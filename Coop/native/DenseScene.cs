using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using UnityEngine;

namespace GalaxyCoop.Native
{
    public sealed partial class NativeMod
    {
        private sealed partial class PairRoom
        {
            // Compact the frequent records only. Recipes, life, special equipment
            // and other uncommon shapes keep the existing JSON representation.
            // Cabins always use the original scene format.
            private const int SceneLimit=SnapshotCodec.Limit;
            private static readonly StackView[][] NoStores=new StackView[0][];
            private static bool SimpleBuilding(SceneEntry row)
            {
                var d=row.Device;
                return row.Kind=="building" && row.Materials.Length==1 && d!=null && row.Parked==null && !row.TowerHeight.HasValue &&
                    d.Custom==null && d.Reaction==null && d.Panel==null && !d.Broken.HasValue && d.Machine==null && row.Cabin==null &&
                    d.Stores!=null && d.Stores.Length==0 && d.Signals==null && d.Rail==null && d.Station==null &&
                    d.StationName==null && d.Orders==null && d.Progress==0 && !d.Charge.HasValue &&
                    !d.Threshold.HasValue && !d.Flow.HasValue && !d.Above && !d.SwitchOn.HasValue &&
                    (d.Pipe==null || (d.Pipe.Tag==null && d.Pipe.Extra==null));
            }
            private static void WriteStack(BinaryWriter w,StackView stack)
            {
                w.Write((int)stack.Element);w.Write(stack.Mass);w.Write(stack.Temp);
                w.Write(stack.Disease);w.Write(stack.Count);w.Write(stack.Rot);w.Write(stack.Incubation);
            }
            private static StackView ReadStack(BinaryReader r)
            {
                return new StackView{Element=(SimHashes)r.ReadInt32(),Mass=r.ReadSingle(),Temp=r.ReadSingle(),
                    Disease=r.ReadByte(),Count=r.ReadInt32(),Rot=r.ReadSingle(),Incubation=r.ReadSingle()};
            }
            private sealed class Symbols
            {
                private readonly Dictionary<string,int> ids=new Dictionary<string,int>(StringComparer.Ordinal);
                private readonly List<string> values=new List<string>();
                internal void Write(BinaryWriter w,string value)
                {
                    int id;
                    if(ids.TryGetValue(value,out id)){w.Write((ushort)id);return;}
                    if(ids.Count>=ushort.MaxValue || string.IsNullOrEmpty(value) || value.Length>160)
                        throw new InvalidDataException("星球物品标识超限");
                    ids.Add(value,ids.Count);w.Write(ushort.MaxValue);w.Write(value);
                }
                internal string Read(BinaryReader r)
                {
                    int id=r.ReadUInt16();
                    if(id<values.Count)return values[id];
                    if(id!=ushort.MaxValue || values.Count>=ushort.MaxValue)throw new InvalidDataException("星球物品索引无效");
                    var name=r.ReadString();
                    if(name.Length==0 || name.Length>160)throw new InvalidDataException("星球物品标识无效");
                    values.Add(name);return name;
                }
            }
            private static void WriteRows(BinaryWriter w,List<SceneEntry> rows)
            {
                var extra=new List<SceneEntry>();
                var labels=new Symbols();
                w.Write(rows.Count);
                foreach(var row in rows){
                    bool item=row.Kind=="item" && row.Items[0].Tag!=null && row.Items[0].Extra==null;
                    if(row.Pose!=null || row.Pending!=null || (!item && !SimpleBuilding(row))){w.Write((byte)0);extra.Add(row);continue;}
                    w.Write((byte)(item?1:2));
                    labels.Write(w,row.Tag);w.Write(row.Cell);w.Write(row.X);w.Write(row.Y);
                    if(item){WriteStack(w,row.Items[0]);continue;}
                    labels.Write(w,row.Materials[0]);w.Write(row.Rotation);w.Write(row.Temp);
                    var d=row.Device;
                    w.Write((byte)((d.HP.HasValue?1:0)|(d.Enabled.HasValue?2:0)|(d.Pipe!=null?4:0)|(row.Links.HasValue?8:0)));
                    if(d.HP.HasValue)w.Write(d.HP.Value);
                    if(d.Enabled.HasValue)w.Write(d.Enabled.Value);
                    if(d.Pipe!=null)WriteStack(w,d.Pipe);
                    if(row.Links.HasValue)w.Write(checked((byte)row.Links.Value));
                }
                using(var text=new StreamWriter(w.BaseStream,new System.Text.UTF8Encoding(false),4096,true))
                    new JsonSerializer().Serialize(text,extra);
            }
            private static List<SceneEntry> ReadRows(BinaryReader r,int limit)
            {
                int count=r.ReadInt32();
                if(count<0 || count>limit || count>r.BaseStream.Length-4)throw new InvalidDataException("星球场景数量无效");
                var labels=new Symbols();
                var result=new List<SceneEntry>(count);
                var missing=new List<int>();
                for(int i=0;i<count;i++){
                    byte kind=r.ReadByte();
                    if(kind==0){missing.Add(i);result.Add(null);continue;}
                    if(kind>2)throw new InvalidDataException("未知星球物体记录");
                    var e=new SceneEntry{Tag=labels.Read(r),Cell=r.ReadInt32(),X=r.ReadSingle(),Y=r.ReadSingle()};
                    if(kind==1){
                        e.Kind="item";e.Items=new[]{ReadStack(r)};e.Items[0].Tag=e.Tag;
                    }else{
                        e.Kind="building";e.Materials=new[]{labels.Read(r)};
                        e.Rotation=r.ReadInt32();e.Temp=r.ReadSingle();
                        int flags=r.ReadByte();
                        if(flags>15)throw new InvalidDataException("未知设备标志");
                        var d=new Equipment{Stores=NoStores};
                        if((flags&1)!=0)d.HP=r.ReadInt32();
                        if((flags&2)!=0)d.Enabled=r.ReadBoolean();
                        if((flags&4)!=0)d.Pipe=ReadStack(r);
                        if((flags&8)!=0)e.Links=r.ReadByte();
                        e.Device=d;
                    }
                    result.Add(e);
                }
                var extra=ReadJsonRows(r.BaseStream);
                if(extra==null || extra.Count!=missing.Count)throw new InvalidDataException("星球场景补充记录不匹配");
                for(int i=0;i<extra.Count;i++)result[missing[i]]=extra[i];
                return result;
            }
            private static List<SceneEntry> ReadJsonRows(Stream stream)
            {
                using(var input=new StreamReader(stream))
                using(var json=new JsonTextReader(input)){
                    json.MaxDepth=64;
                    return new JsonSerializer {TypeNameHandling=TypeNameHandling.None,CheckAdditionalContent=true,
                        MissingMemberHandling=MissingMemberHandling.Error}.Deserialize<List<SceneEntry>>(json);
                }
            }
        }
    }
}
