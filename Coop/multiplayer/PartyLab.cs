#if PARTY_LAB
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Net;
using System.IO;
using UnityEngine;
using Op=GalaxyCoop.Native.PartyWire.Op;

namespace GalaxyCoop.Native
{
    // Isolated four-endpoint transport probe. This file is excluded from release builds.
    public sealed partial class NativeMod
    {
        private sealed partial class PairRoom
        {
            private byte[] testFrame,testReceived;
            private readonly List<PartyListener> testListeners=new List<PartyListener>();
            private readonly List<Task> testWorkers=new List<Task>();
            private PartyRoute testGroup;
            private Guid[] testSlots;
            private int[] testWorlds;
            private string testFolder;
            private bool testDone;
            private static byte[] LabRequest(string[] invite,Guid lease,Op op,Action<BinaryWriter> body){
                var request=PartyWire.Request(new Guid(invite[0]),lease,op,0,body);
                var reply=Wire.Exchange(IPAddress.Loopback,int.Parse(invite[1]),invite[2],request);
                using(var r=new BinaryReader(new MemoryStream(reply,false))){
                    if(!r.ReadBoolean())throw new IOException(r.ReadString());
                    return r.ReadBytes((int)r.BaseStream.Length-1);
                }
            }
            private static void Download(string[] invite,Guid lease,int world,string expected){
                using(var stream=new MemoryStream()){
                    int version=0,total=0;
                    do{
                        int offset=(int)stream.Position;
                        var result=LabRequest(invite,lease,Op.ReadPart,w=>{w.Write(world);w.Write(1);w.Write(0);w.Write(version);w.Write(offset);});
                        int n=BitConverter.ToInt32(result,10);
                        if(n<=0 || n>64*1024*1024 || (version!=0 && n!=total))throw new InvalidDataException("测试分片长度");
                        total=n;version=BitConverter.ToInt32(result,14);
                        if(result.Length<=18 || result.Length-18>total-offset)throw new InvalidDataException("测试分片越界");
                        stream.Write(result,18,result.Length-18);
                    }while(stream.Position<total);
                    if(Convert.ToBase64String(HashPlanet(stream.ToArray()))!=expected)throw new InvalidDataException("四席订阅摘要不同");
                }
            }
            private static void RemoteWorker(string folder,int index,byte[] own){
                string[] invite=File.ReadAllLines(Path.Combine(folder,"endpoint"+index));
                var lease=Guid.NewGuid();
                var joined=LabRequest(invite,lease,Op.Join,w=>w.Write(byte.Parse(invite[5])));
                int a=int.Parse(invite[3]),b=int.Parse(invite[4]);
                for(int i=0;joined[9]==0;i++){
                    if(i>240)throw new TimeoutException("四席握手超时");
                    Thread.Sleep(80);joined=LabRequest(invite,lease,Op.Status,null);
                }
                LabRequest(invite,lease,Op.Subscribe,w=>{w.Write(a);w.Write(true);});
                Download(invite,lease,a,invite[6]);
                if(index==1){
                    for(int p=0;p<own.Length;p+=PartyWire.Piece){
                        int offset=p;
                        LabRequest(invite,lease,Op.SendPart,w=>{
                            w.Write(b);w.Write(1);w.Write(1);w.Write(own.Length);w.Write(offset);
                            w.Write(own,offset,Math.Min(own.Length-offset,PartyWire.Piece));
                        });
                    }
                    File.WriteAllText(Path.Combine(folder,"guest-publishing"),Convert.ToBase64String(HashPlanet(own)));
                    File.Move(Path.Combine(folder,"guest-publishing"),Path.Combine(folder,"guest-published"));
                }else{
                    LabRequest(invite,lease,Op.Subscribe,w=>{w.Write(b);w.Write(true);});
                    string path=Path.Combine(folder,"guest-published");
                    for(int i=0;!File.Exists(path);i++){
                        if(i>500)throw new TimeoutException("好友发布超时");
                        Thread.Sleep(50);
                    }
                    Download(invite,lease,b,File.ReadAllText(path));
                }
            }
            private static int TestDistance(int x,int y){
                var c=ClusterManager.Instance;
                return AxialUtil.GetDistance(c.GetWorld(x).GetComponent<ClusterGridEntity>().Location,
                    c.GetWorld(y).GetComponent<ClusterGridEntity>().Location);
            }
            private void TestReloadBook(string path){
                // Synthetic receipt only. Never transfer people in the underlying paired game.
                var sender=testSlots[2];var receiver=testSlots[3];var tx=Guid.NewGuid();
                var digest=HashPlanet(testFrame);
                var source=Guid.NewGuid();var target=Guid.NewGuid();
                testGroup.Depart(sender,tx,testWorlds[2],1,testWorlds[3],1,source,digest,true,new[]{11},new[]{12});
                var loaded=PartyRoute.ResumeBook(path,binding.Local,binding.Binding,testGroup.Head,TestDistance);
                loaded.Join(sender,PairProtocol.SavePacks);loaded.Join(receiver,PairProtocol.SavePacks);
                if(loaded.Depart(sender,tx,testWorlds[2],1,testWorlds[3],1,source,digest,true,new[]{11},new[]{12}) ||
                    !loaded.Arrive(receiver,tx,target,digest,new[]{21},new[]{22}))throw new InvalidDataException("离站恢复异常");
                loaded=PartyRoute.ResumeBook(path,binding.Local,binding.Binding,loaded.Head,TestDistance);
                loaded.Join(sender,PairProtocol.SavePacks);loaded.Join(receiver,PairProtocol.SavePacks);
                if(loaded.Arrive(receiver,tx,target,digest,new[]{21},new[]{22}) ||
                    !loaded.Knowledge(sender,tx).SequenceEqual(new[]{21,22}) ||
                    !loaded.Knowledge(receiver,tx).SequenceEqual(new[]{11,12}))throw new InvalidDataException("到站恢复异常");
                Debug.Log("[Galaxy Party] Reopened synthetic receipt twice, valid owners and bilateral draw; six distances "+
                    string.Join(",",testWorlds.SelectMany(x=>testWorlds.Where(y=>x<y).Select(y=>TestDistance(x,y).ToString())).ToArray()));
            }
            private bool TestParty(string folder){
                if(testDone)return true;
                if(testFrame==null || testReceived==null || replica.Received<=0 || staged!=null)return false;
                string ready=Path.Combine(folder,"party-start");
                if(testFolder==null){
                    if(binding.Host){
                        testSlots=new[]{binding.Local,binding.Peer,Guid.NewGuid(),Guid.NewGuid()};
                        var candidates=ClusterManager.Instance.WorldContainers.Where(w=>w!=null && !w.IsModuleInterior &&
                            w.id!=LocalWorld && w.id!=RemoteWorld && w.GetComponent<ClusterGridEntity>()!=null)
                            .Select(w=>w.id).Where(i=>TestDistance(LocalWorld,i)>=3 && TestDistance(RemoteWorld,i)>=3).ToArray();
                        testWorlds=(from x in candidates from y in candidates where x<y && TestDistance(x,y)>=3
                            orderby Math.Max(TestDistance(x,y),Math.Max(TestDistance(LocalWorld,x),TestDistance(LocalWorld,y)))
                            select new[]{LocalWorld,RemoteWorld,x,y}).FirstOrDefault();
                        if(testWorlds==null)throw new InvalidDataException("测试星图不足四个间距合格的世界");
                        testGroup=new PartyRoute(binding.Local,binding.Binding,PairProtocol.SavePacks,
                            t=>{throw new InvalidOperationException("实验室禁止真实物资交割");});
                        var wire=new PartyWire(testGroup);
                        for(int i=1;i<4;i++){
                            string secret=Convert.ToBase64String(Wire.Nonce());
                            var server=new PartyListener(wire,testSlots[i],IPAddress.Loopback,0,secret);
                            testListeners.Add(server);
                            File.WriteAllLines(Path.Combine(folder,"endpoint"+i),new[]{binding.Binding.ToString(),server.Port.ToString(),
                                secret,LocalWorld.ToString(),RemoteWorld.ToString(),PairProtocol.SavePacks.ToString(),Convert.ToBase64String(HashPlanet(testFrame))});
                        }
                        File.WriteAllText(ready,"ready");
                        testWorkers.Add(Task.Run(()=>RemoteWorker(folder,2,null)));
                        testWorkers.Add(Task.Run(()=>RemoteWorker(folder,3,null)));
                    }else{
                        if(!File.Exists(ready))return false;
                        if(Convert.ToBase64String(HashPlanet(testReceived))!=File.ReadAllLines(Path.Combine(folder,"endpoint1"))[6])throw new Exception("房主首帧不匹配");
                        var own=testFrame;
                        testWorkers.Add(Task.Run(()=>RemoteWorker(folder,1,own)));
                    }
                    testFolder=folder;
                }
                if(binding.Host){
                    foreach(var server in testListeners)server.Tick(System.DateTime.UtcNow);
                    if(!testGroup.Started && testGroup.Count==4){
                        int max=testWorlds.Max(x=>testWorlds.Max(y=>TestDistance(x,y)));
                        testGroup.Range(binding.Local,testGroup.Revision,3,max);
                        for(int i=0;i<4;i++)testGroup.Pick(testSlots[i],testGroup.Revision,testWorlds[i],"Lab "+testWorlds[i],
                            new[]{3*i,3*i+1,3*i+2});
                        foreach(var slot in testSlots)testGroup.Confirm(slot,testGroup.Revision);
                        // This probe exercises transport using an existing paired map,
                        // not a four-starter world generation run.
                        testGroup.Start(binding.Local,testGroup.Revision,TestDistance);
                        testGroup.BeginBook(Path.Combine(folder,"party.lab"));
                        testGroup.Subscribe(binding.Local,RemoteWorld,true);
                        testGroup.Publish(binding.Local,LocalWorld,1,1,testFrame);
                    }
                }
                foreach(var t in testWorkers)if(t.IsFaulted)throw t.Exception.GetBaseException();
                if(!testWorkers.All(t=>t.IsCompleted))return false;
                if(binding.Host){
                    var other=testGroup.Pull(binding.Local,RemoteWorld,1,0);
                    if(!testSlots.All(testGroup.Present))throw new Exception("四席已断开");
                    if(!other.SequenceEqual(testReceived))throw new Exception("四席与双人首帧不同 "+other.Length+" / "+testReceived.Length);
                    foreach(var s in testListeners)s.Dispose();
                    for(int i=1;i<=3;i++)File.Delete(Path.Combine(folder,"endpoint"+i));
                    TestReloadBook(Path.Combine(folder,"party.lab"));
                    File.WriteAllText(Path.Combine(folder,"party-result"),other.Length.ToString());
                }else if(!File.Exists(Path.Combine(folder,"party-result")))return false;
                Debug.Log("[Galaxy Party] W"+LocalWorld+" sent="+testFrame.Length+" W"+RemoteWorld+" received="+testReceived.Length+
                    " matched, host plus 3 independent TCP clients; 2 simulated subscribers");
                SteamLobby.Instance.PartyStats=new[]{LocalWorld,RemoteWorld,testFrame.Length,testReceived.Length};
                testDone=true;return true;
            }
        }
    }
    public sealed partial class SteamLobby
    {
        internal int[] PartyStats;
        private void PartyOverlay(float width,float height){
            if(PartyStats==null)return;
            float x=(width-454)/2,y=(height-216)/2;
            Block(new Rect(x,y,454,216),new Color(.065f,.09f,.135f,.97f));
            Block(new Rect(x,y,454,4),mint);
            Text(new Rect(x+20,y+14,410,33),"Galaxy Together    /    四席通信实验",light,19,TextAnchor.MiddleLeft,true);
            Caption(new Rect(x+20,y+49,412,27),"TCP  4 / 4     ·     两个游戏客户端  +  两个模拟订阅端",1,15);
            for(int i=0;i<2;i++){
                float top=y+85+i*39;Card(new Rect(x+15,top,424,35));
                Caption(new Rect(x+28,top,165,35),(i==0?"本地发布":"好友发布")+"    W"+PartyStats[i],0,15);
                Caption(new Rect(x+205,top,196,35),(PartyStats[i+2]/1024f).ToString("N1")+" KiB     ·     校验通过",1);
            }
            Caption(new Rect(x+20,y+170,414,32),"双星测试档  ·  六组星距与模拟交割记录重读通过",2,14);
        }
    }
}
#endif
