using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using Newtonsoft.Json;
using UnityEngine;

namespace GalaxyCoop.Native {
 public sealed partial class NativeMod {
  private sealed partial class PairRoom {
   // Bind exclusively to fields declared on the local prefab. The wire carries no CLR types.
   private sealed class Extension {
    public string Schema;
    public string[] Values;
   }
   private static readonly Dictionary<Type,FieldInfo[]> fieldsByType=new Dictionary<Type,FieldInfo[]>();
   private static FieldInfo[] SavedFields(Type t){
    FieldInfo[] fields;
    if(fieldsByType.TryGetValue(t,out fields))return fields;
    var list=new List<FieldInfo>();
    for(var c=t;c!=null && c.Assembly!=typeof(Game).Assembly && c.Assembly!=typeof(KMonoBehaviour).Assembly && c!=typeof(MonoBehaviour);c=c.BaseType){
     var attr=c.GetCustomAttributesData().FirstOrDefault(x=>x.AttributeType.Name=="SerializationConfig");
     bool all=attr!=null && attr.ConstructorArguments.Count>0 && Enum.GetName(attr.ConstructorArguments[0].ArgumentType,attr.ConstructorArguments[0].Value)=="OptOut";
     foreach(var f in c.GetFields(BindingFlags.DeclaredOnly|BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic)){
      if(f.IsNotSerialized || !(all && f.IsPublic || f.IsDefined(typeof(KSerialization.Serialize),false)))continue;
      var type=f.FieldType;
      if(type.IsArray && type.GetArrayRank()==1)type=type.GetElementType();
      else if(type.IsGenericType && type.GetGenericTypeDefinition()==typeof(List<>))type=type.GetGenericArguments()[0];
      if(f.IsInitOnly || !(type.IsEnum || type==typeof(string) || type.IsPrimitive && type!=typeof(IntPtr) && type!=typeof(UIntPtr)))
       return fieldsByType[t]=null;
      list.Add(f);
     }
    }
    return fieldsByType[t]=list.OrderBy(f=>f.DeclaringType.FullName+"."+f.Name,StringComparer.Ordinal).ToArray();
   }
   private static Extension StateFields(GameObject o,Extension incoming=null,bool apply=false,bool schemaOnly=false){
    var names=new List<string>();
    var values=new List<string>();
    var writes=new List<System.Action>();
    foreach(var mb in o.GetComponents<MonoBehaviour>()){
     if(mb==null || !(mb is ISaveLoadable))continue;
     var t=mb.GetType();
     if(t.Assembly==typeof(Game).Assembly || t.Assembly==typeof(KMonoBehaviour).Assembly)continue;
     var fields=SavedFields(t);
     if(fields==null)throw new InvalidDataException("扩展组件包含不支持的引用或字段 "+t.FullName);
     names.Add(t.Assembly.GetName().Name+"@"+t.Assembly.GetName().Version+":"+t.FullName);
     foreach(var f in fields){
      names.Add(f.DeclaringType.FullName+"."+f.Name+":"+f.FieldType.FullName);
      if(schemaOnly)continue;
      if(values.Count>=256)throw new InvalidDataException("扩展字段过多");
      if(incoming!=null && (incoming.Values==null || values.Count>=incoming.Values.Length))throw new InvalidDataException("缺少扩展字段");
      string raw=incoming==null?JsonConvert.SerializeObject(f.GetValue(mb),ItemFormat):incoming.Values[values.Count];
      if(raw==null || raw.Length>65536)throw new InvalidDataException("扩展字段过大");
      values.Add(raw);
      if(incoming!=null){
       var value=JsonConvert.DeserializeObject(raw,f.FieldType,ItemFormat);
       if(JsonConvert.SerializeObject(value,ItemFormat)!=raw)throw new InvalidDataException("扩展字段格式不匹配 "+f.Name);
       if(apply){var target=mb;var field=f;writes.Add(()=>field.SetValue(target,value));}
      }
     }
    }
    var schema=string.Join("|",names);
    if(incoming!=null && (schema!=incoming.Schema || incoming.Values==null || incoming.Values.Length!=values.Count))
     throw new InvalidDataException("扩展组件结构不匹配 "+o.name);
    foreach(var write in writes)write();
    return names.Count==0?null:new Extension{Schema=schema,Values=values.ToArray()};
   }
   private static Extension PreviewFields(GameObject obj){
    try{return StateFields(obj);}catch(InvalidDataException){return null;}
   }
  }
 }
}
