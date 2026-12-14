using UnityEngine;
using HarmonyLib;

namespace ChaosFlame {
    internal sealed partial class ClockElderTrial {
        private static ClockElderTrial duel;
        private int allowance;
        private bool pendingHorizon, restoringTwins;
        internal static void Attempt(Health target,AttackInfo hit){
            var d=duel;
            if(ReferenceEquals(d,null) || !d.active || d.phase!=3 || d.move!=Move.Reversal || d.fired ||
                d.heart==null || target!=d.heart.health || hit==null)return;
            d.reflected=Mathf.Min(22,d.reflected+Mathf.Clamp(hit.damage,0,22));
        }
        private int Room(Health target){
            if(phase==2){
                if(!restoringTwins && healed>=2)return int.MaxValue;
                for(int i=0;i<2;i++){
                    if(actors.Count<=i || actors[i]==null || actors[i].health!=target || maximum[i]<=0)continue;
                    int floor=Mathf.Max(1,maximum[i]/(healed==0?2:5));
                    return restoringTwins?0:Mathf.Max(0,target.CurrentHealthValue-floor);
                }
            }else if(heart!=null && target==heart.health){
                if(guarded)return 0;
                if(lastDuel && !splitStage)
                    return Mathf.Min(allowance,Mathf.Max(0,target.CurrentHealthValue-FinalHealth/2));
                return allowance;
            }
            return int.MaxValue;
        }
        // Match the prison art key, not the order in which the Council appears.
        private static readonly ElementType[] SealAffinity={
            ElementType.Earth,ElementType.Water,ElementType.Fire,
            ElementType.Lightning,ElementType.Air,ElementType.Chaos
        };
        internal static float AffinityMultiplier(Health target,ElementType element){
            var d=duel;
            if(ReferenceEquals(d,null) || !d.active || d.phase==2 || d.heart==null || target!=d.heart.health)return 1f;
            // Final duel runs in phase 3, both before and after the dial breaks.
            if(d.phase==4)
                return d.round>=0 && d.round<SealAffinity.Length && element==SealAffinity[d.round] ? .85f : 1f;
            if(element==ElementType.Chaos)return .92f;
            return TimeBook.Registered && element==TimeBook.Element ? .8f : 1f;
        }
        internal static int BurstLimit(Health target,int amount){
            var d=duel;
            return ReferenceEquals(d,null) || !d.active ? amount : Mathf.Min(amount,d.Room(target));
        }
        internal static void ProtectThreshold(Health target,AttackInfo hit,Entity source,bool burst){
            var d=duel;
            if(ReferenceEquals(d,null) || !d.active || hit==null || hit.damage<=0)return;
            if(!burst && d.phase!=2 && d.heart!=null){
                // Health compares this number with preCalcDmgVal and draws its blue DamageDown indicator.
                float scale=AffinityMultiplier(target,hit.elementType);
                if(scale<1f)hit.damage=Mathf.Max(1,Mathf.RoundToInt(hit.damage*scale));
                if(d.phase==1 && (source==d.heart || hit.entity==d.heart || hit.skillCategory==d.eraserCategory) && hit.skillID=="FinalBossSuperEraser")
                    hit.damage=Mathf.RoundToInt(hit.damage*1.5f);
            }
            hit.damage=Mathf.Min(hit.damage,d.Room(target));
        }
        // Charge actual HP changes, including direct drains and burst settlement. Healing never renews a window.
        internal static void LimitHealth(Health target,ref int value){
            var d=duel;
            if(ReferenceEquals(d,null) || !d.active)return;
#if ELDER_TEST
            if(ArcanaTestPanel.OneShot && value<=0 && !target.invulnerable && (d.phase==2 || !d.guarded))return;
#endif
            int room=d.Room(target);
            if(room==int.MaxValue)return;
            int hp=target.CurrentHealthValue;
            if(value>=hp || hp<=0)return;
            value=Mathf.Max(value,hp-room);
            if(d.phase!=2)d.allowance-=hp-Mathf.Max(0,value);
        }
    }
    [HarmonyPatch(typeof(Health),"set_CurrentHealthValue")]
    internal static class ElderHealthWindow {
        private static void Prefix(Health __instance,ref int __0){ClockElderTrial.LimitHealth(__instance,ref __0);}
    }
}
