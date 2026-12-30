using System;
using System.Linq;
using Steamworks;
using UnityEngine;

namespace GalaxyCoop.Native {
 public sealed partial class NativeMod {
    // A Steam lobby may survive its original host. Prove possession of a paired
    // save without publishing the seat key, or accepting another player's room.
    internal static string ReturnStamp(int seat,ulong roomId,ulong host,ulong peer,string nonce,bool answer){
        Guid key,challenge;
        if(four==null || four.PairScope==null || seat<=0 || seat>=Seats || (four.me!=0 && four.me!=seat) ||
           roomId==0 || host==0 || peer==0 || host==peer || !Guid.TryParseExact(nonce,"N",out challenge) || challenge==Guid.Empty)return null;
        string keys=four.Mark.FourKeys;
        if(keys==null || keys.Length!=(four.me==0?32*Seats:32) ||
           !Guid.TryParseExact(keys.Substring(four.me==0?32*seat:0,32),"N",out key) || key==Guid.Empty)return null;
        using(var auth=new System.Security.Cryptography.HMACSHA256(key.ToByteArray())){
            string message="gt-return-v1|"+four.PairScope+"|"+seat+"|"+roomId+"|"+host+"|"+peer+"|"+nonce+"|"+(answer?"return":"keep");
            return BitConverter.ToString(auth.ComputeHash(System.Text.Encoding.UTF8.GetBytes(message)),0,16).Replace("-","");
        }
    }
 }
 public sealed partial class SteamLobby {
    private const string KeepKey="gt_keep1",ReturnKey="gt_return1";
    private sealed class Reclaim {
        internal CSteamID Room,Keeper;
        internal string Scope,Marker,Response;
        internal ulong Host;
        internal float Until,Next;
        internal bool Ready,Entered,Sent;
    }
    private Reclaim reclaim;
    private string keepNonce;
    private float keepNext;

    // Steam elects a remaining member automatically. Only this member can
    // publish a challenge and transfer Steam ownership back to the saved host.
    // No game authority changes while the peer mesh is in use.
    internal bool MaintainRetained(float now,ulong host,string scope,int seat,bool canSwitch){
        if(meshRoom==CSteamID.Nil || host==0 || scope==null || now<keepNext || !FreeToReconnect ||
           !started || NativeMod.OfflineChosen || NativeMod.ClosingRoom)return false;
        keepNext=now+1;
        try{
            ulong self=local.m_SteamID,id=meshRoom.m_SteamID;
            if(SelfId!=self || SteamMatchmaking.GetLobbyData(meshRoom,LobbyKey)!=FourVersion ||
               SteamMatchmaking.GetLobbyData(meshRoom,DiscoveryKey)!=Tag(scope,host,id))return false;
            var current=SteamMatchmaking.GetLobbyOwner(meshRoom);
            if(current==local){
                if(keepNonce==null){
                    string nonce=Guid.NewGuid().ToString("N");
                    string proof=NativeMod.ReturnStamp(seat,id,host,self,nonce,false);
                    if(proof!=null && SteamMatchmaking.SetLobbyData(meshRoom,KeepKey,seat+"."+self+"."+nonce+"."+proof)){
                        keepNonce=nonce;TraceNet("retained lobby ready");
                    }
                    return false;
                }
                string reply=SteamMatchmaking.GetLobbyMemberData(meshRoom,new CSteamID(host),ReturnKey);
                if(!string.IsNullOrEmpty(reply) && reply==NativeMod.ReturnStamp(seat,id,host,self,keepNonce,true) &&
                   SteamMatchmaking.SetLobbyOwner(meshRoom,new CSteamID(host))){
                    keepNonce=null;TraceNet("retained lobby returned");
                }
                return false;
            }
            keepNonce=null;
            if(!canSwitch || current.m_SteamID!=host || !ReturnResponsive(now,host))return false;
            // Already a Steam member. A second JoinLobby can fail or invalidate
            // the peer pipes. Keep them live until MarkConnected succeeds.
            lobby=meshRoom;owner=current;steamFour=true;testingReturn=true;
            BeginCheck(now);TraceNet("retained lobby testing host");
            return true;
        }catch(Exception e){TraceNet("retained lobby "+e.GetType().Name);return false;}
    }
    private bool StartReclaim(ulong player,ulong room){
        var target=new CSteamID(room);
        if(NativeMod.Seats<3 || NativeMod.DiscoveryScope==null || !target.IsValid() || !target.IsLobby())return false;
        if(!started)Initialize();
        if(!FreeToReconnect || player!=local.m_SteamID || NativeMod.FourActive)return false;
        try{
            if(!SteamMatchmaking.RequestLobbyData(target))return false;
            float now=Time.realtimeSinceStartup;
            reclaim=new Reclaim{Room=target,Scope=NativeMod.DiscoveryScope,Host=player,Until=now+5};
            working=true;operationDeadline=now+22;
            TraceNet("checking retained lobby");
            SetStatus("正在核对原房间和存档");return true;
        }catch(Exception e){TraceNet("retained lookup "+e.GetType().Name);return false;}
    }
    private void ReclaimData(LobbyDataUpdate_t msg){
        if(reclaim!=null && !reclaim.Ready && msg.m_ulSteamIDLobby==reclaim.Room.m_SteamID &&
           msg.m_ulSteamIDMember==msg.m_ulSteamIDLobby){
            if(msg.m_bSuccess!=0)reclaim.Ready=true;else reclaim.Until=0;
        }
    }
    private void ReclaimEnter(LobbyEnter_t result,bool ioFailed){
        var r=reclaim;
        if(r==null || r.Room!=joining)return;
        joining=CSteamID.Nil;
        if(ioFailed || result.m_ulSteamIDLobby!=r.Room.m_SteamID ||
           result.m_EChatRoomEnterResponse!=(uint)EChatRoomEnterResponse.k_EChatRoomEnterResponseSuccess){
            r.Until=0;return;
        }
        r.Entered=true;r.Until=Time.realtimeSinceStartup+7;
    }
    private void DropReclaim(bool contactSteam){
        var r=reclaim;reclaim=null;
        if(r!=null && contactSteam && (r.Entered || joining==r.Room))
            try{SteamMatchmaking.LeaveLobby(r.Room);}catch(Exception e){TraceNet("retained leave "+e.GetType().Name);}
    }
    private bool PairedLobby(Reclaim r){
        ulong id=r.Room.m_SteamID;
        return SteamMatchmaking.GetLobbyData(r.Room,LobbyKey)==FourVersion &&
            SteamMatchmaking.GetLobbyData(r.Room,DiscoveryKey)==Tag(r.Scope,r.Host,id);
    }
    private bool CheckRetained(Reclaim r,string marker){
        ulong id=r.Room.m_SteamID;
        if(string.IsNullOrEmpty(marker) || marker.Length>96)return false;
        if(r.Marker!=null)return marker==r.Marker;
        int seat;ulong who;
        var fields=marker.Split('.');
        if(fields.Length!=4 || !int.TryParse(fields[0],out seat) || !ulong.TryParse(fields[1],out who) ||
           fields[3]!=NativeMod.ReturnStamp(seat,id,r.Host,who,fields[2],false))return false;
        r.Response=NativeMod.ReturnStamp(seat,id,r.Host,who,fields[2],true);
        r.Keeper=new CSteamID(who);r.Marker=marker;
        return r.Response!=null && r.Keeper.IsValid();
    }
    private void TickReclaim(float now){
        var r=reclaim;
        if(r==null)return;
        if(r.Scope!=NativeMod.DiscoveryScope || NativeMod.ClosingRoom || NativeMod.OfflineChosen ||
           NativeMod.FourActive || SelfId!=r.Host){
            ResetRoom("存档或席位已变化，请重新建房邀请",true);return;
        }
        try{
            if(now<r.Until){
                if(!r.Ready || joining!=CSteamID.Nil || now<r.Next)return;
                string marker=SteamMatchmaking.GetLobbyData(r.Room,KeepKey);
                bool paired=PairedLobby(r);
                // The original host may return while the new Steam owner is
                // still saving or waiting for Steam to publish its challenge.
                if(paired && !r.Entered && string.IsNullOrEmpty(marker)){
                    r.Next=now+1;SteamMatchmaking.RequestLobbyData(r.Room);return;
                }
                if(paired && CheckRetained(r,marker)){
                    if(!r.Entered){
                        var call=SteamMatchmaking.JoinLobby(r.Room);
                        if(call!=SteamAPICall_t.Invalid){
                            joining=r.Room;r.Until=now+8;join.Set(call);TraceNet("joining retained lobby");return;
                        }
                    }else{
                        r.Next=now+.2f;
                        var current=SteamMatchmaking.GetLobbyOwner(r.Room);
                        if(current==CSteamID.Nil)return;
                        if(current==r.Keeper){
                            if(!r.Sent){SteamMatchmaking.SetLobbyMemberData(r.Room,ReturnKey,r.Response);r.Sent=true;}
                            return;
                        }
                        if(r.Sent && current==local){
                            reclaim=null;working=false;lobby=r.Room;owner=local;steamFour=true;
                            NativeMod.BeginFour(false);
                            SteamMatchmaking.SetLobbyData(lobby,KeepKey,"");
                            TraceNet("reclaimed original lobby");SetStatus("房间已就绪，同局队友读档后会自动连接");return;
                        }
                    }
                }
            }
        }catch(Exception e){
            TraceNet("retained fallback "+e.GetType().Name);
            if(reclaim==null)throw;
        }
        // Missing, stale, closed, changed owner or older build. Publish a fresh
        // room as before so every paired member can still rediscover the host.
        DropReclaim(true);
        if(joining!=CSteamID.Nil)join.Cancel();
        joining=CSteamID.Nil;working=false;createFour=true;Create();
        if(!working){createFour=false;NativeMod.RetrySteamFailure();}
    }
 }
 public sealed partial class NativeMod {
    internal static bool AllowColdKeeper(int seat,ulong account){
        return seat>0 && account!=0 && four!=null && four.peersOnly && four.meshSteam &&
            four.SteamSeat(new CSteamID(account))==seat;
    }
    internal static bool CanFailover {get{return four!=null && four.MayUseMesh;}}
    private sealed partial class FourSession {
        internal bool MayUseMesh {get{return FourGuest && me>0 && Size>=3 && !manualOffline &&
            !peersOnly && !switching && linkSaved && joiningCode==null && hub!=Guid.Empty &&
            steamSelf!=0 && SteamLobby.Instance!=null && SteamLobby.Instance.SelfId==steamSelf &&
            cards.Any(c=>c!=null && c.Admitted && c.Steam!=0) && SafeReturn;}}
    }
 }
 public sealed partial class SteamLobby {
    private ulong coldJoin;
    private string coldScope;
    private ulong coldHost,coldKeeper;
    // A cold guest may use its own saved lobby as a relay. The keeper must
    // already be authenticated by the local mesh record. This path never
    // grants authority or treats a guest as the primary game coordinator.
    private ulong ColdKeeper(CSteamID room,ulong host,string scope){
        if(!NativeMod.PeerMode || NativeMod.OfflineChosen || NativeMod.ClosingRoom ||
           scope==null || scope!=NativeMod.DiscoveryScope || host==0 || SelfId!=local.m_SteamID ||
           SteamMatchmaking.GetLobbyData(room,LobbyKey)!=FourVersion ||
           SteamMatchmaking.GetLobbyData(room,DiscoveryKey)!=Tag(scope,host,room.m_SteamID))return 0;
        string marker=SteamMatchmaking.GetLobbyData(room,KeepKey);
        if(string.IsNullOrEmpty(marker) || marker.Length>96)return 0;
        var f=marker.Split('.');int seat;ulong account;Guid nonce;
        return f.Length==4 && int.TryParse(f[0],out seat) && ulong.TryParse(f[1],out account) &&
            account!=host && account!=SelfId && Guid.TryParseExact(f[2],"N",out nonce) &&
            nonce!=Guid.Empty && f[3].Length==32 && NativeMod.AllowColdKeeper(seat,account)?account:0;
    }
    private bool StartColdLobby(CSteamID room,ulong host,string scope){
        if(!FreeToReconnect || meshRoom!=CSteamID.Nil || !room.IsValid() || !room.IsLobby())return false;
        ulong keeper=ColdKeeper(room,host,scope);
        if(keeper==0)return false;
        var call=SteamMatchmaking.JoinLobby(room);
        if(call==SteamAPICall_t.Invalid)return false;
        joining=room;working=true;coldJoin=room.m_SteamID;coldHost=host;coldKeeper=keeper;coldScope=scope;
        operationDeadline=Time.realtimeSinceStartup+12;
        join.Set(call);TraceNet("joining retained peer relay");return true;
    }
    private void DropCold(bool leave){
        ulong room=coldJoin;
        coldHost=coldKeeper=coldJoin=0;coldScope=null;
        if(leave && room!=0)try{SteamMatchmaking.LeaveLobby(new CSteamID(room));}
        catch(Exception e){TraceNet("relay leave "+e.GetType().Name);}
    }
    private void ColdEnter(LobbyEnter_t result,bool ioFailed){
        bool entered=!ioFailed && result.m_ulSteamIDLobby==coldJoin && joining.m_SteamID==coldJoin &&
            result.m_EChatRoomEnterResponse==(uint)EChatRoomEnterResponse.k_EChatRoomEnterResponseSuccess;
        try{
            if(entered && coldKeeper!=0 && coldKeeper==ColdKeeper(joining,coldHost,coldScope) &&
               SteamMatchmaking.GetLobbyOwner(joining).m_SteamID==coldKeeper){
                meshRoom=joining;keepNext=0;keepNonce=null;
                TraceNet("retained peer relay ready");
            }
        }catch(Exception e){TraceNet("relay lookup "+e.GetType().Name);}
        finally{
            DropCold(entered && meshRoom!=joining);
            working=false;joining=CSteamID.Nil;operationDeadline=0;
        }
    }

    // A Steam owner can remain present long after the game stops answering.
    // Only an authenticated mesh can use the faster recovery window.
    private float lastPrimaryResponse=-1,silentSince=-1,nextSilent;
    private int silentSamples;
    private void SilentTimeout(float now){
        if(steamFour && !IsHost && directScope==0 && !testingReturn && !NativeMod.PeerMode &&
           NativeMod.FourGuest && !NativeMod.OfflineChosen){
            silentSince=nextSilent=now;silentSamples=0;
        }
    }
    private void NoteHostResponse(float now){
        lastPrimaryResponse=now;
        if(silentSince>=0){silentSince=now;silentSamples=0;}
    }
    private bool TrySilentMesh(float now){
        if(silentSince<0 || !Checking || !steamFour || testingReturn || !HasLobby || IsHost ||
           now<nextSilent || NativeMod.OfflineChosen || NativeMod.ClosingRoom)return false;
        nextSilent=now+1;silentSamples++;
        // Don't count a stalled Unity frame or a long save as many retries.
        if(now-silentSince<6 || silentSamples<5 || NativeMod.WaitingForWorld || NativeMod.OwnerBusy || !NativeMod.CanFailover)return false;
        ulong original=owner.m_SteamID;
        if(original==0 || !NativeMod.ContinueSteam())return false;
        TraceNet("silent primary, retaining peer relay");
        DetachLobby();
        waitingHost=original;returnProbeAt=now+2;returnToken=Guid.Empty;returnAcks=0;
        return true;
    }
    private ulong waitingHost;
    private float returnProbeAt;
    private Guid returnToken;
    private int returnAcks;
    private bool ReturnResponsive(float now,ulong host){
        if(waitingHost==0 || waitingHost!=host)return true;
        if(now>=returnProbeAt){
            if(returnToken!=Guid.Empty || now-returnProbeAt>8)returnAcks=0;
            returnProbeAt=now+3;returnToken=Guid.NewGuid();
            var b=Beacon(meshRoom.m_SteamID,host,returnToken,false);
            SteamMatchmaking.SendLobbyChatMsg(meshRoom,b,b.Length);
        }
        return returnAcks>=2;
    }
    private void ReturnAck(float now,ulong sender,byte[] data){
        if(sender!=waitingHost || waitingHost==0 || returnToken==Guid.Empty || now>=returnProbeAt ||
           ReadBeacon(data,meshRoom.m_SteamID,SelfId,true)!=returnToken)return;
        returnToken=Guid.Empty;returnAcks=Math.Min(2,returnAcks+1);
    }
 }
}
