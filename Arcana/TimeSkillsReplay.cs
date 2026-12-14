using System.Collections;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace ChaosFlame
{
    internal sealed class TimeRecord
    {
        internal readonly string Id;
        internal readonly Vector2 Position, Aim;
        internal readonly bool Ultimate, Buff;
        internal readonly int Charges;
        internal readonly HashSet<int> OriginalHits = new HashSet<int>();
        internal TimeRecord(Player.SkillState skill, Player owner)
        {
            Id = skill.skillID;
            Position = owner.rigidbody2D.position;
            Aim = skill.inputVector.sqrMagnitude > .001f ? skill.inputVector.normalized : Entity.GetFacingDirectionVector(owner.facingDirection);
            Ultimate = skill.isUltimate;
            Buff = skill.isBuffSkill;
            Charges=skill.isChargeSkill ? Mathf.Max(1,TimeSkillGrowth.For(owner).EnteredCharges) : 0;
        }
    }

    public sealed class YesterdayState : ChaosStandardState
    {
        private float readyAt;
        public YesterdayState(FSM fsm, Player player) : base(TimeSkillIds.Replay, fsm, player)
        {
            isMeleeSkill=true;isProjectileSkill=true;isSummonSkill=true;
            hasSignatureVariant = true;
            isUnlocked = signatureUnlocked = Won(player);
            TimeSkillGrowth.For(player);
        }
        private static bool Won(Player player)
        {
            var clone=TimeClone.For(player);
            while(clone!=null)
            {
                player=clone.Source;
                clone=TimeClone.For(player);
            }
            return player!=null && TimeRewards.Available(TimeIds.Replay);
        }
        internal bool Waiting => Time.time < readyAt;
        private bool Available => !Waiting && TimeSkillGrowth.For(parent).Latest != null && isUnlocked;
        public override bool IsReady() => Available && base.IsReady();
        public override bool IsOverdriveReady() => isSignature && Available;
        public override void StartCooldownTimer(float overrideValue = -1f, bool expendCharge = true)
        {
            readyAt = Time.time + (3f*TimeWardrobe.CooldownFactor(parent));
            base.StartCooldownTimer(3f, expendCharge);
        }
        protected override void Cast()
        {
            var progress = TimeSkillGrowth.For(parent);
            var latest = progress.Latest;
            var clone=TimeClone.For(parent);
            if (latest == null || progress.IgnoreCast || (clone!=null && clone.IsReplay)) return;
            var previous = isSignature && isUltimate ? progress.Previous : null;
            parent.StartCoroutine(Repeat(latest, previous));
        }
        private IEnumerator Repeat(TimeRecord latest, TimeRecord earlier)
        {
            var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            foreach(var record in new[]{earlier,latest})
            {
                if(record==null)continue;
                int count=TimeRelics.Has(parent,TimeRelics.Backward)?2:1;
                for(int dir=0;dir<count;dir++)
                {
                    if(parent==null || parent.IsDead || UnityEngine.SceneManagement.SceneManager.GetActiveScene()!=scene)yield break;
                    var original=parent.GetSkill(record.Id);
                    if(original==null || original==this || original.isBasic || original.isDash || ArcanaExecutionGuard.IsNonRecursiveForbiddenSkill(record.Id))continue;
                    var progress=TimeSkillGrowth.For(parent);
                    var marker=parent.GetComponent<TimeReplayOrigin>() ?? parent.gameObject.AddComponent<TimeReplayOrigin>();
                    marker.Original=record; marker.Progress=progress; marker.MatchingHits.Clear();
                    marker.Multiplier=(IsEmpowered?1.35f:1f)+progress.ReplayBonus;
                    marker.Until=Time.time+7f; marker.Button=skillSlot;
                    bool wasUltimate=original.isUltimate;
                    // Some chain attacks spend charges directly, bypassing the cooldown manager.
                    // The registered timer must keep recharging even during a long replay.
                    var live=original.cooldownRef;
                    Cooldown local=null;
                    if(original.isChargeSkill && live!=null){
                        int max=Mathf.Max(1,live.MaxChargeCount);
                        local=new Cooldown(live.ID,live.MaxTime,live.statData,original){
                            isChargeSkill=true, MaxChargeCount=max,chargeDelayTime=live.chargeDelayTime,
                            chargeCount=Mathf.Clamp(record.Charges,1,max)
                        };
                        original.cooldownRef=local;
                        progress.ReplayChargedSkill=original;
                    }
                    progress.IgnoreCast=true; progress.BuffReplay=original;
                    ArcanaExecutionGuard.YesterdayDepth++;
                    try
                    {
                        original.isUltimate=record.Ultimate;
                        parent.fsm.ChangeState(record.Id,true);
                        if(dir!=0)original.inputVector=-original.inputVector;
                        while(parent!=null && !parent.IsDead && parent.fsm.currentState==original)yield return null;
                    }
                    finally
                    {
                        ArcanaExecutionGuard.YesterdayDepth--;
                        if(local!=null && original.cooldownRef==local)original.cooldownRef=live;
                        progress.ReplayChargedSkill=null;
                        original.isUltimate=wasUltimate;progress.IgnoreCast=false;progress.BuffReplay=null;
                    }
                }
            }
        }
    }

    internal sealed class TimeReplayOrigin : MonoBehaviour
    {
        internal TimeRecord Original;
        internal TimeSkillGrowth Progress;
        internal int Button;internal float Until;
        internal bool Matches(AttackInfo hit)=>Original!=null && Time.time<Until && (Original.Id==hit.skillID || (hit.skillID!=null && hit.skillID.StartsWith(Original.Id)));
        internal float Multiplier;
        internal readonly HashSet<int> MatchingHits=new HashSet<int>();
    }

    [HarmonyPatch]
    internal static class ReplayInput
    {
        static IEnumerable<System.Reflection.MethodBase> TargetMethods()
        {
            foreach(var name in new[]{"GetButton","GetButtonUp","GetButtonDown"})yield return AccessTools.Method(typeof(ChaosInputDevice),name);
        }
        static void Prefix(ChaosInputDevice __instance,ref string buttonName)
        {
            var p=__instance.player;if(p==null)return;
            var state=p.GetComponent<TimeSkillGrowth>();
            var original=state==null?null:state.BuffReplay;
            if(original==null || buttonName!="Skill"+original.skillSlot)return;
            var m=p.GetComponent<TimeReplayOrigin>();if(m!=null)buttonName="Skill"+m.Button;
        }
    }
    [HarmonyPatch(typeof(Cooldown),nameof(Cooldown.MaxTime),MethodType.Getter)]
    internal static class ReplayClockDisplay
    {
        static bool Prefix(Cooldown __instance,ref float __result)
        {
            var replay=__instance.skillState as YesterdayState;
            if(replay==null)return true;
            __result=3f*TimeWardrobe.CooldownFactor(replay.parent);
            return false;
        }
    }
    [HarmonyPatch]
    internal static class ReplayFixedClock
    {
        private static IEnumerable<System.Reflection.MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(Cooldown), nameof(Cooldown.ReduceRemainingTime));
            yield return AccessTools.Method(typeof(Cooldown), nameof(Cooldown.ReduceTimePercentage));
            yield return AccessTools.Method(typeof(Cooldown), nameof(Cooldown.Reset));
        }
        private static bool Prefix(Cooldown __instance)
        {
            var replay=__instance.skillState as YesterdayState;
            return replay==null || !replay.Waiting;
        }
    }

    [HarmonyPatch(typeof(CooldownManager), nameof(CooldownManager.StartCooldownTimer))]
    internal static class ReplayBuffCooldown
    {
        private static bool Prefix(CooldownManager __instance,string cooldownID)
        {
            Cooldown cd;
            if (!__instance.cooldowns.TryGetValue(cooldownID,out cd) || cd.skillState==null || cd.skillState.parent==null) return true;
            var data=cd.skillState.parent.GetComponent<TimeSkillGrowth>();
            return data==null || (data.BuffReplay!=cd.skillState && data.ReplayChargedSkill!=cd.skillState);
        }
    }

    [HarmonyPatch(typeof(CooldownManager), nameof(CooldownManager.StartChargeCounter))]
    internal static class ReplayChargeCounter
    {
        private static IEnumerator Empty(){ yield break; }
        private static bool Prefix(CooldownManager __instance,string __0,ref IEnumerator __result)
        {
            if(!__instance.cooldowns.TryGetValue(__0,out var cd))return true;
            var skill=cd.skillState;
            if(skill==null || skill.parent==null || skill.parent.GetComponent<TimeSkillGrowth>()?.ReplayChargedSkill!=skill)return true;
            __result=Empty();
            return false;
        }
    }

    internal static class ReplayAttribution
    {
        internal static Player Caster(AttackInfo hit, Entity source)
        {
            TimeClone clone;
            if(TimeClone.TryCategory(hit.skillCategory,out clone)) return clone.Actor;
            if (source is Player) return (Player)source;
            if (hit.entity is Player) return (Player)hit.entity;
            if (hit.gameObject != null)
            {
                var shot=hit.gameObject.GetComponentInParent<Projectile>();
                if(shot!=null && shot.parentEntity is Player) return (Player)shot.parentEntity;
                var player=hit.gameObject.GetComponentInParent<Player>();
                if(player!=null) return player;
            }
            if (GameController.activePlayers != null)
                foreach(var p in GameController.activePlayers)
                    if(p!=null && p.skillCategory==hit.skillCategory) return p;
            return null;
        }
    }

    [HarmonyPatch(typeof(Health), nameof(Health.AnnouncePreShieldEvent))]
    internal static class ReplayPower
    {
        private static void Prefix(AttackInfo __0,Entity __1)
        {
            if(ArcanaExecutionGuard.IsMirrorActive || ArcanaExecutionGuard.IsFourDActive) return;
            var player=ReplayAttribution.Caster(__0,__1);
            if(player==null || TimeClone.IsClone(player)) return;
            var mark=player.GetComponent<TimeReplayOrigin>();
            if(mark!=null && mark.Matches(__0) && __0.damage>0) __0.damage=Mathf.Max(1,Mathf.RoundToInt(__0.damage*mark.Multiplier));
        }
    }

    [HarmonyPatch(typeof(Health), nameof(Health.AnnounceTakeDamageActual))]
    internal static class ReplayHits
    {
        private static void Postfix(Health __instance,AttackInfo __0,Entity __1)
        {
            if(__0.damage<=0 || __instance.entityScript==null) return;
            var player=ReplayAttribution.Caster(__0,__1);
            if(player==null) return;
            var mark=player.GetComponent<TimeReplayOrigin>();
            int target=__instance.entityScript.GetInstanceID();
            if(mark!=null && mark.Matches(__0))
            {
                if(mark.Progress!=null && mark.Original!=null && mark.Original.OriginalHits.Contains(target) && mark.MatchingHits.Add(target))
                    mark.Progress.Repeats++;
                return;
            }
            var data=player.GetComponent<TimeSkillGrowth>();
            if(data==null || data.IgnoreCast || data.BuffReplay!=null) return;
            var record=data.Latest != null && data.Latest.Id==__0.skillID ? data.Latest :
                data.Previous != null && data.Previous.Id==__0.skillID ? data.Previous : null;
            if(record!=null) record.OriginalHits.Add(target);
        }
    }
}
