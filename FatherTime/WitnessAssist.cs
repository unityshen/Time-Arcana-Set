using UnityEngine;
using HarmonyLib;

namespace ChaosFlame {
    internal sealed partial class ClockElderTrial {
        private float assistAge;
        private int assistCount,echoTurns;
        private bool assistFire;
        private void EndAssist(){
            ClearForecasts();EndArts();
            beyondSky.pose=-1;beyondSky.windup=beyondSky.recoil=0;
        }
        private void CrossGaze(Player player,float delay,int amount){
            Vector2 point=player.transform.position;
            Mark(player,point,new Vector2(.70710678f,.70710678f),.39f,delay,amount);
            Mark(player,point,new Vector2(-.70710678f,.70710678f),.39f,delay,amount);
        }
        // The native Council AI may enter its finisher after this trial's
        // Update. Clear our warnings on that same frame, before any ult hit.
        [HarmonyPatch(typeof(Boss.BossUltimateState), "OnEnter")]
        private static class CouncilFinisher {
            private static void Prefix(Boss.BossUltimateState __instance){
                var fight=duel;
                if(fight==null || !fight.active || fight.phase!=4 || fight.challenger==null ||
                   fight.captive || CouncilDuel.current==null || __instance.parent!=CouncilDuel.current ||
                   (!__instance.queueUltimate && !__instance.isUltimate))return;
                fight.EndAssist();
            }
        }
        private void TickAssist(Player player,float dt){
            if(!challenger.AllowAssist){
                if(marks.Count!=0 || beds.Count!=0 || beyondSky.pose>=0)EndAssist();
                return;
            }
            assistAge+=dt;
            // Count only eligible casting time. Short strings may still end
            // after one tell. Never carry a queued strike into a finisher.
            if(assistCount<2 && assistAge>=(assistCount==0?1.55f:5.00f)){
                beyondSky.pose=assistFire?1:0;
                if(assistFire)Mark(player,player.transform.position,Vector2.zero,1.42f,.96f,14);
                else CrossGaze(player,.95f,16);
                assistFire=!assistFire;assistCount++;
                SoundManager.PlayWithDistAndSPR("CrestSpinUp",player.transform.position,.28f);
            }
            if(marks.Count==0){beyondSky.pose=-1;beyondSky.windup=beyondSky.recoil=0;return;}
            float u=marks[0].time/marks[0].wind;
            beyondSky.windup=Mathf.Clamp01(u*1.2f)*(1-Mathf.Clamp01((u-.83f)*6));
            beyondSky.recoil=Mathf.Clamp01(1-Mathf.Abs(u-1)*6);
            ImpactImprints(dt);
        }
    }
}
