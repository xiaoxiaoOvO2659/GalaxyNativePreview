using System;
using System.IO;
using System.Text;

namespace GalaxyCoop.Native
{
    internal sealed class PairPacket
    {
        internal Guid Binding, Colony, Instance, PreviousGuest, PreviousHost;
        internal int Turn,Subscribe,Served;
        internal Guid PadProbe,PadEcho;
        internal int HeldPad=-1;
        internal int[] Pads;
        internal int Latency,ChatId,ChatAck;
        internal string Message;
        internal Guid Authority;
        internal bool OwnerReady,StandardPrinting;
        internal byte[] Handover, Safety;
        internal bool Applying;
        internal ColonyStatus ColonyState;
        internal Guid Branch,Point;
        internal byte PointStage;
        internal Guid UpgradeKey;
        internal string UpgradePlan;
        internal byte[] Publication, Freight, FlightMap, Radio, Offer, Reply, Cells, Mining, Sky, Fleet, Dock;
    }

    // Requests and replies are ordered within a single authenticated pair session.
    // Never treat a missing status or the previous connection as a vote.
    internal enum ColonyStatus : byte { Unknown, Living, Empty, Check, Confirm, End }
    internal sealed class ColonyVote
    {
        internal ColonyStatus Last,Peer;
        internal bool Approved;
        internal void Observe(bool host,ColonyStatus received,bool empty)
        {
            if(received>ColonyStatus.End || (host && (received==ColonyStatus.Check || received==ColonyStatus.End)) ||
               (!host && received==ColonyStatus.Confirm) ||
               (received==ColonyStatus.Check && Last!=ColonyStatus.Empty) ||
               (received==ColonyStatus.Confirm && Last!=ColonyStatus.Check) ||
               (received==ColonyStatus.End && Last!=ColonyStatus.Confirm))
                throw new InvalidDataException("Invalid colony status sequence");
            Peer=received;
            Approved=!host && empty && received==ColonyStatus.End;
        }
        internal ColonyStatus Reply(bool host,ColonyStatus local)
        {
            if(local>ColonyStatus.Empty)throw new InvalidDataException("Invalid local colony status");
            Last=local;
            if(local==ColonyStatus.Empty){
                if(host && Peer==ColonyStatus.Empty)Last=ColonyStatus.Check;
                if(host && Peer==ColonyStatus.Confirm)Last=ColonyStatus.End;
                if(!host && Peer==ColonyStatus.Check)Last=ColonyStatus.Confirm;
            }
            if(host)Approved=Last==ColonyStatus.End;
            else if(local!=ColonyStatus.Empty)Approved=false;
            return Last;
        }
    }

    internal static class PairProtocol
    {
        private const int Signature = 0x3150474f;
        internal const int Version = 74;
        internal const string Release = "0.3.137";
        private const int PadLimit=1024;
        internal const int FleetCount=64, GroundCrew=2048, RouteLimit=3*1024;
        internal const int TransferSlice=112*1024;
        // Set once on the game thread at menu initialization. Network code only reads the value.
        internal static ulong Profile { get; set; }
        // Wire-only discriminator. Never change the on-disk profile or offsets.
        internal static ulong TransportProfile { get { return Profile ^ 0x4754313030000000UL ^ OpeningProtocol.Local; } }
        internal static ulong Enabled132(ulong incoming){return incoming ^ Profile ^ 0x4754313030000000UL;}
        internal static bool CompatibleProfile(ulong incoming){
            ulong remote=Enabled132(incoming);
            if(remote>31)return false;
            OpeningProtocol.Shared(OpeningProtocol.Local,(byte)remote);
            return true;
        }
        internal static byte SavePacks = 1;
        internal const int SkyLimit = 8 * 1024;
        internal const int MiningLimit = 8 * 1024;
        internal const int CellLimit = 16 * 1024;
        internal const int KnowledgeLimit = 2 * 1024;
        internal const int RadioLimit = 3072;
        internal const int MaxPacket = 128 * 1024;
        internal const int FleetLimit = 22 * 1024;
        internal const int DockLimit = 512;
        // Leave room for a full platform roster even at all channel limits.
        internal const int Slice = 33 * 1024;
        internal const int FreightLimit = 21 * 1024;
        internal const int HostWorld = 0, GuestWorld = 9;

        internal const int ChatLimit=160;
        private static readonly Encoding Utf8=new UTF8Encoding(false,true);
        internal static bool ValidMessage(string text)
        {
            if(string.IsNullOrWhiteSpace(text) || text.Length>ChatLimit)return false;
            foreach(char c in text)if(char.IsControl(c) || c=='\u2028' || c=='\u2029' ||
                (c>='\u202a' && c<='\u202e') || (c>='\u2066' && c<='\u2069'))return false;
            try{return Utf8.GetByteCount(text)<=ChatLimit*3;}
            catch(EncoderFallbackException){return false;}
        }
        private static void CheckChat(PairPacket p)
        {
            if(p.Latency<0 || p.Latency>15000 || p.ChatId<0 || p.ChatAck<0 ||
                (p.ChatId==0?p.Message!=null:!ValidMessage(p.Message) && !(p.Message!=null && p.Message.Length<=ChatLimit && p.Message.StartsWith("\u001fGTA368|",StringComparison.Ordinal) && ValidMessage(p.Message.Substring(1)))))
                throw new InvalidDataException("无效的聊天或延迟数据");
        }

        internal static byte[] Write(PairPacket packet)
        {
            return Encode(writer =>
            {
                writer.Write(Signature);
                writer.Write(Version);
                writer.Write(WorldProtocol.Version);
                writer.Write(WorldProtocol.Build);
                writer.Write(TransportProfile);
                writer.Write(SavePacks);
                writer.Write(true);
                writer.Write(packet.Binding.ToByteArray());
                writer.Write(packet.Colony.ToByteArray());
                writer.Write(packet.Instance.ToByteArray());
                writer.Write(packet.PreviousGuest.ToByteArray());
                writer.Write(packet.PreviousHost.ToByteArray());
                writer.Write(packet.Turn);
                writer.Write(packet.Applying);writer.Write(packet.StandardPrinting);
                writer.Write(packet.Subscribe);
                writer.Write(packet.Served);
                writer.Write((byte)packet.ColonyState);
                writer.Write(packet.Branch.ToByteArray());
                writer.Write(packet.Point.ToByteArray());
                writer.Write((byte)(packet.PointStage|(packet.UpgradeKey==Guid.Empty?0:128)));
                if(packet.UpgradeKey!=Guid.Empty){
                    writer.Write(packet.UpgradeKey.ToByteArray());writer.Write(packet.UpgradePlan);
                }
                writer.Write(packet.PadProbe.ToByteArray());
                writer.Write(packet.PadEcho.ToByteArray());
                writer.Write(packet.HeldPad);
                int pads=packet.Pads==null?0:packet.Pads.Length;
                if(pads>PadLimit)throw new InvalidDataException("火箭平台数量超限");
                writer.Write((ushort)pads);
                for(int i=0;i<pads;i++)writer.Write(packet.Pads[i]);
                int size = packet.Publication == null ? 0 : packet.Publication.Length;
                if (size > TransferSlice) throw new InvalidDataException("Oversized planet fragment");
                writer.Write(size);
                if (size != 0) writer.Write(packet.Publication);
                int freight=packet.Freight==null?0:packet.Freight.Length;
                if(freight>FreightLimit)throw new InvalidDataException("Oversized freight");
                writer.Write(freight);
                if(freight!=0)writer.Write(packet.Freight);
                var map=packet.FlightMap??new byte[0];
                if(map.Length>RouteLimit)throw new InvalidDataException("Oversized flight map");
                writer.Write(map.Length);writer.Write(map);
                var fleet=packet.Fleet??new byte[0];
                if(fleet.Length>FleetLimit)throw new InvalidDataException("Oversized fleet");
                writer.Write(fleet.Length);writer.Write(fleet);
                var dock=packet.Dock??new byte[0];
                if(dock.Length>DockLimit)throw new InvalidDataException("Oversized docking request");
                writer.Write(dock.Length);writer.Write(dock);
                var radio=packet.Radio??new byte[0];
                if(radio.Length>RadioLimit)throw new InvalidDataException("Oversized radio frame");
                writer.Write(radio.Length);writer.Write(radio);
                int cells=packet.Cells==null?0:packet.Cells.Length;
                if(cells>CellLimit)throw new InvalidDataException("Oversized star cells");
                writer.Write(cells);
                if(cells>0)writer.Write(packet.Cells);
                int mining=packet.Mining==null?0:packet.Mining.Length;
                if(mining>MiningLimit)throw new InvalidDataException("Oversized mining");
                writer.Write(mining);
                if(mining>0)writer.Write(packet.Mining);
                int sky=packet.Sky==null?0:packet.Sky.Length;
                if(sky>SkyLimit)throw new InvalidDataException("Oversized sky");
                writer.Write(sky);
                if(sky>0)writer.Write(packet.Sky);
                foreach(var frame in new[]{packet.Offer,packet.Reply}){
                    int length=frame==null?0:frame.Length;
                    if(length>KnowledgeLimit)throw new InvalidDataException("Oversized knowledge frame");
                    writer.Write(length);
                    if(length>0)writer.Write(frame);
                }
                CheckChat(packet);
                writer.Write(packet.Latency);
                writer.Write(packet.ChatAck);
                writer.Write(packet.ChatId);
                if(packet.ChatId!=0){
                    var text=Utf8.GetBytes(packet.Message);
                    writer.Write((ushort)text.Length);writer.Write(text);
                }
                writer.Write(packet.Authority.ToByteArray());writer.Write(packet.OwnerReady);
                var transfer=packet.Handover;
                if(transfer!=null && transfer.Length>192)throw new InvalidDataException("交接头过长");
                writer.Write((byte)(transfer==null?0:transfer.Length));
                if(transfer!=null)writer.Write(transfer);
                if(size>Slice+64 && (transfer==null || transfer.Length==0 || transfer[0]!=3))throw new InvalidDataException("超长订阅分片");
                var proof=packet.Safety??new byte[0];
                if(proof.Length>2048 || (proof.Length!=0 && packet.Turn!=1))throw new InvalidDataException("安全档消息无效");
                writer.Write((ushort)proof.Length);writer.Write(proof);
                if(writer.BaseStream.Length>MaxPacket)throw new InvalidDataException("Paired packet exceeds its limit");
            });
        }

        private static byte[] ReadKnowledge(BinaryReader reader)
        {
            int length=reader.ReadInt32();
            if(length<0 || length>reader.BaseStream.Length-reader.BaseStream.Position)throw new InvalidDataException("Invalid knowledge frame");
            if(length>KnowledgeLimit){reader.BaseStream.Position+=length;return null;}
            return length==0?null:Wire.Read(reader.BaseStream,length);
        }

        internal static PairPacket Read(byte[] bytes)
        {
            if (bytes.Length > MaxPacket) throw new InvalidDataException("Paired packet exceeds its limit");
            using (var reader = Reader(bytes))
            {
                if (reader.ReadInt32() != Signature || reader.ReadInt32() != Version ||
                    reader.ReadInt32() != WorldProtocol.Version ||
                    reader.ReadInt32() != WorldProtocol.Build)
                    throw new InvalidDataException("联机协议或游戏版本不一致 (protocol)，请双方安装相同试玩包");
                if(!CompatibleProfile(reader.ReadUInt64()) || reader.ReadByte()!=SavePacks)throw new InvalidDataException("地图组件、试玩包或 DLC 不一致，请核对联机面板");
                if (!reader.ReadBoolean()) throw new InvalidDataException(reader.ReadString());
                var packet = new PairPacket { Binding = ReadGuid(reader), Colony = ReadGuid(reader),
                    Instance = ReadGuid(reader), PreviousGuest=ReadGuid(reader), PreviousHost=ReadGuid(reader), Turn = reader.ReadInt32(), Applying=reader.ReadBoolean(),StandardPrinting=reader.ReadBoolean(),
                    Subscribe=reader.ReadInt32(), Served=reader.ReadInt32() };
                packet.ColonyState=(ColonyStatus)reader.ReadByte();
                if(packet.ColonyState>ColonyStatus.End)throw new InvalidDataException("Unknown colony status");
                packet.Branch=ReadGuid(reader);packet.Point=ReadGuid(reader);packet.PointStage=reader.ReadByte();
                if((packet.PointStage&128)!=0){
                    packet.PointStage&=127;packet.UpgradeKey=ReadGuid(reader);packet.UpgradePlan=reader.ReadString();
                    if(packet.PointStage==0 || packet.UpgradeKey==Guid.Empty || packet.UpgradePlan.Length!=64)throw new InvalidDataException("多人升级请求无效");
                }
                packet.PadProbe=ReadGuid(reader);packet.PadEcho=ReadGuid(reader);
                packet.HeldPad=reader.ReadInt32();
                int pads=reader.ReadUInt16();
                if(pads>PadLimit || packet.HeldPad< -1)throw new InvalidDataException("平台状态无效");
                packet.Pads=new int[pads];
                for(int i=0;i<pads;i++)packet.Pads[i]=reader.ReadInt32();
                if(packet.PointStage>5 || (packet.PointStage==0)!=(packet.Point==Guid.Empty))
                    throw new InvalidDataException("无效的共同存档请求");
                if(packet.Subscribe<0 || packet.Served<0)throw new InvalidDataException("Invalid subscription sequence");
                int size = reader.ReadInt32();
                if (size < 0 || size > TransferSlice) throw new InvalidDataException("Invalid planet fragment");
                if (size != 0) packet.Publication = Wire.Read(reader.BaseStream, size);
                int freight=reader.ReadInt32();
                if(freight<0 || freight>FreightLimit)throw new InvalidDataException("Invalid freight size");
                if(freight!=0)packet.Freight=Wire.Read(reader.BaseStream,freight);
                int map=reader.ReadInt32();
                if(map<0 || map>RouteLimit)throw new InvalidDataException("Invalid flight map");
                if(map>0)packet.FlightMap=Wire.Read(reader.BaseStream,map);
                int fleet=reader.ReadInt32();
                if(fleet<0 || fleet>FleetLimit)throw new InvalidDataException("Invalid fleet size");
                if(fleet>0)packet.Fleet=Wire.Read(reader.BaseStream,fleet);
                int dock=reader.ReadInt32();
                if(dock<0 || dock>DockLimit)throw new InvalidDataException("Invalid docking frame");
                if(dock>0)packet.Dock=Wire.Read(reader.BaseStream,dock);
                int radio=reader.ReadInt32();
                if(radio<0 || radio>RadioLimit)throw new InvalidDataException("Invalid radio frame");
                if(radio>0)packet.Radio=Wire.Read(reader.BaseStream,radio);
                int cells=reader.ReadInt32();
                if(cells<0 || cells>CellLimit)throw new InvalidDataException("Invalid star cells");
                if(cells>0)packet.Cells=Wire.Read(reader.BaseStream,cells);
                int mining=reader.ReadInt32();
                if(mining<0 || mining>MiningLimit)throw new InvalidDataException("Invalid mining");
                if(mining>0)packet.Mining=Wire.Read(reader.BaseStream,mining);
                int sky=reader.ReadInt32();
                if(sky<0 || sky>SkyLimit)throw new InvalidDataException("Invalid sky size");
                if(sky>0)packet.Sky=Wire.Read(reader.BaseStream,sky);
                packet.Offer=ReadKnowledge(reader);
                packet.Reply=ReadKnowledge(reader);
                packet.Latency=reader.ReadInt32();
                packet.ChatAck=reader.ReadInt32();
                packet.ChatId=reader.ReadInt32();
                if(packet.ChatId!=0){
                    int length=reader.ReadUInt16();
                    if(length<1 || length>ChatLimit*3)throw new InvalidDataException("聊天长度无效");
                    try{packet.Message=Utf8.GetString(Wire.Read(reader.BaseStream,length));}
                    catch(DecoderFallbackException){packet.Message=null;}
                }
                // Bounded optional chat is validated on the game thread by RoomChat.Accept.
                packet.Authority=ReadGuid(reader);packet.OwnerReady=reader.ReadBoolean();
                int header=reader.ReadByte();
                if(header>192)throw new InvalidDataException("交接头过长");
                if(header!=0)packet.Handover=Wire.Read(reader.BaseStream,header);
                if(size>Slice+64 && (header==0 || packet.Handover[0]!=3))throw new InvalidDataException("超长订阅分片");
                int proof=reader.ReadUInt16();
                if(proof>2048 || (proof!=0 && packet.Turn!=1))throw new InvalidDataException("安全档消息无效");
                if(proof!=0)packet.Safety=Wire.Read(reader.BaseStream,proof);
                End(reader);
                return packet;
            }
        }

        internal static byte[] Error(string reason)
        {
            return Encode(writer =>
            {
                writer.Write(Signature);
                writer.Write(Version);
                writer.Write(WorldProtocol.Version);
                writer.Write(WorldProtocol.Build);
                writer.Write(TransportProfile);
                writer.Write(SavePacks);
                writer.Write(false);
                writer.Write(reason);
            });
        }

        private static Guid ReadGuid(BinaryReader reader) { return new Guid(Wire.Read(reader.BaseStream, 16)); }

        private static BinaryReader Reader(byte[] data) { return new BinaryReader(new MemoryStream(data, false)); }

        private static void End(BinaryReader reader)
        {
            if (reader.BaseStream.Position != reader.BaseStream.Length) throw new InvalidDataException("Unexpected paired packet data");
        }

        private static byte[] Encode(Action<BinaryWriter> write)
        {
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream))
            {
                write(writer);
                writer.Flush();
                return stream.ToArray();
            }
        }
    }
}
