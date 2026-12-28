using System;
using System.IO;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace GalaxyCoop.Native {
 public sealed partial class NativeMod {
    // Presentation only. No instantiated minion prefab, simulation, events or save root.
    // Resolve animation hashes within the local duplicant batch, never load network assets.
    private sealed class Portrait {
        private static readonly System.Reflection.FieldInfo Clip=AccessTools.Field(typeof(KAnimControllerBase),"curAnim");
        private static readonly System.Reflection.FieldInfo Stopped=AccessTools.Field(typeof(KAnimControllerBase),"stopped");
        private static readonly System.Reflection.FieldInfo Groups=AccessTools.Field(typeof(KAnimBatchManager),"batchGroupData");
        internal static readonly System.Reflection.FieldInfo Hidden=AccessTools.Field(typeof(KAnimControllerBase),"hiddenSymbolsSet");
        internal GameObject View;
        internal KBatchedAnimController Anim;
        internal SymbolOverrideController Wardrobe;
        internal int File,Action,Style;
        internal float Seen,Duration,FromTime,ToTime;
        internal Vector3 Start,End;
        internal bool Loop;
        internal void Remove(){if(View!=null){View.SetActive(false);UnityEngine.Object.Destroy(View);}View=null;}

        internal void Create(bool bio,Vector3 pos){
            var prefab=Assets.GetPrefab(bio?BionicMinionConfig.ID:MinionConfig.ID);
            var src=prefab.GetComponent<KBatchedAnimController>();
            View=new GameObject("Galaxy Crew View");
            View.SetActive(false);
            View.transform.position=pos;
            Anim=View.AddComponent<KBatchedAnimController>();
            Anim.AnimFiles=src.AnimFiles;Anim.initialAnim=null;
            Anim.animScale=src.animScale;Anim.animWidth=src.animWidth;Anim.animHeight=src.animHeight;
            Anim.materialType=src.materialType;Anim.isMovable=true;
            Anim.sceneLayer=Grid.SceneLayer.Move;Anim.fgLayer=src.fgLayer;
            Anim.randomiseLoopedOffset=false;
            Wardrobe=SymbolOverrideControllerUtil.AddToPrefab(View);
            View.SetActive(true);
            Anim.PlayMode=KAnim.PlayMode.Paused;
            Stopped.SetValue(Anim,false);
        }

        internal void Dress(BinaryReader r,int version){
            var groups=(Dictionary<HashedString,KBatchGroupData>)Groups.GetValue(KAnimBatchManager.Instance());
            Wardrobe.RemoveAllSymbolOverrides(int.MinValue);
            int n=r.ReadUInt16();
            for(int j=0;j<n;j++){
                var target=new HashedString(r.ReadInt32());
                var tag=new HashedString(r.ReadInt32());
                int file=r.ReadInt32();var key=new KAnimHashedString(r.ReadInt32());
                const int priority=0;
                KBatchGroupData group;
                if(!groups.TryGetValue(tag,out group))continue;
                var symbol=group.GetSymbol(key);
                if(symbol==null || symbol.build.fileHash.HashValue!=file){
                    symbol=null;
                    foreach(var build in group.builds)if(build.fileHash.HashValue==file){symbol=build.GetSymbol(key);break;}
                }
                if(symbol!=null && symbol.build.textureCount>0)Wardrobe.AddSymbolOverride(target,symbol,priority);
            }
            var hide=(HashSet<KAnimHashedString>)Hidden.GetValue(Anim);
            hide.Clear();
            int hidden=r.ReadUInt16();
            for(int j=0;j<hidden;j++)hide.Add(new KAnimHashedString(r.ReadInt32()));
            Anim.UpdateAllHiddenSymbols();
            Anim.SetDirty();Style=version;
        }

        internal bool Pose(int file,int action,int index,float time,byte flags,Vector3 pos,float angle,float now){
            bool same=File==file && Action==action && Anim.CurrentAnim!=null;
            if(!same){
                var batch=KAnimBatchManager.Instance().GetBatchGroupData(Anim.batchGroupID);
                var clip=index>=0 && index<batch.anims.Count?batch.anims[index]:null;
                if(clip==null || clip.hash.HashValue!=action || clip.animFile.hashName.HashValue!=file){
                    clip=null;
                    foreach(var a in batch.anims)if(a.hash.HashValue==action && a.animFile.hashName.HashValue==file){clip=a;break;}
                }
                if(clip==null || clip.numFrames<=0 || clip.totalTime<=0)return false;
                // Play() also starts gameplay animation events. Only feed time to the renderer.
                Clip.SetValue(Anim,clip);Anim.SetDirty();File=file;Action=action;
            }
            float period=Anim.CurrentAnim.totalTime;
            Loop=(flags&2)!=0;
            if(Anim.FlipX!=((flags&1)!=0))Anim.FlipX=(flags&1)!=0;
            if(Anim.FlipY!=((flags&4)!=0))Anim.FlipY=(flags&4)!=0;
            if(Anim.Rotation!=angle)Anim.Rotation=angle;
            Start=View.transform.position;End=pos;
            Duration=Seen>0 && now-Seen<.55f && (Start-End).sqrMagnitude<25f?Mathf.Clamp(now-Seen,.025f,.16f):0;
            FromTime=same && Duration>0?Anim.GetElapsedTime():time;
            ToTime=Loop?time%period:Mathf.Clamp(time,0,period);
            if(Loop){FromTime%=period;if(FromTime>ToTime+.001f)ToTime+=period;}
            if(Mathf.Abs(ToTime-FromTime)>.9f || (flags&16)!=0)FromTime=ToTime;
            if((flags&16)!=0)Duration=0;
            Seen=now;return true;
        }
        internal void Draw(float now){
            if(Anim==null || Anim.CurrentAnim==null)return;
            var u=Duration>0?Mathf.Clamp01((now-Seen)/Duration):1f;
            var p=Vector3.Lerp(Start,End,u);
            float time=Mathf.Lerp(FromTime,ToTime,u);
            if(Loop)time%=Anim.CurrentAnim.totalTime;
            if(View.transform.position!=p)View.transform.position=p;
            else if(Anim.GetElapsedTime()==time && Anim.GetCurrentFrameIndex()==Anim.GetFrameIdx(time,true))return;
            Anim.SetElapsedTime(time);Anim.UpdateAnim(0);
        }
    }

    private sealed partial class FourSession {
        internal bool ShowCrew=true;
        internal int Observed(int seat){
            if(!ShowCrew || instance==Guid.Empty || Frozen || damaged || change!=null || !Online(seat))return -1;
            var cm=ClusterManager.Instance;
            var world=cm.GetWorld(cm.activeWorldId);
            return world!=null && !world.IsModuleInterior && world.IsDiscovered && Views.Rule(world.id).Hz>0 && SeatOf(Mark,world.id)==seat &&
                ReadOnlyWorld(world.id)?world.id:-1;
        }
        internal bool CanPublishCrew(int world){
            if(world<0 || instance==Guid.Empty || Frozen || damaged || change!=null || SeatOf(Mark,world)!=me)return false;
            var w=ClusterManager.Instance.GetWorld(world);
            return w!=null && !w.IsModuleInterior && w.IsDiscovered;
        }
        private float PortraitDelay(int i,float normal){
            if(lanes[i]!=null){
                int id=Observed(i),hz=Math.Max(id<0?0:EffectiveHz(i,id),lanes[i].Watching?lanes[i].RequestedHz:0);
                if(hz>0)return Math.Min(normal,Math.Max(.015f,.88f/hz-.057f));
                if(StreamWorld(i)>=0 || links[i].Watch>=0)return Math.Min(normal,.060f);
            }
            return normal;
        }
        private void DrawPortraits(){
            foreach(var lane in lanes)if(lane!=null)lane.DrawCrew();
        }
        private void ClearPortraits(){
            foreach(var lane in lanes)if(lane!=null)lane.ResetPortraits();
        }
    }

    private sealed partial class PairRoom {
        private sealed class Look {
            private readonly Dictionary<int,SymbolOverrideController.SymbolEntry> top=
                new Dictionary<int,SymbolOverrideController.SymbolEntry>();
            internal int SymbolVersion,VisibilityVersion,Revision;
            internal float Sent,Sampled;
            internal byte[] Bytes;
            internal void Sample(KBatchedAnimController a,SymbolOverrideController wardrobe){
                int version=wardrobe==null?0:wardrobe.version;
                int visibility=a.symbolInstanceGpuData==null?0:a.symbolInstanceGpuData.version;
                if(Bytes!=null && version==SymbolVersion && visibility==VisibilityVersion)return;
                using(var s=new MemoryStream())using(var w=new BinaryWriter(s)){
                    var entries=wardrobe==null?new SymbolOverrideController.SymbolEntry[0]:wardrobe.GetSymbolOverrides;
                    // Same winner as vanilla ApplyOverrides. Never transmit obscured layers.
                    top.Clear();
                    foreach(var entry in entries){
                        SymbolOverrideController.SymbolEntry old;
                        int target=entry.targetSymbol.HashValue;
                        if(entry.sourceSymbol!=null && (!top.TryGetValue(target,out old) || entry.priority>old.priority))
                            top[target]=entry;
                    }
                    w.Write((ushort)top.Count);
                    foreach(var e in top.Values){
                        var b=e.sourceSymbol.build;
                        w.Write(e.targetSymbol.HashValue);w.Write(b.batchTag.HashValue);
                        w.Write(b.fileHash.HashValue);w.Write(e.sourceSymbol.hash.HashValue);
                    }
                    var hidden=(HashSet<KAnimHashedString>)Portrait.Hidden.GetValue(a);
                    w.Write((ushort)hidden.Count);
                    foreach(var key in hidden)w.Write(key.HashValue);
                    var data=s.ToArray();
                    if(Bytes==null || !System.Linq.Enumerable.SequenceEqual(Bytes,data)){
                        Bytes=data;Revision++;Sent=-100;
                    }
                }
                SymbolVersion=version;VisibilityVersion=visibility;
            }
        }
        private readonly Dictionary<int,Look> looks=new Dictionary<int,Look>();
        private readonly Dictionary<int,Portrait> actors=new Dictionary<int,Portrait>();
        private readonly List<int> retired=new List<int>();
        private int want=-1,shown=-1,cursor,viewToken,remoteToken;
        private float nextPoseAt=-100;
        internal bool Watching {get{return want>=0 && four.CanPublishCrew(want);}}
        internal int RequestedHz=8;
        internal long PortraitReceived,PortraitBytes,PortraitFrames,PortraitStamp,PortraitSamples;
        internal int PortraitMisses;
        private bool warnedPortrait;
        private void PortraitError(Exception e){
            if(!warnedPortrait)Debug.LogWarning("[Galaxy View] "+e.Message);
            warnedPortrait=true;
        }
        private void ClearViews(){
            foreach(var p in actors.Values)try{p.Remove();}catch(Exception ex){ViewWarning("portrait cleanup",ex);}
            actors.Clear();shown=-1;viewToken++;
        }
        internal void ResetPortraits(){
            ClearViews();looks.Clear();want=-1;cursor=0;
        }
        internal void DrawCrew(){
            if(actors.Count==0)return;
            try{
                if(four.Observed(peerSeat)!=shown){ClearViews();return;}
                float now=Time.realtimeSinceStartup;
                retired.Clear();
                foreach(var kv in actors){
                    if(now-kv.Value.Seen>2.5f){
                        retired.Add(kv.Key);
                        try{kv.Value.Remove();}catch(Exception ex){ViewWarning("portrait expiry",ex);}
                    }
                    else try{kv.Value.Draw(now);}catch(Exception failure){
                        PortraitError(failure);retired.Add(kv.Key);
                        try{kv.Value.Remove();}catch(Exception cleanup){PortraitError(cleanup);}
                    }
                }
                foreach(int key in retired)actors.Remove(key);
                if(retired.Count>0 && actors.Count==0)viewToken++;
            }catch(Exception e){PortraitError(e);ClearViews();}
        }

        // A length-delimited, disposable view is carried outside the durable freight body.
        // Never delay an acknowledgement or truncate a cabin fragment to fit a view.
        private byte[] AddPortraits(byte[] body){
            byte[] view=null;
            try{
                int requested=four.Observed(peerSeat);
                int room=Math.Min(8192,28*1024-4-body.Length);
                if(room>=24 && (requested>=0 || want>=0 || announced>=0)){
                    using(var s=new MemoryStream())using(var w=new BinaryWriter(s)){
                        w.Write(requested);w.Write(viewToken);w.Write((byte)(requested<0?0:four.EffectiveHz(SeatOf(four.Mark,requested),requested)));announced=requested;
                        float now=Time.realtimeSinceStartup;
                        if(Watching && now>=nextPoseAt && room>=150){
                            w.Write(want);w.Write(remoteToken);w.Write(System.DateTime.UtcNow.Ticks);
                            WritePoses(w,room,now);
                            // Keep the fractional remainder across polls. A slow frame must not
                            // turn every other poll into a missed sample or cause a burst.
                            float period=1f/RequestedHz;
                            nextPoseAt=nextPoseAt<=now-period?now+period:nextPoseAt+period;
                        }
                        view=s.ToArray();
                    }
                }
            }catch(Exception e){PortraitError(e);}
            int size=view==null?0:view.Length;
            if(size>0)PortraitBytes+=size;
            byte[] packet=new byte[body.Length+size+2];
            packet[0]=(byte)size;packet[1]=(byte)(size>>8);
            if(size!=0)Buffer.BlockCopy(view,0,packet,2,size);
            Buffer.BlockCopy(body,0,packet,2+size,body.Length);
            return packet;
        }
        private int announced=-1;
        private void WritePoses(BinaryWriter w,int room,float now){
            var people=Components.LiveMinionIdentities.GetWorldItems(want);
            int total=people.Count;
            // 39 bytes per live pose. Reserve space for the other actors, then rotate
            // wardrobe updates so a crowded planet keeps moving while outfits stream in.
            int i=0,deferred=-1;
            bool paused=SpeedControlScreen.Instance.IsPaused;
            int batch=Math.Min(total,Math.Max(1,(room-25)/56));
            for(;i<batch && w.BaseStream.Position+39<=room;i++){
                long start=w.BaseStream.Position;
                int identity=0;
                try{
                var person=people[(cursor+i)%total];
                if(person==null || person.GetMyWorldId()!=want)continue;
                var a=person.GetComponent<KBatchedAnimController>();
                if(a==null || !a.enabled || !a.gameObject.activeInHierarchy || a.CurrentAnim==null || a.CurrentAnim.numFrames<=0)continue;
                int id=person.GetComponent<KPrefabID>().InstanceID;
                identity=id;
                Look look;
                if(!looks.TryGetValue(id,out look))looks[id]=look=new Look();
                if(now-look.Sampled>2f)look.Sent=-100;
                look.Sampled=now;
                look.Sample(a,person.GetComponent<SymbolOverrideController>());
                var p=a.PositionIncludingOffset;
                var clip=a.CurrentAnim;
                bool loop=a.PlayMode==KAnim.PlayMode.Loop;
                float at=a.GetElapsedTime();
                if(clip.totalTime>0 && loop)at%=clip.totalTime;
                int visible=a.GetCurrentFrameIndex()-clip.firstFrameIdx;
                if(paused && a.IsVisible() && visible>=0 && visible<clip.numFrames && clip.frameRate>0)
                    at=visible/clip.frameRate;
                w.Write(id);w.Write(p.x);w.Write(p.y);w.Write(a.Rotation);
                w.Write(clip.animFile.hashName.HashValue);w.Write(clip.hash.HashValue);w.Write(clip.index);
                w.Write(Mathf.Max(0,at));
                w.Write((byte)((a.FlipX?1:0)|(loop?2:0)|(a.FlipY?4:0)|(person.model==BionicMinionConfig.MODEL?8:0)|
                    (paused?16:0)));
                w.Write(look.Revision);
                bool due=now-look.Sent>18;
                int remaining=(batch-1-i)*39;
                int n=due && w.BaseStream.Position+2+look.Bytes.Length+remaining<=room?look.Bytes.Length:0;
                w.Write((ushort)n);
                if(n>0){w.Write(look.Bytes);look.Sent=now;}
                else if(due && deferred<0 && i>0)deferred=i;
                }catch(Exception ex){
                    ViewWarning("portrait sample "+identity,ex);
                    looks.Remove(identity);
                    w.BaseStream.SetLength(start);w.BaseStream.Position=start;
                }
            }
            cursor=total==0?0:(cursor+(deferred>=0?deferred:i))%total;
            if(looks.Count>total+32)looks.Clear();
        }
        private void ReadPortraits(BinaryReader r){
            int n=r.ReadUInt16();
            if(n==0)return;
            if(n>8192 || n>r.BaseStream.Length-r.BaseStream.Position)throw new InvalidDataException("人物画面长度无效");
            var end=r.BaseStream.Position+n;
            try{
                PortraitReceived+=n;
                int world=r.ReadInt32(),token=r.ReadInt32();
                int rate=r.ReadByte();
                if(Array.IndexOf(ViewRule.Rates,rate)<0 || (world>=0 && rate==0))throw new InvalidDataException("动画频率错误");
                if(rate!=RequestedHz || world!=want || token!=remoteToken)nextPoseAt=-100;
                RequestedHz=rate;
                if(world!=want || token!=remoteToken){
                    looks.Clear();cursor=0;want=world;remoteToken=token;
                }
                if(r.BaseStream.Position>=end)return;
                int received=r.ReadInt32(),generation=r.ReadInt32();
                if(received<0 || generation!=viewToken || four.Observed(peerSeat)!=received)return;
                if(shown!=received){if(actors.Count!=0)ClearViews();shown=received;}
                PortraitStamp=r.ReadInt64();PortraitFrames++;
                float now=Time.realtimeSinceStartup;
                var bounds=ClusterManager.Instance.GetWorld(received);
                while(r.BaseStream.Position<end){
                    int id=r.ReadInt32();float x=r.ReadSingle(),y=r.ReadSingle(),angle=r.ReadSingle();
                    int f=r.ReadInt32(),action=r.ReadInt32(),index=r.ReadInt32();
                    float at=r.ReadSingle();byte flags=r.ReadByte();
                    int revision=r.ReadInt32(),size=r.ReadUInt16();
                    long next=r.BaseStream.Position+size;
                    if(next>end)throw new InvalidDataException("人物外观截断");
                    if(!(at>=0 && at<=86400)){at=0;Repair382("crew animation");}
                    if(!(Mathf.Abs(angle)<=36000)){angle=0;Repair382("crew rotation");}
                    if(!(x>=bounds.WorldOffset.x && x<bounds.WorldOffset.x+bounds.WorldSize.x &&
                        y>=bounds.WorldOffset.y && y<bounds.WorldOffset.y+bounds.WorldSize.y)){Repair382("crew position");r.BaseStream.Position=next;continue;}
                    Vector3 pos=new Vector3(x,y,Grid.GetLayerZ(Grid.SceneLayer.Move));
                    Portrait p=null;
                    try{
                    if(!actors.TryGetValue(id,out p)){
                        if(size==0 || (flags&32)!=0 || actors.Count>=PairProtocol.GroundCrew){r.BaseStream.Position=next;continue;}
                        actors[id]=p=new Portrait();p.Create((flags&8)!=0,pos);
                    }
                    // Ignore optional legacy profile payloads from protocol 68 peers.
                    if((flags&32)==0 && size!=0 && p.Style!=revision)p.Dress(r,revision);
                    if(r.BaseStream.Position>next)throw new InvalidDataException("人物外观长度无效");
                    r.BaseStream.Position=next;
                    if(!p.Pose(f,action,index,at,flags,pos,angle,now))PortraitMisses++;else PortraitSamples++;
                    }catch(Exception failure){
                        r.BaseStream.Position=next;actors.Remove(id);PortraitMisses++;PortraitError(failure);
                        if(p!=null)try{p.Remove();}catch(Exception cleanup){PortraitError(cleanup);}
                    }
                }
            }catch(Exception e){PortraitError(e);ClearViews();}
            finally{r.BaseStream.Position=end;}
        }
    }
 }
}
