using System;
using System.Linq;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
namespace GalaxyCoop.Native {
 public sealed partial class NativeMod {
    private static void RememberReserves110(SubscribedPlanet m){
        if(m.ReserveIds!=null && m.ReserveIds.Length!=0 && m.ReserveHistory110==null)
            m.ReserveHistory110=m.ReserveIds.ToArray();
    }
    private static bool WasReserve110(SubscribedPlanet m,int id){
        return id>=0 && (Reserved387(m,id) || (m.ReserveHistory110!=null && m.ReserveHistory110.Contains(id)));
    }
    private static int[] WarpEligible110(SubscribedPlanet m){
        if(m.ReserveHistory110==null || m.FourOwners==null)return m.FourHomes;
        return m.FourHomes.Concat(m.FourOwners.Keys.Where(id=>WasReserve110(m,id))).ToArray();
    }
    private sealed partial class FourSession {
        internal bool Enrolling110(int id){
            return (pending389!=null && pending389.World==-3-id) || (change!=null && change.World==-3-id) ||
                (waiting390!=null && waiting390.Length>2 && waiting390[2]==id.ToString());
        }
        private void RegisterReserves110(){
            RememberReserves110(Mark);
            if(Mark.ReserveIds==null || Mark.ReserveHistory110==null)return;
            if(Mark.ReserveIds.Any(Mark.FourOwners.ContainsKey))
                Mark.ReserveIds=Mark.ReserveIds.Where(id=>!Mark.FourOwners.ContainsKey(id)).ToArray();
            if(Mark.ReservePairs!=null){
                Mark.FourWarpPairs=ActiveEdges387(WarpEligible110(Mark),Mark.ReservePairs);probe=0;
            }
        }
        private int Incumbent110(int id){
            int k=Array.IndexOf(Mark.FourHomes,id),seat;
            return k>=0?Mark.FourRulers[k]:Mark.FourOwners.TryGetValue(id,out seat)?seat:-1;
        }
        private bool ChallengedHome110(int id){
            return WasReserve110(Mark,id) && Mark.FourHomes.Contains(id);
        }
        private bool OwnCopy110(int id){
            return Mine().Contains(id) || (ChallengedHome110(id) && Incumbent110(id)==me && !Yielded110(id));
        }
        private bool Yielded110(int id){
            return Mark.Yield110!=null && Mark.Yield110.ContainsKey(id);
        }
        // Only a local, explicit surrender can authorize a change in our simulated homes.
        private bool AllowRuler110(int k,int owner){
            int id=Mark.FourHomes[k];
            return ChallengedHome110(id) && (owner==me && PendingColony(Mark,id) ||
                Mark.FourRulers[k]==me && Yielded110(id) && Mark.Yield110[id]==owner);
        }
        private void EndChallenge110(){
            foreach(int id in Mine().Where(ChallengedHome110).ToArray()){
                if(Incumbent110(id)!=me)continue;
                Mark.OfflineClaims=Mine().Where(w=>w!=id).ToArray();
            }
            if(Mark.Yield110!=null)foreach(int id in Mark.Yield110.Keys.ToArray())
                if(Incumbent110(id)==Mark.Yield110[id])Mark.Yield110.Remove(id);
        }
        private void YieldReserve110(int id,int winner){
            if(!WasReserve110(Mark,id) || Incumbent110(id)!=me)return;
            if(Mark.Yield110==null)Mark.Yield110=new Dictionary<int,int>();
            Mark.Yield110[id]=winner;
            if(me!=0)Mark.FourOwners.Remove(id);
        }
        // A normal world report cannot encode a surrender. Send the selected winner
        // only after the relinquishment checkpoint and only to a host adjudicating it.
        private int[] ReportClaims110(){
            if(retiring<0 && (Mark.Yield110==null || Mark.Yield110.Count==0))return Mine();
            var ids=Mine().ToList();
            if(retiring>=0 && !ids.Contains(retiring))ids.Add(retiring);
            if(Mark.Yield110!=null)foreach(var row in Mark.Yield110)
                if(row.Key!=retiring && WasReserve110(Mark,row.Key))
                    ids.Add(-1-row.Key-256*row.Value);
            return ids.ToArray();
        }
        private bool Released110(int seat,int id,int winner){
            if(seat==me)return retiring!=id && Yielded110(id) && Mark.Yield110[id]==winner;
            return Online(seat) && reports[seat]!=null && reports[seat].Contains(-1-id-256*winner);
        }
        private void SettleReserve110(int id,int winner){
            int home=Array.IndexOf(Mark.FourHomes,id);
            CommitOwners122("Reserve-W"+id,()=>{
                if(home>=0){Mark.FourRulers=(int[])Mark.FourRulers.Clone();Mark.FourRulers[home]=winner;}
                else{Mark.FourOwners=new Dictionary<int,int>(Mark.FourOwners);Mark.FourOwners[id]=winner;}
                EndChallenge110();
                Mark.PeerClaims=Mark.FourOwners.Where(x=>x.Value!=me).Select(x=>x.Key).ToArray();
                RefreshSubscriptions();probe=0;
            });
            Refresh();
        }
    }
 }
}
