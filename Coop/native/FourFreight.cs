using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using UnityEngine;

namespace GalaxyCoop.Native
{
    public sealed partial class NativeMod
    {
        internal static bool DeferredPublic {get{return four!=null && four.HasDeferred;}}
        internal static void ReviewPublic(){four.ReviewDeferred();}
        internal static void DeferPublic(){var p=four.PendingPublic;if(p!=null)p.DeferSettlement();}
        internal static string PublicPartner {get{var p=four.PendingPublic;return p==null?"":p.Partner;}}
        internal static object SettlementTarget392 {get{return four==null?null:four.PendingPublic;}}
        internal static bool PublicApproval {get{return four!=null && FourHost && four.PendingPublic!=null;}}
        internal static void ApprovePublic(){var p=four==null?null:four.PendingPublic;if(p!=null)p.Approve();}
        internal static string IdentityNotice {get{return four==null || four.choices.Count==0?null:four.choices.Peek().Key;}}
        internal static void DecideIdentity(bool accept){
            if(IdentityNotice==null)return;
            if(!four.SafeSwitch){Show("请等待保存完成再处理编号");return;}
            var choice=four.choices.Dequeue();
            four.NotifyAll(choice.Key+(accept?(choice.Value()?" · 已覆盖编号，旧实体换号保留":" · 对象已发生变化，保留现状"):" · 保留本地编号"));
        }
        private static PairRoom FreightFor(int world){
            if(pair!=null)return pair;
            return four==null?null:four.Lane(world);
        }
        internal static int PendingGoodsCount {get{return four==null || four.Mark.DeferredGoods==null?0:four.Mark.DeferredGoods.Count;}}
        internal static void RetryStored(){if(four!=null)four.QueueStored(true);}
        internal static bool QueueGoods(string token){
            if(!CanRetryLane || token==null || token!=GoodsToken)return false;
            return four.Held.HoldShipment(token);
        }
        internal static string[] HeldGoods(){
            if(PendingGoodsCount==0)return new string[0];
            return four.Mark.DeferredGoods.Keys.Where(k=>k!=null && k.Contains("/hold/")).OrderBy(k=>k).ToArray();
        }
        // Seat 1 may also occur in the key. Only the fourth field is a disposition.
        private static bool ManualRocket124(string key){
            var parts=key.Split('/');
            return parts.Length==5 && parts[3]=="1";
        }
        private static void ReturnHeld124(Dictionary<string,byte[]> rows,string key){
            if(rows==null || key==null)return;
            var parts=key.Split('/');
            byte[] data;
            if(parts.Length!=5 || (parts[3]!="0" && parts[3]!="1") || !rows.TryGetValue(key,out data))return;
            parts[3]="hold";
            string held=string.Join("/",parts);
            if(rows.ContainsKey(held))return;
            rows.Add(held,data);rows.Remove(key);
        }
        internal static bool RetryStoredOne(string key){
            if(four==null || !four.SafeSwitch || !HeldGoods().Contains(key))return false;
            try{four.Codec.Materialize(key);return true;}
            catch(Exception e){
                if(HeldRocket119(key)){PairRoom.Record124(four.Mark,key.Split('/')[2],e);Show(RocketNote124(key));return false;}
                PairRoom.ViewWarning("held "+key,e);Show(LocaleGT.T("暂时无法还原，货物仍在搁置列表"));return false;}
        }
        internal static bool ReleaseGoods(string key,bool delete){
            if(four==null || !four.SafeSwitch || !HeldGoods().Contains(key))return false;
            var d=four.Mark.DeferredGoods;
            if(delete && HeldRocket119(key)){
                // Deleting the reminder never destroys a crewed manifest.
                var archive=key.Replace("/hold/","/1/");
                if(d.ContainsKey(archive))return false;
                d.Add(archive,d[key]);d.Remove(key);return true;
            }
            var next=key.Replace("/hold/","/0/");
            if(!delete){
                if(d.ContainsKey(next))return false;
                d.Add(next,d[key]);
            }
            d.Remove(key);four.QueueStored();return true;
        }
        private sealed partial class FourSession {
            private Queue<string> storedKeys;
            private float nextStored,nextRegistry;
            private int registryVersion;
            private bool manual119;
            internal void QueueStored(bool manual=false){manual119|=manual;storedKeys=null;nextStored=0;}
            private void RestoreStored(){
                if(rescue125!=null){TickRescue125();return;}
                if(Time.realtimeSinceStartup>=nextRegistry){
                    nextRegistry=Time.realtimeSinceStartup+2;
                    int version=GalaxyContent.Generation;
                    if(registryVersion!=version){registryVersion=version;QueueStored();}
                }
                if(Time.realtimeSinceStartup<nextStored || !SafeSwitch || ClosingRoom || Mark.FourSeat!=me)return;
                if(Mark.DeferredGoods==null || Mark.DeferredGoods.Count==0){storedKeys=null;return;}
                if(storedKeys==null){
                    storedKeys=new Queue<string>(Mark.DeferredGoods.Keys.Where(k=>k!=null && !k.Contains("/hold/") &&
                        (manual119 || !ManualRocket124(k) || !PairRoom.Rocket119(Mark.DeferredGoods[k]))));
                    manual119=false;
                }
                if(storedKeys.Count==0)return;
                nextStored=Time.realtimeSinceStartup+0.25f;
                string key=storedKeys.Dequeue();
                try{Codec.Materialize(key);}
                catch(Exception ex){
                    if(HeldRocket119(key) && key.Split('/').Length==5){
                        PairRoom.Record124(Mark,key.Split('/')[2],ex);
                        ReturnHeld124(Mark.DeferredGoods,key);
                        Show(LocaleGT.T("火箭已搁置，人员及货物保留，可在搁置列表重试"));
                        return;
                    }
                    PairRoom.ViewWarning("deferred "+key,ex);
                    if(storedKeys.Count==0)Show("仍有物品待还原，请在更多中查看");
                }
            }
        }
        private sealed partial class PairRoom {
            private bool onlyDeferred,queueShipment;
            internal bool HoldShipment(string token){
                if(!ChooseGoods(token,false,false))return false;
                choiceGoods=3;return true;
            }
            private List<byte[]> deferredRows;
            private void StageDeferred(Guid id){
                if(replica.DeferredGoods==null)replica.DeferredGoods=new Dictionary<string,byte[]>();
                for(int i=0;i<deferredRows.Count;i++){
                    byte[] row=deferredRows[i];
                    string key=replica.FourSeat+"/"+peerSeat+"/"+id.ToString("N")+"/"+(queueShipment?"hold":i.ToString())+"/"+Stamp(row);
                    replica.DeferredGoods[key]=row;
                }
                Debug.Log("[Galaxy Deferred] saved with receipt "+id+" rows="+deferredRows.Count);
            }
            internal void Materialize(string key){
                byte[] row;
                if(!replica.DeferredGoods.TryGetValue(key,out row))return;
                string[] fields=key.Split('/');
                if(fields.Length!=5 || fields[0]!=replica.FourSeat.ToString() || row==null || row.Length<12 ||
                    Stamp(row)!=fields[4])throw new InvalidDataException("Deferred item identity mismatch");
                int from=BitConverter.ToInt32(row,0),to=BitConverter.ToInt32(row,4);
                if(!LocalPlanet(to))throw new InvalidDataException("Deferred destination unavailable");
                if(BitConverter.ToInt32(row,8)==Remainder125){Salvage125(key,row);return;}
                if(Rocket119(row)){
                    Guid id=Guid.ParseExact(fields[2],"N");
                    if(!fourCodec || fourLane || four==null || !four.SafeSwitch || this!=four.Codec ||
                        Components.Clustercrafts.Items.Any(c=>c!=null && c.GetComponent<FlightIdentity>()!=null &&
                            c.GetComponent<FlightIdentity>().Flight==id.ToString()))throw new IOException("Rocket already present or busy");
                    Start119(row,key,id);
                    return;
                }
                var route=new RouteIds(from,to);
                var items=IsOrbital(row)?ReadOrbit(row,route).SelectMany(x=>x).ToArray():
                    IsPipe(row)?UnpackPipe(row,route).Where(x=>x!=null).SelectMany(x=>x).ToArray():DecodeCargo(row,from,to);
                if(items.Length==0)throw new InvalidDataException("Deferred empty shipment");
                // Both the live pod and removal from the pending list belong to this same local save.
                Land(items,new RouteIds(from,to),true);
                replica.DeferredGoods.Remove(key);
                Debug.Log("[Galaxy Deferred] restored "+key+" W"+to);
                Show(LocaleGT.T("已还原暂存物品")+" · W"+to);
            }
        }
        internal static string GoodsToken {get{return SafetyLane && !four.Held.LedgerHeld?four.ReviewToken:null;}}
        internal static int GoodRows {get{return SafetyLane?four.GoodCount:0;}}
        internal static int BadRows {get{return SafetyLane?four.BadCount:0;}}
        internal static bool HasGoodsRules {get{return four!=null && four.HasRules;}}
        internal static void ResetGoodsRules(){if(four!=null)four.ForgetRules();}
        internal static bool DecideGoods(string token,bool discard,bool remember){
            return CanRetryLane && token!=null && four.Decide(token,discard,remember);
        }
        private sealed partial class FourSession {
            internal string ReviewToken {get{return Held==null?null:Held.TokenForGoods;}}
            internal int GoodCount {get{return Held==null?0:Held.goodRows;}}
            internal int BadCount {get{return Held==null?0:Held.badRows;}}
            internal bool HasRules {get{return lanes.Any(p=>p!=null && p.HasRules);}}
            internal void ForgetRules(){foreach(var p in lanes)if(p!=null)p.ForgetRules();}
            internal bool Decide(string token,bool discard,bool remember){
                var p=Held;
                return p!=null && p.ChooseGoods(token,discard,remember);
            }
        }
        private sealed partial class PairRoom {
            // Per peer and per connection only. Remember only after the save and journal succeed.
            private sealed class RowErrors:List<int>{
                internal readonly List<byte[]> Raw=new List<byte[]>();
                internal readonly HashSet<string> Keys=new HashSet<string>();
                internal void Describe(StackView v,string detail,Exception ex){
                    var extra=v.Extra;
                    string kind=extra==null || string.IsNullOrEmpty(extra.Tag) || extra.Bins!=null || extra.Contents!=null || extra.Custom!=null
                        ?Stamp(System.Text.Encoding.UTF8.GetBytes(detail)):extra.Tag;
                    string sig=(int)v.Element+"|"+kind+"|"+ex.GetType().FullName+"|"+ex.Message;
                    Keys.Add(Stamp(System.Text.Encoding.UTF8.GetBytes(sig)));
                }
            }
            private readonly HashSet<string> skipRules=new HashSet<string>(),dropRules=new HashSet<string>();
            private string[] reviewedKeys;
            private bool rememberChoice,automaticChoice;
            internal bool HasRules {get{return skipRules.Count!=0 || dropRules.Count!=0 || frameRules.Count!=0;}}
            internal void ForgetRules(){skipRules.Clear();dropRules.Clear();frameRules.Clear();rememberChoice=false;}
            private string DropRuleKey(){
                string key=BitConverter.ToString(reviewHash)+"|"+reviewRows+"|"+string.Join(",",reviewedKeys.OrderBy(k=>k,StringComparer.Ordinal).ToArray());
                return Stamp(System.Text.Encoding.UTF8.GetBytes(key));
            }
            private void SaveRule(){
                if(!rememberChoice || reviewedKeys==null)return;
                if(discarding){
                    if(dropRules.Count>=64)dropRules.Clear();
                    dropRules.Add(DropRuleKey());
                }else{
                    if(skipRules.Count+reviewedKeys.Length>128)skipRules.Clear();
                    foreach(string key in reviewedKeys)skipRules.Add(key);
                    dropRules.Remove(DropRuleKey());
                }
            }
            private Guid reviewId;
            private byte[] reviewHash;
            private string reviewRows,reviewToken;
            private int choiceGoods;
            internal int goodRows,badRows;
            private bool discarding;
            private static bool LooseGoods(byte[] data){
                if(data==null || data.Length<12 || IsTicket(data) || IsCabin(data) || IsDock(data))return false;
                if(IsPipe(data) || IsOrbital(data))return true;
                int n=BitConverter.ToInt32(data,8);
                return n!=0 && n>=-128 && n<=128;
            }
            private void ClearGoodsReview(){
                reviewedKeys=null;rememberChoice=automaticChoice=false;
                reviewId=Guid.Empty;reviewHash=null;reviewRows=reviewToken=null;choiceGoods=goodRows=badRows=0;
            }
            internal string TokenForGoods {get{
                return reviewToken!=null && waiting!=null && waiting.Id==reviewId && PausedReason!=null?reviewToken:null;
            }}
            internal bool ChooseGoods(string token,bool discard,bool remember){
                if(!RetryAllowed || token==null || token!=TokenForGoods ||
                   !HashPlanet(waiting.Cargo).SequenceEqual(reviewHash))return false;
                ResumeHeld();rememberChoice=remember;choiceGoods=discard?2:1;
                return true;
            }
            private void KeepUnresolved(RowErrors refused,int good){
                if(discarding)return;
                if(refused.Count==0 || refused.Raw.Count!=refused.Count)throw new InvalidDataException("Incomplete cargo rows");
                deferredRows=refused.Raw;onlyDeferred=good==0;
            }
            // Only invoked after ledger, source, destination and cargo type validation, before mutation.
            private bool ReviewEntireShipment(Exception error){
                if(!ViewFault(error) || committing!=null)throw error;
                var invalid=new RowErrors();
                invalid.Add(1);invalid.Raw.Add(waiting.Cargo);
                invalid.Keys.Add("whole:"+Stamp(waiting.Cargo));
                Debug.LogWarning("[Galaxy Transit] whole cargo "+waiting.Id+" "+error);
                if(!ApproveGoods(invalid,0))return false;
                committing=this;return true;
            }
            private bool ApproveGoods(RowErrors refused,int good){
                if(refused.Count==0){ClearGoodsReview();return true;}
                string rows=string.Join(",",refused.Select(n=>n.ToString()).ToArray());
                byte[] hash=HashPlanet(waiting.Cargo);
                if(choiceGoods!=0 && reviewId==waiting.Id && reviewRows==rows && good==goodRows &&
                    reviewHash!=null && hash.SequenceEqual(reviewHash) && refused.Keys.SetEquals(reviewedKeys)){
                    queueShipment=choiceGoods==3;
                    discarding=choiceGoods==2;choiceGoods=0;
                    if(queueShipment){onlyDeferred=true;deferredRows=new List<byte[]>{waiting.Cargo};}
                    else KeepUnresolved(refused,good);
                    Debug.LogWarning("[Galaxy Transit] accepted exception "+waiting.Id+" discardAll="+discarding+" invalid="+rows);
                    return true;
                }
                bool fresh=reviewId==Guid.Empty;
                reviewId=waiting.Id;reviewHash=hash;reviewRows=rows;choiceGoods=0;
                rememberChoice=false;reviewedKeys=refused.Keys.ToArray();
                if(fresh && reviewedKeys.Length!=0){
                    bool drop=dropRules.Contains(DropRuleKey());
                    if(drop || reviewedKeys.All(k=>skipRules.Contains(k))){
                        discarding=drop;automaticChoice=true;
                        KeepUnresolved(refused,good);
                        Debug.LogWarning("[Galaxy Transit] repeated cargo rule "+waiting.Id+" discardAll="+drop+" invalid="+rows);
                        return true;
                    }
                }
                // A bounded, identified parcel can be accepted into durable local custody
                // even if this client cannot instantiate every entry. Never issue a receipt
                // here: StageDeferred and the ledger commit must succeed together.
                if(fourLane && LooseGoods(waiting.Cargo) && refused.Count>0){
                    if(good>0 && refused.Raw.Count==refused.Count)KeepUnresolved(refused,good);
                    else{
                        queueShipment=onlyDeferred=true;
                        deferredRows=new List<byte[]>{waiting.Cargo};
                    }
                    automaticChoice=true;
                    Debug.LogWarning("[Galaxy Transit] retained unresolved cargo "+waiting.Id+" groups="+refused.Count);
                    return true;
                }
                holdAfter119=Time.realtimeSinceStartup+20;
                reviewToken=Guid.NewGuid().ToString("N");goodRows=good;badRows=refused.Count;
                PauseInvalidTransfer(new InvalidDataException(LocaleGT.T("无法还原的货物组序号")+" "+rows+"  ·  "+waiting.Id.ToString("N").Substring(0,8)));
                return false;
            }
        }
        private static readonly List<string> notices=new List<string>();
        internal static string safetyIssue {
            get{return notices.Count==0?null:notices[0];}
            set{
                if(string.IsNullOrEmpty(value)){notices.Clear();return;}
                if(notices.Contains(value))return;
                if(notices.Count==32){Debug.LogWarning("[Galaxy notices] "+value);return;}
                notices.Add(value);
            }
        }
        internal static void DeferNotice(string reason){
            if(notices.Count>1 && notices[0]==reason){notices.RemoveAt(0);notices.Add(reason);}
        }
        internal static bool NeedsRecovery {get{return four!=null && four.SafetyStop!=null;}}
        internal static void ClearNotice(string issue){
            notices.Remove(issue);
            if(fourIssue==issue)fourIssue=null;
        }
        internal static void SafetyAlert(string why){
            safetyIssue=why;Show(why);
        }
        internal static string SafetyReason {
            get{
                if(four!=null && four.SafetyStop!=null)return four.SafetyStop;
                if(four!=null && four.PendingLane!=null)return four.PendingLane;
                return safetyIssue;
            }
        }
        internal static bool SafetyLane {get{return four!=null && four.SafetyStop==null && four.PendingLane!=null;}}
        internal static string FrameToken {get{return SafetyLane?four.Held.decisionId:null;}}
        internal static bool HasFrame {get{return SafetyLane && four.Held.rejectedFrame!=null;}}
        internal static bool HasLedgerIssue {get{return SafetyLane && four.Held.LedgerHeld;}}
        internal static bool ResolveFrame(string token,bool drop,bool remember){
            return CanRetryLane && four.Held.ResolveFrame(token,drop,remember);
        }
        internal static void DeferLane(){if(SafetyLane)four.NextHeld();}
        internal static bool CanRetryLane {get{return SafetyLane && four.CanRetry;}}
        internal static void RetryLane(string expected){
            if(CanRetryLane && expected==SafetyReason)four.RetryPending();
        }
        private sealed partial class FourSession {
            internal string SafetyStop {get{return damaged?"写入中断，请重新读取安全档":blocked?reason:null;}}
            internal int reviewFrom;
            internal PairRoom Held {get{
                for(int n=0;n<Size;n++){
                    int i=(reviewFrom+n)%Size;
                    if(lanes[i]!=null && lanes[i].PausedReason!=null)return lanes[i];
                }
                return null;
            }}
            internal void NextHeld(){
                var p=Held;
                if(p!=null)reviewFrom=(Array.IndexOf(lanes,p)+1)%Size;
            }
            internal string PendingLane {get{var p=Held;return p==null?null:p.PausedReason;}}
            internal bool CanRetry {get{return SafeSwitch && Held!=null && Held.RetryAllowed;}}
            internal void RetryPending(){
                var lane=Held;
                if(lane==null || !SafeSwitch)return;
                int i=Array.IndexOf(lanes,lane);
                if(i>=0 && repairNotice[i]!=null && lane.decisionId==repairNotice[i])repairAfter[i]=0;
                if(lane.RetryAllowed)lane.ResumeHeld();
            }
        }
        private sealed partial class PairRoom {
            private float holdAfter119;
            internal void AutoHold119(){
                if(holdAfter119<=0 || Time.realtimeSinceStartup<holdAfter119 || LedgerHeld || !RetryAllowed ||
                    TokenForGoods==null || waiting==null || !LooseGoods(waiting.Cargo))return;
                if(HoldShipment(TokenForGoods))holdAfter119=0;
            }
            private string pausedError;
            internal string decisionId;
            internal byte[] rejectedFrame;
            private readonly Dictionary<string,bool> frameRules=new Dictionary<string,bool>();
            internal bool ResolveFrame(string id,bool discard,bool remember){
                if(id==null || id!=decisionId || PausedReason==null || !RetryAllowed)return false;
                if(LedgerHeld)return ResolveLedger370(discard);
                if(TokenForGoods!=null)return false;
                if(rejectedFrame!=null){
                    var hash=Stamp(rejectedFrame);
                    if(!discard){
                        try{
                            var dir=Path.Combine(FreightRoot,"Four","Unparsed",Guid.Parse(replica.FourId).ToString("N"),
                                replica.FourSeat+"-"+peerSeat);
                            Directory.CreateDirectory(dir);
                            string stem=Path.Combine(dir,hash.Substring(0,20));
                            string path=stem+".bin";
                            for(int i=1;File.Exists(path) && !File.ReadAllBytes(path).SequenceEqual(rejectedFrame);i++)
                                path=stem+"-"+i+".bin";
                            if(!File.Exists(path)){
                                using(var file=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                                    file.Write(rejectedFrame,0,rejectedFrame.Length);file.Flush(true);
                                }
                            }
                        }catch(Exception ex){
                            if(!ViewFault(ex))throw;
                            Show(ex.GetBaseException().Message);Debug.LogWarning("[Galaxy Transit] archive "+ex);return false;
                        }
                    }
                    if(remember){if(frameRules.Count>=64)frameRules.Clear();frameRules[hash]=discard;}
                    Debug.Log("[Galaxy Transit] P"+(peerSeat+1)+(discard?" discarded frame ":" archived frame ")+hash);
                }
                ResumeHeld();return true;
            }
            internal string PausedReason {get{return LedgerHeld?LedgerWarning370:pausedError!=null && fault==pausedError?Player(peerSeat)+" · "+pausedError:null;}}
            internal bool RetryAllowed {get{return !Rebuilding372 && PausedReason!=null && !broken && writing==null &&
                (LedgerHeld?staged==null:!CargoBlocked108 && four.Paired(peerSeat));}}
            internal void ResumeHeld(){
                if(!RetryAllowed)return;
                if(LedgerHeld){RetryLedger370();return;}
                if(waiting!=null)TrackTransfer(waiting,true,"已请求重试");
                pausedError=fault=null;choiceGoods=0;decisionId=null;rejectedFrame=null;
                Show("已请求重试，等待原交割核对");
            }
        }
        private static bool FourCanSend(int world){
            var lane=four==null?null:four.Lane(world);
            return lane!=null && !four.Disputed(world) && lane.TradeReady;
        }
        private sealed partial class FourSession
        {
            internal readonly Queue<KeyValuePair<string,Func<bool>>> choices=new Queue<KeyValuePair<string,Func<bool>>>();
            internal void AskIdentity(string label,Func<bool> swap){
                choices.Enqueue(new KeyValuePair<string,Func<bool>>(label,swap));
                NotifyAll(label+" · 编号冲突，由接收方在房间页确认");
            }
            internal void NotifyAll(string message){Show(message);BroadcastNotice(message);}
            internal bool SettlementOnline(int i){
                if(!Paired(i) || Time.realtimeSinceStartup-links[i].Contact>10f)return false;
                if(me!=0 || fourServers!=null)return true;
                var ui=SteamLobby.Instance;
                return ui!=null && cards[i]!=null && ui.SettlementMember(cards[i].Steam);
            }
            internal bool HasDeferred {get{return lanes.Any(p=>p!=null && p.deferredPublic && p.NeedsApproval);}}
            internal void ReviewDeferred(){foreach(var p in lanes)if(p!=null)p.EndRecheck();}
            internal PairRoom PendingPublic {get{return lanes.FirstOrDefault(p=>p!=null && !p.deferredPublic && p.NeedsApproval);}}
            private PairRoom[] lanes;
            private int tradeCursor;
            private void BindTrade(){
                if(Mark.FourBooks==null)Mark.FourBooks=new Dictionary<int,byte[]>();
                foreach(int index in Mark.FourBooks.Keys.ToArray()){
                    if(index<0 || index>=Size || index==me){
                        Debug.LogWarning("[Galaxy ledger] ignored unrelated key "+index);
                        SafetyAlert("多人交割记录含无效席位");
                    }
                    // A null byte array cannot be hashed by the save vector. Keep its seat quarantined.
                    if(Mark.FourBooks[index]==null)Mark.FourBooks[index]=new byte[0];
                }
                for(int i=0;i<Size;i++)if(i!=me)lanes[i]=new PairRoom(Mark,i,this);
            }
            internal PairRoom Lane(int world){
                int i=SeatOf(Mark,world);
                return i<0?null:lanes[i];
            }
            internal void ConfirmRoute117(int seat){
                if(instance!=Guid.Empty && seat!=me && Online(seat))confirmed[seat]=true;
            }
            internal bool Paired(int i){return !switching && instance!=Guid.Empty && Online(i) && confirmed[i] && !links[i].ChatOnly117 &&
                    (!peersOnly || (cards[i]!=null && cards[i].RemoteReady)) && retiring<0 && change==null && !recovering && !blocked;}
            // At most one writer owns a native save. Other links retain their
            // own acknowledgements and manifests while this save completes.
            private readonly float[] repairAfter=new float[OpeningProtocol.SeatCapacity];
            private readonly string[] repairNotice=new string[OpeningProtocol.SeatCapacity];
            private bool TradeTick(){
                if(committing!=null)return true;
                for(int n=0;n<Size;n++){
                    int i=tradeCursor++%Size;
                    if(i==me)continue;
                    if(lanes[i].Rebuilding372){
                        if(lanes[i].StepRebuild372())return true;
                        continue;
                    }
                    if(lanes[i].Parked370 || lanes[i].Unsafe370 || lanes[i].LedgerHeld)continue;
                    bool publicOnly=lanes[i].IndependentPublic121;
                    if(!publicOnly && Time.realtimeSinceStartup<repairAfter[i])continue;
                    try{
                        if(Time.realtimeSinceStartup>=repairAfter[i] && lanes[i].RepairLane()){
                            lanes[i].EndRepairNotice(repairNotice[i]);repairNotice[i]=null;
                            return true;
                        }
                    }catch(Exception e){
                        if(committing!=null || lanes[i].InWrite || !PairRoom.ViewFault(e))throw;
                        Debug.LogWarning("[Galaxy Settlement] repair deferred P"+(i+1)+" "+e);
                        repairAfter[i]=Time.realtimeSinceStartup+10;
                        if(!publicOnly && lanes[i].PausedReason==null){
                            lanes[i].PauseInvalidTransfer(e);repairNotice[i]=lanes[i].decisionId;
                        }
                        continue;
                    }
                    if(repairNotice[i]!=null){lanes[i].EndRepairNotice(repairNotice[i]);repairNotice[i]=null;}
                    try{
                        lanes[i].AutoHold119();
                        if(!lanes[i].TradeReady)continue;
                        lanes[i].CommitTick();
                    }
                    catch(Exception ex){
                        if(committing!=null || !PairRoom.ViewFault(ex) || lanes[i].InWrite)throw;
                        lanes[i].PauseInvalidTransfer(ex);continue;
                    }
                    if(committing!=null)return true;
                }
                return false;
            }
        }

        private sealed partial class PairRoom
        {
            internal void EndRepairNotice(string id){
                if(id==null || id!=decisionId || pausedError!=fault || rejectedFrame!=null || reviewId!=Guid.Empty)return;
                decisionId=pausedError=fault=null;
            }
            internal void PauseInvalidTransfer(Exception error){
                decisionId=Guid.NewGuid().ToString("N");rejectedFrame=null;
                pausedError=fault="交割暂停 · "+error.GetBaseException().Message;
                if(waiting!=null)TrackTransfer(waiting,true,"交割待处理",pausedError);
                Show(fault);Debug.LogWarning("[Galaxy Transit] P"+(peerSeat+1)+" "+error);
            }
            private int peerSeat=-1;
            private bool fourLane {get{return peerSeat>=0;}}
            private byte[] laneOffer,laneReply,laneCabin;
            private byte[] OutgoingOffer {
                get{return fourLane?laneOffer:replica.OutgoingTech;}
                set{if(fourLane)laneOffer=value;else replica.OutgoingTech=value;}
            }
            private byte[] ReturnOffer {
                get{return fourLane?laneReply:replica.ReturnTech;}
                set{if(fourLane)laneReply=value;else replica.ReturnTech=value;}
            }
            private byte[] IncomingCabin {get{return fourLane?laneCabin:replica.Cabin;}}
            internal bool Diverged;
            private bool publicConflict;
            // Public and freight envelopes share a header, not a receipt ledger.
            // A generation change, a pending decision or a real cargo fork is never waived.
            private bool cargoFork108;
            internal bool IndependentPublic121 {get{return publicLane && publicConflict && !cargoFork108 &&
                !needProof && remoteKnown && peerBaseline==baselineId;}}
            private bool PublicHold108 {get{return publicLane && (Diverged || publicConflict || awaitEcho);}}
            private bool CargoBlocked108 {get{return cargoFork108 || ((awaitEcho || Diverged) &&
                (!publicLane || !publicConflict || !remoteKnown || peerBaseline!=baselineId));}}
            internal bool PublicWarning372 {get{return publicLane && publicConflict;}}
            internal bool deferredPublic;
            // Control frame only in the unused cell slot of a divergent public lane.
            // A recheck never creates a proposal or changes either ledger.
            private const int RecheckTag=0x38525447;
            private float recheckAt,probeUntil;
            private bool retryAfterMail;
            internal void DeferSettlement(){
                deferredPublic=true;recheckAt=Time.realtimeSinceStartup+15f;probeUntil=0;
            }
            internal void EndRecheck(){
                deferredPublic=retryAfterMail=false;probeUntil=recheckAt=0;
            }
            private bool CanProbe {get{return !cargoFork108 && publicConflict && Diverged && !awaitEcho &&
                proposal==Guid.Empty && remoteKnown && peerBaseline==baselineId;}}
            private void RetryPublicFrames(){
                EndRecheck();
                publicConflict=Diverged=HasStock=false;
                sentCells.Clear();replyId=Guid.Empty;
                Debug.Log("[Galaxy Settlement] recheck frames P"+(peerSeat+1));
            }
            internal void AfterPublicMail(){
                // The same warning header is repeated in the freight envelope. Consume both first.
                if(!retryAfterMail)return;
                retryAfterMail=false;
                if(!binding.Host && CanProbe)RetryPublicFrames();
            }
            private byte[] RecheckCells(){
                float now=Time.realtimeSinceStartup;
                if(now<recheckAt || !NeedsApproval)return null;
                if(!CanProbe || (probeUntil>0 && now>=probeUntil)){
                    EndRecheck();Show(LocaleGT.T("公共结算仍需确认，请在房间页核对"));return null;
                }
                if(probeUntil==0){
                    probeUntil=now+20;
                    Debug.Log("[Galaxy Settlement] auto recheck P"+(peerSeat+1));
                }
                var msg=new byte[20];BitConverter.GetBytes(RecheckTag).CopyTo(msg,0);
                baselineId.ToByteArray().CopyTo(msg,4);return msg;
            }
            private void FlagDifference(bool stock=false){
                if(!stock)cargoFork108=true;
                publicConflict|=stock;
                Diverged=true;
                if(CargoBlocked108)freightReady=false;
                if(!publicConflict)ReviewBranch370();
                four.WarnLane(peerSeat);
            }
            // A confirmed baseline is published only after a native save and its journal.
            private Guid baselineId,proposal,remoteSentId;
            private int remoteSent;
            private bool needProof,remoteKnown,awaitEcho;
            internal string Partner {get{return Player(peerSeat,10);}}
            private Guid challengeId,replyId,peerBaseline;
            private bool approvalReady,checkedIntent;
            private string approvalScope;
            private string SettlementPath {get{return journal+".settlement";}}
            private string PeerScopeKey {get{return binding.Binding.ToString("N")+"|"+binding.Peer+"|"+peerBaseline+"|"+remoteSent+"|"+remoteSentId+"|"+replica.FourGeneration;}}
            private void ResetSettlementLink(){
                EndRecheck();
                challengeId=replyId=Guid.Empty;approvalReady=checkedIntent=false;approvalScope=null;
            }
            private void FinishSettlement(){
                if(binding.Host){
                    try{if(File.Exists(SettlementPath))File.Delete(SettlementPath);}
                    catch(Exception e){Debug.LogWarning("[Galaxy Settlement] cleanup "+e.Message);}
                    Debug.Log("[Galaxy Settlement] peer saved P"+(peerSeat+1)+" "+baselineId);
                    four.NotifyAll("公共结算已完成，双方均已保存");
                }
                ResetSettlementLink();checkedIntent=true;
            }
            // Only the matching host book and the exact unacknowledged peer may resume.
            private void ResumeSettlement(){
                if(checkedIntent || !binding.Host || !publicLane || !remoteKnown)return;
                checkedIntent=true;
                try{
                    if(!File.Exists(SettlementPath))return;
                    var a=File.ReadAllLines(SettlementPath);
                    Guid id;
                    if(a.Length!=4 || !Guid.TryParse(a[0],out id) || id==Guid.Empty)return;
                    if(id==baselineId && peerBaseline==id){FinishSettlement();return;}
                    if(a[1]!=PeerScopeKey || (baselineId!=id && a[2]!=LaneStamp()) ||
                       (baselineId==id && a[3]!=LaneStamp())){
                        Debug.LogWarning("[Galaxy Settlement] changed history; awaiting new choice");return;
                    }
                    proposal=id;approvalScope=a[1];publicConflict=true;freightReady=false;
                    if(baselineId==id && !needProof){awaitEcho=true;Diverged=false;}
                    else{Diverged=true;challengeId=Guid.NewGuid();}
                    Debug.Log("[Galaxy Settlement] resume P"+(peerSeat+1)+" "+id);
                    TransferInfo("正在续传已确认的公共结算");
                }catch(Exception e){Debug.LogWarning("[Galaxy Settlement] pending record "+e.Message);}
            }
            internal bool NeedsApproval {get{return binding.Host && publicConflict && Diverged && remoteKnown && proposal==Guid.Empty && !awaitEcho && four.SettlementOnline(peerSeat);}}
            internal void Approve(){
                if(!NeedsApproval)return;
                EndRecheck();
                proposal=Guid.NewGuid();challengeId=Guid.NewGuid();approvalScope=PeerScopeKey;
                approvalReady=false;checkedIntent=true;
                try{FourSession.Atomic(SettlementPath,proposal.ToString(),approvalScope,LaneStamp(),"");}
                catch(Exception e){
                    proposal=challengeId=Guid.Empty;
                    Debug.LogWarning("[Galaxy Settlement] intent "+e.Message);
                    Show("公共结算暂未保存，请重试。联机继续");return;
                }
                Debug.Log("[Galaxy Settlement] awaiting live response P"+(peerSeat+1)+" "+proposal);
                Show("等待好友在线确认，期间可继续经营");
            }
            // A divergent frame has no usable cell delta. Send a nonce in this otherwise
            // ignored slot. An old peer ignores it and never authorizes a local write.
            private byte[] SettlementCells(){
                if(!Diverged)return SendCells();
                if(!publicConflict)return null;
                if(binding.Host && deferredPublic)return RecheckCells();
                var id=binding.Host?challengeId:replyId;
                if(id==Guid.Empty)return null;
                var buf=new byte[20];BitConverter.GetBytes(0x34535447).CopyTo(buf,0);id.ToByteArray().CopyTo(buf,4);
                return buf;
            }
            private void SettlementResponse(byte[] cells){
                if(!publicConflict || !Diverged || cells==null || cells.Length!=20)return;
                if(!binding.Host && BitConverter.ToInt32(cells,0)==RecheckTag && CanProbe &&
                    new Guid(cells.Skip(4).ToArray())==baselineId){retryAfterMail=true;return;}
                if(BitConverter.ToInt32(cells,0)!=0x34535447)return;
                var id=new Guid(cells.Skip(4).ToArray());
                if(id==Guid.Empty)return;
                if(!binding.Host){replyId=id;return;}
                if(id==challengeId && proposal!=Guid.Empty && approvalScope==PeerScopeKey)approvalReady=true;
            }
            private const int OrbitCapability118=1<<21;
            private bool peerOrbit118;
            // Keep a sealed in-flight delivery intact while renegotiating. A ticket
            // and the bytes it announces must always be present in the same frame.
            private bool WaitOrbitPeer118 {get{return !peerOrbit118 && !delivered && durable!=null &&
                durable.Cargo!=null && IsOrbitRocket118(durable.Cargo);}}
            private bool ReadWarnings(BinaryReader r,bool publicFrame=false){
                bool mismatch=r.ReadBoolean(),stock=r.ReadBoolean();
                int alerts=r.ReadInt32();
                impactPeer112=(alerts&ImpactCapability112)!=0;
                replicaPeer115=(alerts&ReplicaCapability115)!=0;
                if(!publicFrame)peerOrbit118=(alerts&OrbitCapability118)!=0;
                if(publicFrame && peerSeat==0 && replica.MapGuest)replica.LegacyImpactHost112=!impactPeer112;
                four.Announce(alerts,peerSeat);
                var generation=new Guid(r.ReadBytes(16));
                var approval=new Guid(r.ReadBytes(16));
                int sent=r.ReadInt32();var id=new Guid(r.ReadBytes(16));
                if(sent<0 || (sent==0)!=(id==Guid.Empty))throw new InvalidDataException("交割编号异常");
                bool rebuilding=ReadRebuild372(r,alerts,generation,publicFrame);
                if(!publicFrame)dreamUntil109=(alerts&DreamFlag109)!=0?Time.realtimeSinceStartup+15f:0;
                if(HoldWarnings370(alerts) || rebuilding)return false;
                if(awaitEcho && generation!=baselineId)return false;
                remoteKnown=true;remoteSent=sent;remoteSentId=id;peerBaseline=generation;
                ResumeSettlement();
                if(publicFrame && binding.Host && probeUntil>0 && !mismatch && !stock && approval==Guid.Empty && CanProbe)
                    RetryPublicFrames();
                if(binding.Host && publicConflict && proposal!=Guid.Empty && !awaitEcho && approvalScope!=PeerScopeKey){
                    proposal=challengeId=Guid.Empty;approvalReady=false;
                    Show("公共结算记录已变化，请重新选择");
                }
                if(replica.FourSeat>peerSeat && approval!=Guid.Empty && approval!=baselineId && proposal==Guid.Empty){
                    FlagDifference(stock);proposal=approval;
                }
                if(generation==baselineId && awaitEcho){
                    if(publicConflict && binding.Host){sentCells.Clear();FinishSettlement();}
                    awaitEcho=publicConflict=false;proposal=Guid.Empty;
                }
                if(generation==baselineId && mismatch && stock && publicLane && !awaitEcho && proposal==Guid.Empty){
                    if(!Diverged || !publicConflict)FlagDifference(true);
                    return !publicFrame && !CargoBlocked108;
                }
                if(generation!=baselineId || mismatch){
                    if(!awaitEcho && proposal==Guid.Empty)FlagDifference(stock || (generation!=baselineId && publicLane));
                    return false;
                }
                return !Diverged || (!publicFrame && !CargoBlocked108);
            }
            private void WriteWarnings(BinaryWriter w,bool publicFrame=false){
                int flags=RebuildFlags372(publicFrame)|ImpactCapability112|ReplicaCapability115|OrbitCapability118;
                if(!publicFrame && WaitOrbitPeer118)flags|=LedgerHoldFlag370;
                w.Write(Diverged);w.Write(publicConflict);w.Write(four.Alerts | LedgerFlags370 | flags | (!publicFrame && four.DreamSourceLive109?DreamFlag109:0));
                w.Write(baselineId.ToByteArray());
                w.Write((awaitEcho?proposal:Guid.Empty).ToByteArray());
                w.Write(durable.Sent);w.Write(durable.Id.ToByteArray());
                WriteRebuild372(w,flags);
            }
            internal bool RepairLane(){
                if(Rebuilding372 || Parked370 || Unsafe370 || LedgerHeld || peerLedgerHeld370)return false;
                if(writing!=null || staged!=null || !four.Paired(peerSeat))return false;
                if(Diverged && remoteKnown && !publicConflict && replica.FourSeat<peerSeat && proposal==Guid.Empty)
                    proposal=Guid.NewGuid();
                bool settle=Diverged && proposal!=Guid.Empty && remoteKnown;
                if(settle && publicConflict){
                    if(!four.SettlementOnline(peerSeat) || (binding.Host && !approvalReady))return false;
                    return CommitPublic();
                }
                if(!settle && (!needProof || (Diverged && !publicConflict)))return false;
                if(!settle && head!=""){
                    // A temporarily locked head may be readable on the next attempt.
                    string file;
                    try{
                        if(ReadHead(out file)==head && File.Exists(file) && stagedTicket==Guid.Empty){
                            ClearParkMarker370();needProof=false;return false;
                        }
                    }catch(InvalidDataException){}
                }
                return settle?CommitBranch370():PersistRepair(false);
            }
            private bool CommitPublic(){
                // Restore all staged fields if creation of the native checkpoint or journal fails.
                byte[] prior;bool had=replica.FourBooks.TryGetValue(peerSeat,out prior);
                var oldId=baselineId;var oldHead=head;var oldSky=sky;var oldMining=mining;var oldSaved=savedMining;
                var oldLocal=replica.Mining;var pending=replica.PendingMine;var ore=replica.OfflineOre;
                var windows=replica.MineWindows;var debt=replica.MineDebt;
                try{return PersistRepair(true);}
                catch{
                    baselineId=oldId;head=oldHead;sky=oldSky;mining=oldMining;savedMining=oldSaved;
                    replica.Mining=oldLocal;replica.PendingMine=pending;replica.OfflineOre=ore;
                    replica.MineWindows=windows;replica.MineDebt=debt;
                    if(had)replica.FourBooks[peerSeat]=prior;else replica.FourBooks.Remove(peerSeat);
                    if(binding.Host){approvalReady=false;challengeId=Guid.NewGuid();}
                    throw;
                }
            }
            private bool PersistRepair(bool settle){
                if(settle){
                    if(!publicConflict){
                        // The new generation uses this cutoff only to suppress old retries.
                        // It must never materialize the old branch or report it as delivered.
                        durable.Received=remoteSent;durable.Receipt=remoteSentId;durable.ReceiptHash=null;
                        replica.FourClosed[peerSeat]=durable.Id.ToString();
                        laneOffer=laneReply=null;
                    }
                    if(publicLane && publicConflict){
                        ClearPublic();sky=new Ledger();savedMining=null;InitPublic();
                        if(!binding.Host){replica.PendingMine=null;replica.OfflineOre=null;replica.MineWindows=new List<long>();replica.MineDebt=new Dictionary<int,float>();}
                    }
                    baselineId=proposal;
                    writing=durable;
                    try{StageBook();}finally{writing=null;}
                    if(publicConflict && binding.Host)FourSession.Atomic(SettlementPath,proposal.ToString(),approvalScope,head??"",LaneStamp());
                }
                var ticket=stagedTicket==Guid.Empty?Guid.NewGuid():stagedTicket;
                var path=SaveTransfer("Four-P"+(peerSeat+1),ticket);
                var sha=NativeMod.Digest(path);
                head=LaneStamp();
                if(head!=""){
                    four.CaptureTransfer(path,sha,peerSeat,ticket,"核对");
                    FourSession.Atomic(journal,head,path,ticket.ToString(),sha);
                }
                else if(File.Exists(journal))File.Delete(journal);
                ClearParkMarker370();
                needProof=false;
                if(stagedTicket!=Guid.Empty){
                    string intent=journal+"."+stagedTicket.ToString("N")+".pending";
                    try{File.Delete(intent+".ready");File.Delete(intent);stagedTicket=Guid.Empty;}
                    catch(IOException e){Debug.LogWarning("[Galaxy Persistence] retained marker "+e.Message);}
                }
                if(settle){
                    awaitEcho=replica.FourSeat<peerSeat;
                    if(!awaitEcho)proposal=Guid.Empty;
                    Diverged=false;cargoFork108=false;if(!publicConflict)delivered=true;freightReady=false;
                    if(publicConflict){
                        Debug.Log("[Galaxy Settlement] saved P"+(peerSeat+1)+" "+baselineId+" awaitEcho="+awaitEcho);
                        replyId=challengeId=Guid.Empty;approvalReady=false;
                        TransferInfo(awaitEcho?"公共结算已处理，等待好友同步存档":"公共结算已按房主确认更新，正在刷新星图");
                    }else FinishBranch370();
                    if(!awaitEcho)publicConflict=false;
                }else TransferInfo("已按本地存档补建交割凭据");
                return true;
            }
            internal string CheckStage {
                get{
                    if(Rebuilding372)return RebuildStatus372;
                    if(Parked370 || pendingPersist)return WriteStatus140;
                    if(WaitOrbitPeer118)return "等待对方确认在轨交割支持，请双方使用 0.3.118 或更高版本";
                    if(LedgerHeld)return LedgerWarning370;
                    if(peerLedgerHeld370)return "对方正在核对交割记录，其他连接继续";
                    if(!string.IsNullOrEmpty(fault))return fault;
                    if(broken)return "交割核对失败，请检查本席存档";
                    if(publicConflict && awaitEcho)return "公共结算已处理，等待好友同步存档";
                    if(publicConflict && proposal!=Guid.Empty)return "等待好友在线确认，期间可继续经营";
                    if(Diverged && publicConflict)return "公共资源待核对，交割单独检查";
                    if(needProof)return "正在补建本地交割凭据";
                    if(!freightReady)return "核对交割记录";
                    if(mineInbox!=null || mineWrite!=null || (mining!=null && mining.State==Requested))return "核对公共资源结算";
                    if(skyInbox!=null || skyWrite!=null)return "核对公共事件";
                    if(writing!=null || waiting!=null || pendingReply!=null)return "核对交割存档与回执";
                    if(!TradeReady)return "等待连接确认";
                    return null;
                }
            }
            // Non-cargo controls require a live, authenticated peer and current ownership.
            // Their validity does not depend on the last cargo receipt.
            internal bool ControlReady108 {get{return fourLane && four!=null && four.Paired(peerSeat) &&
                !ClosingRoom && !ChangingOwner && !Unsafe370 && !four.LocalUnsafe370 &&
                !four.Frozen && !broken && Time.realtimeSinceStartup-lastContact<15f;}}
            internal bool TradeReady {get{
                return !Rebuilding372 && !Parked370 && !Unsafe370 && !LedgerHeld && !peerLedgerHeld370 && !CargoBlocked108 && !needProof && fourLane && four!=null && four.Paired(peerSeat) && freightReady && !broken && fault==null &&
                    Time.realtimeSinceStartup-lastContact<45f && !ClosingRoom;
            }}
            private static void PutBytes(BinaryWriter w,byte[] data){
                w.Write(data==null?0:data.Length);
                if(data!=null)w.Write(data);
            }
            private static byte[] GetBytes(BinaryReader r,int max,bool optionalKnowledge=false){
                int count=r.ReadInt32();
                if(optionalKnowledge && count>max && count<=r.BaseStream.Length-r.BaseStream.Position){
                    r.BaseStream.Position+=count;
                    Debug.LogWarning("[Galaxy Knowledge] skipped oversized optional frame");return null;
                }
                if(count<0 || count>max || count>r.BaseStream.Length-r.BaseStream.Position)throw new InvalidDataException("交割数据长度无效");
                return count==0?null:r.ReadBytes(count);
            }
            private byte[] PublicTail(byte[] book){
                bool pending=replica.PendingMine!=null || replica.OfflineOre!=null ||
                    (replica.MineWindows!=null && replica.MineWindows.Count>0) ||
                    (replica.MineDebt!=null && replica.MineDebt.Count>0);
                if(book==null){
                    if(pending || replica.Mining!=null)return new byte[0];
                    using(var s=new MemoryStream())using(var w=new BinaryWriter(s)){
                        PutBytes(w,null);PutBytes(w,new Ledger().Encode(true));return s.ToArray();
                    }
                }
                using(var r=new BinaryReader(new MemoryStream(book,false))){
                    r.BaseStream.Position=36;
                    for(int i=0;i<3;i++){
                        int n=r.ReadInt32();
                        if(n<0 || n>r.BaseStream.Length-r.BaseStream.Position)throw new InvalidDataException("交割记录不完整");
                        r.BaseStream.Position+=n;
                    }
                    // The optional settlement generation at the end belongs to the
                    // local receipt. Compare only the two public payloads and
                    // never substitute a different mining ledger or event stream.
                    long start=r.BaseStream.Position;
                    if(start==r.BaseStream.Length)return new byte[0];
                    GetBytes(r,PairProtocol.MiningLimit);GetBytes(r,PairProtocol.SkyLimit);
                    long end=r.BaseStream.Position;
                    if(end!=r.BaseStream.Length && end+16!=r.BaseStream.Length)
                        throw new InvalidDataException("交割记录不完整");
                    // A different settlement generation might have consumed
                    // offline claims stored outside this receipt.
                    if(pending)end=r.BaseStream.Length;
                    r.BaseStream.Position=start;
                    return r.ReadBytes((int)(end-start));
                }
            }
            private Guid stagedTicket;
            private bool PendingBookMatches(int other){
                byte[] book;
                if(!replica.FourBooks.TryGetValue(other,out book) || book==null)return false;
                bool parked=replica.ParkedBooks370!=null && replica.ParkedBooks370.Length==Math.Max(4,replica.FourHomes.Length) &&
                    !string.IsNullOrEmpty(replica.ParkedBooks370[other]) && replica.ParkedBooks370[other]==Stamp(book);
                try{
                    var dir=Path.GetDirectoryName(journal);
                    if(!Directory.Exists(dir))return parked;
                    foreach(string file in Directory.EnumerateFiles(dir,Path.GetFileName(journal)+".*.pending")){
                        try{
                            if(!PlainPath(file))continue;
                            using(var r=new BinaryReader(File.OpenRead(file))){
                                var id=new Guid(r.ReadBytes(16));r.ReadBoolean();
                                if(id==Guid.Empty || file!=journal+"."+id.ToString("N")+".pending" ||
                                    r.ReadInt32()!=book.Length || !r.ReadBytes(book.Length).SequenceEqual(book))continue;
                                stagedTicket=id;
                                Debug.Log("[Galaxy Persistence] resume staged ledger "+id);
                            TransferInfo(LocaleGT.T("已找到未完成交割，正在核对并续传"));
                                return true;
                            }
                        }catch(Exception e){Debug.LogWarning("[Galaxy Persistence] skipped intent "+e.Message);}
                    }
                }catch(Exception e){Debug.LogWarning("[Galaxy Persistence] scan "+e.Message);}
                return parked;
            }
            private void ClearParkMarker370(){
                if(replica.ParkedBooks370!=null && replica.ParkedBooks370.Length==Math.Max(4,replica.FourHomes.Length))
                    replica.ParkedBooks370[peerSeat]=null;
            }
            private void BindLane(int other,FourSession session){
                peerSeat=other;
                binding.Binding=Guid.Parse(replica.FourId);
                binding.NativePeer=StartAnchor(replica.FourHomes,other);
                binding.Peer=FourColony(binding.Binding,other);
                journal=Path.Combine(FreightRoot,"Four",binding.Local.ToString("N")+"-"+other+".head");
                ReadRebuildIntent372(session);
                byte[] original;bool present=replica.FourBooks.TryGetValue(other,out original);
                byte[] previousMining=replica.Mining;
                try{LoadLane370(other,session);}
                catch(Exception e){
                    if(!ViewFault(e))throw;
                    if(present)replica.FourBooks[other]=original;else replica.FourBooks.Remove(other);
                    replica.Mining=previousMining;
                    IsolateLedger370(e);
                }
            }
            private void LoadLane370(int other,FourSession session){
                byte[] bytes;
                string previousFile=null;
                string expected;
                try{expected=ReadHead(out previousFile);}
                catch(Exception e){
                    if(!(e is InvalidDataException || e is IOException || e is UnauthorizedAccessException))throw;
                    Debug.LogWarning("[Galaxy Settlement] local proof unavailable P"+(other+1)+" "+e.Message);
                    expected="";needProof=true;Show("本地凭据无法读取，按所选存档重新核对");
                }
                // Never replace a freshly loaded, interrupted book with an older receipt.
                bool interrupted=PendingBookMatches(other);
                if(!Rebuilding372 && !interrupted && expected!="" && expected!=LaneStamp()){
                    var book=session.ConfirmedBook(other,expected);
                    byte[] old;
                    replica.FourBooks.TryGetValue(other,out old);
                    if(book!=null && CanRestoreBook370(old) && (!publicLane || PublicTail(old).SequenceEqual(PublicTail(book)))){
                        replica.FourBooks[other]=book;
                        Debug.Log("[Galaxy ledger] restored confirmed receipts only peer="+other);
                        TransferInfo("已沿用本席已确认交割记录，保留所选存档中的人员和物资");
                    }
                }
                if(replica.FourBooks.TryGetValue(other,out bytes)){
                    using(var r=new BinaryReader(new MemoryStream(bytes,false))){
                        if(r.ReadInt32()!=0x32425447 || new Guid(r.ReadBytes(16))!=binding.Local ||
                           new Guid(r.ReadBytes(16))!=binding.Peer)throw new InvalidDataException("交割双方身份不符");
                        durable=Ledger.Read(GetBytes(r,CabinLimit+256));
                        laneOffer=GetBytes(r,PairProtocol.KnowledgeLimit,true);laneReply=GetBytes(r,PairProtocol.KnowledgeLimit,true);
                        ReadSavedPublic(r);
                        if(r.BaseStream.Length-r.BaseStream.Position==16)baselineId=new Guid(r.ReadBytes(16));
                        if(r.BaseStream.Position!=bytes.Length)throw new InvalidDataException("未知交割存档格式");
                    }
                }else durable=new Ledger();
                InitPublic();savedOffer=laneOffer;savedReply=laneReply;
                savedOffer=LocalKnowledge(savedOffer,durable.Id);
                savedReply=LocalKnowledge(savedReply,durable.Receipt);
                delivered=StoppedBranch370;
                if(durable.Sent>0 && replica.FourClosed[other]!=durable.Id.ToString()){
                    if(LooseGoods(durable.Cargo)){
                        var route=ReadRoute(durable.Cargo,false);
                        if(IsPipe(durable.Cargo))CheckWarpRoute(route,false);
                    }else CheckParcel(durable.Cargo,false);
                }
                head=LaneStamp();
                if(interrupted || expected!=head || (head!="" && !File.Exists(previousFile))){
                    needProof=true;
                    Debug.LogWarning("[Galaxy Settlement] P"+(other+1)+" proof repair pending="+interrupted+" missing="+!File.Exists(previousFile)+" mismatch="+(expected!=head));
                    Show("交割凭据缺失或回档，按本地进度核对");
                }
                validatedLedger370=true;
                ResumeSaved372();
                ResumeDepartures();
            }
            private void StageBook(){
                using(var s=new MemoryStream())using(var w=new BinaryWriter(s)){
                    w.Write(0x32425447);w.Write(binding.Local.ToByteArray());w.Write(binding.Peer.ToByteArray());
                    PutBytes(w,writing.Encode(true));PutBytes(w,laneOffer);PutBytes(w,laneReply);
                    StagePublic(w);if(baselineId!=Guid.Empty)w.Write(baselineId.ToByteArray());replica.FourBooks[peerSeat]=s.ToArray();
                }
            }
            private string LaneStamp(){
                byte[] bytes;
                return replica.FourBooks.TryGetValue(peerSeat,out bytes) && bytes!=null?Stamp(bytes):"";
            }
            private void CheckParcel(byte[] content,bool inbound){
                if(IsDock(content) || IsBoard(content))throw new InvalidDataException("多人档不接受该交割类型");
                CheckManifest(content,inbound);
            }
            internal void ClearLane(){
                skipImpact112=impactPeer112=false;nextImpact112=0;
                ForgetRules();
                replicaPeer115=false;SplitPlants=false;nextPlants=0;peerWarpSites=false;nextWarpSiteRecord=0;
                peerOrbit118=false;retry379=0;orbit379.Clear();
                if(rejectedFrame!=null && !broken && writing==null){
                    rejectedFrame=null;decisionId=null;if(fault==pausedError)pausedError=fault=null;
                }
                if(writing==null && reviewId!=Guid.Empty){ClearGoodsReview();if(fault==pausedError)pausedError=fault=null;}
                cargoFork108=remoteKnown=awaitEcho=false;proposal=Guid.Empty;Diverged=publicConflict=deferredPublic=false;
                ResetSettlementLink();

                dreamUntil109=0;fleetKnown109=false;ResetPortraits();peerPorts=0;peerWorld=-1;portsByWorld.Clear();requestedBins.Clear();Buffered375=advertised375=false;ClearPublic();CloseRadio();freightReady=false;lastContact=padSample=-100;remotePadStates.Clear();
                padProbe=padEcho=receivedEcho=requestedReply=Guid.Empty;
                emitted138=Guid.Empty;
                laneBuffer=null;laneOffset=0;laneSending=Guid.Empty;
                if(writing==null){
                    waiting=null;waitingOffer=null;laneCabin=null;pendingReply=null;
                    delivered=StoppedBranch370;
                }
                ClearLink370();
                ResetRebuildLink372();
            }
            private const int PartSize=17*1024;
            private int laneOffset;
            private Guid laneSending;
            private MemoryStream laneBuffer;
            private byte[] laneTicket137;
            private bool[] parts137;
            private int missing137;
            private float nextRetry128;
            private void RestartCabin128(Guid id,int offset){
                laneBuffer=null;laneIncoming=Guid.Empty;
                if(Time.realtimeSinceStartup<nextRetry128)return;
                nextRetry128=Time.realtimeSinceStartup+30;
                Debug.LogWarning("[Galaxy 128] retrying cabin P"+(peerSeat+1)+" "+id+" offset="+offset);
                TransferInfo(LocaleGT.T("火箭分片不完整，正在自动重收")+" · "+id.ToString("N").Substring(0,8));
            }
            private Guid laneIncoming;
            // Only the durable pair ledger is visible on the wire. While a
            // vehicle is being assembled, a repeated ticket is harmless.
            internal bool FreightPriority {get{return waiting!=null || writing!=null || pendingReply!=null || !delivered && durable!=null && durable.Cargo!=null;}}
            internal bool BlocksUnrelated121 {get{return Unsafe370 || broken || staged!=null ||
                (writing!=null && !(Parked370 && pendingPersist && !string.IsNullOrEmpty(parkStamp370) && LaneStamp()==parkStamp370 &&
                 replica.ParkedBooks370!=null && peerSeat<replica.ParkedBooks370.Length && replica.ParkedBooks370[peerSeat]==parkStamp370));}}
            internal bool InWrite {get{return broken || writing!=null || staged!=null;}}
            private float warnRadioAt;
            private bool sendHeld;
            private void ReviewFrame(Exception ex){
                if(!ViewFault(ex))throw ex;
                // An outer length was already verified. Drop only this frame, never an item or receipt.
                if(fault==null && !broken && !LedgerHeld)PauseInvalidTransfer(ex);
            }
            internal byte[] SendLane(){
                var chat=four.DirectChat(peerSeat,sendHeld || LedgerHeld || Rebuilding372);if(chat!=null)return chat;
                if(sendHeld && PausedReason!=null && !Rebuilding372)return new byte[]{0};
                sendHeld=false;
                try{
                    var bytes=EncodeLane();
                    if(bytes.Length>FourSession.LaneLimit)throw new InvalidDataException("交割分片超限");
                    four.CommitChat(peerSeat);
                    return bytes;
                }catch(Exception ex){
                    ReviewFrame(ex);sendHeld=true;laneOffset=0;
                    return new byte[]{0};
                }
            }
            private byte[] EncodeLane(){
                PairPacket packet=null;
                if((!Diverged || !CargoBlocked108) && !LedgerHeld && !Rebuilding372 && !WaitOrbitPeer118){
                    packet=new PairPacket{Freight=SendFreight()};
                    SendKnowledge(packet);SendPads(packet);
                }
                using(var s=new MemoryStream())using(var w=new BinaryWriter(s)){
                    w.Write(LocalWorld);w.Write(RemoteWorld);WriteWarnings(w);WriteCatalogue(w);
                    four.AddGroup(w,peerSeat);WritePorts(w);
                    PutBytes(w,SendRadio());
                    if(packet==null)return four.AttachChanges(peerSeat,AddPortraits(s.ToArray()));
                    PutBytes(w,packet.Freight);PutBytes(w,packet.Offer);PutBytes(w,packet.Reply);
                    w.Write(packet.PadProbe.ToByteArray());w.Write(packet.PadEcho.ToByteArray());w.Write(packet.HeldPad);
                    if(packet.Pads.Length>512)throw new InvalidDataException("火箭平台列表过长");
                    w.Write(packet.Pads.Length);foreach(int pad in packet.Pads)w.Write(pad);
                    if(!delivered && IsCabin(durable.Cargo)){
                        if(laneSending!=durable.Id){laneOffset=0;laneSending=durable.Id;}
                        int count=Math.Min(PartSize,durable.Cargo.Length-laneOffset);
                        w.Write(durable.Cargo.Length);w.Write(laneOffset);
                        w.Write(durable.Cargo,laneOffset,count);
                        ObservePart138(count);
                        laneOffset=(laneOffset+count)%durable.Cargo.Length;
                    }else w.Write(0);
                    return four.AttachChanges(peerSeat,AddPortraits(s.ToArray()));
                }
            }
            internal void ReadLane(byte[] data){
                // A one-byte idle marker carries no ledger and cannot acknowledge anything.
                if(data!=null && data.Length==1 && data[0]==0)return;
                try{if(!four.ReadDirectChat(peerSeat,data))DecodeLane(data);}
                catch(Exception ex){
                    laneBuffer=null;laneIncoming=Guid.Empty;
                    bool fresh=fault==null && !broken && !LedgerHeld;
                    ReviewFrame(ex);
                    if(fresh && data!=null && data.Length>0 && data.Length<=FourSession.LaneLimit){
                        rejectedFrame=(byte[])data.Clone();
                        bool drop;
                        if(frameRules.TryGetValue(Stamp(data),out drop) && four.SafeSwitch)ResolveFrame(decisionId,drop,false);
                    }
                }
            }
            private void DecodeLane(byte[] data){
                using(var r=new BinaryReader(new MemoryStream(data,false))){
                    try{
                        if(!four.ReceiveChanges(peerSeat,r))return;
                        ReadPortraits(r);
                        if(r.BaseStream.Length-r.BaseStream.Position<8)throw new EndOfStreamException();
                    }catch(Exception ex){
                        // Preview damage does not invalidate previously verified transport frames.
                        ViewWarning("lane preview P"+(peerSeat+1),ex);
                        return;
                    }
                    if(r.ReadInt32()!=RemoteWorld || r.ReadInt32()!=LocalWorld)throw new InvalidDataException("交割路由不匹配");
                    bool consistent=ReadWarnings(r);ReadCatalogue(r);four.ReadGroup(r,peerSeat);ReadPorts(r);
                    // Authenticated, correctly routed control mail can arrive long before a large preview.
                    // The ledger, durable receipt and peer readiness checks remain independent.
                    four.ConfirmRoute117(peerSeat);
                    var radio=GetBytes(r,4096);
                    try{ReceiveRadio(radio);}
                    catch(Exception ex){
                        if(!ViewFault(ex))throw;
                        if(Time.realtimeSinceStartup>=warnRadioAt){
                            warnRadioAt=Time.realtimeSinceStartup+30;
                            Debug.LogWarning("[Galaxy Radio] P"+(peerSeat+1)+" "+ex);
                            Show(Player(peerSeat)+" · "+LocaleGT.T("自动化信号异常，等待下次更新"));
                        }
                    }
                    if(!consistent || CargoBlocked108 || Parked370 || Unsafe370){lastContact=Time.realtimeSinceStartup;return;}
                    // Older peers omit the entire cargo body while public settlement is pending.
                    if(PublicHold108 && r.BaseStream.Position==r.BaseStream.Length){
                        freightReady=false;lastContact=Time.realtimeSinceStartup;return;
                    }
                    var p=new PairPacket{Freight=GetBytes(r,PairProtocol.FreightLimit),Offer=GetBytes(r,PairProtocol.KnowledgeLimit,true),
                        Reply=GetBytes(r,PairProtocol.KnowledgeLimit,true),PadProbe=new Guid(r.ReadBytes(16)),
                        PadEcho=new Guid(r.ReadBytes(16)),HeldPad=r.ReadInt32()};
                    if(p.Freight==null)throw new InvalidDataException("缺少交割编号");
                    int pads=r.ReadInt32();
                    if(pads<0 || pads>512)throw new InvalidDataException("平台列表无效");
                    p.Pads=new int[pads];
                    for(int k=0;k<pads;k++){
                        int v=p.Pads[k]=r.ReadInt32();
                        if(!Grid.IsValidCell(v>>2) || (!PeerDestination(Grid.WorldIdx[v>>2]) && !four.Disputed(Grid.WorldIdx[v>>2])))
                            throw new InvalidDataException("平台不属于发布者");
                    }
                    var other=Ledger.Read(p.Freight);
                    bool acknowledged=other.Received==durable.Sent && other.Receipt==durable.Id;
                    confirmedOutgoing370=acknowledged?durable.Id:Guid.Empty;
                    bool previous=!delivered && other.Received==durable.Sent-1 && other.Receipt==durable.Previous;
                    bool same=other.Sent==durable.Received && other.Id==durable.Receipt;
                    bool next=other.Sent==durable.Received+1 && other.Previous==durable.Receipt && other.Cargo.Length!=0;
                    if((!acknowledged && !previous) || (!same && !next)){
                        FlagDifference();return;
                    }
                    if(other.Sent>durable.Received && other.Cargo.Length>0 && !IsTicket(other.Cargo) && !LooseGoods(other.Cargo))CheckParcel(other.Cargo,true);
                    int size=r.ReadInt32();
                    if(IsTicket(other.Cargo)){
                        int offset=r.ReadInt32();
                        if(size<32 || size>CabinLimit-16 || offset<0 || offset>=size || offset%PartSize!=0 ||
                           data.Length-r.BaseStream.Position!=Math.Min(PartSize,size-offset))throw new InvalidDataException("太空舱分片无效");
                        if(other.Sent==durable.Received && durable.ReceiptHash!=null && !HashPlanet(other.Cargo).SequenceEqual(durable.ReceiptHash))
                            {FlagDifference();return;}
                        if(other.Sent>durable.Received && laneCabin==null){
                            // The transport repeats a rotation. A relay swap may deliver
                            // fragments out of order or repeat the first part before the last.
                            if(laneBuffer==null || laneIncoming!=other.Id || laneBuffer.Capacity!=size ||
                               !other.Cargo.SequenceEqual(laneTicket137)){
                                laneBuffer=new MemoryStream(size);laneBuffer.SetLength(size);laneIncoming=other.Id;
                                laneTicket137=other.Cargo;
                                missing137=(size+PartSize-1)/PartSize;
                                parts137=new bool[missing137];
                                Debug.Log("[Galaxy Cabin] receiving P"+(peerSeat+1)+" "+other.Id+" parts="+missing137);
                            }
                            int index=offset/PartSize;
                            if(!parts137[index]){
                                int count=Math.Min(PartSize,size-offset);
                                laneBuffer.Position=offset;
                                laneBuffer.Write(data,data.Length-count,count);
                                parts137[index]=true;missing137--;
                                if(index==0)partial138=PartialRocket138?laneIncoming:Guid.Empty;
                            }
                            if(missing137==0){
                                var cabin=laneBuffer.ToArray();
                                if(!Ticket(cabin).SequenceEqual(other.Cargo)){RestartCabin128(other.Id,offset);return;}
                                CheckParcel(cabin,true);
                                laneCabin=other.Id.ToByteArray().Concat(cabin).ToArray();laneBuffer=null;
                            }
                        }
                    }else if(size!=0 || r.BaseStream.Position!=data.Length)throw new InvalidDataException("交割尾部异常");
                    if(p.Reply!=null && durable.Previous!=Guid.Empty && p.Reply.Take(16).SequenceEqual(durable.Previous.ToByteArray()))
                        p.Reply=null;
                    ReceiveFreight(p);ReceivePads(p);
                    // Public reconciliation may have brought the old ledgers back into
                    // agreement. An old archive decision cannot authorize a later fork.
                    if(archived370 && !Diverged && !awaitEcho)ClearArchiveChoice370();
                    lastContact=Time.realtimeSinceStartup;
                }
            }
        }
    }
}
