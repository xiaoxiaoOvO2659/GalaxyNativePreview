using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace GalaxyCoop.Native {
 public sealed partial class NativeMod {
    // Only cache type metadata during a single GT journal. Never retain components,
    // serialized state or payload buffers. Save callbacks and their order stay native.
    [HarmonyPatch]
    private static class Journal383 {
        private sealed class TypeInfo383 {
            internal bool Skip;
            internal byte[] Name;
        }
        [ThreadStatic] private static Dictionary<Type,TypeInfo383> cache;
        internal static void End(){cache=null;}
        private static MethodBase TargetMethod(){
            return AccessTools.Method(typeof(SaveLoadRoot),"SaveWithoutTransform",new[]{typeof(BinaryWriter)});
        }
        private static bool Prepare(){return TargetMethod()!=null;}
        private static bool Defined(MemberInfo obj,Type attribute,bool inherit){
            var t=obj as Type;
            if(writingJournal376==null || t==null || inherit || attribute!=typeof(SkipSaveFileSerialization))
                return obj.IsDefined(attribute,inherit);
            if(cache==null)cache=new Dictionary<Type,TypeInfo383>(256);
            TypeInfo383 info;
            if(!cache.TryGetValue(t,out info)){
                info=new TypeInfo383{Skip=t.IsDefined(attribute,false)};
                cache.Add(t,info);
            }
            return info.Skip;
        }
        private static void Name(BinaryWriter writer,Type t){
            TypeInfo383 info;
            if(cache==null || !cache.TryGetValue(t,out info)){
                KSerialization.IOHelper.WriteKleiString(writer,t.ToString());return;
            }
            if(info.Name==null){
                using(var stream=new MemoryStream())
                using(var temp=new BinaryWriter(stream)){
                    KSerialization.IOHelper.WriteKleiString(temp,t.ToString());
                    temp.Flush();info.Name=stream.ToArray();
                }
            }
            writer.Write(info.Name,0,info.Name.Length);
        }
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions){
            var code=instructions.ToList();
            var defined=AccessTools.Method(typeof(MemberInfo),"IsDefined",new[]{typeof(Type),typeof(bool)});
            var getType=AccessTools.Method(typeof(object),"GetType",Type.EmptyTypes);
            var text=AccessTools.Method(typeof(object),"ToString",Type.EmptyTypes);
            var write=AccessTools.Method(typeof(KSerialization.IOHelper),"WriteKleiString",new[]{typeof(BinaryWriter),typeof(string)});
            if(defined==null || write==null || code.Count(x=>x.Calls(defined))!=2)return code;
            int pos=-1;
            for(int i=2;i<code.Count;i++){
                if(!code[i].Calls(write) || !code[i-1].Calls(text) || !code[i-2].Calls(getType))continue;
                if(pos>=0 || code[i].labels.Count!=0 || code[i-1].labels.Count!=0)return code;
                pos=i;
            }
            if(pos<0)return code;
            foreach(var op in code)if(op.Calls(defined)){
                op.opcode=OpCodes.Call;op.operand=AccessTools.Method(typeof(Journal383),"Defined");
            }
            code[pos-1].opcode=OpCodes.Nop;code[pos-1].operand=null;
            code[pos].operand=AccessTools.Method(typeof(Journal383),"Name");
            return code;
        }
    }
 }
}
