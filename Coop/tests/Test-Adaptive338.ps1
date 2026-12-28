# Exercise the production scheduling methods with a deterministic clock.
$ErrorActionPreference='Stop'
$src="$PSScriptRoot/../native"
function Get-GTMethodBlock([string]$file,[string]$start,[string]$end){
    $s=[IO.File]::ReadAllText("$src/$file.cs")
    $a=$s.IndexOf($start)
    $b=$s.IndexOf($end,$a+1)
    if($a -lt 0 -or $b -lt 0){throw $start}
    $s.Substring($a,$b-$a)
}
$types=Get-GTMethodBlock ViewPlan 'internal const int SolidLayer' 'internal sealed class ViewBook'
$timers=Get-GTMethodBlock ViewPlan 'private sealed class TimerSet' 'private int lastWorld'
$due=Get-GTMethodBlock ViewPlan 'private int Due(' 'private void ViewTick'
$network=Get-GTMethodBlock Adaptive 'private readonly int[] pressure' 'public sealed partial class SteamLobby'
$network=$network.Substring(0,$network.LastIndexOf('    }'))
$code=@"
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
public class Probe338 {
    static class OpeningProtocol {public const int SeatCapacity=byte.MaxValue;}
    const int me=0,Size=4,Mark=1;
    static int SeatOf(int m,int id){return id;}
    bool LobbyRoute(int peer){return peer==3;}
    class LocaleGT {public static bool Auto=true;}
    class Time {public static float realtimeSinceStartup=0;}
    class ClusterManager {public static ClusterManager Instance=new ClusterManager();public int activeWorldId=1;}
    class GameClock {public static GameClock Instance=new GameClock();public double GetTimeAsDouble(){return 0;}}
    class Views {public static ViewRule r=new ViewRule();public static ViewRule Rule(int id){return r;}}
    $types
    $timers
    $due
    $network
    public void Run(){
        ObserveDelay(1,1200);ObserveDelay(2,1200);
        ObserveDelay(7,148);if(RecentDelay(7)!=148 || RecentDelay(6)!=0)throw new Exception("seat RTT");
        measuredAt[7]-=16L*System.Diagnostics.Stopwatch.Frequency;if(RecentDelay(7)!=0)throw new Exception("stale RTT");
        var rule=Views.r;rule.Hz=8;rule.Mask=127;rule.Gap[6]=-1;
        if(Due(1,false,true)!=63 || Due(2,false,true)!=63)throw new Exception("manual layer");
        if(Timer(1).Due[0]!=30 || Timer(1).Due[2]!=60 || Timer(2).Due[0]!=240)throw new Exception("foreground/background");
        Timer(2).Manual=true;
        if(Due(2,false,true)!=127 || Timer(2).Manual)throw new Exception("refresh");
        for(int k=0;k<10;k++)ObserveDelay(1,50);
        if(EffectiveHz(1,1)!=8 || EffectiveHz(2,2)!=2 || EffectiveHz(3,3)!=5)throw new Exception("independent links");
        LocaleGT.Auto=false;
        if(EffectiveHz(2,2)!=8 || EffectiveHz(3,3)!=8)throw new Exception("manual");
        rule.Mode=2;
        if(Due(3,false,true)!=0)throw new Exception("manual scheduling");
    }
}
"@
Add-Type -TypeDefinition $code
[Probe338]::new().Run()
'Adaptive scheduler OK'