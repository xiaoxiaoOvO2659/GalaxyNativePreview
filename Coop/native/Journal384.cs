using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace GalaxyCoop.Native {
 public sealed partial class NativeMod {
    // Cache the accessor only. KSerialization still dispatches every callback,
    // reads the live value and writes it with the original type descriptor.
    [HarmonyPatch]
    private static class Journal384 {
        private sealed class Slot {
            internal int Hits;
            internal Func<object,object> Read;
        }
        [ThreadStatic] private static Dictionary<FieldInfo,Slot> slots;
        private static MethodBase TargetMethod(){
            var type=AccessTools.TypeByName("KSerialization.SerializationTemplate");
            return type==null?null:AccessTools.Method(type,"SerializeData",new[]{typeof(object),typeof(BinaryWriter)});
        }
        private static bool Prepare(){return TargetMethod()!=null;}
        private static Func<object,object> Compile(FieldInfo field){
            var owner=field.DeclaringType;
            var type=field.FieldType;
            if(owner==null || owner.Assembly!=typeof(SaveLoadRoot).Assembly || owner.ContainsGenericParameters ||
                field.IsStatic || field.IsLiteral || type.IsPointer || type.IsByRef ||
                field.GetRequiredCustomModifiers().Length!=0)return null;
            var method=new DynamicMethod("GTRead_"+field.Name,typeof(object),new[]{typeof(object)},owner,true);
            var il=method.GetILGenerator();
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(owner.IsValueType?OpCodes.Unbox:OpCodes.Castclass,owner);
            il.Emit(OpCodes.Ldfld,field);
            if(type.IsValueType)il.Emit(OpCodes.Box,type);
            il.Emit(OpCodes.Ret);
            return (Func<object,object>)method.CreateDelegate(typeof(Func<object,object>));
        }
        private static object ReadLive(FieldInfo field,object instance){
            if(writingJournal376==null || instance==null)return field.GetValue(instance);
            if(slots==null)slots=new Dictionary<FieldInfo,Slot>(2048);
            Slot slot;
            if(!slots.TryGetValue(field,out slot)){
                if(slots.Count>=8192 || field.DeclaringType==null || field.DeclaringType.Assembly!=typeof(SaveLoadRoot).Assembly)
                    return field.GetValue(instance);
                slots.Add(field,slot=new Slot());
            }
            if(slot.Read!=null){
                try{return slot.Read(instance);}
                catch(Exception){slot.Read=null;}
            }else if(slot.Hits<64 && ++slot.Hits==64){
                try{slot.Read=Compile(field);}
                catch(Exception){slot.Read=null;}
            }
            return field.GetValue(instance);
        }
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions){
            var code=instructions.ToList();
            var read=AccessTools.Method(typeof(FieldInfo),"GetValue",new[]{typeof(object)});
            if(read==null || code.Count(x=>x.Calls(read))!=1)return code;
            var op=code.First(x=>x.Calls(read));
            op.opcode=OpCodes.Call;
            op.operand=AccessTools.Method(typeof(Journal384),"ReadLive");
            return code;
        }
    }
 }
}
