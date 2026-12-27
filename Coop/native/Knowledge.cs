using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text;
using HarmonyLib;
using UnityEngine;

namespace GalaxyCoop.Native
{
    public sealed partial class NativeMod
    {
        private sealed partial class PairRoom
        {
            // These references advance only after the local .sav and journal are durable.
            private byte[] savedOffer,savedReply,waitingOffer,pendingReply;
            private Guid requestedReply;
            private bool savingKnowledge;

            private sealed class Unlock
            {
                internal Tech Tech;
                internal string Poi;
            }
            private Unlock[] catalog;
            private byte[] catalogHash,wireHash;
            private int[] wireIndex;
            private int wireCount;

            // Build 766861 builds Techs from locally installed packs even in a
            // shared save with a smaller DLC set. Keep these optional IDs in
            // fixed network slots. Never change the journal's local bit order.
            private static readonly string[] OptionalUnlocks={
                "Combustion\tReefGenerator","DataScience\t","Jobs\tCampfire",
                "Luxury\tWoodTile","TemperatureModulation\tIceKettle"
            };
            private byte[] Digest(IEnumerable<string> names){
                return HashPlanet(Encoding.UTF8.GetBytes(string.Join("\n",names.Concat(chart.Select(c=>
                    string.Format(System.Globalization.CultureInfo.InvariantCulture,"hex {0},{1}",c.r,c.q))).ToArray())));
            }

            private void EnsureCatalog()
            {
                if(catalog!=null)return;
                var entries=new List<Unlock>();
                foreach(var tech in Db.Get().Techs.resources.OrderBy(t=>t.Id,StringComparer.Ordinal)){
                    entries.Add(new Unlock{Tech=tech});
                    foreach(var item in tech.unlockedItems.Where(i=>i.isPOIUnlock).OrderBy(i=>i.Id,StringComparer.Ordinal))
                        entries.Add(new Unlock{Tech=tech,Poi=item.Id});
                }
                chart=ClusterGrid.Instance.cellContents.Keys.OrderBy(p=>p.r).ThenBy(p=>p.q).ToArray();
                if(entries.Count==0 || chart.Length==0 || 80+(entries.Count+chart.Length+7)/8>PairProtocol.KnowledgeLimit)
                    throw new InvalidDataException("科技目录为空或超限");
                catalog=entries.ToArray();
                var names=catalog.Select(e=>e.Tech.Id+"\t"+e.Poi).ToArray();
                catalogHash=Digest(names);
                var shared=names.Union(OptionalUnlocks,StringComparer.Ordinal).OrderBy(n=>n,StringComparer.Ordinal).ToArray();
                if(names.Distinct(StringComparer.Ordinal).Count()!=names.Length || 80+(shared.Length+chart.Length+7)/8>PairProtocol.KnowledgeLimit)
                    throw new InvalidDataException("科技标识重复或目录超限");
                wireHash=Digest(shared);
                wireCount=shared.Length;
                wireIndex=names.Select(n=>Array.BinarySearch(shared,n,StringComparer.Ordinal)).ToArray();
            }

            private byte[] TranslateKnowledge(byte[] source,bool incoming){
                if(source==null)return null;
                EnsureCatalog();
                int from=incoming?wireCount:catalog.Length,to=incoming?catalog.Length:wireCount;
                int bits=from+chart.Length;
                var expected=incoming?wireHash:catalogHash;
                if(source.Length<80 || !source.Skip(48).Take(32).SequenceEqual(expected))
                    throw new InvalidDataException("科技或星图目录不匹配，请核对双方的游戏版本和配对存档");
                if(source.Length!=80+(bits+7)/8 || (bits%8!=0 && (source[source.Length-1]>>(bits%8))!=0))
                    throw new InvalidDataException("科技交割数据长度或尾部标记异常");
                var result=new byte[80+(to+chart.Length+7)/8];
                Buffer.BlockCopy(source,0,result,0,48);
                (incoming?catalogHash:wireHash).CopyTo(result,48);
                for(int i=0;i<catalog.Length+chart.Length;i++){
                    int wire=i<catalog.Length?wireIndex[i]:wireCount+i-catalog.Length;
                    int read=incoming?wire:i,write=incoming?i:wire;
                    if((source[80+read/8]&(1<<(read%8)))!=0)
                        result[80+write/8]|=(byte)(1<<(write%8));
                }
                return result;
            }

            // Three UUIDs, SHA-256 of the ordered catalog, then one bit per unlock and fully explored hex.
            private byte[] KnowledgeFrame(Guid id,bool local)
            {
                if(id==Guid.Empty)throw new InvalidDataException("科技交割编号为空");
                EnsureCatalog();
                var data=new byte[80+(catalog.Length+chart.Length+7)/8];
                id.ToByteArray().CopyTo(data,0);
                (local?binding.Local:binding.Peer).ToByteArray().CopyTo(data,16);
                (local?binding.Peer:binding.Local).ToByteArray().CopyTo(data,32);
                catalogHash.CopyTo(data,48);
                return data;
            }

            private byte[] CaptureKnowledge(Guid id)
            {
                var data=KnowledgeFrame(id,true);
                for(int i=0;i<catalog.Length;i++){
                    var entry=catalog[i];
                    var own=Research.Instance.Get(entry.Tech);
                    if(own!=null && (entry.Poi==null?own.IsComplete():own.UnlockedPOITechIds.Contains(entry.Poi)))
                        data[80+i/8]|=(byte)(1<<(i%8));
                }
                CaptureChart(data);
                return data;
            }

            // A completed v16 exchange leaves its frozen reply in the journal. Keep
            // the original bytes for the stamp, never upgrade an outstanding offer.
            private bool LegacyReply(byte[] data,Guid id)
            {
                var expected=KnowledgeFrame(id,true);
                if(data.Length!=80+(catalog.Length+7)/8)return false;
                var digest=HashPlanet(Encoding.UTF8.GetBytes(string.Join("\n",catalog.Select(e=>e.Tech.Id+"\t"+e.Poi).ToArray())));
                return data.Take(48).SequenceEqual(expected.Take(48)) && data.Skip(48).Take(32).SequenceEqual(digest);
            }

            private void CheckKnowledge(byte[] data,Guid id,bool local)
            {
                if(data==null)return;
                var expected=KnowledgeFrame(id,local);
                int bits=(catalog.Length+chart.Length)%8;
                if(data.Length<80)throw new InvalidDataException("科技交割数据不完整");
                if(!data.Take(16).SequenceEqual(expected.Take(16)))
                    throw new InvalidDataException("科技交割编号不匹配，期望 "+id+"，收到 "+new Guid(data.Take(16).ToArray()));
                if(!data.Skip(16).Take(32).SequenceEqual(expected.Skip(16).Take(32)))
                    throw new InvalidDataException("科技交割双方身份不匹配，请核对配对存档");
                if(!data.Skip(48).Take(32).SequenceEqual(catalogHash))
                    throw new InvalidDataException("科技或星图目录不匹配，本地 "+BitConverter.ToString(catalogHash,0,4)+"，对方 "+BitConverter.ToString(data,48,4));
                if(data.Length!=expected.Length || (bits!=0 && (data[data.Length-1]>>bits)!=0))
                    throw new InvalidDataException("科技交割数据长度或尾部标记异常");
            }

            private string learnedTech,learnedHex;

            // The transfer UUID is random and already durable. Replaying a receipt
            // against the same checkpoint must not roll a different reward.
            private static int PickUnlock(byte[] peer,byte[] mine,int first,int end,int seed)
            {
                var pool=new List<int>();
                for(int i=first;i<end;i++){
                    int pos=80+i/8,mask=1<<(i%8);
                    if((peer[pos]&mask)!=0 && (mine[pos]&mask)==0)pool.Add(i);
                }
                return pool.Count==0?-1:pool[new System.Random(seed).Next(pool.Count)];
            }

            private void ImportKnowledge(byte[] data)
            {
                Guid id=new Guid(data.Take(16).ToArray());
                var mine=CaptureKnowledge(id);
                // POI rewards are item-specific discoveries, not completed research.
                for(int i=0;i<catalog.Length;i++)
                    if(catalog[i].Poi!=null)mine[80+i/8]|=(byte)(1<<(i%8));
                int seed=id.GetHashCode()^binding.Local.GetHashCode();
                int tech=PickUnlock(data,mine,0,catalog.Length,seed);
                int hex=PickUnlock(data,mine,catalog.Length,catalog.Length+chart.Length,seed^0x5d214a37);
                learnedTech=null;learnedHex=null;
                if(tech>=0)LearnTech(catalog[tech].Tech);
                if(hex>=0)LearnCell(chart[hex-catalog.Length]);
                Debug.Log("[Galaxy Knowledge] transfer="+id+" tech="+(learnedTech??"-")+" hex="+(learnedHex??"-"));
            }

            private void LearnTech(Tech tech)
            {
                var research=Research.Instance;
                var own=research.GetOrAdd(tech);
                if(own.IsComplete())return;
                own.Purchased();
                learnedTech=STRINGS.UI.StripLinkFormatting(tech.Name);
                Game.Instance.Trigger((int)GameHashes.ResearchComplete,(object)tech);
                // Keep local order and points. SetActiveResearch would run CheckBuyResearch.
                var queue=(List<TechInstance>)AccessTools.Field(typeof(Research),"queuedTech").GetValue(research);
                if(queue.RemoveAll(t=>t.IsComplete())!=0){
                    AccessTools.Field(typeof(Research),"activeResearch").SetValue(research,queue.FirstOrDefault());
                    AccessTools.Method(typeof(Research),"NotifyResearchCenters").Invoke(research,
                        new object[]{GameHashes.ActiveResearchChanged,queue});
                }
            }

            // Only announce committed results. UI failures cannot invalidate a saved transfer.
            private void NotifyKnowledge()
            {
                string tech=learnedTech,hex=learnedHex;
                learnedTech=null;learnedHex=null;
                TransferInfo("载人交割完成"+(tech==null && hex==null?"，没有新增科技或星图格":"")+
                    (tech==null?"":" · 科技 "+tech)+(hex==null?"":" · 星图 "+hex));
                if(tech==null && hex==null)return;
                try{
                    var notifier=Game.Instance.gameObject.AddOrGet<Notifier>();
                    if(tech!=null)notifier.Add(new Notification("交割解锁科技："+tech,NotificationType.Good));
                    if(hex!=null)notifier.Add(new Notification("交割探索星图："+hex,NotificationType.Good));
                }catch(Exception e){Debug.LogWarning("[Galaxy Knowledge] notification failed "+e);}
            }

            private void SendKnowledge(PairPacket packet)
            {
                packet.Offer=TranslateKnowledge(savedOffer,false);
                if(savedReply!=null && requestedReply==durable.Receipt &&
                    Ledger.Read(packet.Freight).Receipt==requestedReply)
                    packet.Reply=TranslateKnowledge(savedReply,false);
            }

            private void ReceiveKnowledge(PairPacket packet,Ledger other,bool ack)
            {
                packet.Offer=TranslateKnowledge(packet.Offer,true);
                packet.Reply=TranslateKnowledge(packet.Reply,true);
                CheckKnowledge(packet.Offer,other.Id,false);
                if(packet.Offer!=null && !IsTicket(other.Cargo))
                    throw new InvalidDataException("科技只能随载人交割发送");
                requestedReply=packet.Offer==null?Guid.Empty:other.Id;
                if(other.Sent==durable.Received){
                    if(packet.Offer!=null && savedReply==null)throw new InvalidDataException("未找到载人科技回执");
                }else{
                    if(waiting!=null && !(waitingOffer??new byte[0]).SequenceEqual(packet.Offer??new byte[0]))
                        throw new InvalidDataException("载人交割科技快照发生变化");
                    waitingOffer=packet.Offer;
                }
                if(packet.Reply==null)return;
                if(!ack)throw new InvalidDataException("科技回执缺少到站确认");
                CheckKnowledge(packet.Reply,durable.Id,false);
                if(savedOffer==null)return; // Late duplicate after local commit.
                if(pendingReply!=null && !pendingReply.SequenceEqual(packet.Reply))
                    throw new InvalidDataException("科技回执发生变化");
                pendingReply=packet.Reply;
            }

            private void ReceivePeople(bool occupied)
            {
                if(occupied!=(waitingOffer!=null))throw new InvalidDataException("乘员和科技交割不一致");
                ReturnOffer=occupied?CaptureKnowledge(waiting.Id):null;
                if(occupied)ImportKnowledge(waitingOffer);
            }
        }
    }
}
