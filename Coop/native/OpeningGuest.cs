using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;

namespace GalaxyCoop.Native
{
    internal sealed partial class OpeningGuest
    {
        private readonly Guid client = Guid.NewGuid();
        private Task<byte[]> pending;
        private float sentAt;
        internal int Ping;
        private OpeningEdit queued;
        private OpeningSnapshot view;
        private float pollAt, firstFailure;
        private bool reading,resetOptions;
        internal bool Loading
        {
            get { return view!=null && (view.GuestReady || view.Phase==OpeningPhase.Generating || view.Phase==OpeningPhase.Launching); }
        }
        private string error;
        internal OpeningSnapshot ResumeRoom {get;private set;}
        private string confirmedKey,confirmedLabel;
        private int mapSeat,lockedSeat;
        private void VerifyAssignment(OpeningSnapshot next){
            if(next.Phase==OpeningPhase.Map){
                // Equal template keys cannot distinguish seats. A new host includes
                // our assigned seat in the map preview, before @home is issued.
                var host=next.Rows.SingleOrDefault(r=>r.Key=="@primary" && r.Slot==1);
                if(host!=null){
                    int slot;
                    if(!int.TryParse(host.Summary,out slot) || slot<1 || slot>=OpeningProtocol.SeatCapacity || mapSeat!=0 && slot!=mapSeat)
                        throw new InvalidDataException("确认的初始星与房主记录不一致，请重新选星");
                    mapSeat=slot;
                }
                if(next.Receipt.Length!=0 || next.GuestReady){
                    var mine=next.Rows.SingleOrDefault(r=>r.Slot==2);
                    if(mine==null || mine.Key!=confirmedKey)
                        throw new InvalidDataException("确认的初始星与房主记录不一致，请重新选星");
                }
                return;
            }
            if(next.Phase==OpeningPhase.Waiting){
                if(view!=null && view.Phase==OpeningPhase.Map){
                    // The same room can now be started with a different roster.
                    // Drop only pending map edits. Keep the connection and chat.
                    mapSeat=lockedSeat=0;
                    confirmedLabel=confirmedKey=assignedKey=worldKeys=null;
                    queued=null;error=null;resetOptions=false;
                    SteamLobby.Instance.ShowRoomMode(false);
                }
                return;
            }
            var home=next.Rows.SingleOrDefault(r=>r.Key=="@home");
            int seat;
            if(home==null || !int.TryParse(home.Detail,out seat) || seat<1 || seat>=OpeningProtocol.SeatCapacity ||
                string.IsNullOrEmpty(home.Label) || mapSeat!=0 && seat!=mapSeat || lockedSeat!=0 && seat!=lockedSeat ||
                confirmedKey!=null && home.Label!=confirmedKey)
                throw new InvalidDataException("房主分配的席位或星球与确认结果不一致，已停止接收初始档");
            if(lockedSeat==0)Debug.Log("[Galaxy Seats] accepted P"+(seat+1)+" "+home.Label);
            lockedSeat=seat;confirmedKey=home.Label;
        }

        internal readonly SteamLobby Steam;
        internal readonly ulong Lobby;
        internal readonly Func<byte[], Task<byte[]>> Exchange;

        internal OpeningGuest(Func<byte[], Task<byte[]>> exchange, SteamLobby steam)
        {
            Exchange = exchange;
            Steam = steam;
            Lobby = steam == null ? 0 : steam.LobbyId;
        }

        internal int AssignedSeat {get{return int.Parse(view.Rows.Single(r=>r.Key=="@home").Detail);}}
        internal string AssignedWorld {get{return view.Rows.Single(r=>r.Key=="@home").Label;}}
        internal bool Continuing {get{return view!=null && view.Continuing;}}
        internal bool Split {get{return view!=null && view.Split;}}
        internal byte Common {get{return view.Common;}}
        internal bool Tick()
        {
            if (pending != null)
            {
                if(!pending.IsCompleted){
                    if(Time.realtimeSinceStartup-sentAt<135f)return false;
                    pending.ContinueWith(t=>{var ignored=t.Exception;},TaskContinuationOptions.OnlyOnFaulted);
                    Retry392();return false;
                }
                if(!pending.IsFaulted && !pending.IsCanceled)Ping=Math.Max(1,(int)((Time.realtimeSinceStartup-sentAt)*1000));
                // Vanilla world generation can block the host thread longer than a TCP read.
                // Recover by reading the room. Never replay an edit or confirmation.
                if (pending.IsCanceled || pending.IsFaulted){
                    var cause=pending.Exception==null?null:pending.Exception.GetBaseException();
                    if(pending.IsCanceled || cause is IOException && !(cause is InvalidDataException) ||
                        cause is TimeoutException || cause is System.Net.Sockets.SocketException){
                        Retry392();return false;
                    }
                }
                var next = OpeningProtocol.ReadReply(pending.GetAwaiter().GetResult());
                if(next.Common==0){
                    if(next.Continuing && next.Receipt=="resume" && next.Phase==OpeningPhase.Waiting &&
                        next.Revision>=2 && next.Revision<=OpeningProtocol.SeatCapacity){
                        pending=null;queued=null;ResumeRoom=next;return false;
                    }
                    throw new InvalidDataException(next.Error);
                }
                if(firstFailure!=0 || next.Error.Length!=0)resetOptions=true;
                if(firstFailure!=0){firstFailure=0;error="已恢复连接，请核对当前选择和确认状态。中断的操作未自动重发。";Debug.Log("[Galaxy Native] Opening poll resumed");}
                pending = null;
                if (view != null && (next.Draft != view.Draft || next.Revision < view.Revision))
                    throw new InvalidDataException("开局房间或版本已变化，请重新加入");
                if(NativeMod.FourGuest)VerifyAssignment(next);
                if(NativeMod.FourGuest)chat392.Receive(next);
                view = next;
                if (view.Error.Length != 0) error = view.Error;
                else if(!reading)error=null;
                if (next.Phase == OpeningPhase.Playing) return true;
                if (next.Receipt.Length != 0) Send(OpeningAction.Acknowledge, next.Receipt);
            }

            if ((firstFailure!=0 || queued==null) && Time.realtimeSinceStartup < pollAt) return false;
            reading = firstFailure!=0 || queued==null;
            var request = reading ? new OpeningEdit {
                Action = firstFailure==0 || view==null ? OpeningAction.Read : OpeningAction.Resume,
                Draft = view==null ? Guid.Empty : view.Draft,
                Revision = view==null ? 0 : view.Revision
            } : queued;
            request.Client=client;
            if(NativeMod.FourGuest)request.Nickname=NativeMod.LocalNickname;
            pollAt = Time.realtimeSinceStartup + 0.45f;
            request.Ping=Ping;sentAt=Time.realtimeSinceStartup;
            if(NativeMod.FourGuest && request.Action==OpeningAction.Read)chat392.Poll(request);
            var bytes=OpeningProtocol.Request(request);
            try{pending=Exchange(bytes);}
            catch(Exception ex){
                if(!(ex is IOException && !(ex is InvalidDataException) || ex is TimeoutException || ex is System.Net.Sockets.SocketException))throw;
                Retry392();return false;
            }
            if(!reading)queued = null;
            return false;
        }

        internal void NotifyTcpLeave()
        {
            if (Steam != null || view == null || view.Phase == OpeningPhase.Playing) return;
            // Best effort. A broken connection falls back to the host's timeout.
            var leave = new OpeningEdit { Client=client, Draft=view.Draft, Revision=view.Revision, Action=OpeningAction.Leave };
            Exchange(OpeningProtocol.Request(leave)).ContinueWith(
                t => t.Exception.Handle(e => true), TaskContinuationOptions.OnlyOnFaulted);
        }

        private void Send(OpeningAction action, string key = "", string value = "")
        {
            if (view == null || queued != null) return;
            if(NativeMod.FourGuest && action==OpeningAction.Ready && view.Phase==OpeningPhase.Map){
                var mine=view.Rows.Single(r=>r.Slot==2);
                confirmedKey=mine.Key;confirmedLabel=mine.Label;
            }
            error = null;
            queued = new OpeningEdit { Draft = view.Draft, Revision = view.Revision, Action = action, Key = key, Value = value };
        }

    }
}
