using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

namespace GalaxyCoop.Native
{
    internal static class SessionTest
    {
        private static void Require(bool condition)
        {
            if (!condition) throw new Exception("Unexpected native session result");
        }

        private static void Reject(System.Action request, string expected)
        {
            try { request(); }
            catch (InvalidDataException error)
            {
                if (error.Message.IndexOf(expected, StringComparison.OrdinalIgnoreCase) >= 0) return;
                throw;
            }
            throw new Exception("Expected rejection: " + expected);
        }

        private static void Main()
        {
            foreach(CrewedFlight.Vehicle type in Enum.GetValues(typeof(CrewedFlight.Vehicle))){
                var launcher=Guid.NewGuid();
                var local=Guid.NewGuid();
                var worlds=new Dictionary<int,Guid>{{0,launcher},{9,local}};
                var f=new CrewedFlight(Guid.NewGuid(),type,launcher);
                Require(f.LandingOwner(worlds,9)==local && f.Owner==launcher && !f.Landed);
                Reject(()=>f.CommitLanding(worlds,9,launcher),"owner changed");
                f.CommitLanding(worlds,9,local);
                f.CommitLanding(worlds,9,local);
                Require(f.Landed && f.Owner==local);
                Reject(()=>f.CommitLanding(worlds,1,local),"Conflicting");
                var pioneer=new CrewedFlight(Guid.NewGuid(),type,launcher);
                Require(pioneer.LandingOwner(worlds,1)==launcher && !worlds.ContainsKey(1));
                pioneer.CommitLanding(worlds,1,launcher);
                Require(worlds[1]==launcher && pioneer.Owner==launcher);
            }
            Console.WriteLine("Rocket and astronaut pod ownership policies passed");
            TestOpening();
            TestSteamPackets();
            TestWorldProtocol();
            TestPlanetView();
            TestPairedProtocol();
            TestRoomBacklog();
            byte[] checkpoint = Wire.Nonce();
            string key = Convert.ToBase64String(Wire.Nonce());
            var room = new Session(checkpoint);
            int guestApplied = 0;
            using (var server = new RoomServer(IPAddress.Loopback, key))
            {
                Func<byte[], byte[]> process = packet => room.Handle(packet, order =>
                {
                    if (order.X != 9) return false;
                    guestApplied++;
                    room.Record(order);
                    return true;
                });
                Func<byte[], Guid, int, DigOrder?, Session.Reply> exchange = (hash, id, cursor, order) =>
                {
                    var task = Task.Run(() => Session.Exchange(IPAddress.Loopback, key, hash, id, cursor, order));
                    while (!task.IsCompleted)
                    {
                        server.Tick(process);
                        Thread.Sleep(1);
                    }
                    return task.GetAwaiter().GetResult();
                };

                room.Record(new DigOrder(3, 4));
                var joined = exchange(checkpoint, Guid.Empty, 0, null);
                Require(joined.Id != Guid.Empty && joined.Orders.Length == 1 && joined.Orders[0].X == 3);
                var accepted = exchange(checkpoint, joined.Id, 1, new DigOrder(9, 6));
                Require(!accepted.Rejected && accepted.Orders.Length == 1 && accepted.Orders[0].Y == 6);
                var rejected = exchange(checkpoint, joined.Id, 2, new DigOrder(-1, 4));
                Require(rejected.Rejected && rejected.Orders.Length == 0 && guestApplied == 1);

                Reject(() => exchange(Wire.Nonce(), joined.Id, 2, new DigOrder(9, 6)), "Starting save");
                Reject(() => exchange(checkpoint, Guid.NewGuid(), 2, null), "session");
                Reject(() => exchange(checkpoint, joined.Id, 3, null), "cursor");
                Reject(() => exchange(checkpoint, Guid.Empty, 0, new DigOrder(9, 6)), "Join");
                Require(guestApplied == 1);

                for (int i = 0; i < Session.PageSize + 1; i++)
                    room.Record(new DigOrder(i, 10));
                var page = exchange(checkpoint, joined.Id, 2, null);
                Require(page.Orders.Length == Session.PageSize && page.Orders[0].X == 0);
                page = exchange(checkpoint, joined.Id, 2 + Session.PageSize, null);
                Require(page.Orders.Length == 1 && page.Orders[0].X == Session.PageSize);
            }
            Console.WriteLine("Native TCP session: join, ordered replay, command result, checkpoint, session, cursor, paging passed");
        }

        private static void TestOpening()
        {
            var draft = new OpeningDraft();
            Func<string, OpeningSnapshot> map = seed => new OpeningSnapshot
            {
                Common=1, Phase = OpeningPhase.Map,
                Seed = seed,
                Rows = new[] { new OpeningRow { Key = "w9", Label = "Second", Detail = "Starter", Slot = 2 } }
            };
            var original = draft.Observe(map("9"), "settings");
            var edit = new OpeningEdit { Client = Guid.NewGuid(), Draft = original.Draft, Revision = original.Revision, Action = OpeningAction.Ready };
            var packet = OpeningProtocol.Request(edit);
            var mismatched=(byte[])packet.Clone();mismatched[8]^=1;
            Reject(()=>OpeningProtocol.ReadRequest(mismatched),"DLC");
            Require(OpeningProtocol.Matches(packet));
            for(int a=1;a<=31;a+=2)
                for(int b=1;b<=31;b+=2)Require(OpeningProtocol.Shared((byte)a,(byte)b)==(a&b));
            var withoutExpansion=(byte[])packet.Clone();withoutExpansion[16]=30;
            Reject(()=>OpeningProtocol.ReadRequest(withoutExpansion),"眼冒金星");
            withoutExpansion[16]=33;
            Reject(()=>OpeningProtocol.ReadRequest(withoutExpansion),"未知 DLC");
            OpeningProtocol.Local=9;
            var withExtra=OpeningProtocol.Request(edit);
            OpeningProtocol.Local=23;
            Reject(()=>OpeningProtocol.ReadRequest(withExtra),"DLC");
            for(byte a=1;a<=31;a+=2){
                OpeningProtocol.Local=a;
                var offer=OpeningProtocol.Request(edit);
                var profile=PairProtocol.TransportProfile;
                for(byte b=1;b<=31;b+=2){
                    OpeningProtocol.Local=b;
                    if(a==b){
                        Require(OpeningProtocol.ReadRequest(offer).Available==a);
                        Require(PairProtocol.CompatibleProfile(profile));
                    }else{
                        Reject(()=>OpeningProtocol.ReadRequest(offer),"DLC");
                        Reject(()=>PairProtocol.CompatibleProfile(profile),"DLC");
                    }
                }
            }
            OpeningProtocol.Local=23;
            var unavailable=map("9");unavailable.Common=9;
            Reject(()=>OpeningProtocol.ReadReply(OpeningProtocol.Reply(new OpeningDraft().Observe(unavailable))),"DLC");
            OpeningProtocol.Local=1;
            var received=OpeningProtocol.ReadRequest(packet);
            Require(received.Nickname=="");
            edit.Nickname="青禾 · 测试";
            var named=OpeningProtocol.ReadRequest(OpeningProtocol.Request(edit));
            Require(named.Nickname==edit.Nickname && named.Client==edit.Client && named.Draft==edit.Draft);
            edit.Nickname=new string('A',17);
            Reject(()=>OpeningProtocol.ReadRequest(OpeningProtocol.Request(edit)),"field limit");
            edit.Nickname="";
            received.Key=draft.Offer(received);
            Require(!draft.Observe(map("9"),"settings").GuestReady);
            draft.Acknowledge(received);
            Reject(()=>draft.Acknowledge(received),"回执");
            var stable = OpeningProtocol.ReadReply(OpeningProtocol.Reply(draft.Observe(map("9"), "settings")));
            Require(stable.GuestReady && stable.Revision == original.Revision && stable.Rows[0].Slot == 2);
            draft.ConfirmHost(stable.Revision,true);
            var both=OpeningProtocol.ReadReply(OpeningProtocol.Reply(draft.Observe(map("9"),"settings")));
            Require(both.HostReady && both.GuestReady && both.Revision==stable.Revision);
            draft.Withdraw(edit);
            var withdrawn=draft.Observe(map("9"),"settings");
            Require(!withdrawn.GuestReady && withdrawn.HostReady && withdrawn.Revision>both.Revision);
            Reject(()=>draft.Acknowledge(received),"开局设置已更新");
            edit.Revision=withdrawn.Revision;
            edit.Key=draft.Offer(edit);
            draft.Acknowledge(edit);
            var owners=draft.Observe(map("10"),"settings");
            Require(!owners.HostReady && !owners.GuestReady && owners.Revision>original.Revision);
            Reject(()=>draft.ConfirmHost(original.Revision,true),"变化");
            Reject(() => draft.DemandCurrent(edit), "开局设置已更新");
            var changed = draft.Observe(map("9"), "different hex placement");
            Require(!changed.GuestReady && changed.Revision > original.Revision);
            Reject(() => draft.DemandCurrent(edit), "开局设置已更新");
            edit.Draft = Guid.NewGuid();
            edit.Revision = changed.Revision;
            Reject(() => draft.DemandCurrent(edit), "开局设置已更新");
            Reject(() => OpeningProtocol.ReadRequest(packet.Concat(new byte[] { 0 }).ToArray()), "Unexpected");
            var oversize = new OpeningEdit { Client = Guid.NewGuid(), Draft = original.Draft, Revision = 1, Action = OpeningAction.Rename, Value = new string('x', 129) };
            Reject(() => OpeningProtocol.ReadRequest(OpeningProtocol.Request(oversize)), "field limit");
            Console.WriteLine("Opening edits and confirmation follow the authoritative draft revision");
        }

        private static void TestSteamPackets()
        {
            var probe = new SteamPacket(SteamPacketKind.Probe, 123, 7, new byte[0]).Encode();
            var decoded = SteamPacket.Decode(probe);
            Require(decoded.Kind == SteamPacketKind.Probe && decoded.Lobby == 123 &&
                decoded.Sequence == 7 && decoded.Body.Length == 0);
            byte[] checkpoint = Wire.Nonce();
            var session = new Session(checkpoint);
            byte[] request = Session.EncodeRequest(checkpoint, Guid.Empty, 0, null);
            var inbound = SteamPacket.Decode(new SteamPacket(SteamPacketKind.Request, 123, 8, request).Encode());
            byte[] result = session.Handle(inbound.Body, order => false);
            var outbound = SteamPacket.Decode(new SteamPacket(SteamPacketKind.Reply, 123, 8, result).Encode());
            Require(Session.DecodeReply(outbound.Body, Guid.Empty).Id != Guid.Empty);
            Require(SteamPacket.LaunchLobby(new[]{ "ONI.exe", "-logFile", "path", "+connect_lobby", "123" }) == 123);
            Require(SteamPacket.LaunchLobby(new[]{ "ONI.exe", "+connect_lobby" }) == 0);
            Require(SteamPacket.LaunchLobby(new[]{ "ONI.exe", "+connect_lobby", "invalid" }) == 0);
            Reject(() => SteamPacket.Decode(new byte[SteamPacket.HeaderSize - 1]), "size");
            probe[0] ^= 1;
            Reject(() => SteamPacket.Decode(probe), "protocol");
            Reject(() => new SteamPacket(SteamPacketKind.ProbeReply, 123, 0, new byte[0]), "Malformed");
            Console.WriteLine("Steam packet framing, cold invite argument and unchanged game handshake passed");
        }

        private static void TestWorldProtocol()
        {
            Guid session = Guid.NewGuid();
            var original = new byte[WorldProtocol.ChunkSize * 2 + 123];
            byte[] expected;
            using (var random = RandomNumberGenerator.Create()) random.GetBytes(original);
            using (var sha = SHA256.Create()) expected = sha.ComputeHash(original);
            byte[] info = WorldProtocol.Info(session, original.Length, expected);
            Guid receivedSession;
            int size;
            byte[] receivedHash;
            WorldProtocol.ReadInfo(info, out receivedSession, out size, out receivedHash);
            Require(receivedSession == session && size == original.Length &&
                Convert.ToBase64String(receivedHash) == Convert.ToBase64String(expected));

            var downloaded = new byte[size];
            for (int index = 0; index < 3; index++)
            {
                var frame = new SteamPacket(SteamPacketKind.Reply, 123, (uint)index + 1, WorldProtocol.Chunk(index, original));
                WorldProtocol.ReadChunk(SteamPacket.Decode(frame.Encode()).Body, index, downloaded);
            }
            using (var sha = SHA256.Create())
                Require(Convert.ToBase64String(sha.ComputeHash(downloaded)) == Convert.ToBase64String(expected));
            Reject(() => WorldProtocol.ReadChunk(WorldProtocol.Chunk(1, original), 0, downloaded), "Unexpected checkpoint");
            Reject(() => WorldProtocol.Chunk(3, original), "out of range");

            var target = new WorldCell(9, 62, 73);
            var request = WorldProtocol.Parse(WorldProtocol.Request(WorldRequestKind.Dig, session, 0, target));
            Require(request.Kind == WorldRequestKind.Dig && request.Session == session && request.Index == 0 &&
                request.Target.World == 9 && request.Target.X == 62 && request.Target.Y == 73);
            var changes = new List<WorldChange>
            {
                new WorldChange { Target = target, Kind = WorldChangeKind.Work, Work = WorkType.StorageBin,
                    State = WorkState.Planned, Priority = 8, Element = 8 },
                new WorldChange { Target = target, Kind = WorldChangeKind.Terrain, Element = 8, Temperature = 300f, Mass = 1.5f }
            };
            var page = WorldProtocol.Changes(9, changes, 0);
            var reply = WorldProtocol.ReadChanges(page, 9, 0);
            Require(reply.Length == 2 && reply[0].Target.World == 9 && reply[0].State == WorkState.Planned &&
                 reply[0].Work == WorkType.StorageBin && reply[0].Priority == 8 && reply[1].Kind == WorldChangeKind.Terrain &&
                 reply[1].Mass == 1.5f);
            var build = WorldProtocol.Parse(WorldProtocol.Request(WorldRequestKind.Build, session, 0, target, WorkType.MeshTile, 8, 9));
            Require(build.Kind == WorldRequestKind.Build && build.Work == WorkType.MeshTile && build.Material == 8 && build.Priority == 9);
            Require(WorldProtocol.ReadAcknowledgement(WorldProtocol.Acknowledge(build, true), build));
            Require(!WorldProtocol.ReadAcknowledgement(WorldProtocol.Acknowledge(build, false), build));
            Reject(() => WorldProtocol.ReadAcknowledgement(WorldProtocol.Acknowledge(build, true), request), "does not match");
            Reject(() => WorldProtocol.ReadChanges(page, 9, 1), "out of order");
            Reject(() => WorldProtocol.ReadChanges(page, 0, 0), "different asteroid");
            Reject(() => WorldProtocol.ReadChanges(WorldProtocol.Changes(0, changes, 0), 0, 0), "different asteroid");
            var poll = WorldProtocol.Parse(WorldProtocol.Request(WorldRequestKind.Poll, session, 2, target));
            Require(poll.Target.World == 9 && poll.Index == 2 &&
                WorldProtocol.ReadChanges(WorldProtocol.Changes(9, changes, 2), 9, 2).Length == 0);
            Console.WriteLine("World checkpoint, per-asteroid work cursors, command acknowledgement and work state passed");
        }

        private static void TestPlanetView()
        {
            Guid session = Guid.NewGuid();
            var target = new WorldCell(9, 62, 73);
            int slice = WorldProtocol.MaterialSlice(target.X);
            var request = WorldProtocol.Parse(WorldProtocol.Request(WorldRequestKind.View, session, slice, target));
            Require(request.Kind == WorldRequestKind.View && request.Session == session && request.Target.World == 9 && request.Index == slice);
            var model = new AsteroidView {
                People = new[] { new DuplicantView { Id = 732, X = 63.5f, Y = 74f, Animation = -125, Elapsed = 0.5f, FlipX = true } },
                Materials = new[] { new WorldChange { Target = target, Element = 8, Mass = 20f, Temperature = 300f } }
            };
            var view = WorldProtocol.View(9, slice, model);
            var copy = WorldProtocol.ReadView(view, 9, slice);
            var person = copy.People[0];
            Require(person.Id == 732 && person.X == 63.5f && person.Y == 74f && person.Animation == -125 &&
                person.Elapsed == 0.5f && person.FlipX && copy.Materials[0].Target.X == 62 && copy.Materials[0].Mass == 20f);
            Reject(() => WorldProtocol.ReadView(view, 0, slice), "does not match");
            Reject(() => WorldProtocol.ReadView(view, 9, 0), "does not match");
            Reject(() => WorldProtocol.ReadView(WorldProtocol.View(9, 0, model), 9, 0), "outside the requested slice");
            model.People[0].Elapsed = float.NaN;
            Reject(() => WorldProtocol.ReadView(WorldProtocol.View(9, slice, model), 9, slice), "Invalid duplicant");
            var max = new AsteroidView { People = new DuplicantView[WorldProtocol.MaxViewPeople],
                Materials = new WorldChange[WorldProtocol.MaxViewMaterials] };
            for (int i = 0; i < max.Materials.Length; i++) max.Materials[i] = copy.Materials[0];
            var packet = new SteamPacket(SteamPacketKind.Reply, 123, 1, WorldProtocol.View(9, slice, max));
            Require(SteamPacket.Decode(packet.Encode()).Body.Length == packet.Body.Length);
            Console.WriteLine("Asteroid view scope, duplicant animation, loose material and maximum Steam frame passed");
        }

        // Run only on loopback, with no concurrent game room on Session.Port.
        private static void TestRoomBacklog()
        {
            string key=Convert.ToBase64String(Wire.Nonce());
            int applied=0;
            Func<int,Task<byte[]>> send=number=>Task.Run(()=>Wire.Exchange(IPAddress.Loopback,Session.Port,key,BitConverter.GetBytes(number)));
            var slot=typeof(RoomServer).GetField("pending",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance);
            using(var server=new RoomServer(IPAddress.Loopback,key)){
                var stale=send(0);
                Require(SpinWait.SpinUntil(()=>slot.GetValue(server)!=null,5000));
                // Let the real 15 second worker deadline elapse with the game thread blocked.
                Require(SpinWait.SpinUntil(()=>stale.IsCompleted,22000));
                try{stale.GetAwaiter().GetResult();throw new Exception("Expired request got a reply");}
                catch(IOException){}
                Require(slot.GetValue(server)==null);
                server.Tick(data=>{applied++;return data;});
                Require(applied==0);
            }
            for(int index=1;index<=100;index++){
                using(var server=new RoomServer(IPAddress.Loopback,key)){
                    var current=send(index);
                    var end=System.DateTime.UtcNow.AddSeconds(5);
                    while(!current.IsCompleted && System.DateTime.UtcNow<end){
                        server.Tick(data=>{Require(BitConverter.ToInt32(data,0)==index);applied++;return data;});
                        Thread.Sleep(1);
                    }
                    Require(current.IsCompleted && BitConverter.ToInt32(current.GetAwaiter().GetResult(),0)==index);
                    var closing=send(-1);
                    Require(SpinWait.SpinUntil(()=>slot.GetValue(server)!=null,5000));
                    server.Dispose();
                    Require(SpinWait.SpinUntil(()=>closing.IsCompleted,5000));
                    try{closing.GetAwaiter().GetResult();throw new Exception("Closed room replied");}
                    catch(IOException){}
                    server.Tick(data=>{applied++;return data;});
                    Require(applied==index && slot.GetValue(server)==null);
                }
            }
            Console.WriteLine("Expired request dropped, 100 loopback room restarts, 100 live requests and 100 interrupted requests verified");
        }

        private static void TestColonyVotes()
        {
            var host=new ColonyVote();
            var guest=new ColonyVote();
            var empty=ColonyStatus.Empty;
            foreach(var alive in new[]{ColonyStatus.Unknown,ColonyStatus.Living}){
                host.Observe(true,guest.Reply(false,alive),true);
                guest.Observe(false,host.Reply(true,empty),false);
                Require(!host.Approved && !guest.Approved);
                host.Observe(true,guest.Reply(false,empty),false);
                guest.Observe(false,host.Reply(true,alive),true);
                Require(!host.Approved && !guest.Approved);
            }
            host.Observe(true,guest.Reply(false,empty),true);
            guest.Observe(false,host.Reply(true,empty),true);
            Require(host.Last==ColonyStatus.Check && !host.Approved && !guest.Approved);
            // A person can reappear between the first empty report and confirmation.
            host.Observe(true,guest.Reply(false,ColonyStatus.Living),true);
            guest.Observe(false,host.Reply(true,empty),false);
            Require(!host.Approved && !guest.Approved);
            host.Observe(true,guest.Reply(false,empty),true);
            guest.Observe(false,host.Reply(true,empty),true);
            host.Observe(true,guest.Reply(false,empty),false);
            guest.Observe(false,host.Reply(true,ColonyStatus.Unknown),true);
            Require(!host.Approved && !guest.Approved);
            for(int i=0;i<2;i++){
                host.Observe(true,guest.Reply(false,empty),true);
                guest.Observe(false,host.Reply(true,empty),true);
                Require(host.Approved==(i==1) && guest.Approved==(i==1));
            }
            Reject(()=>new ColonyVote().Observe(false,ColonyStatus.End,true),"sequence");
            Reject(()=>new ColonyVote().Observe(true,ColonyStatus.Confirm,true),"sequence");
            Reject(()=>new ColonyVote().Observe(true,ColonyStatus.Check,true),"sequence");
            Reject(()=>new ColonyVote().Observe(false,ColonyStatus.Confirm,true),"sequence");
            Console.WriteLine("Loss votes: asymmetric, unknown, restored, both empty and stale session cases passed");
        }

        private static void TestPairedProtocol()
        {
            TestColonyVotes();
            var packet = new PairPacket { Binding = Guid.NewGuid(), Colony = Guid.NewGuid(), Instance = Guid.NewGuid(),
                Turn = 14 };
            packet.PreviousGuest=Guid.NewGuid();packet.PreviousHost=Guid.NewGuid();
            packet.Freight = new byte[PairProtocol.FreightLimit];
            packet.Freight[0]=71;
            packet.Dock=new byte[PairProtocol.DockLimit];
            packet.Dock[3]=42;
            packet.Fleet=new byte[PairProtocol.FleetLimit];
            packet.Fleet[packet.Fleet.Length-1]=63;
            packet.FlightMap=new byte[PairProtocol.RouteLimit];
            packet.FlightMap[1023]=31;
            packet.Radio=new byte[PairProtocol.RadioLimit];
            packet.Radio[packet.Radio.Length-1]=113;
            packet.Offer=new byte[PairProtocol.KnowledgeLimit];
            packet.Reply=new byte[PairProtocol.KnowledgeLimit];
            packet.Reply[0]=14;
            packet.Cells=new byte[PairProtocol.CellLimit];
            packet.Cells[packet.Cells.Length-1]=21;
            packet.Sky=new byte[PairProtocol.SkyLimit];
            packet.Sky[packet.Sky.Length-1]=56;
            packet.Mining=new byte[PairProtocol.MiningLimit];
            packet.Mining[packet.Mining.Length-1]=47;
            packet.Applying=true;
            packet.Branch=Guid.NewGuid();packet.Point=Guid.NewGuid();packet.PointStage=3;
            packet.Subscribe=7;packet.Served=3;packet.ColonyState=ColonyStatus.Check;
            packet.ChatId=7;packet.ChatAck=5;packet.Latency=241;
            packet.Message=new string('星',PairProtocol.ChatLimit);
            packet.Publication = new byte[PairProtocol.Slice + 64];
            packet.Publication[0] = 17;
            byte[] bytes = PairProtocol.Write(packet);
            var steam = new SteamPacket(SteamPacketKind.Reply, 123, 1, bytes);
            var copy = PairProtocol.Read(SteamPacket.Decode(steam.Encode()).Body);
            Require(copy.PreviousGuest==packet.PreviousGuest && copy.PreviousHost==packet.PreviousHost);
            Require(copy.Publication.SequenceEqual(packet.Publication));
            Require(copy.Message==packet.Message && copy.ChatId==7 && copy.ChatAck==5 && copy.Latency==241);
            foreach(string invalid in new[]{"","  ","a\nb","abc\0","\ud800",packet.Message+"!"}){
                packet.Message=invalid;
                Reject(()=>PairProtocol.Write(packet),"聊天");
            }
            packet.Message=copy.Message;
            var malformed=(byte[])bytes.Clone();malformed[malformed.Length-21]=0xff;
            var ignored=PairProtocol.Read(malformed);
            Require(ignored.Message==null && ignored.ChatId==7 && ignored.Freight.SequenceEqual(packet.Freight));
            packet.Authority=Guid.NewGuid();packet.OwnerReady=true;packet.Handover=new byte[192];
            packet.Handover[191]=42;
            var assigned=PairProtocol.Read(PairProtocol.Write(packet));
            Require(assigned.Authority==packet.Authority && assigned.OwnerReady && assigned.Handover.SequenceEqual(packet.Handover));
            packet.Handover=new byte[193];
            Reject(()=>PairProtocol.Write(packet),"交接头");
            packet.Handover=null;
            packet.Latency=15001;Reject(()=>PairProtocol.Write(packet),"延迟");packet.Latency=copy.Latency;
            Require(copy.Freight.SequenceEqual(packet.Freight));
            Require(copy.Subscribe==7 && copy.Served==3 && copy.ColonyState==ColonyStatus.Check);
            Require(copy.Branch==packet.Branch && copy.Point==packet.Point && copy.PointStage==3);
            packet.PointStage=6;
            Reject(()=>PairProtocol.Read(PairProtocol.Write(packet)),"无效的共同存档请求");
            packet.PointStage=3;
            packet.ColonyState=(ColonyStatus)255;
            Reject(()=>PairProtocol.Read(PairProtocol.Write(packet)),"Unknown colony status");
            packet.ColonyState=ColonyStatus.Check;
            Require(copy.Applying && copy.FlightMap.SequenceEqual(packet.FlightMap));
            packet.PadProbe=Guid.NewGuid();packet.PadEcho=Guid.NewGuid();packet.HeldPad=109;
            packet.Pads=Enumerable.Range(1,1024).Select(i=>i*4+i%3).ToArray();
            var pads=PairProtocol.Read(SteamPacket.Decode(new SteamPacket(SteamPacketKind.Reply,125,1,
                PairProtocol.Write(packet)).Encode()).Body);
            Require(pads.PadProbe==packet.PadProbe && pads.PadEcho==packet.PadEcho &&
                pads.HeldPad==109 && pads.Pads.SequenceEqual(packet.Pads));
            packet.Pads=new int[1025];
            Reject(()=>PairProtocol.Write(packet),"平台数量");
            packet.Pads=null;
            Require(copy.Dock.SequenceEqual(packet.Dock));
            packet.Dock=new byte[PairProtocol.DockLimit+1];
            Reject(()=>PairProtocol.Write(packet),"Oversized docking request");
            packet.Dock=copy.Dock;
            Require(copy.Fleet.SequenceEqual(packet.Fleet));
            packet.Fleet=new byte[PairProtocol.FleetLimit+1];
            Reject(()=>PairProtocol.Write(packet),"Oversized fleet");
            packet.Fleet=copy.Fleet;
            Require(copy.Radio.SequenceEqual(packet.Radio));
            Require(copy.Cells.SequenceEqual(packet.Cells));
            Require(copy.Sky.SequenceEqual(packet.Sky));
            packet.Sky=new byte[PairProtocol.SkyLimit+1];
            Reject(()=>PairProtocol.Write(packet),"Oversized sky");
            packet.Sky=copy.Sky;
            Require(copy.Mining.SequenceEqual(packet.Mining));
            packet.Mining=new byte[PairProtocol.MiningLimit+1];
            Reject(()=>PairProtocol.Write(packet),"Oversized mining");
            packet.Mining=copy.Mining;
            packet.Cells=new byte[PairProtocol.CellLimit+1];
            Reject(()=>PairProtocol.Write(packet),"Oversized star cells");
            packet.Cells=copy.Cells;
            Require(copy.Offer.SequenceEqual(packet.Offer) && copy.Reply.SequenceEqual(packet.Reply));
            packet.Offer=new byte[PairProtocol.KnowledgeLimit+1];
            Reject(()=>PairProtocol.Write(packet),"Oversized knowledge");
            packet.Offer=copy.Offer;
            packet.Radio=new byte[PairProtocol.RadioLimit+1];
            Reject(()=>PairProtocol.Write(packet),"Oversized radio");
            packet.Radio=copy.Radio;
            packet.FlightMap=new byte[PairProtocol.RouteLimit+1];
            Reject(()=>PairProtocol.Write(packet),"Oversized flight map");
            packet.FlightMap=copy.FlightMap;
            packet.Freight=new byte[PairProtocol.FreightLimit+1];
            Reject(()=>PairProtocol.Write(packet),"Oversized freight");
            packet.Freight=copy.Freight;
            Require(bytes.Length<=PairProtocol.MaxPacket && copy.Turn==packet.Turn &&
                copy.Binding==packet.Binding && copy.Instance==packet.Instance && copy.Colony==packet.Colony);
            var target=new WorldCell(PairProtocol.GuestWorld,40,56);
            var command=WorldProtocol.Request(WorldRequestKind.Dig,packet.Binding,0,target);
            var injected=PairProtocol.Write(new PairPacket { Binding=packet.Binding, Turn=1 }).Concat(command).ToArray();
            Reject(()=>PairProtocol.Read(injected),"Unexpected paired packet data");
            var obsolete = (byte[])bytes.Clone();
            obsolete[4] = (byte)(PairProtocol.Version - 1);
            Reject(() => PairProtocol.Read(obsolete), "protocol");
            var otherSave=(byte[])bytes.Clone();otherSave[24]^=2;
            Reject(()=>PairProtocol.Read(otherSave),"DLC");
            var otherProfile=(byte[])bytes.Clone();otherProfile[16]^=1;
            Reject(()=>PairProtocol.Read(otherProfile),"DLC");
            var cancel = WorldProtocol.Parse(WorldProtocol.Request(WorldRequestKind.Cancel, packet.Binding,
                (int)WorkState.Deconstruct, target, WorkType.Tile));
            Require(cancel.Kind == WorldRequestKind.Cancel && cancel.Work == WorkType.Tile && cancel.Index == (int)WorkState.Deconstruct);
            Reject(() => PairProtocol.Read(PairProtocol.Error("Paired binding differs")), "binding differs");
            packet.Publication = new byte[PairProtocol.Slice + 65];
            Reject(() => PairProtocol.Write(packet), "超长订阅");
            packet.Publication = new byte[PairProtocol.TransferSlice+1];
            Reject(() => PairProtocol.Write(packet), "Oversized");
            var big=new PairPacket{Turn=2,Publication=new byte[PairProtocol.TransferSlice],Handover=new byte[]{3}};
            Require(PairProtocol.Read(PairProtocol.Write(big)).Publication.Length==PairProtocol.TransferSlice);
            big.Safety=new byte[57];
            Reject(()=>PairProtocol.Write(big),"安全档");
            big.Turn=1;big.Handover=new byte[]{7};big.Publication=null;
            Require(PairProtocol.Read(PairProtocol.Write(big)).Safety.Length==57);
            packet.Publication = null;
            Console.WriteLine("Read-only pairs exchange snapshots, freight and flight data and reject appended commands");
        }
    }
}
