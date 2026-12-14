using System.Collections.Generic;
using UnityEngine;

namespace ChaosFlame {
    internal sealed partial class ClockElderTrial {
        private const float FinalRestSeconds=1.65f, StaffDazeSeconds=3f;
        private sealed class DazedPlayer {
            internal Player target;
            internal int token,watch;
            internal float until;
            internal bool untilRestEnds;
            internal StunEffect stars;
            internal void Release(){
                if(target!=null)PlayerCoreFreeze.Release(target,token);
                // Pool items may already have returned and be playing on someone else.
                if(stars!=null && stars.gameObject.activeSelf && stars.stopwatchID==watch)
                    stars.Stop(false);
            }
        }
        private readonly List<DazedPlayer> dazedPlayers=new List<DazedPlayer>(2);
        private void Daze(Player target,bool afterCuts){
            if(target==null || target.IsDead || target.health==null ||
               target.health.CurrentHealthValue<=0 || !active || !groundDuel || !Alive(heart))return;
            foreach(var other in dazedPlayers)if(other.target==target)return;
            float duration=afterCuts?FinalRestSeconds:StaffDazeSeconds;
            var state=new DazedPlayer{target=target,token=target.GetInstanceID(),
                until=Time.time+duration,untilRestEnds=afterCuts};
            dazedPlayers.Add(state);
            PlayerCoreFreeze.Hold(target,state.token);
            var stars=PoolManager.GetPoolItem<StunEffect>();
            if(stars!=null){
                stars.duration=duration;
                stars.Play(-1,target.transform,Vector3.up*2.25f);
                state.stars=stars;state.watch=stars.stopwatchID;
            }
        }
        private void TickDazes(){
            for(int i=dazedPlayers.Count-1;i>=0;i--){
                var d=dazedPlayers[i];
                // The ten-cut penalty ends on LockCore, or the first hit that
                // interrupts the rest in co-op. A cane strike has its own clock.
                if(active && groundDuel && Alive(heart) && d.target!=null && !d.target.IsDead &&
                   d.target.isActiveAndEnabled && (d.untilRestEnds || Time.time<d.until))continue;
                d.Release();dazedPlayers.RemoveAt(i);
            }
        }
        private void ClearDazes(){
            foreach(var d in dazedPlayers)d.Release();
            dazedPlayers.Clear();
        }
    }
}
