$ErrorActionPreference='Stop'
$code=[IO.File]::ReadAllText("$PSScriptRoot/../native/SteamLobby.cs")
$start=$code.IndexOf('private readonly uint[] pathProbe=')
$body=$code.Substring($start,$code.IndexOf('private void Send(SteamPacket packet)',$start)-$start)
Add-Type -TypeDefinition @"
using System;
using System.IO;
using System.Collections.Generic;
public class LiveRoute339 {
    enum SteamPacketKind { Probe,ProbeReply }
    class SteamPacket {
        public ulong Lobby;public uint Sequence;public SteamPacketKind Kind;
        public SteamPacket(SteamPacketKind k,ulong room,uint seq,byte[] b){Kind=k;Lobby=room;Sequence=seq;}
    }
    class RoomPipe {
        public bool Ready=true,Busy=false;
        public RoomPipe(ulong room,ulong remote,bool host){}
    }
    static class Time {public static float realtimeSinceStartup;}
    struct User {public ulong m_SteamID;}
    User peer=new User{m_SteamID=7};
    Dictionary<User,RoomPipe> pipes=new Dictionary<User,RoomPipe>();
    bool IsHost=false,connected=true,roomSelected=false,classicSelected=false;
    ulong LobbyId=99;
    uint roomPing=0,serial;
    byte[] Empty=new byte[0];
    object pending=null;
    float lastContact=0,probeAt,nextClassic;
    uint NextSequence(){return ++serial;}
    void SendClassic(User id,SteamPacket p){}
    void SendTo(User id,SteamPacket p){}
    void TraceNet(string message){Console.WriteLine(message);}
    $body
    void Tick(float t){Time.realtimeSinceStartup=t;MaintainRoute(t);}
    void Echo(int i){
        var p=new SteamPacket(SteamPacketKind.ProbeReply,LobbyId,pathProbe[i],Empty);
        if(!PathReply(p,i==1) || PathReply(p,i==1))throw new Exception("reply correlation");
    }
    public void Run(){
        ResetPaths();Tick(8);Echo(1);pending=new object();Tick(9);
        if(classicSelected)throw new Exception("pending");
        pending=null;Tick(10);
        if(!classicSelected)throw new Exception("legacy");
        Tick(23);Tick(24);
        if(!roomSelected)throw new Exception("lobby");
        Tick(30);Echo(0);Tick(35);Echo(0);Tick(36);
        if(!roomSelected)throw new Exception("early");
        Tick(40);Echo(0);Tick(41);
        if(roomSelected || classicSelected || probeAt!=41 || nextClassic!=41)throw new Exception("upgrade");
    }
}
"@
[LiveRoute339]::new().Run()
'PASS route selection with simulated probes, pending request, duplicate response and promotion'