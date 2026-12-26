using System;
using System.Reflection;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace GalaxyCoop.Native {
 public sealed partial class NativeMod {
    // Stable profile salt for protocol 74. Never derive it from a player's binary.
    private const string ProfileSalt="41e84cff-1b2c-485b-a1a3-f7235d6240d6";
    private static readonly List<string> skippedHooks=new List<string>();
    private static string buildDecision="unchecked", moduleId="?";
    internal static uint runtimeBuild;
    internal static string BuildLabel {get{return runtimeBuild==0?"?":runtimeBuild.ToString();}}
    internal static string BuildReport {
        get{return "game="+BuildLabel+" baseline="+WorldProtocol.Build+" mvid="+moduleId+
            " mvidMatch="+(moduleId==ProfileSalt)+" decision="+buildDecision+
            " skippedHooks="+skippedHooks.Count+" profile="+PairProtocol.Profile.ToString("X16");}
    }
    internal static string HookReport {get{return string.Join("\r\n",skippedHooks.ToArray());}}
    private static void HookError(string name,Exception e){
        var reason=e.GetBaseException();
        string line=name+" "+reason.GetType().Name+" "+reason.Message;
        skippedHooks.Add(line);
        Debug.LogWarning("[Galaxy Compatibility] "+line);
    }
    private static void InstallHooks(Harmony harmony){
        Type[] types;
        try{types=typeof(NativeMod).Assembly.GetTypes();}
        catch(ReflectionTypeLoadException e){
            types=e.Types;
            foreach(var ex in e.LoaderExceptions)if(ex!=null)HookError("type",ex);
        }
        foreach(var t in types){
            if(t==null)continue;
            try{
                if(t.IsDefined(typeof(HarmonyPatch),false))harmony.CreateClassProcessor(t).Patch();
            }catch(Exception e){HookError(t.FullName,e);}
        }
    }
    private static void DetectBuild(){
        uint number=0;
        string id="?";
        var assembly=typeof(Game).Assembly;
        // ChangeList is const. A direct C# reference inlines the compiler's build.
        try{number=Convert.ToUInt32(assembly.GetType("KleiVersion",true).GetField("ChangeList",
            BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static).GetValue(null));}
        catch(Exception e){Debug.LogWarning("[Galaxy] ChangeList "+e.GetType().Name);}
        try{id=assembly.ManifestModule.ModuleVersionId.ToString();}
        catch(Exception e){Debug.LogWarning("[Galaxy] MVID "+e.GetType().Name);}
        AssessBuild(number,id);
    }
    private static void AssessBuild(uint number,string id){
        if(buildDecision=="unchecked" || runtimeBuild!=number)
            buildDecision=number==WorldProtocol.Build?"baseline":"pending";
        runtimeBuild=number;moduleId=id;
        UpdateSetup();
        Debug.Log("[Galaxy Compatibility] "+BuildReport);
    }
    private static void UpdateSetup(){
        SetupIssue=!DlcManager.IsExpansion1Active()?"请启用眼冒金星，重启游戏。":
            buildDecision=="pending" || buildDecision=="offline"?"请在联机面板确认游戏版本风险":null;
    }
    private static void DecideBuild(bool accept){
        buildDecision=accept?"accepted":"offline";
        UpdateSetup();
        Debug.Log("[Galaxy Compatibility] "+BuildReport);
    }
    internal static bool BuildDialog(SteamLobby ui,Rect area,bool open){
        if(!DlcManager.IsExpansion1Active() || !(buildDecision=="pending" || (buildDecision=="offline" && open)))return false;
        ui.Card(area);
        float x=area.x+22,y=area.y+12,w=area.width-44;
        ui.Caption(new Rect(x,y,w,36),"联机前确认游戏版本",1,19);
        ui.Caption(new Rect(x,y+40,w,32),LocaleGT.T("本机游戏构建")+"  "+BuildLabel+"     /     "+LocaleGT.T("测试构建")+"  "+WorldProtocol.Build,2,16);
        ui.Caption(new Rect(x,y+76,w,88),"当前版本未经验证。部分功能可能不可用，读档或交割可能失败。建议先备份存档。选择离线后，可重新打开联机面板再决定。",0,15);
        if(ui.KeyButton(new Rect(x,y+174,200,40),"保持离线")){DecideBuild(false);ui.CloseBuildPanel();}
        if(ui.KeyButton(new Rect(x+216,y+174,w-216,40),"继续联机",true,true))DecideBuild(true);
        return true;
    }
 }
}
