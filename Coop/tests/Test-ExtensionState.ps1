#requires -Version 7.4
$ErrorActionPreference='Stop'
$lib=Join-Path ([IO.Path]::GetTempPath()) ('gt-schema-'+[guid]::NewGuid().ToString('N')+'.dll')
Add-Type -OutputAssembly $lib -TypeDefinition @"
namespace KSerialization {public sealed class Serialize:System.Attribute{}}
public class Game {}
public interface ISaveLoadable {}
public class KMonoBehaviour:UnityEngine.MonoBehaviour {}
namespace UnityEngine {
 public class MonoBehaviour {}
 public class GameObject {
  public string name="item";
  public MonoBehaviour[] Components;
  public T[] GetComponents<T>(){return (T[])(object)Components;}
 }
}
"@
[void][Reflection.Assembly]::LoadFrom($lib)
$source=[IO.File]::ReadAllText("$PSScriptRoot/../native/ModState.cs")
$source+=@"

namespace GalaxyCoop.Native {
 public sealed partial class NativeMod {
  private sealed partial class PairRoom {
   static readonly JsonSerializerSettings ItemFormat=new JsonSerializerSettings { TypeNameHandling=TypeNameHandling.None };
   class Sample:KMonoBehaviour,ISaveLoadable {
    [KSerialization.Serialize] public int Level=1;
    [KSerialization.Serialize] public List<int> Values=new List<int>{2,3};
    [KSerialization.Serialize] public string[] Names=new[]{"a","b"};
    public int Local=9;
   }
   class Ref:KMonoBehaviour,ISaveLoadable {
    [KSerialization.Serialize] public GameObject Node=new GameObject();
   }
   static void Reject(System.Action action){
    try{action();}catch(InvalidDataException){return;}
    throw new Exception("Unexpected acceptance");
   }
   internal static void Test(){
    var a=new Sample{Level=37,Local=2};
    var b=new Sample();
    var obj=new GameObject{Components=new MonoBehaviour[]{a}};
    var state=StateFields(obj);
    obj.Components[0]=b;
    StateFields(obj,state,true);
    if(b.Level!=37 || b.Local!=9 || b.Names[1]!="b" || b.Values[1]!=3 || b.Values==a.Values)throw new Exception("Round trip");
    b.Level=17;
    state.Schema+="X";
    Reject(()=>StateFields(obj,state,true));
    if(b.Level!=17)throw new Exception("Partial write");
    Reject(()=>StateFields(new GameObject{Components=new MonoBehaviour[]{new Ref()}}));
    GalaxyContent.Register<Ref>("test.inventory",1,x=>x.Node.name,s=>s=="ore",(x,s)=>x.Node.name=s);
    var custom=new Ref();custom.Node.name="ore";obj.Components[0]=custom;
    var packet=StateFields(obj);custom.Node.name="empty";
    StateFields(obj,packet);
    if(custom.Node.name!="empty")throw new Exception("Preflight mutation");
    packet.Schema+="X";Reject(()=>StateFields(obj,packet,true));
    if(custom.Node.name!="empty")throw new Exception("Mismatched adapter applied");
    packet.Schema="adapter:test.inventory:1";StateFields(obj,packet,true);
    if(custom.Node.name!="ore")throw new Exception("Adapter restore");
    packet.Values[0]="invalid";Reject(()=>StateFields(obj,packet,true));
    obj.Components[0]=b;
    b.Names=new[]{new string('a',65537)};
    Reject(()=>StateFields(obj));
   }
  }
  public static void Run(){PairRoom.Test();}
 }
}
"@
Add-Type -CompilerOptions "/nowarn:1701,SYSLIB0050" -TypeDefinition $source -ReferencedAssemblies (@((Get-ChildItem "$PSHOME/ref/*.dll").FullName)+$lib+"$PSHOME/Newtonsoft.Json.dll")
[GalaxyCoop.Native.NativeMod]::Run()
'PASS scalar, array, list, local-only, schema mismatch, atomic rejection, object reference and length limit'
