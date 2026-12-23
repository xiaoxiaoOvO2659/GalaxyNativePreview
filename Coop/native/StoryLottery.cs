using System;
using System.Collections.Generic;
using System.Linq;

namespace GalaxyCoop.Native
{
    internal static class StoryLottery
    {
        internal static HashSet<string> First(IEnumerable<string> selected,int seed){
            var ids=selected.Distinct(StringComparer.Ordinal).OrderBy(x=>x,StringComparer.Ordinal).ToArray();
            var rng=new Random(seed ^ 0x53746f72);
            for(int i=ids.Length-1;i>0;i--){
                int j=rng.Next(i+1);
                var tmp=ids[i];ids[i]=ids[j];ids[j]=tmp;
            }
            // With odd counts, either side can receive the extra story.
            int count=ids.Length/2+(ids.Length%2)*rng.Next(2);
            return new HashSet<string>(ids.Take(count),StringComparer.Ordinal);
        }
    }
}
