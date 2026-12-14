using HarmonyLib;
using UnityEngine;

namespace ChaosFlame
{
    [HarmonyPatch(typeof(Health),nameof(Health.TakeDamage))]
    internal static class TimeCombatProgress
    {
        private static void Prefix(Health __instance,out int __state)
        {
            __state=__instance.CurrentHealthValue;
        }
        private static void Postfix(Health __instance,AttackInfo __0,Entity __1,int __state,AttackInfo ___currentAtkInfo)
        {
            if(__state<=0 || __0==null)return;
            int now=__instance.CurrentHealthValue;
            if(now>=__state)return;
            var target=__instance.entityScript;
            var defender=target as Player;
            if(defender!=null && !TimeClone.IsClone(defender))
            {
                int actualLost=__state-now;
                if(now>0 && __1!=defender && TimeRelics.Has(defender,TimeRelics.Mend))
                    TimeRelicEffect.For(defender).MendHit(actualLost);
                var refund=defender.GetComponent<BorrowedTimeRefundTracker>();
                if(refund!=null) refund.RecordActualHpLoss(actualLost, __0);
            }
            if(!(target is Enemy || (TimeClone.For(target)?.Hostile==true)))return;
            if(ArcanaExecutionGuard.IsMirrorActive || ArcanaExecutionGuard.IsFourDActive)return;
            var p=ReplayAttribution.Caster(__0,__1);
            if(p==null || TimeClone.IsClone(p))return;
            if(p.outfitID==BloodRobe.Id) BloodRobe.For(p).OnHit(__state-now, ___currentAtkInfo!=null && ___currentAtkInfo.isCritical, now<=0);
            if(now>0 || string.IsNullOrEmpty(__0.skillID))return;
            bool arcana=p.skillsDict.ContainsKey(__0.skillID);
            // Some arcana emit child attacks with a suffix (for example linked damage).
            if(!arcana && p.assignedSkills!=null)
                foreach(var skill in p.assignedSkills)
                    if(skill!=null && __0.skillID.StartsWith(skill.skillID,System.StringComparison.Ordinal)){arcana=true;break;}
            if(arcana)TimeSkillGrowth.For(p).ArcanaKills++;
        }
    }
}

