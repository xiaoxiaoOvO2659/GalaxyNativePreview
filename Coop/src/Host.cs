using System;
using System.IO;
using System.Net.Sockets;
using System.Collections.Generic;
using System.Threading;
using System.Text;
using HarmonyLib;
using UnityEngine;

namespace GalaxyCoop {
    public sealed class Host : KMod.UserMod2 {
        static Room room;
        static string folder, notice="";
        static float until;
        static bool attached;
        public override void OnLoad(Harmony h){
            folder=Path.GetDirectoryName(typeof(Host).Assembly.Location);
            h.Patch(AccessTools.DeclaredMethod(typeof(Game),"Update"),postfix:new HarmonyMethod(typeof(Host),"Tick"));
            h.Patch(AccessTools.DeclaredMethod(typeof(Game),"OnCleanUp"),prefix:new HarmonyMethod(typeof(Host),"Close"));
        }
        static void Note(string s){
            notice=s;until=Time.realtimeSinceStartup+6;
            Debug.Log("[GalaxyCoop] "+s);
        }
        static void Close(){
            if(room!=null) room.Stop();
            room=null;attached=false;
        }
        public static void Toggle(){
            if(room!=null){room.Stop();room=null;Note("Room closed");return;}
            if(!Game.IsDlcActiveForCurrentSave("EXPANSION1_ID")) {Note("Spaced Out required");return;}
            var cfg=File.ReadAllLines(Path.Combine(folder,"room.txt"));
            var address=Wire.Address(cfg[0]);
            if(Convert.FromBase64String(cfg[1]).Length!=32) throw new InvalidDataException();
            string id=SaveLoader.Instance.GameInfo.colonyGuid.ToString();
            Guid parsed;
            if(!Guid.TryParse(id,out parsed)||parsed==Guid.Empty) throw new InvalidDataException();
            string mark=Path.Combine(folder,parsed.ToString("N")+".room");
            if(!File.Exists(mark)){
                if(SaveLoader.Instance.loadedFromSave){Note("New colonies only - press F8 before first save");return;}
                File.WriteAllText(mark,"766861");
            }
            WorldContainer world=null;
            foreach(var w in ClusterManager.Instance.WorldContainers) if(w.IsStartWorld) world=w;
            if(world==null || DigTool.Instance==null) throw new InvalidOperationException("Start planet unavailable");
            room=new Room(world,address,cfg[1]);
            Note("Room open "+address+":"+Wire.Port);
        }
        static bool Breathable(int c,int world){
            if(Grid.WorldIdx[c]!=world || Grid.Solid[c] || Grid.Objects[c,1]!=null || Grid.DiseaseCount[c]!=0) return false;
            var gas=Grid.Element[c].id;
            return (gas==SimHashes.Oxygen || gas==SimHashes.ContaminatedOxygen) &&
                Grid.Mass[c]>=0.35f && Grid.Temperature[c]>=278 && Grid.Temperature[c]<=310;
        }
        public static void Outpost(){
            if(room==null || SaveLoader.Instance.loadedFromSave){Note("Open F8 in a new colony first");return;}
            var id=Guid.Parse(SaveLoader.Instance.GameInfo.colonyGuid.ToString()).ToString("N");
            var marker=Path.Combine(folder,id+".landing");
            if(File.Exists(marker)){Note("Landing already registered");return;}
            int best=-1,bx=0,by=0;
            WorldContainer pick=null;
            foreach(var w in ClusterManager.Instance.WorldContainers){
                if(w.IsStartWorld || w.IsModuleInterior || w.IsDupeVisited || w.IsDiscovered)continue;
                var p=w.WorldOffset;
                for(int y=8;y<w.WorldSize.y-8;y++)for(int x=8;x<w.WorldSize.x-8;x++){
                    int c=Grid.XYToCell(p.x+x,p.y+y);
                    if(!Breathable(c,w.id)||!Breathable(Grid.XYToCell(p.x+x,p.y+y+1),w.id)||
                        !Grid.Solid[Grid.XYToCell(p.x+x,p.y+y-1)] || Grid.Objects[c,5]!=null) continue;
                    int score=0;
                    for(int j=-5;j<=5;j++)for(int i=-5;i<=5;i++){
                        int n=Grid.XYToCell(p.x+x+i,p.y+y+j);
                        if(Breathable(n,w.id))score+=Grid.Element[n].id==SimHashes.Oxygen?2:1;
                    }
                    if(score>best){pick=w;best=score;bx=p.x+x;by=p.y+y;}
                }
            }
            if(pick==null || best<14){Note("No viable natural landing site");return;}
            using(var f=new StreamWriter(new FileStream(marker,FileMode.CreateNew))) f.WriteLine(pick.id);
            pick.SetDiscovered(false);
            for(int j=-6;j<=6;j++)for(int i=-6;i<=6;i++){
                int c=Grid.XYToCell(bx+i,by+j);
                if(Grid.WorldIdx[c]==pick.id)Grid.Reveal(c);
            }
            var stats=new MinionStartingStats(MinionConfig.MODEL,true);
            var person=stats.Deliver(Grid.CellToPosCBC(Grid.XYToCell(bx,by),Grid.SceneLayer.Front));
            if(person==null || person.GetMyWorldId()!=pick.id) throw new InvalidOperationException("landing failed");
            pick.SetDupeVisited();
            Note("Outpost W"+pick.id+" at "+(bx-pick.WorldOffset.x)+","+(by-pick.WorldOffset.y));
        }
        static void Tick(Game __instance){
            if(__instance.IsLoading() || GameClock.Instance==null || ClusterManager.Instance==null ||
               SaveLoader.Instance==null || DigTool.Instance==null) return;
            try{
                if(!attached){__instance.gameObject.AddComponent<Badge>();attached=true;}
                if(Input.GetKeyDown(KeyCode.F8)) Toggle();
                if(room!=null && Input.GetKeyDown(KeyCode.F9) && (Input.GetKey(KeyCode.LeftControl)||Input.GetKey(KeyCode.RightControl)))Outpost();
                if(room!=null) room.Tick();
            }catch(Exception ex){if(room!=null)room.Stop();room=null;Note("Closed: "+ex.GetType().Name);Debug.LogException(ex);}
        }
        public class Badge : MonoBehaviour {
            void OnGUI(){
                if(room!=null || Time.realtimeSinceStartup<until)
                    GUI.Box(new Rect(12,110,330,31),Time.realtimeSinceStartup<until?notice:
                        "Galaxy Together   |   F8 Close   |   "+room.Last);
            }
        }
    }
    sealed class Room {
        readonly TcpListener listener;
        readonly string secret;
        readonly string session=Guid.NewGuid().ToString("N");
        readonly object gate=new object();
        readonly HashSet<string> seen=new HashSet<string>();
        volatile bool closed;
        volatile Request pending;
        public string Last="Waiting";
        readonly int home;
        sealed class Request {
            public string Id,Op;
            public int Index,World,Expected;
            public byte[] Reply;
        }
        public Room(WorldContainer w,System.Net.IPAddress ip,string key){
            home=w.id;secret=key;
            listener=new TcpListener(ip,Wire.Port);
            listener.Start(4);
            new Thread(Loop){IsBackground=true}.Start();
        }
        public void Stop(){closed=true;listener.Stop();lock(gate)Monitor.PulseAll(gate);}
        static GameObject Structure(int c){
            var go=Grid.Objects[c,(int)ObjectLayer.Building];
            if(go==null) go=Grid.Objects[c,(int)ObjectLayer.FoundationTile];
            return go;
        }
        static byte State(int c,int world){
            if(!Grid.IsValidCell(c)||Grid.WorldIdx[c]!=world||Grid.Visible[c]==0) return 0;
            if(Grid.Objects[c,7]!=null) return 3;
            var go=Structure(c);
            if(go!=null){
                var building=go.GetComponent<Building>();
                if(building==null || building.Def==null)return 4;
                bool ladder=building.Def.PrefabID==LadderConfig.ID;
                if(!ladder && building.Def.PrefabID!=TileConfig.ID)return 4;
                if(go.GetComponent<Constructable>()!=null)return ladder?(byte)6:(byte)7;
                var dc=go.GetComponent<Deconstructable>();
                if(dc!=null && dc.IsMarkedForDeconstruction())return 10;
                return ladder?(byte)8:(byte)9;
            }
            if(Grid.Foundation[c]) return 4;
            if(Grid.Solid[c]) return 2;
            return Grid.Element[c].IsLiquid?(byte)5:(byte)1;
        }
        static string Execute(Request r,int c,WorldContainer planet){
            int world=planet.id;
            int state=State(c,world);
            if(state==0 || state!=r.Expected)return "STALE";
            if(r.Op=="DIG" && state==2 && DigTool.PlaceDig(c,0)!=null && Grid.Objects[c,7]!=null)return "PLACED";
            if(r.Op=="CANCEL" && state==3){
                Grid.Objects[c,7].Trigger(2127324410,(object)BoxedBools.Box(true));
                return "CANCELLED";
            }
            if((r.Op=="LADDER" || r.Op=="TILE") && state==1){
                var def=Assets.GetBuildingDef(r.Op=="TILE"?TileConfig.ID:LadderConfig.ID);
                var pos=Grid.CellToPosCBC(c,Grid.SceneLayer.Front);
                if(!def.IsValidBuildLocation(def.BuildingPreview,pos,Orientation.Neutral))return "BLOCKED";
                var selected=new Tag("SandStone");
                float best=0;
                foreach(var material in new[]{"SandStone","IgneousRock","Granite","SedimentaryRock","MaficRock","Obsidian"}){
                    var tag=new Tag(material);
                    float available=planet.worldInventory.GetAmount(tag,false);
                    if(available>best){best=available;selected=tag;}
                }
                var placed=def.TryPlace(def.BuildingPreview,pos,Orientation.Neutral,
                    new List<Tag>{selected},null,false);
                return placed!=null?"BLUEPRINT":"BLOCKED";
            }
            var go=Structure(c);
            if(go==null) return "REJECT";
            if(r.Op=="CANCEL" && (state==6||state==7)){
                go.Trigger(2127324410);return "CANCELLED";
            }
            var dc=go.GetComponent<Deconstructable>();
            if(dc!=null && r.Op=="REMOVE" && (state==8||state==9) && dc.allowDeconstruction){
                dc.QueueDeconstruction(true);
                return dc.IsMarkedForDeconstruction()?"QUEUED":"REJECT";
            }
            if(dc!=null && r.Op=="CANCEL" && state==10){dc.CancelDeconstruction();return "CANCELLED";}
            return "REJECT";
        }
        byte[] Process(Request r){
            var ids=new List<int>();
            WorldContainer target=null,initial=null;
            foreach(var w in ClusterManager.Instance.WorldContainers){
                if(w.IsModuleInterior || !(w.IsStartWorld||w.IsDiscovered)) continue;
                ids.Add(w.id);
                if(w.id==home)initial=w;
                if(w.id==r.World)target=w;
            }
            bool found=target!=null;
            if(!found) target=initial;
            int width=target.WorldSize.x,height=target.WorldSize.y;
            int x=target.WorldOffset.x,y=target.WorldOffset.y;
            string result="MAP";
            if(r.Op!="MAP"){
                if(!found || r.Index<0 || r.Index>=width*height)result="REJECT";
                else if(seen.Count>=10000)result="FULL";
                else if(!seen.Add(r.Id))result="DUPLICATE";
                else result=Execute(r,Grid.XYToCell(x+r.Index%width,y+r.Index/width),target);
                Last=r.Op+" "+result+" W"+target.id+" "+(r.Index%width)+","+(r.Index/width);
                Debug.Log("[GalaxyCoop] "+Last);
            }
            var map=new byte[width*height];
            for(int i=0;i<map.Length;i++) map[i]=State(Grid.XYToCell(x+i%width,y+i/width),target.id);
            using(var ms=new MemoryStream())
            using(var b=new BinaryWriter(ms)){
                b.Write(766861);b.Write(3);b.Write(session);b.Write(result);
                b.Write(target.id);b.Write(ids.Count);foreach(int id in ids)b.Write(id);
                b.Write(width);b.Write(height);b.Write(map);
                var people=new List<int>();
                foreach(MinionIdentity person in Components.LiveMinionIdentities.Items){
                    if(person==null)continue;
                    int cell=Grid.PosToCell(person);
                    if(!Grid.IsValidCell(cell)||Grid.WorldIdx[cell]!=target.id)continue;
                    var pt=Grid.CellToXY(cell);
                    if(pt.x>=x && pt.x<x+width && pt.y>=y && pt.y<y+height)people.Add((pt.y-y)*width+pt.x-x);
                }
                b.Write(people.Count);foreach(int pos in people)b.Write(pos);
                b.Write(SpeedControlScreen.Instance.IsPaused);
                return ms.ToArray();
            }
        }
        public void Tick(){
            if(pending==null)return;
            lock(gate){
                var r=pending;
                if(r==null)return;
                r.Reply=Process(r);pending=null;Monitor.PulseAll(gate);
            }
        }
        byte[] Command(string text){
            string[] p=text.Split(' ');
            Guid id;
            var r=new Request{Op=p[0]};
            if(p.Length==2 && p[0]=="MAP"){
                if(!int.TryParse(p[1],out r.World))return null;
            }else{
                if(p.Length!=6 || p[1]!=session || !Guid.TryParseExact(p[2],"N",out id) ||
                    !int.TryParse(p[3],out r.World)||!int.TryParse(p[4],out r.Index)||
                    !int.TryParse(p[5],out r.Expected) || Array.IndexOf(new[]{"DIG","CANCEL","LADDER","TILE","REMOVE"},p[0])<0)return null;
                r.Id=id.ToString("N");
            }
            lock(gate){
                if(closed)return null;
                pending=r;Monitor.Wait(gate,2500);pending=null;return r.Reply;
            }
        }
        void Loop(){
            while(!closed){
                try{
                    using(var c=listener.AcceptTcpClient()){
                        c.ReceiveTimeout=2500;c.SendTimeout=2500;c.NoDelay=true;
                        var s=c.GetStream();var salt=Wire.Nonce();s.Write(salt,0,32);
                        byte[] nonce=Wire.Read(s,32);
                        string msg=Encoding.ASCII.GetString(Wire.Receive(s,secret,salt,128));
                        byte[] reply=Command(msg);
                        if(reply!=null)Wire.Send(s,secret,nonce,reply);
                    }
                }catch(Exception){if(!closed)Thread.Sleep(80);}
            }
        }
    }
}


