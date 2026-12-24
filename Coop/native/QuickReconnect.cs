using System;
using System.IO;
using System.Security.Cryptography;
using Steamworks;
using UnityEngine;

namespace GalaxyCoop.Native
{
    public sealed partial class NativeMod
    {
        // Only accepted, bound sessions may update this machine-local hint. No
        // TCP secret, address, save payload, live lease or transaction is stored.
        private sealed class LastLink
        {
            internal Guid Room,Local,Peer;
            internal ulong Account,Partner;
            internal bool Host;
            internal bool Steam {get{return Partner!=0;}}
            internal bool Matches(PairBinding b){
                return Room==b.Binding && Local==b.Local && Peer==b.Peer && Host==b.Host;
            }
            private static string FileName(Guid id){
                return Path.Combine(FreightRoot,"Reconnect",id.ToString("N")+".txt");
            }
            internal void Save(){
                string path=FileName(Local);
                string record=string.Join("|",new[]{Room.ToString("N"),Local.ToString("N"),Peer.ToString("N"),
                    Host?"H":"G",Steam?"Steam":"TCP",Account.ToString(),Partner.ToString()});
                if(File.Exists(path) && File.ReadAllText(path)==record)return;
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                string tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
                File.WriteAllText(tmp,record);
                if(File.Exists(path))File.Replace(tmp,path,null);else File.Move(tmp,path);
            }
            internal static LastLink Read(PairBinding b){
                var path=FileName(b.Local);
                if(!File.Exists(path))return null;
                var s=File.ReadAllText(path).Split('|');
                var link=new LastLink{Host=b.Host};
                if(s.Length!=7 || !Guid.TryParseExact(s[0],"N",out link.Room) ||
                    !Guid.TryParseExact(s[1],"N",out link.Local) || !Guid.TryParseExact(s[2],"N",out link.Peer) ||
                    s[3]!=(b.Host?"H":"G") || !link.Matches(b) ||
                    !ulong.TryParse(s[5],out link.Account) || !ulong.TryParse(s[6],out link.Partner) ||
                    (s[4]=="TCP" ? link.Account!=0 || link.Partner!=0 :
                        s[4]!="Steam" || !SteamLobby.ValidAccounts(link.Account,link.Partner)))
                    throw new InvalidDataException("重连记录与存档不符，请核对配对档并重新建立连接");
                return link;
            }
        }

        private static LastLink lastLink;
        private static Guid previousLocal,previousRemote,previousBranch;
        private const string LeaseReleased="原连接已释放，正在恢复配对";
        internal static bool CanReconnect {get{return IsLocalPair && !ClosingRoom && pair==null && SetupIssue==null;}}
        private static void ForgetSession(){
            lastLink=null;
            previousLocal=previousRemote=previousBranch=Guid.Empty;
        }
        internal static void QuickReconnect(SteamLobby steam){
            try{
                RequireSetup();
                if(!CanReconnect){Show(pair!=null?"配对已在进行，请等待连接":"请先载入自己的联机存档");return;}
                if(SaveLocked() || activeSave!=null || delayedSaves.Count!=0 || pendingLoad!=null ||
                    committing!=null || finishingScene!=null || localStart!=null){
                    Show("正在完成本地保存或交割，完成后再点一键重连");return;
                }
                RequireVaultReady();
                var b=PairBinding.Load();
                b.ValidateCheckpoint();
                if(reconnectBinding!=null){
                    retryAt=0;
                    RetryPair(steam);
                    if(pair!=null){Show("已立即重试，正在核对配对存档");return;}
                    if(reconnectBinding!=null && reconnectLobby==0)return;
                }
                if(steam!=null && steam.Connected){
                    if(steam.IsHost!=b.Host)throw new InvalidDataException("Steam 房间身份与存档不符");
                    steam.ResetExchange();
                    pairedSteamLobby=0;
                    Show("正在重新核对原房间的配对存档");return;
                }
                var link=lastLink!=null && lastLink.Matches(b)?lastLink:LastLink.Read(b);
                if(steam!=null && steam.CanProbeAgain(b.Host)){
                    steam.ProbeAgain();
                    return;
                }
                if(link==null){
                    if(steam!=null && steam.HasLobby){Show("请先邀请原好友加入此房间");return;}
                    if(!HasTcpSettings){
                        Show(b.Host?"旧档尚未记录好友，请先创建 Steam 房间并邀请一次":"旧档尚未记录房主，请先接受一次 Steam 邀请");
                        return;
                    }
                }
                if(link!=null && link.Steam){
                    if(steam==null)throw new IOException("Steam 尚未就绪");
                    steam.RejoinPartner(b.Binding,b.Host,link.Account,link.Partner);
                    return;
                }
                if(steam!=null && steam.HasLobby)throw new InvalidDataException("当前有 Steam 房间，请先离开再恢复 TCP");
                if(!HasTcpSettings)throw new IOException("未找到 TCP 记录，请打开「其他连接方式」重新开房或加入");
                OpenPairTcp(b);
                Show(b.Host?"TCP 已恢复，等待好友重连":"正在重新连接原 TCP 房主");
            }catch(Exception e){Show("无法重连 · "+e.GetBaseException().Message);}
        }

        private sealed partial class PairRoom
        {
            private bool retireLease,sessionReady;
            internal SafePair localSafety;
            internal SafePair peerSafety;
            internal bool pendingSafety;
            private SafePair LocalSafety(){
                string file;
                if(ReadHead(out file)!=ExpectedHead || FlightStamp()!=head)
                    throw new InvalidDataException("当前进度与最新安全档分叉，请在存档与恢复中核对");
                if(file!=null && !historyProbe){
                    CheckedSafeFile(binding.Local,file,head);
                    try{ProtectHead(binding,file,head,journal);}catch(Exception e){HistoryWarning(e);}
                }
                return new SafePair{Sent=durable.Sent,Received=durable.Received,Id=durable.Id,Previous=durable.Previous,
                    Receipt=durable.Receipt,Replay=!delivered && durable.Cargo.Length!=0,
                    Token=head.Length==0?"":head.Substring(0,12)};
            }
            private void CheckSafety(PairPacket packet){
                if(durable==null){
                    if(packet.Safety!=null)throw new InvalidDataException("双方联机存档模式不一致");
                    return;
                }
                if(packet.Turn!=1){
                    if(peerSafety==null)throw new InvalidDataException("双方安全档尚未核对");
                    return;
                }
                var offer=HistoryOffer.Read(packet.Safety);
                var other=offer.Live;
                if(localSafety==null)localSafety=LocalSafety();
                else if(CurrentHead()!=ExpectedHead || FlightStamp()!=head)throw new InvalidDataException("核对期间存档已变化，请重新连接");
                if(MatchHistory(offer,packet.Instance))return;
                pendingSafety=localSafety.Compare(other);
                peerSafety=other;
                Debug.Log("[Galaxy Safe] local "+localSafety.Label+" peer "+other.Label+" replay="+pendingSafety);
            }
            private void RememberSession(){
                CancelRetry();
                var link=new LastLink{Room=binding.Binding,Host=binding.Host,Local=binding.Local,Peer=binding.Peer};
                if(steam!=null && !steam.PartnerIds(out link.Account,out link.Partner))return;
                lastLink=link;
                previousLocal=instance;
                previousRemote=peerInstance;
                previousBranch=CurrentBranch();
                try{
                    if(steam==null && Connection!=null)SaveTcp(binding,Connection);
                    link.Save();
                }
                catch(Exception e){Debug.LogWarning("[Galaxy Reconnect] "+e.Message);Show("已连接，本机无法保存下次重连信息");}
            }
            private void AttachPrevious(PairPacket p){
                if(binding.Host || p.Turn!=1 || lastLink==null || !lastLink.Matches(binding) ||
                    previousBranch!=p.Branch || lastLink.Steam!=(steam!=null))return;
                if(steam!=null){
                    ulong self,other;
                    if(!steam.PartnerIds(out self,out other) || self!=lastLink.Account || other!=lastLink.Partner)return;
                }
                p.PreviousGuest=previousLocal;p.PreviousHost=previousRemote;
            }
            private bool CanRetire(PairPacket p){
                // A new turn 1 may retire only the exact previous pair of live
                // nonces. It cannot dispatch any gameplay or bypass the next bind.
                if(!binding.Host || peerInstance==Guid.Empty || p.Instance==Guid.Empty || p.Instance==peerInstance ||
                    p.Turn!=1 || p.Binding!=binding.Binding || p.Colony!=binding.Peer ||
                    p.Handover==null || p.Handover.Length!=1 || p.Handover[0]!=7 || p.Authority!=AuthorityId ||
                    p.PreviousHost!=instance || p.PreviousGuest!=peerInstance || p.Branch!=CurrentBranch() ||
                    move!=null || committing!=null || finishingScene!=null || SaveLocked() || broken || fault!=null)return false;
                if(steam==null)return true;
                ulong self,other;
                return lastLink!=null && lastLink.Matches(binding) && steam.PartnerIds(out self,out other) &&
                    self==lastLink.Account && other==lastLink.Partner;
            }
        }
    }

    public sealed partial class SteamLobby
    {
        // An opted-in return to an already paired colony uses the existing
        // SteamNetworkingMessages channel. No matchmaking calls use this scope.
        private ulong directScope;
        internal static bool ValidAccounts(ulong a,ulong b){
            var x=new CSteamID(a);var y=new CSteamID(b);
            return a!=b && x.IsValid() && y.IsValid() && x.BIndividualAccount() && y.BIndividualAccount();
        }
        internal bool PartnerIds(out ulong self,out ulong other){
            self=local.m_SteamID;other=peer.m_SteamID;
            return HasLobby && ValidAccounts(self,other);
        }
        internal bool CanProbeAgain(bool host){
            return HasLobby && IsHost==host && peer!=CSteamID.Nil;
        }
        internal void ProbeAgain(){
            probeAt=0;
            SetStatus(IsHost?"等待好友点击一键重连":"正在探测房主连接，请房主保持联机");
        }
        private static ulong DirectScope(Guid room){
            using(var sha=SHA256.Create())
                return BitConverter.ToUInt64(sha.ComputeHash(room.ToByteArray()),0) | (1UL<<63);
        }
        private ulong ActiveSteamUser(){return SteamUser.GetSteamID().m_SteamID;}
        internal void RejoinPartner(Guid room,bool host,ulong self,ulong other){
            if(working)throw new IOException("Steam 正在处理其他请求");
            if(!started || !SteamReady())throw new IOException("请先让 Steam 恢复在线");
            if(!ValidAccounts(self,other) || local.m_SteamID!=self || ActiveSteamUser()!=self)
                throw new InvalidDataException("Steam 账号已变化，请使用原账号或重新邀请配对");
            if(HasLobby){
                if(!host || !IsHost || peer!=CSteamID.Nil)throw new IOException("请先离开其他 Steam 房间");
                ResetRoom("正在恢复上次连接",true);
            }
            directScope=DirectScope(room);
            peer=new CSteamID(other);
            owner=host?local:peer;
            connected=false;probeAt=0;
            ProbeAgain();
        }
        private void ReconnectButton(){
            expanded=true;otherWays=quickChat=records=authorityTab=showFriends=false;LeaveField();
            if(NativeMod.CheckRecoveryFirst()){records=true;NativeMod.LookForHistory();return;}
            NativeMod.QuickReconnect(this);
        }
    }
}
