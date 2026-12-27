using System;
using System.Linq;

namespace GalaxyCoop.Native {
    // Ordering and ownership of worlds can change. Persist the actual edges
    // once, from the same locked choice that produced the four home worlds.
    internal static class WarpPairs {
        internal static int[] AtStart(int[] homes,int first){
            if(homes.Length!=4)return null; // keep vanilla discovery for a single pair
            if(first==0)return new int[0];
            if(first<0 || first>15 || homes.Count(x=>x>=0)!=4 || homes.Distinct().Count()!=4 ||
                Enumerable.Range(0,4).Count(i=>(first & (1<<i))!=0)!=2)
                throw new InvalidOperationException("传送器配对与存档不符，仅暂停该路线");
            return Enumerable.Range(0,4).OrderByDescending(i=>(first & (1<<i))!=0).Select(i=>homes[i]).ToArray();
        }
        internal static bool Valid(int[] homes,int[] pairs){
            return pairs!=null && (pairs.Length==0 || pairs.Length==4 && homes.Length==4 &&
                pairs.Distinct().Count()==4 && pairs.All(id=>id>=0 && Array.IndexOf(homes,id)>=0));
        }
        internal static int To(int[] pairs,int from){
            int i=from<0 || pairs==null?-1:Array.IndexOf(pairs,from);
            return i<0 || (i^1)>=pairs.Length?-1:pairs[i^1];
        }
    }
}
