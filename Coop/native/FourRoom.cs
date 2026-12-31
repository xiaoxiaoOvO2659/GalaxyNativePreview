using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using Steamworks;
using UnityEngine;
namespace GalaxyCoop.Native
{
    public sealed partial class NativeMod
    {
        internal static int RoomSize=OpeningProtocol.SeatCapacity;
        internal static readonly int[] LobbyPing=new int[OpeningProtocol.SeatCapacity-1];
        internal static string GuestDelay {get{return openingGuest==null || openingGuest.Ping<=0?"测量中":openingGuest.Ping+" ms";}}
        internal static int Seats {get{return four==null?RoomSize:four.Mark.FourHomes.Length;}}
        private const int FourPort=39771;
        private static RoomServer[] fourServers;
        // A sparse TCP roster retains its physical ports when compacted.
        // Keep the other invitations so the host can go back without replacing the room.
        private static string[] spareInvitations;
        private static bool[] spareListening;
        internal static string[] FourCodes;
        internal static bool FourHost {get;private set;}
        internal static bool FourGuest {get;private set;}
        internal static bool FourActive {get{return FourHost || FourGuest;}}
        private static string fourIssue;
        private static string initialWorld;
        internal static int[] InitialCounts;
        private static bool fourPlaying;
        private static bool MenuRoom {get{return FourActive && !fourPlaying && !loadingFour && four==null;}}
        private static Guid expectedRoom;
        private static int expectedSize;
        internal static string ResumeHint {get;private set;}
        // A visitor has no simulation seat. Only the host can release a never-used
        // empty invitation originally created by the single-save splitter.
        private const int ObserverMagic=0x314F5447;
        internal static bool CanObserve,Observing;
        private sealed class Visitor {
            internal Guid Token;
            internal string Name;
            internal float Last,Snooze;
            internal int Seat;
            internal bool Reserved,Supports390;
            internal byte[] Save,Info;
        }
        private static readonly Visitor[] visitors=new Visitor[OpeningProtocol.SeatCapacity-1];
        private static Guid visitId;
        private static float visitSent126;
        private static Task<byte[]> visitTask;
        private static int visitIndex,visitSeat;
        private static byte[] visitHash,visitSave;
        private static float visitNext;
        internal static string VisitStatus,VisitFile;
        // A resume hint may include the *save's* packs. Other installed DLC do not matter.
        private static byte visitPacks113;
        internal static bool VisitMissing113 {get{return (visitPacks113&~OpeningProtocol.Local)!=0;}}
        private static bool MissingVisitPacks113(){
            if(!VisitMissing113)return false;
            VisitStatus=LocaleGT.T("此存档需要本机未启用的 DLC")+" · "+MapContent.MissingPacks(visitPacks113&~OpeningProtocol.Local);
            visitNext=Time.realtimeSinceStartup+2;return true;
        }
        private static void StartVisit(Guid room,int size,bool ownership=false){
            ResetVisit();expectedRoom=room;expectedSize=size;CanObserve=true;
            Observing=true;visitId=Guid.NewGuid();visitIndex=-1;
            VisitStatus=ownership?"星球归属不一致，已转为观众，本地进度保留":"席位未确认，已作为观众等待房主分配";
            Show(VisitStatus);
        }
        private static void ResetVisit(){
            CanObserve=Observing=false;visitTask=null;visitId=Guid.Empty;visitIndex=-1;
            visitSeat=0;visitSave=visitHash=null;visitNext=0;VisitStatus=VisitFile=null;visitPacks113=0;
        }
        internal static void Observe(){
            if(!CanObserve || Observing || expectedRoom==Guid.Empty || !MenuRoom)return;
            Observing=true;visitIndex=-1;
            if(MissingVisitPacks113())return;
            visitId=Visitor390(expectedRoom);
            VisitStatus="等待房主分配星球或空席位";
        }
        internal static int VisitorIndex {
            get{return Array.FindIndex(visitors,v=>v!=null && v.Save==null &&
                Time.realtimeSinceStartup-v.Last<15 && Time.realtimeSinceStartup>=v.Snooze);}
        }
        internal static string VisitorName(int i){return visitors[i].Name;}
        private static bool VacantSeat(int seat){
            if(four==null || !FourHost || seat<=0 || seat>=Seats || FourOnline(seat))return false;
            var m=four.Mark;
            return m.FourHomes[seat]<0 && Published(m,seat).Length==0 &&
                string.IsNullOrEmpty(m.FourSeen[seat]) && string.IsNullOrEmpty(m.FourClosed[seat]);
        }
        private static string EmptyInvite(int seat){
            var id=Guid.Parse(four.Mark.FourId);
            return InviteFile(id,seat,id);
        }
        internal static int VacantFor(int i){
            for(int seat=1;seat<Seats;seat++)
                if((fourServers==null || seat==i+1) && VacantSeat(seat) &&
                    File.Exists(EmptyInvite(seat)) && !File.Exists(EmptyInvite(seat)+".issued"))return seat;
            return 0;
        }
        internal static void AllowVisitor(int i,bool accept){
            if(i<0 || i!=VisitorIndex)return;
            var v=visitors[i];
            if(!accept){v.Snooze=Time.realtimeSinceStartup+45;return;}
            int seat=VacantFor(i);
            if(seat==0 || !four.SafeSwitch){Show("请等待当前存档或交割完成后再批准");return;}
            try{
                string path=EmptyInvite(seat);
                if(new FileInfo(path).Length>WorldProtocol.MaxSave)throw new IOException("Invitation exceeds save limit");
                var data=File.ReadAllBytes(path);
                MapContent.CheckHeader(path,MapContent.SaveMask());
                using(var sha=System.Security.Cryptography.SHA256.Create())
                    v.Info=WorldProtocol.Info(Guid.Parse(four.Mark.FourId),data.Length,sha.ComputeHash(data));
                using(var f=new FileStream(path+".issued",FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                    var bytes=v.Token.ToByteArray();f.Write(bytes,0,bytes.Length);f.Flush(true);
                }
                v.Seat=seat;v.Save=data;
            }catch(Exception ex){Show(ex.Message);}
        }
        private static byte[] AnswerVisitor(int channel,byte[] request){
            using(var r=new BinaryReader(new MemoryStream(request))){
                r.ReadInt32();
                if(request.Length>512 || !PairProtocol.CompatibleProfile(r.ReadUInt64()) ||
                    new Guid(r.ReadBytes(16))!=Guid.Parse(four.Mark.FourId))return new byte[]{255};
                Guid id=new Guid(r.ReadBytes(16));int index=r.ReadInt32();
                if(index==-2){
                    string key=r.ReadString();int seat=r.ReadInt32();
                    return r.BaseStream.Position==request.Length?four.AcceptCrew390(id,key,seat,channel):new byte[]{255};
                }
                string raw390=r.ReadString();bool capable=raw390.StartsWith("GT390|",StringComparison.Ordinal);
                string name=CleanNickname(capable?raw390.Substring(6):raw390);
                if(id==Guid.Empty || r.BaseStream.Position!=request.Length)return new byte[]{255};
                var v=visitors[channel];
                if(v==null || v.Token!=id){
                    if(index!=-1)return new byte[]{255};
                    visitors[channel]=v=new Visitor{Token=id,Name=name,Supports390=capable};
                }
                v.Last=Time.realtimeSinceStartup;
                if(v.Save==null && index==-1)four.RestoreOffer390(v,channel);
                if(v.Save==null)return new byte[]{0};
                if(v.Reserved && FourOnline(v.Seat)){visitors[channel]=null;return new byte[]{255};}
                if((v.Reserved?v.Seat>Seats || FourOnline(v.Seat):!VacantSeat(v.Seat)) || index< -1 || index>(v.Save.Length-1)/WorldProtocol.ChunkSize)return new byte[]{255};
                var payload=index==-1?v.Info:WorldProtocol.Chunk(index,v.Save);
                var result=new byte[1+payload.Length];result[0]=(byte)v.Seat;
                Buffer.BlockCopy(payload,0,result,1,payload.Length);return result;
            }
        }
        private static void VisitTick(){
            if(!Observing || VisitFile!=null || Time.realtimeSinceStartup<visitNext || !FourGuest)return;
            bool running=four!=null;
            if(!running && (!MenuRoom || Game.Instance!=null))return;
            try{
                if(MissingVisitPacks113())return;
                if(visitId==Guid.Empty){
                    visitId=Visitor390(expectedRoom);
                    VisitStatus="等待房主分配星球或空席位";
                }
                if(visitTask!=null){
                    if(!visitTask.IsCompleted){
                    if(Time.realtimeSinceStartup-visitSent126<135f)return;
                    visitTask.ContinueWith(t=>{var ignored=t.Exception;},TaskContinuationOptions.OnlyOnFaulted);
                    visitTask=null;throw new TimeoutException();
                }
                    var task=visitTask;visitTask=null;
                    var bytes=task.GetAwaiter().GetResult();
                    if(bytes.Length==1 && bytes[0]==0){visitNext=Time.realtimeSinceStartup+2;return;}
                    if(bytes.Length<2 || bytes[0]==0 || bytes[0]>expectedSize || bytes[0]>=OpeningProtocol.SeatCapacity)throw new InvalidDataException("Observer invitation unavailable");
                    var body=bytes.Skip(1).ToArray();
                    if(visitIndex<0){
                        Guid room;int size;
                        WorldProtocol.ReadInfo(body,out room,out size,out visitHash);
                        if(room!=expectedRoom || size<=0 || size>WorldProtocol.MaxSave)throw new InvalidDataException("Wrong invitation");
                        visitSave=new byte[size];visitSeat=bytes[0];visitIndex=0;ResumeChunks390();
                    }else{
                        if(bytes[0]!=visitSeat)throw new InvalidDataException("Invitation changed");
                        WorldProtocol.ReadChunk(body,visitIndex,visitSave);StoreChunk390();visitIndex++;
                        VisitStatus=LocaleGT.T(visitSeat==expectedSize?"正在接收新席位档":"正在接收观众档")+" "+Math.Min(100,100L*visitIndex*WorldProtocol.ChunkSize/visitSave.Length)+"%";
                        if(visitIndex*WorldProtocol.ChunkSize>=visitSave.Length){
                            string path=FinishChunks390();
                            if(path==null){visitSave=null;visitIndex=-1;return;}
                            if(running){
                                VisitFile=path;visitSave=null;
                                VisitStatus="已收到观众档，请保存本地进度后载入";
                                Show(VisitStatus);return;
                            }
                            expectedSize=Math.Max(expectedSize,visitSeat+1);
                            Debug.Log("[Galaxy Join] verified P"+(visitSeat+1)+" bytes="+visitSave.Length);
                            ResetVisit();ResumeHint=Path.GetFileName(path);
                            LoadingOverlay.Load(()=>LoadScreen.DoLoad(path));return;
                        }
                    }
                }
                using(var s=new MemoryStream())using(var w=new BinaryWriter(s)){
                    w.Write(ObserverMagic);w.Write(PairProtocol.TransportProfile);w.Write(expectedRoom.ToByteArray());
                    w.Write(visitId.ToByteArray());w.Write(visitIndex);w.Write("GT390|"+LocalNickname);
                    visitSent126=Time.realtimeSinceStartup;visitTask=fourExchange(s.ToArray());
                }
            }catch(Exception ex){
                visitNext=Time.realtimeSinceStartup+4;
                if(ex is InvalidDataException || visitSave!=null && visitIndex*WorldProtocol.ChunkSize>=visitSave.Length){
                    visitIndex=-1;visitSave=null;
                }
                VisitStatus=LocaleGT.T("观众连接重试中")+" · "+ex.GetBaseException().Message;
            }
        }
        private static void ClearRoomHint(){ResetVisit();ResumeHint=null;expectedRoom=Guid.Empty;expectedSize=0;}
        private static void WaitForSave(SteamLobby ui,OpeningSnapshot notice){
            ResetVisit();CanObserve=notice.Seed=="observer1";expectedRoom=notice.Draft;expectedSize=notice.Revision;
            var packs=notice.Rows.FirstOrDefault(row=>row.Key=="@save-packs");
            if(packs!=null && packs.Slot>0 && packs.Slot<=31)visitPacks113=(byte)packs.Slot;
            openingGuest.Release(false);openingGuest=null;
            var known=Enumerable.Range(1,expectedSize-1).Where(i=>File.Exists(Path.Combine(FreightRoot,"Reconnect",
                "four-"+FourColony(expectedRoom,i).ToString("N")+".txt"))).ToArray();
            ResumeHint=known.Length==1?FourName(expectedRoom,known[0]):
                FourName(expectedRoom,1)+(expectedSize==2?"":" 至 P"+expectedSize);
            ui.ShowRoomMode(false);
            Show("房主已读档，请读取本人对应的最新档 "+ResumeHint);
        }
        // Join order is not an identity. Only a verified local marker may
        // turn the pending menu connection into a game session.
        private static void ContinueInRoom(SubscribedPlanet m){
            if(FourHost && m.FourSeat!=0)throw new InvalidDataException("房主须读取自己的 P1 档，已停止连接");
            if(FourGuest){
                if(m.FourSeat==0 || (expectedRoom!=Guid.Empty &&
                    (m.FourId!=expectedRoom.ToString("N") || m.FourHomes.Length>expectedSize)))
                    throw new InvalidDataException("所选档与房间不匹配，请读取 "+(ResumeHint??"自己的好友席位档")+" 后重新加入");
                if(joiningCode!=null && SeatNumber(joiningCode)-1!=m.FourSeat)
                    throw new InvalidDataException("本机是 P"+(m.FourSeat+1)+"，请向房主索取对应席位码后重新连接");
                if(openingGuest!=null){openingGuest.Release(false);openingGuest=null;}
            }else{
                ResetOpening();
                if(FourCodes!=null){
                    for(int i=m.FourHomes.Length-1;i<fourServers.Length;i++)
                        if(fourServers[i]!=null)fourServers[i].Dispose();
                    Array.Resize(ref fourServers,m.FourHomes.Length-1);
                    Array.Resize(ref FourCodes,m.FourHomes.Length-1);
                    for(int i=0;i<FourCodes.Length;i++)ListenSeat(i);
                }
                Array.Clear(playerKeys,0,playerKeys.Length);
            }
            ClearRoomHint();RoomSize=m.FourHomes.Length;
            SteamLobby.Instance.ShowRoomMode(true);
            Debug.Log("[Galaxy Four] menu -> resume P"+(m.FourSeat+1)+" seats="+RoomSize);
        }
        private static readonly bool[] delivered=new bool[OpeningProtocol.SeatCapacity-1];
        private static readonly Guid[] playerKeys=new Guid[OpeningProtocol.SeatCapacity-1];
        internal static void BeginFour(bool tcp){
            RequireSetup();
            bool resume=FourSave && four!=null && four.Mark.FourSeat==0;
            if(Opening!=null || FourActive || PairConfigured || (Game.Instance!=null && !resume) || openingGuest!=null || host!=null || guest!=null)
                throw new InvalidOperationException("请先回到主菜单并关闭其他房间");
            try{
                if(!resume)RoomSize=OpeningProtocol.SeatCapacity;
                if(tcp){
                    fourServers=new RoomServer[Seats-1];FourCodes=new string[Seats-1];
                    for(int i=0;i<FourCodes.Length;i++){
                        var key=reuseCodes==null?Convert.ToBase64String(Wire.Nonce()):reuseCodes[i].Substring(reuseCodes[i].IndexOf('-')+1).Replace('-','+').Replace('_','/')+"=";
                        FourCodes[i]=reuseCodes==null?SeatPrefix(i+2,i+2)+"-"+key.TrimEnd('=').Replace('+','-').Replace('/','_'):reuseCodes[i];
                        if(resume || i<3)ListenSeat(i);
                    }
                }
                FourHost=true;fourIssue=safetyIssue=null;
                if(resume){fourPlaying=true;four.Connect();if(tcp && !string.IsNullOrEmpty(four.PendingCode390))NewCode388();return;}
                BeginNames();hostChat392=new DraftChat392(true);Opening=new OpeningHost();Opening.Four();openingStatusAt=0;
                Show("房间已建立，等待好友加入");
            }catch{EndFour();throw;}
        }
        // Initial invitations identify a port. A sparse lobby can assign that same
        // port a different save seat. Persist both for automatic reconnect.
        private static string SeatPrefix(int n,int port){
            if(n<=9 && port<=9)return n.ToString()+(port==n?"":port.ToString());
            return n.ToString("D3")+port.ToString("D3");
        }
        private static int SeatNumber(string code,bool port=false){
            int p=code.IndexOf('-');
            if(p==1 || p==2)return code[port?p-1:0]-'0';
            int n;
            return p==6 && int.TryParse(code.Substring(port?3:0,3),out n) && n<=OpeningProtocol.SeatCapacity?n:-1;
        }
        internal static void ListenSeat(int i){
            if(fourServers[i]!=null)return;
            var code=FourCodes[i];
            string key=code.Substring(code.IndexOf('-')+1).Replace('-','+').Replace('_','/')+"=";
            fourServers[i]=new RoomServer(IPAddress.Any,key,PairProtocol.MaxPacket,CodePort(code),15000){ReplyWaitMs=85000};
        }
        internal static bool ValidSeatCode(string code){
            int p=code.IndexOf('-');
            return (p==1 || p==2 || p==6) && code.Length==p+44 && code.Take(p).All(c=>c>='0' && c<='9') && SeatNumber(code)>=2 && SeatNumber(code,true)>=2 &&
                code.Skip(p+1).All(c=>c=='-' || c=='_' || c>='0' && c<='9' || c>='A' && c<='Z' || c>='a' && c<='z');
        }
        private static int CodePort(string code){
            if(!ValidSeatCode(code))
                throw new InvalidDataException("请粘贴房主分给你的完整席位码");
            return FourPort+SeatNumber(code,true)-2;
        }
        private static string AssignedCode(int seat,string code){
            int port=CodePort(code)-FourPort+2;
            return SeatPrefix(seat+1,port)+code.Substring(code.IndexOf('-'));
        }
        internal static int JoinedCount {get{return FourHost && Opening!=null?1+Opening.JoinedGuests().Length:0;}}
        internal static void StartJoined(int[] joined){
            if(!FourHost || four!=null || Opening==null || fourPlaying)throw new InvalidOperationException("请先创建房间");
            if(joined==null || joined.Length==0)throw new InvalidOperationException("请等待至少一位好友加入");
            var keys=joined.Select(i=>playerKeys[i]).ToArray();
            var names=joined.Select(i=>lobbyNames[i+1]).ToArray();
            var delays=joined.Select(i=>LobbyPing[i]).ToArray();
            var kept=fourServers==null?null:joined.Select(i=>fourServers[i]).ToArray();
            var codes=FourCodes==null?null:joined.Select((i,k)=>AssignedCode(k+1,FourCodes[i])).ToArray();
            var old=fourServers;
            Opening=Opening.LockGuests(joined);
            if(old!=null){
                var unused=Enumerable.Range(0,old.Length).Except(joined).ToArray();
                spareInvitations=unused.Select(i=>FourCodes[i]).ToArray();
                spareListening=unused.Select(i=>old[i]!=null).ToArray();
            }
            RoomSize=joined.Length+1;
            Array.Clear(LobbyPing,0,LobbyPing.Length);delays.CopyTo(LobbyPing,0);
            Array.Clear(playerKeys,0,playerKeys.Length);keys.CopyTo(playerKeys,0);
            Array.Clear(lobbyNames,1,lobbyNames.Length-1);names.CopyTo(lobbyNames,1);
            fourServers=kept;FourCodes=codes;
            if(old!=null)foreach(var unused in old.Except(kept))if(unused!=null)unused.Dispose();
            Debug.Log("[Galaxy Four] locked "+RoomSize+" players, DLC "+Opening.Common);
        }
        internal static void ReopenInvitations(){
            if(!MenuRoom || !FourHost || Opening==null || !Opening.CanReturnToLobby)return;
            Opening.ReopenSeats();
            RoomSize=OpeningProtocol.SeatCapacity;
            if(fourServers!=null && spareInvitations!=null){
                int first=fourServers.Length;
                Array.Resize(ref fourServers,RoomSize-1);
                Array.Resize(ref FourCodes,RoomSize-1);
                for(int i=first;i<fourServers.Length;i++){
                    FourCodes[i]=AssignedCode(i+1,spareInvitations[i-first]);
                    if(!spareListening[i-first])continue;
                    try{ListenSeat(i);}
                    catch(Exception e){PairRoom.ViewWarning("TCP P"+(i+2),e);}
                }
            }
            spareInvitations=null;spareListening=null;openingStatusAt=0;
            SteamLobby.Instance.ShowRoomMode(false);
            Debug.Log("[Galaxy Four] returned to invitation lobby, joined="+JoinedCount);
        }
        internal static void ResumeTcpAddress(string address){
            var code=four==null?null:four.PreviousTcpCode();
            if(code==null)throw new InvalidDataException("请重新输入 TCP 地址和席位码");
            JoinFour(address,code,null);
        }
        internal static void JoinFour(string address,string invitation,SteamLobby steam){
            RequireSetup();
            bool resume=FourSave && four!=null && four.Mark.FourSeat>0;
            if(FourActive || (Game.Instance!=null && !resume) || PairConfigured || Opening!=null || openingGuest!=null || guest!=null || host!=null)
                throw new InvalidOperationException("请先关闭原房间，在主菜单加入多人开局");
            safetyIssue=null;
            if(steam!=null)fourExchange=steam.Request;
            else{
                var ip=Wire.Address(address.Trim());
                var code=invitation.Trim();
                int port=CodePort(code);string key=code.Substring(code.IndexOf('-')+1).Replace('-','+').Replace('_','/')+"=";
                if(Convert.FromBase64String(key).Length!=32)throw new InvalidDataException("席位码不完整");
                // A mismatched TCP seat can only use the visitor channel.
                joiningAddress=address.Trim();joiningCode=code;
                fourExchange=bytes=>Task.Run(()=>{
                    try{return Wire.Exchange(ip,port,key,bytes,FourSession.ProbeEnvelope(bytes)?4000:90000,resume?4000:0);}
                    catch(EndOfStreamException ex){
                        throw new IOException("房主连接已关闭，跨星交割暂停。请保留本席最新存档，等房主重建房间后再连接。",ex);
                    }
                });
            }
            fourIssue=null;
            if(!resume)openingGuest=new OpeningGuest(fourExchange,steam);
            else if(joiningCode!=null && SeatNumber(joiningCode)-1!=four.Mark.FourSeat){
                fourPlaying=true;StartVisit(Guid.Parse(four.Mark.FourId),Seats);
            }else{fourPlaying=true;four.Connect();}
            FourGuest=true;
        }
        internal static void EndFour(){
            Array.Clear(visitors,0,visitors.Length);
            ClearRoomHint();
            if(fourServers!=null)foreach(var listener in fourServers)if(listener!=null)listener.Dispose();
            fourServers=null;FourCodes=spareInvitations=null;spareListening=null;joiningCode=joiningAddress=null;
            if(four!=null){four.coldTcp=false;four.Disconnect();}
            InitialCounts=null;initialWorld=null;initialId=Guid.Empty;initialSeat=0;initialPath=null;seatFiles=null;fourExchange=null;loadingFour=false;
            if(FourHost)ResetOpening();
            if(FourGuest){
                if(openingGuest!=null && !ClosingRoom)openingGuest.Release(false);
                openingGuest=null;guest=null;
            }
            hostChat392=null;FourHost=FourGuest=fourPlaying=false;RoomSize=OpeningProtocol.SeatCapacity;
            Array.Clear(delivered,0,delivered.Length);Array.Clear(playerKeys,0,playerKeys.Length);
        }
        internal static string FourProgress {
            get{return FourHost?(fourPlaying?"共同开局已生成   ·   已发送初始档 "+delivered.Count(x=>x)+" / "+(Seats-1):Opening.Status()):
                "正在载入多人独立档";}
        }
        internal static byte[] FourRequest(int i,byte[] request){
            try{
                if(!FourHost || i<0 || i>=playerKeys.Length)throw new InvalidDataException("无效多人席位");
                if(four!=null && request.Length>=4 && BitConverter.ToInt32(request,0)==ObserverMagic)return AnswerVisitor(i,request);
                if(four!=null && OpeningProtocol.Matches(request)){
                    OpeningProtocol.ReadRequest(request);
                    byte required=0;
                    try{required=MapContent.PackMask(SaveLoader.Instance.GameInfo.dlcIds);}
                    catch(InvalidDataException){ /* An older/unknown header still gets checked before load. */ }
                    return OpeningProtocol.ContinueRoom(Guid.Parse(four.Mark.FourId),Seats,required);
                }
                if(i>=Seats-1 && fourServers!=null)throw new InvalidDataException("无效多人席位");
                if(four!=null && four.IsReturnProbe(request))return request;
                if(FourSession.Matches(request)){
                    if(four==null)return new byte[]{0};
                    return four.Answer(i,request,fourServers==null);
                }
                if(Opening==null)return WorldProtocol.Failure("请先读取自己的多人存档");
                if(OpeningProtocol.Matches(request)){
                    var edit=OpeningProtocol.ReadRequest(request);
                    if(playerKeys.Where((v,k)=>k!=i).Contains(edit.Client))throw new InvalidDataException("请勿重复占用席位");
                    if(fourPlaying && playerKeys[i]!=edit.Client)throw new InvalidDataException("已出发，不能更换席位");
                    var result=Opening.DispatchFour(i,request);
                    var state=OpeningProtocol.ReadReply(result);
                    LobbyPing[i]=edit.Ping;
                    if(state.Error.Length==0 && edit.Action!=OpeningAction.Leave){playerKeys[i]=edit.Client;lobbyNames[i+1]=CleanNickname(edit.Nickname);}else if(edit.Action==OpeningAction.Leave)lobbyNames[i+1]=null;
                    var reply=Opening.WithProgress(state,result);
                    if(hostChat392!=null && state.Common!=0 && state.Error.Length==0){
                        try{return hostChat392.Answer(edit,reply);}
                        catch(Exception ex){Debug.LogWarning("[Galaxy Chat] "+ex.Message);}
                    }
                    return reply;
                }
                if(!fourPlaying || playerKeys[i]==Guid.Empty || !GameReady(Game.Instance))return WorldProtocol.Failure(Waiting);
                return InitialFile(i,request);
            }catch(Exception ex){
                var why=ex.GetBaseException().Message;
                if(OpeningProtocol.Matches(request))return OpeningProtocol.Reply(new OpeningSnapshot{
                    Draft=Guid.NewGuid(),Error=why.Length>512?why.Substring(0,512):why});
                return WorldProtocol.Failure(why);
            }
        }
        private static void TickFour(SteamLobby steam){
            if(MenuRoom && !FourSave && GameReady(Game.Instance) && Game.Instance.GameStarted() && SaveLoader.Instance.loadedFromSave){
                FourError(new InvalidDataException("所选存档不属于多人房间，已停止连接。请读取本人的 Galaxy4 席位档。"));
                return;
            }
            if(FourHost){
                for(int j=0;j<visitors.Length;j++)if(visitors[j]!=null && Time.realtimeSinceStartup-visitors[j].Last>120)visitors[j]=null;
                if(!fourPlaying && !FourSave)StartMap.RefreshRoom();
                if(!fourPlaying && !FourSave && Opening!=null && Opening.Common!=0 && GameReady(Game.Instance) &&
                    !SaveLoader.Instance.loadedFromSave && Game.Instance.GameStarted() && Game.Instance.baseAlreadyCreated &&
                    Game.Instance.CanSave() && !string.IsNullOrEmpty(SaveLoader.GetActiveSaveFilePath()) &&
                    InitialCounts!=null && InitialCounts.Length==Seats && Components.LiveMinionIdentities.Count>=InitialCounts.Sum()){
                    if(!SpeedControlScreen.Instance.IsPaused)SpeedControlScreen.Instance.Pause(false);
                    initialId=Guid.NewGuid();initialSeat=0;initialWorld=Opening.HomeKey(0);
                    new LocalStart(true,initialId,null,null).MakeFour();
                    high126=new int[Seats-1];splitProgress126=Time.realtimeSinceStartup;
                    fourPlaying=true;Opening.Started();
                    Show("共同开局已完成，等待好友下载初始档");
                }
                if(fourServers!=null)for(int i=0;i<fourServers.Length;i++){int seat=i;
                    if(fourServers[i]==null)continue;
                    try{fourServers[i].Tick(bytes=>FourRequest(seat,bytes));}
                    catch(Exception fault){PairRoom.ViewWarning("TCP P"+(seat+2),fault);}
                }
                if(!loadingFour && four==null && seatFiles!=null && ReadyToLoad126())LoadFour(initialPath);
                return;
            }
            if(openingGuest!=null){
                if(openingGuest.Leaving){LeaveOpeningGuest();EndFour();return;}
                if(!openingGuest.Tick()){
                    if(openingGuest.ResumeRoom!=null)WaitForSave(steam,openingGuest.ResumeRoom);
                    else openingGuest.SyncFrontend();
                    return;
                }
                initialWorld=openingGuest.AssignedWorld;initialSeat=openingGuest.AssignedSeat;
                openingGuest.Release(true);
                guest=new GuestWorld(openingGuest.Exchange,openingGuest.Steam,false,openingGuest.Common);
                openingGuest=null;
            }
            if(Observing)VisitTick();
            if(guest!=null && !loadingFour)guest.TickTransport();
        }
    }

    public sealed partial class SteamLobby
    {
        private bool startPending,createFour,steamFour;
        internal void ShowRoomMode(bool loaded){
            startPending=false;lockedPeers=null;showFriends=false;
            fourError="";fourLink=loaded;expanded=true;records=false;
            showAssignment=showFourStories=fourHistoryPage=quickChat=false;
            focusDraft=false;EditMode(false);
        }
        private string fourIp="",fourCode="",fourError="";
        private Task<string[]> fourAddresses;
        private int fourAddress;
        private Vector2 lobbyScroll;
        private readonly CSteamID[] fourPeers=new CSteamID[OpeningProtocol.SeatCapacity-1];
        private static string FourVersion { get{return RoomVersion+"-4-v15";} }
        private CSteamID[] lockedPeers;
        private int MemberIndex(CSteamID member){
            if(!IsHost || !steamFour || member==local || member==CSteamID.Nil)return -1;
            int count=SteamMatchmaking.GetNumLobbyMembers(lobby);
            for(int i=0;i<count;i++)if(SteamMatchmaking.GetLobbyMemberByIndex(lobby,i)==member)return Array.IndexOf(fourPeers,member);
            return -1;
        }
        internal bool SettlementMember(ulong user){
            try{return user!=0 && HasLobby && MemberIndex(new CSteamID(user))>=0;}
            catch(Exception){return false;}
        }
        private void SyncMembers(){
            if(!steamFour || !IsHost)return;
            if(NativeMod.FourSave)lockedPeers=null;
            if(NativeMod.CanAdd388 && SteamMatchmaking.GetLobbyMemberLimit(lobby)==NativeMod.Seats)
                SteamMatchmaking.SetLobbyMemberLimit(lobby,Math.Min(250,NativeMod.Seats+1));
            for(int i=0;i<fourPeers.Length;i++){
                var user=fourPeers[i];
                if(user==CSteamID.Nil || MemberIndex(user)>=0)continue;
                var id=new SteamNetworkingIdentity();id.SetSteamID(user);
                SteamNetworkingMessages.CloseChannelWithUser(ref id,Channel);
                hostReplies.Forget(user.m_SteamID);DropPipe(user);DropClassic(user);nudged.Remove(user);answered.Remove(user);fourPeers[i]=CSteamID.Nil;
                if(NativeMod.FourHost && NativeMod.Opening!=null)NativeMod.Opening.Lost(i);
            }
            int count=SteamMatchmaking.GetNumLobbyMembers(lobby);
            for(int j=0;j<count;j++){
                var user=SteamMatchmaking.GetLobbyMemberByIndex(lobby,j);
                if(user==CSteamID.Nil || user==local || Array.IndexOf(fourPeers,user)>=0)continue;
                int i=lockedPeers==null?Array.IndexOf(fourPeers,CSteamID.Nil):Array.IndexOf(lockedPeers,user);
                if(i>=0 && i<NativeMod.Seats-1+(NativeMod.CanAdd388?1:0))fourPeers[i]=user;
            }
        }
        private void RouteFour(CSteamID sender,SteamPacket packet,bool legacy=false,bool viaRoom=false){
            int i=MemberIndex(sender);
            if(i<0 || packet.Lobby!=LobbyId)return;
            if(packet.Kind==SteamPacketKind.Probe)
            {
                if(NativeMod.Opening!=null && Array.IndexOf(NativeMod.Opening.JoinedGuests(),i)<0)TraceNet("probe received seat="+i+" seq="+packet.Sequence);
                SendTo(sender,new SteamPacket(SteamPacketKind.ProbeReply,LobbyId,packet.Sequence,Empty));
            }
            else if(packet.Kind==SteamPacketKind.Request)
                {
                    var response=hostReplies.Answer(sender.m_SteamID,packet,data=>NativeMod.FourRequest(i,data));
                    if(response==null)return;
                    if(viaRoom)lobbyRoutes.Add(sender);else lobbyRoutes.Remove(sender);
                    if(legacy)legacyRoutes.Add(sender);else legacyRoutes.Remove(sender);
                    if(viaRoom)pipes[sender].Queue(response.Encode(),Time.realtimeSinceStartup);
                    else if(legacy)SendClassic(sender,response);else SendTo(sender,response);
                }
        }
        private void CloseFour(){
            if(HasLobby && steamFour)ResetRoom("已离开多人房间",SteamReady());
            else NativeMod.EndFour();
            lockedPeers=null;startPending=false;if(!NativeMod.FourSave)fourCode="";fourError="";fourAddresses=null;fourAddress=0;LeaveField();
        }
        private bool acceptedNetworkWarning;
        private int[] pendingPlayers;
        private void RequestLobbyStart(){
            if(!NativeMod.FourHost || NativeMod.Opening==null || NativeMod.Opening.Common!=0)return;
            pendingPlayers=NativeMod.Opening.JoinedGuests();
            startPending=true;
        }
        private void RunLobbyStart(){
            if(!startPending)return;
            startPending=false;
            try{
                var menu=UnityEngine.Object.FindFirstObjectByType<MainMenu>();
                if(menu==null || Game.Instance!=null || !NativeMod.FourHost || NativeMod.Opening==null)
                    throw new InvalidOperationException("请回到主菜单后开始游戏");
                var start=HarmonyLib.AccessTools.DeclaredMethod(typeof(MainMenu),"NewGame",Type.EmptyTypes);
                if(start==null)throw new MissingMethodException("无法找到原版新游戏入口");
                if(steamFour){
                    SyncMembers();
                    if(SteamMatchmaking.GetNumLobbyMembers(lobby)!=pendingPlayers.Length+1)
                        throw new InvalidOperationException("有好友正在连接，请等名单更新后再开始");
                }
                var selected=pendingPlayers.Select(i=>fourPeers[i]).ToArray();
                NativeMod.StartJoined(pendingPlayers);
                if(steamFour){
                    lockedPeers=selected;Array.Clear(fourPeers,0,fourPeers.Length);selected.CopyTo(fourPeers,0);
                }
                fourError="";showFriends=false;LeaveField();expanded=false;
                start.Invoke(menu,null);
            }catch(Exception e){expanded=true;fourError=e.GetBaseException().Message;NativeMod.SafetyAlert(fourError);}
        }
        private void FourPanel(){
            bool active=NativeMod.FourActive || HasLobby || working;
            float top=active?58:102;
            if(NativeMod.ResumeHint!=null){
                if(NativeMod.Observing){
                    Band(60,"加入已有殖民地","已保留房间连接");
                    bool missing=NativeMod.VisitMissing113;
                    Text(new Rect(24,150,492,95),NativeMod.VisitStatus,missing?amber:mint,18,TextAnchor.MiddleCenter,true);
                    Text(new Rect(28,260,480,92),missing?"已暂停接收。请启用所列 DLC 并重新加入，其他玩家可继续游戏。":"请留在房间。收到预留星球存档后自动载入，选好复制人即可开始经营。",light,16);
                    if(Hit(new Rect(342,387,180,45),"离开房间",tile,light))CloseFour();
                    return;
                }
                Band(60,"继续已有存档","已保留房间连接");
                Text(new Rect(25,116,495,46),"房主已读档，请载入自己的最新进度",light,20,TextAnchor.MiddleCenter,true);
                Block(new Rect(20,179,500,76),tile);
                Text(new Rect(25,179,490,76),NativeMod.ResumeHint,mint,20,TextAnchor.MiddleCenter,true);
                if(NativeMod.CanObserve && Hit(new Rect(20,329,500,43),"没有本人存档 · 等待房主分配星球",tile,mint,15))NativeMod.Observe();
                Text(new Rect(30,258,481,68),"回到主菜单，点击「载入游戏」，选择上方编号中属于你的存档。核对通过后会自动连接。\n请勿读取房主的 P1 档。",light,16);
                if(Hit(new Rect(19,387,315,45),"收起面板，去读档",mint,ink))expanded=false;
                if(Hit(new Rect(342,387,180,45),"离开房间",tile,light))CloseFour();
                Text(new Rect(24,443,498,40),"找不到对应存档时，请先与房主确认原来的席位。",muted,14);
                return;
            }
            if(!active && NativeMod.NetworkMod!=null && !acceptedNetworkWarning){
                Band(106,"联机 Mod 冲突","请核对后再继续");
                Text(new Rect(26,170,488,64),NativeMod.NetworkMod,amber,22,TextAnchor.MiddleCenter,true);
                Text(new Rect(35,250,470,125),"其他联机模组可能同时处理邀请或修改游戏状态。可以继续，也可先停用冲突模组后重启。",light,16);
                if(Hit(new Rect(24,386,242,44),"稍后处理",tile,light))expanded=false;
                if(Hit(new Rect(276,386,242,44),"继续",plum,light))acceptedNetworkWarning=true;
                return;
            }
            try{
                if(!active){
                    if(offered==CSteamID.Nil)NicknameRow(103);
                    else{
                        Text(new Rect(23,101,250,43),inviter+" 邀请你加入",light,15);
                        if(Hit(new Rect(278,103,145,39),"接受邀请",mint,ink)){Join(offered);return;}
                        if(Hit(new Rect(430,103,92,39),"忽略",tile,light))offered=CSteamID.Nil;
                    }
                    Band(151,"创建房间","5 人及以上为实验性功能");
                    Text(new Rect(24,186,492,36),"共同开局点「开始游戏」，续玩可建房后读取自己的 P1 档。",light,15);
                    if(Hit(new Rect(20,233,248,40),"创建 Steam 房间",mint,ink)){LeaveField();createFour=true;Create();if(!working)createFour=false;}
                    if(Hit(new Rect(274,233,248,40),"创建 TCP 房间",tile,light)){LeaveField();fourError="";NativeMod.BeginFour(true);return;}
                    NumberFields(288,false);
                }else{
                    bool host=NativeMod.FourHost && NativeMod.Opening!=null;
                    bool waiting=host && NativeMod.Opening.Common==0;
                    int joined=NativeMod.JoinedCount;
                    Band(top,waiting?"联机大厅":host?"共同开局":"加入房间",host?NativeMod.Player(0,10)+"   ·   房主":"");
                    Text(new Rect(23,97,waiting && NativeMod.FourCodes!=null?328:498,44),waiting?"已加入   "+joined+"     "+(joined>=5?"5 人及以上为实验性功能":joined>1?"确认好友到齐后即可开始":(memberCount>joined?"Steam 房间 "+memberCount+" 人，等待连接":"等待好友加入")):
                        host?NativeMod.FourProgress:NativeMod.FourGuest?(roomSelected?"Lobby 备用   ·   ":classicSelected?"旧版 P2P   ·   ":"已连接房主   ·   ")+NativeMod.GuestDelay+"   ·   等待开局或读档":status,light,16);
                    if(Checking)CheckPanel();
                    if(host && NativeMod.FourCodes!=null){
                        SeatsList(146,true);AddressLine(295);
                        Text(new Rect(24,342,492,40),waiting?"将房主 IP 和不同的席位码分别发给好友。":"开局名单已确定，断线的好友可用原席位码重连。",muted,14);
                    }else if(host && IsHost && steamFour){
                        if(waiting)NumberHost(145);
                        if(showFriends && waiting)FourFriends();
                        else {int end=waiting?Math.Min(NativeMod.Seats-1,Math.Max(1,Array.FindLastIndex(fourPeers,p=>p!=CSteamID.Nil)+1)):NativeMod.Seats-1;
                        lobbyScroll=GUI.BeginScrollView(new Rect(0,196,541,190),lobbyScroll,new Rect(0,196,522,end*51));
                        for(int i=0;i<end;i++){
                            float y=196+i*51;Block(new Rect(17,y,508,47),tile);
                            SeatTag(i+1,26,y+10);
                            Text(new Rect(178,y,201,46),NativeMod.Opening.SeatStatus(i),light,15);
                            if(NativeMod.Opening.HasSeat(i))Text(new Rect(380,y,126,46),NativeMod.LobbyPing[i]>0?NativeMod.LobbyPing[i]+" ms":"测量中",mint,15,TextAnchor.MiddleRight);
                        }
                        GUI.EndScrollView();}
                    }else if(NativeMod.MapPreviewGuest!=null){
                        var preview=NativeMod.MapPreviewGuest;
                        Text(new Rect(25,146,490,67),preview.PreviewConfirmed?"星球已确认，房主开始后将自动继续。":"尚未确认星球，继续选星后才能开局。",light,16);
                        if(Hit(new Rect(18,224,506,43),"继续选星",plum,light)){
                            preview.SetLobbyPreview(false);expanded=false;LeaveField();return;
                        }
                    }
                    if(waiting && KeyButton(new Rect(208,394,316,43),joined>1?"开始游戏   ·   "+joined+" 人":"开始游戏",joined>1 && !startPending,true))RequestLobbyStart();
                    if(!working && Hit(new Rect(18,394,waiting?181:506,43),host?"关闭房间":"离开房间",tile,light))CloseFour();
                }
            }catch(Exception ex){fourError=ex.GetBaseException().Message;NativeMod.SafetyAlert(fourError);}
            string issue=string.IsNullOrEmpty(fourError)?NativeMod.SetupIssue:fourError;
            ExportButton();
            if(issue==null && NativeMod.FourHost && NativeMod.Opening!=null && NativeMod.JoinedCount>1){
                var line=new Rect(22,440,350,55);
                Text(line,MapContent.Label(NativeMod.Opening.Preview132()),mint,14);
                if(line.Contains(Event.current.mousePosition))fullText=NativeMod.Opening.Detail132();
                return;
            }
            Text(new Rect(22,440,350,55),issue??(NativeMod.FourHost && NativeMod.Opening!=null && NativeMod.Opening.Common==0?
                "续玩请直接读取房主存档":NativeMod.FourCodes!=null?"TCP 39771+":
                active || started?status:"请先启动 Steam 或使用 TCP。"),issue==null?muted:amber,14);
        }
        private Vector2 fourScroll;
        private void FourFriends(){
            fourScroll=GUI.BeginScrollView(new Rect(32,193,460,190),fourScroll,new Rect(0,0,433,friends.Count*34));
            for(int i=0;i<friends.Count;i++)
                if(Hit(new Rect(0,i*34,425,31),"邀请   "+friends[i].Value,tile,light))SendInvite(friends[i].Key);
            GUI.EndScrollView();
        }
    }
}
