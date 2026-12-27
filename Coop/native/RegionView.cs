using System;
using System.IO;
using System.Collections.Generic;
namespace GalaxyCoop.Native {
 // Runs on immutable decoded V6 payloads only. No additional baseline or wire dependency.
 internal sealed class RegionView {
    internal const int Edge=32;
    private readonly int cols;
    private readonly int[] spans;
    private readonly bool[] changed;
    internal int Total,Skipped;
    private RegionView(int w,int h){
        cols=(w+Edge-1)/Edge;
        Total=cols*((h+Edge-1)/Edge);
        spans=new int[cols*h];changed=new bool[Total];
    }
    internal int Skip(int x,int y){
        int c=x/Edge;
        return changed[y/Edge*cols+c]?0:spans[y*cols+c];
    }
    static int Read(byte[] a,int p){return BitConverter.ToInt32(a,p);}
    static Dictionary<int,int> Index(byte[] a){
        var result=new Dictionary<int,int>();
        if(Read(a,0)!=0x36574556)throw new InvalidDataException();
        int n=Read(a,4),pos=8;
        if(n<0 || n>255)throw new InvalidDataException();
        for(int k=0;k<n;k++){
            int id=Read(a,pos),len=Read(a,pos+4);pos+=8;
            if(len<17 || len>a.Length-pos || Read(a,pos)!=0x38504E4F || Read(a,pos+4)!=id)throw new InvalidDataException();
            result.Add(id,pos);pos+=len;
        }
        return result;
    }
    static int Advance(byte[] b,int p,int stop,int cells,int stride){
        for(int i=0;i<cells;i++){
            if(p>=stop || b[p]>2)throw new InvalidDataException();
            p+=b[p]==1?stride:1;
        }
        if(p>stop)throw new InvalidDataException();
        return p;
    }
    static bool Equal(byte[] a,int p,byte[] b,int q,int n){
        for(;n>=8;n-=8,p+=8,q+=8)if(BitConverter.ToInt64(a,p)!=BitConverter.ToInt64(b,q))return false;
        for(;n>0;n--)if(a[p++]!=b[q++])return false;
        return true;
    }
    internal static Dictionary<int,RegionView> Compare(byte[] a,byte[] b){
        if(a==null || b==null)return null;
        try{
            var previous=Index(a);
            var maps=new Dictionary<int,RegionView>();
            foreach(var item in Index(b)){
                int p,q=item.Value;
                if(!previous.TryGetValue(item.Key,out p) || !Equal(a,p,b,q,17))continue;
                int w=Read(b,q+8),h=Read(b,q+12),mask=b[q+16];
                if((mask&3)==0 || w<1 || h<1 || w>4096 || h>4096 || (long)w*h>Read(b,q-4)-17)continue;
                int endA=p+Read(a,p-4),endB=q+Read(b,q-4),stride=(mask&4)!=0?20:11;
                p+=17;q+=17;
                var map=new RegionView(w,h);
                for(int y=0;y<h;y++)for(int x=0;x<w;x+=Edge){
                    int count=Math.Min(Edge,w-x),i=y/Edge*map.cols+x/Edge;
                    int u=Advance(a,p,endA,count,stride),v=Advance(b,q,endB,count,stride);
                    map.spans[y*map.cols+x/Edge]=v-q;
                    if(!map.changed[i] && (u-p!=v-q || !Equal(a,p,b,q,v-q)))map.changed[i]=true;
                    p=u;q=v;
                }
                foreach(bool dirty in map.changed)if(!dirty)map.Skipped++;
                if(map.Skipped>0)maps.Add(item.Key,map);
            }
            return maps;
        }catch(ArgumentException){return null;}catch(InvalidDataException){return null;}
    }
 }
}
