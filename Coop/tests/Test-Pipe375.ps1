# Exercise the exact production slicing and arrival rollback paths with faulting storage.
$ErrorActionPreference="Stop"
$src=[IO.File]::ReadAllText("$PSScriptRoot/../native/FourWarp.cs")
function Get-PipeBlock([string]$from,[string]$until){
    $i=$src.IndexOf($from)
    $j=$src.IndexOf($until,$i)
    if($i -lt 0 -or $j -lt $i){throw "missing $from"}
    $src.Substring($i,$j-$i)
}
$send=Get-PipeBlock 'private byte[] EncodeBin' 'private void DispatchFrom'
$arrive=Get-PipeBlock 'var prior=new List<GameObject>[3]' 'Debug.Log("[Galaxy Warp] pipes received'
Add-Type -TypeDefinition @"
using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using GameObject=System.Int32;
using RouteIds=System.Int32;
public class PipeTest375 {
    class Storage{
        public List<int> items=new List<int>();
        public float MassStored(){return items.Sum();}
    }
    class Stack{public int Mass;}
    static class Grid{public static int PosToCell(int x){return x;}}
    class Node{public int Receiver=0;}
    bool fail;
    byte[] EncodeCargo(Storage bin,bool loaded,int route){
        if(fail)throw new IOException();
        return bin.items.Select(x=>(byte)x).ToArray();
    }
    static void DrainCargo(Storage bin){bin.items.Clear();}
    static bool ViewFault(Exception e){return e is IOException;}
    static void IsolateArrival370(Exception e){}
    void PutCargo(Storage bin,int cell,Stack stack){
        bin.items.Add(stack.Mass);
        if(fail && stack.Mass==3)throw new IOException();
    }
    $send
    bool Receive(Storage[] bins){
        var node=new Node();
        var parts=Enumerable.Range(1,3).Select(n=>new[]{new Stack{Mass=n}}).ToArray();
        $arrive
        return true;
    }
    public void Check(){
        var b=new Storage();b.items.AddRange(Enumerable.Range(1,180));
        fail=true;
        try{EncodeBin(b,0);throw new Exception("missing failure");}catch(IOException){}
        if(!b.items.SequenceEqual(Enumerable.Range(1,180)))throw new Exception("changed on failure");
        fail=false;
        if(!EncodeBin(b,0).Select(n=>(int)n).SequenceEqual(Enumerable.Range(1,128)))throw new Exception("head");
        DrainBin(b);
        if(!b.items.SequenceEqual(Enumerable.Range(129,52)))throw new Exception("tail");
        var bins=Enumerable.Range(0,3).Select(i=>new Storage{items={100}}).ToArray();
        fail=true;
        if(Receive(bins) || bins.Any(s=>!s.items.SequenceEqual(new[]{100})))throw new Exception("rollback");
        fail=false;
        if(!Receive(bins) || !bins.Select(s=>s.MassStored()).SequenceEqual(new float[]{101,102,103}))throw new Exception("append");
    }
}
"@
[PipeTest375]::new().Check()
'PASS: 180 stacks, encode failure, FIFO split, failed third bin rollback, retry with old stock'
