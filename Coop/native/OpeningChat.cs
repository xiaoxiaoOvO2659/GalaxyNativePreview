using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GalaxyCoop.Native {
    // Chat only rides read polls. Neither a line nor its receipt changes the opening draft.
    internal sealed class DraftChat392 {
        internal readonly RoomChat Room=new RoomChat();
        private readonly Dictionary<Guid,int> accepted=new Dictionary<Guid,int>();
        private readonly Queue<string> outbox=new Queue<string>();
        private int cursor,sequence;
        private bool supported;
        internal DraftChat392(bool host){
            Room.Host=host;
            Room.Broadcast=text=>{
                if(host)Append(text,NativeMod.LocalNickname,Guid.Empty);
                else if(supported && outbox.Count<8)outbox.Enqueue(text);
                else return false;
                return true;
            };
        }
        private void Append(string text,string name,Guid author){
            var line=Room.Add(++cursor,text,author==Guid.Empty);
            line.Seat=name;Room.Ack=cursor;
            // Retain only the authors of the visible history.
            authors[cursor%60]=author;
        }
        private readonly Guid[] authors=new Guid[60];
        internal void Poll(OpeningEdit edit){
            edit.Key="chat392/"+cursor+"/"+(sequence+1);
            if(outbox.Count>0)edit.Value=outbox.Peek();
        }
        internal byte[] Answer(OpeningEdit edit,byte[] original){
            if(edit.Action!=OpeningAction.Read || !edit.Key.StartsWith("chat392/",StringComparison.Ordinal))return original;
            var parts=edit.Key.Split('/');
            int after,id,last;
            if(parts.Length!=3 || !int.TryParse(parts[1],out after) || !int.TryParse(parts[2],out id) || after<0 || id<1)return original;
            accepted.TryGetValue(edit.Client,out last);
            if(id==last+1 && PairProtocol.ValidMessage(edit.Value)){
                Append(edit.Value,NativeMod.CleanNickname(edit.Nickname),edit.Client);
                accepted[edit.Client]=last=id;
            }
            if(after==cursor && cursor>0 && edit.Value.Length==0)return original;
            var state=OpeningProtocol.ReadReply(original);
            if(state.Rows.Length>=512)return original;
            var rows=state.Rows.ToList();
            rows.Add(new OpeningRow{Key="@chat392",Slot=-9,Label="",Detail="",Summary=last.ToString()});
            foreach(var line in Room.Lines.Where(l=>l.Id>after).Take(Math.Min(4,512-rows.Count)))
                rows.Add(new OpeningRow{Key="@line392/"+line.Id,Slot=-9,Label=line.Seat??"",Detail=line.Text,
                    Summary=authors[line.Id%60]==edit.Client?"1":"0"});
            state.Rows=rows.ToArray();
            var bytes=OpeningProtocol.Reply(state);
            return bytes.Length<=SteamPacket.MaxBodySize?bytes:original;
        }
        internal void Receive(OpeningSnapshot view){
            Room.Last=Time.realtimeSinceStartup;Room.Online=true;
            var marker=view.Rows.FirstOrDefault(r=>r.Key=="@chat392");
            if(marker==null)return;
            supported=true;
            int ack;
            if(outbox.Count>0 && int.TryParse(marker.Summary,out ack) && ack==sequence+1){outbox.Dequeue();sequence++;}
            foreach(var r in view.Rows.Where(r=>r.Key.StartsWith("@line392/",StringComparison.Ordinal))){
                int id;
                if(!int.TryParse(r.Key.Substring(9),out id) || id<=cursor || !PairProtocol.ValidMessage(r.Detail))continue;
                var line=Room.Add(id,r.Detail,r.Summary=="1");line.Seat=r.Label;Room.Ack=cursor=id;
            }
            view.Rows=view.Rows.Where(r=>r.Key!="@chat392" && !r.Key.StartsWith("@line392/",StringComparison.Ordinal)).ToArray();
        }
    }
    public sealed partial class NativeMod {
        private static DraftChat392 hostChat392;
        internal static OpeningGuest SteamDraft392 {get{return FourGuest && openingGuest!=null && openingGuest.Steam!=null ? openingGuest:null;}}
        internal static RoomChat SetupChat392 {
            get{
                if(FourSave || fourPlaying)return null;
                if(FourGuest && openingGuest!=null)return openingGuest.chat392.Room;
                if(!FourHost || Opening==null || hostChat392==null)return null;
                var room=hostChat392.Room;room.Online=true;room.Last=Time.realtimeSinceStartup;
                return room;
            }
        }
    }
    internal sealed partial class OpeningGuest {
        internal readonly DraftChat392 chat392=new DraftChat392(false);
        private void Retry392(){
            float now=Time.realtimeSinceStartup;
            if(firstFailure==0)firstFailure=now;
            error="等待房主恢复响应，正在重新读取开局状态…";
            pending=null;queued=null;pollAt=now+Mathf.Min(5f,1f+(now-firstFailure)/15f);
            chat392.Room.Online=false;
        }
    }
}