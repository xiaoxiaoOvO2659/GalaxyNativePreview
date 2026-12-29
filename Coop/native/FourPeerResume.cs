using System;
using System.IO;
using System.Linq;
using UnityEngine;

namespace GalaxyCoop.Native {
 public sealed partial class NativeMod {
    internal static void ResumeFriends(SteamLobby ui){
        if(four==null || FourActive || !ui.FreeToReconnect)return;
        four.CancelAuto();
        if(!four.RestoreFriends(ui,true))throw new IOException("暂无本档直连记录，请与房主和好友先联机一次");
    }
    private sealed partial class FourSession {
        private string PeerFile {get{return Path.Combine(FreightRoot,"Reconnect","friends-"+LocalId+".txt");}}
        private Guid hub;
        private string writtenRoutes;
        private bool routeError;
        private float saveRoutesAt;
        private string ScopeForPeers(string[] last){
            return Sum(LinkScope+"|"+Contract+"|"+PairProtocol.Profile+"|"+Mark.FourKeys+"|"+string.Join("|",last));
        }
        // Only keep peers who completed a real subscription in this primary session.
        // The retry record is local, never copied into a snapshot or sent via chat.
        private void RememberFriends(bool direct){
            if(me==0 || Size<3 || hub==Guid.Empty || !linkSaved || peersOnly || switching || Frozen ||
                ownershipPending || change!=null || damaged || retiring>=0 || !FourActive)return;
            float now=Time.realtimeSinceStartup;
            if(!direct && now<saveRoutesAt)return;
            saveRoutesAt=now+1;
            try{
                bool steam=joiningCode==null;
                int count=0;
                string[] rows=new string[6+Math.Max(4,Size)];
                rows[0]="GTF311";rows[2]=hub.ToString("N");rows[3]=steam?steamSelf.ToString():"TCP";
                rows[4]=direct?"D":"H";
                for(int i=1;i<=Math.Max(4,Size);i++){
                    rows[i+4]="";
                    if(i>=Size || i==me || cards[i]==null)continue;
                    var c=cards[i];
                    if(confirmed[i] && lanes[i]!=null && (lanes[i].TradeReady || lanes[i].ControlReady108))c.Admitted=true;
                    if(!c.Admitted)continue;
                    rows[i+4]=steam?c.Steam.ToString():c.Address+"|"+c.Secret;
                    count++;
                }
                if(count==0)return;
                var stamp=Contract+string.Join(";",rows);
                if(writtenRoutes==stamp)return;
                if(!PlainPath(LastPath))throw new IOException("缺少原房间连接记录");
                var last=File.ReadAllLines(LastPath);
                if(last.Length!=4 || last[0]!=LinkScope || last[1]!=(steam?"Steam":"TCP"))throw new IOException("原房间连接记录已变化");
                rows[1]=ScopeForPeers(last);rows[rows.Length-1]=Seal(rows);
                Atomic(PeerFile,rows);writtenRoutes=stamp;routeError=false;
                Debug.Log("[Galaxy Peers] stored "+count+" routes P"+(me+1)+" "+rows[4]);
            }catch(Exception e){
                if(!routeError){Show("好友重连记录未保存，请检查本机存档目录");Debug.LogWarning("[Galaxy Peers] remember "+e.GetType().Name);}
                routeError=true;
            }
        }
        internal bool coldTcp;
        internal bool AutoFriends(SteamLobby ui){
            if(me==0 || Size<3 || manualOffline || ui==null || !SafeSwitch || !ui.FreeToReconnect ||
               Codec.FourStaged || restoring || recovering || waitingMatch || blocked || ClosingRoom)return false;
            try{return RestoreFriends(ui,false);}
            catch(Exception e){
                Debug.LogWarning("[Galaxy Peers] automatic restore deferred "+e.GetType().Name);
                if(!FourActive && retryAt==0)Later();
                return false;
            }
        }
        internal bool RestoreFriends(SteamLobby ui,bool manual){
            if(me==0 || Size<3 || !PlainPath(PeerFile))return false;
            bool reuse=!manual && coldTcp && FourGuest && joiningCode!=null && !linkSaved && !peersOnly && !switching;
            if(!SafeSwitch || enrollPath!=null || ClosingRoom || !ui.FreeToReconnect || (FourActive && !reuse))
                throw new IOException("请先完成存档、归属或交割恢复，再尝试直连");
            if(new FileInfo(PeerFile).Length>65536 || !PlainPath(LastPath))throw new InvalidDataException("本席重连记录不可用，请重新配对");
            var rows=File.ReadAllLines(PeerFile);var last=File.ReadAllLines(LastPath);
            if(rows.Length!=6+Math.Max(4,Size) || rows[0]!="GTF311" || rows[rows.Length-1]!=Seal(rows) || (rows[4]!="D" && rows[4]!="H"))
                throw new InvalidDataException("好友直连记录不完整，请使用原房间重新配对");
            if(reuse && (last.Length!=4 || last[1]!="TCP" || last[2]!=joiningAddress || last[3]!=joiningCode))return false;
            if(last.Length!=4 || last[0]!=LinkScope || rows[1]!=ScopeForPeers(last)){
                if(!manual)return false; // A newer primary pairing supersedes the local shortcut.
                throw new InvalidDataException("房间、版本或归属已变化，请先连接房主");
            }
            bool steam=last[1]=="Steam";
            Guid prior=Guid.ParseExact(rows[2],"N");
            if(prior==Guid.Empty || (!steam && (last[1]!="TCP" || rows[3]!="TCP")))throw new InvalidDataException("无法识别直连方式");
            ulong self=steam?ulong.Parse(rows[3]):0;
            if(steam && (!ui.PeerAvailable || ui.SelfId!=self || last[2]!=rows[3]))throw new IOException("请先登录原 Steam 账号");
            var restored=new RouteCard[Size];
            for(int i=1;i<=Math.Max(4,Size);i++){
                string row=rows[i+4];if(row.Length==0)continue;
                if(i>=Size || i==me)throw new InvalidDataException("好友席位记录不符");
                var c=new RouteCard{Admitted=true};
                if(steam){
                    c.Steam=ulong.Parse(row);
                    if(!SteamLobby.ValidAccounts(self,c.Steam) || restored.Any(x=>x!=null && x.Steam==c.Steam))
                        throw new InvalidDataException("Steam 好友身份重复或无效");
                }else{
                    var v=row.Split('|');
                    if(v.Length!=2 || Convert.FromBase64String(v[1]).Length!=32)throw new InvalidDataException("好友直连凭据不完整");
                    c.Address=Wire.Address(v[0]);c.Secret=v[1];
                }
                restored[i]=c;
            }
            if(!restored.Any(x=>x!=null))return false;
            try{
                if(!steam){if(!reuse)JoinFour(last[2],last[3],null);}
                else{RequireSetup();FourGuest=fourPlaying=true;fourIssue=null;}
                hub=prior;meshSteam=steam;steamSelf=self;steamScope=BitConverter.ToUInt64(prior.ToByteArray(),0)|1UL;
                Array.Copy(restored,cards,Size);
                coldTcp=false;BeginPeers();
                // A cold guest has no live meshRoom. A retained lobby can still
                // be verified even if the paired host does not advertise presence.
                if(steam)ulong.TryParse(last[3],out cachedHostRoom);
                Debug.Log("[Galaxy Peers] restored routes P"+(me+1));
                return true;
            }catch{EndFour();throw;}
        }
    }
 }
}
