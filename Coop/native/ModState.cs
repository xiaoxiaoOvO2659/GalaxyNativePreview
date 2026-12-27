using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using Newtonsoft.Json;
using UnityEngine;

namespace GalaxyCoop.Native {
 // Register before entering a colony. IDs and revisions are carried by the existing schema.
 public static class GalaxyContent {
    // Register a standalone animated POI prefab on both ends before loading a world.
    private static readonly HashSet<string> siteViews=new HashSet<string>(StringComparer.Ordinal);
    public static void RegisterSiteView(string prefabId){
        if(string.IsNullOrWhiteSpace(prefabId))throw new ArgumentException("prefabId");
        lock(siteViews)siteViews.Add(prefabId);
    }
    internal static bool HasSiteView(string tag){lock(siteViews)return siteViews.Contains(tag);}
    internal sealed class Handler {
        internal string Contract;
        internal Func<MonoBehaviour,string> Capture;
        internal Func<string,bool> Validate;
        internal Action<MonoBehaviour,string> Restore;
    }
    private static int generation;
    internal static int Generation {get{lock(registry)return generation;}}
    private static readonly Dictionary<Type,Dictionary<string,Handler>> readers=new Dictionary<Type,Dictionary<string,Handler>>();
    // Only trusted local code chooses which older payload revisions it can read.
    public static void RegisterReader<T>(int revision,Func<string,bool> validate,Action<T,string> restore) where T:MonoBehaviour {
        lock(registry){
            Handler current;
            if(!registry.TryGetValue(typeof(T),out current) || revision<1 || validate==null || restore==null)
                throw new ArgumentException("Register a current adapter before a legacy reader");
            int colon=current.Contract.LastIndexOf(':');
            if(revision>=int.Parse(current.Contract.Substring(colon+1)))throw new ArgumentException("Expected older content revision");
            string key=current.Contract.Substring(0,colon+1)+revision;
            Dictionary<string,Handler> map;
            if(!readers.TryGetValue(typeof(T),out map))readers[typeof(T)]=map=new Dictionary<string,Handler>();
            map.Add(key,new Handler{Contract=key,Validate=validate,Restore=(m,s)=>restore((T)m,s)});
            generation++;
        }
    }
    public static void NotifyContentReady(){lock(registry)generation++;}
    internal static Handler Reader(Type type,string key){
        lock(registry){
            Dictionary<string,Handler> map;Handler handler;
            if(readers.TryGetValue(type,out map) && map.TryGetValue(key,out handler))return handler;
            throw new InvalidDataException("No reader for "+type.Name);
        }
    }
    private static readonly Dictionary<Type,Handler> registry=new Dictionary<Type,Handler>();
    public static void Register<T>(string id,int revision,Func<T,string> capture,Func<string,bool> validate,Action<T,string> restore) where T:MonoBehaviour {
        if(string.IsNullOrEmpty(id) || id.Length>96 || id.Any(c=>!char.IsLetterOrDigit(c) && "._-".IndexOf(c)<0) ||
           revision<1 || capture==null || validate==null || restore==null || typeof(T).Assembly==typeof(Game).Assembly)
            throw new ArgumentException("Invalid Galaxy content adapter");
        string key="adapter:"+id+":"+revision;
        lock(registry){
            if(registry.ContainsKey(typeof(T)) || registry.Values.Any(v=>v.Contract==key))throw new ArgumentException("Duplicate Galaxy content adapter");
            registry.Add(typeof(T),new Handler{Contract=key,Capture=m=>capture((T)m),Validate=validate,Restore=(m,s)=>restore((T)m,s)});generation++;
        }
    }
    internal static Handler Find(Type type){Handler adapter;lock(registry)return registry.TryGetValue(type,out adapter)?adapter:null;}
 }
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
    if(incoming!=null && (incoming.Schema==null || incoming.Schema.Length>131072))throw new InvalidDataException("Invalid extension schema");
    string[] contracts=incoming==null?null:incoming.Schema.Split('|');
    var names=new List<string>();
    var values=new List<string>();
    var checks=new List<System.Action>();
    var writes=new List<System.Action>();
    foreach(var mb in o.GetComponents<MonoBehaviour>()){
     if(mb==null)continue;
     var adapter=GalaxyContent.Find(mb.GetType());
     if(adapter!=null){
      if(contracts!=null && names.Count<contracts.Length && contracts[names.Count]!=adapter.Contract)
       adapter=GalaxyContent.Reader(mb.GetType(),contracts[names.Count]);
      names.Add(adapter.Contract);
      if(schemaOnly)continue;
      try{
       if(values.Count>=256 || (incoming!=null && (incoming.Values==null || values.Count>=incoming.Values.Length)))throw new InvalidDataException();
       var payload=incoming==null?adapter.Capture(mb):incoming.Values[values.Count];
       if(payload==null || payload.Length>65536)throw new InvalidDataException();
       checks.Add(()=>{try{if(!adapter.Validate(payload))throw new InvalidDataException();}
        catch(Exception error){throw new InvalidDataException("Unsupported content: "+adapter.Contract,error);}});
       values.Add(payload);
       if(incoming!=null && apply){var obj=mb;writes.Add(()=>{try{adapter.Restore(obj,payload);}catch(Exception ex){
           if(!ViewFault(ex))throw;
           throw new InvalidDataException("Adapter restore failed: "+adapter.Contract,ex);
       }});}
      }catch(Exception ex){throw new InvalidDataException("Unsupported content: "+adapter.Contract,ex);}
      continue;
     }
     if(!(mb is ISaveLoadable))continue;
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
    foreach(var check in checks)check();
    foreach(var write in writes)write();
    return names.Count==0?null:new Extension{Schema=schema,Values=values.ToArray()};
   }
   private static Extension PreviewFields(GameObject obj){
    try{return StateFields(obj);}catch(Exception ex){ViewWarning("preview extension",ex);return null;}
   }
  }
 }
}
