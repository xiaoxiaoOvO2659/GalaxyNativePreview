using System;
using System.Linq;

namespace GalaxyCoop.Native {
    // Ordering and ownership of worlds can change. Persist the actual edges
    // once, from the same locked choice that produced the initial worlds.
    internal static class WarpPairs {
        internal static int[] AtStart(int[] homes,System.Numerics.BigInteger first){
            if(homes.Length<4)return null; // keep vanilla discovery for a single pair
            if(first==0)return new int[0];
            if(first<0 || first>=(System.Numerics.BigInteger.One<<homes.Length) || homes.Count(x=>x>=0)!=homes.Length || homes.Distinct().Count()!=homes.Length ||
                Enumerable.Range(0,homes.Length).Count(i=>(first & (System.Numerics.BigInteger.One<<i))!=0)!=2)
                throw new InvalidOperationException("传送器配对与存档不符，仅暂停该路线");
            return Enumerable.Range(0,homes.Length).OrderByDescending(i=>(first & (System.Numerics.BigInteger.One<<i))!=0).Take(homes.Length/2*2).Select(i=>homes[i]).ToArray();
        }
        // Only a two-home save has an unambiguous missing partner. An explicit
        // empty list means disabled and must never be treated as a missing list.
        internal static bool SingleLocal(int[] homes,int[] pairs,int[] scanned,int local){
            return pairs==null && homes!=null && homes.Length==2 && homes[0]!=homes[1] &&
                homes.All(id=>id>=0 && id<255) && scanned.Length==1 && scanned[0]==local &&
                Array.IndexOf(homes,local)>=0;
        }
        internal static bool Valid(int[] homes,int[] pairs){
            return pairs!=null && (pairs.Length==0 || pairs.Length>=2 && pairs.Length%2==0 && pairs.Length<=homes.Length &&
                pairs.Distinct().Count()==pairs.Length && pairs.All(id=>id>=0 && Array.IndexOf(homes,id)>=0));
        }
        internal static int To(int[] pairs,int from){
            int i=from<0 || pairs==null?-1:Array.IndexOf(pairs,from);
            return i<0 || (i^1)>=pairs.Length?-1:pairs[i^1];
        }
    }
}
