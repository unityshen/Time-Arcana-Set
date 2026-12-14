using System;
using System.Reflection;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace ChaosFlame
{
    // A second, local instance of the built-in boss. Only this instance gets the
    // hard attack budget. Never change the run's tier, loop or the real throne room.
    internal sealed class CouncilDuel
    {
        private static readonly string[] Keys={"EarthBoss","IceBoss","FireBoss","LightningBoss","AirBoss","FinalBoss"};
        private static readonly FieldInfo Ultimate=AccessTools.Field(typeof(Boss),"bossUltimateState");
        private static readonly FieldInfo Eraser=AccessTools.Field(typeof(FinalBoss),"superEraserState");
        private static readonly FieldInfo Used=AccessTools.Field(typeof(Boss),"ultUsed");
        internal static Boss current;
        private static readonly HashSet<PillarWave> pillars=new HashSet<PillarWave>();
        // The native wave only tests its configured layer mask. This arena's
        // outer colliders stop actors but are not part of the pit mask.
        [HarmonyPatch(typeof(EarthBoss.EarthBossEarthPillarState),"CreatePillarWave")]
        private static class RememberPillars {
            private static void Postfix(EarthBoss.EarthBossEarthPillarState __instance,PillarWave ___currentPW){
                if(current!=null && ReferenceEquals(__instance.parent,current) && ___currentPW!=null)
                    pillars.Add(___currentPW);
            }
        }
        [HarmonyPatch(typeof(PillarWave),"ActivateWave")]
        private static class StopAtRim {
            private static bool Prefix(PillarWave __instance,float ___calculatedSpacing){
                if(current==null || !pillars.Contains(__instance))return true;
                Vector2 next=__instance.spawnTransform==null?__instance.lastWavePosition+
                    __instance.moveVector*___calculatedSpacing:(Vector2)__instance.spawnTransform.position;
                const float limit=LastBackdrop.FloorRadius-.35f;
                if((next-current.stageCenter).sqrMagnitude<=limit*limit)return true;
                __instance.StopWave(true);
                return false;
            }
        }
        [HarmonyPatch(typeof(EarthBoss.EarthBossPoisonBombState),"ThrowBomb")]
        private static class PoisonRim {
            private static void Prefix(EarthBoss.EarthBossPoisonBombState __instance,ref Vector2 __0,float ___bombAttackRadius){
                if(current==null || !ReferenceEquals(current,__instance.parent))return;
                Vector2 origin=current.stageCenter;
                __0=origin+Vector2.ClampMagnitude(__0-origin,LastBackdrop.FloorRadius-___bombAttackRadius);
            }
        }
        private GameObject root;
        private Boss boss;
        private GameObject partner;
        private SpriteRenderer[] body;
        private bool started,attacked,finished;
        private float elapsed;
        private int first;
        private string last;
        private Vector2 center;
        internal Vector2 Spot=>boss!=null?(Vector2)boss.transform.position:center;
        internal void Spawn(int index,Vector2 arena){
            center=arena;
            var template=ChaosBundle.Get(Keys[index]);
            if(template==null)throw new InvalidOperationException("Missing council prefab "+Keys[index]);
            var holder=new GameObject("Awaiting council");
            holder.SetActive(false);
            try{
                float offset=index==0?4:index==3?2:index==4?3:0;
                root=UnityEngine.Object.Instantiate(template,arena+Vector2.up*offset,Quaternion.identity,holder.transform);
                root.SetActive(false);
                boss=root.GetComponentInChildren<Boss>(true);
                if(boss==null)throw new InvalidOperationException("Missing native Boss on "+Keys[index]);
                current=boss;
                boss.transitionToIntro=false;
                boss.dropLoot=false;boss.countDeathInStats=false;
                boss.spawnAlerted=true;
                boss.alertRadius=40;boss.maxAlertDistance=45;boss.escapeRadius=48;
                root.transform.SetParent(null,true);
                root.SetActive(true);
                if(boss.gameObject!=root)boss.gameObject.SetActive(true);
                boss.health.invulnerable=true;
                body=root.GetComponentsInChildren<SpriteRenderer>(true);
                if(boss is LightningBoss thunder && thunder.Partner!=null)partner=thunder.Partner.gameObject;
                first=Time.frameCount;
            }finally{UnityEngine.Object.Destroy(holder);}
        }
        internal const float Tempo=1.30f;
        private void Begin(){
            if(!(boss is FinalBoss)){
                if(boss.anim!=null)boss.anim.speed=Tempo;
                var other=partner==null?null:partner.GetComponentInChildren<Animator>(true);
                if(other!=null)other.speed=Tempo;
            }
            boss.stageCenter=center;
            boss.attackIndexCurrentMax=boss.attackIndexAbsMax;
            if(boss is FinalBoss sura){
                sura.chaosMode=false;sura.superMode=true;
                Ultimate.SetValue(sura,Eraser.GetValue(sura));
                sura.attackIndexCurrentMax=6;
            }
            var ultimate=Ultimate.GetValue(boss) as Boss.BossUltimateState;
            if(ultimate!=null)ultimate.UltIsReady=true;
            var point=center+new Vector2((Array.IndexOf(Keys,boss.GetType().Name)&1)==0?-4.65f:4.65f,2.2f);
            boss.transform.position=point;
            if(boss.rigidbody2D!=null)boss.rigidbody2D.position=point;
            if(boss.healthBar!=null)boss.healthBar.gameObject.SetActive(false);
            boss.UpdateTargetInfo(-1,false);
            boss.fsm.ChangeState("Ready",true);
            started=true;
        }
        internal bool Tick(float dt){
            if(finished)return true;
            if(Time.frameCount==first)return false;
            if(boss==null || boss.health==null || !boss.gameObject.activeInHierarchy)return true;
            if(!started)Begin();
            // Shuu writes absolute speeds in Idle and Vortex. Scale only these three
            // native values. None of the results match an input, and zero stays paused.
            if(boss is AirBoss && boss.anim!=null){
                float rate=boss.anim.speed;
                if(rate==1f || rate==.25f || rate==1.5f)boss.anim.speed=rate*Tempo;
            }
            elapsed+=dt;
            string state=boss.fsm.currentStateName;
            boss.health.invulnerable=true;
            if(boss.healthBar!=null && boss.healthBar.gameObject.activeSelf)boss.healthBar.gameObject.SetActive(false);
            if(state!=last){
                last=state;
#if ELDER_TEST
                ChaosFlamePlugin.Log.LogInfo("Council "+boss.GetType().Name+" "+state+" "+boss.attackIndex+"/"+boss.attackIndexCurrentMax+" ult="+Used.GetValue(boss));
#endif
                if(state!="Ready" && state!="Idle" && state!="Intro")attacked=true;
                else if(attacked && elapsed>.65f)finished=true;
            }
            if(elapsed>36){
                ChaosFlamePlugin.Log.LogWarning("Council combo timed out in "+state);
                return true;
            }
            return finished;
        }
        internal bool AllowAssist {
            get {
                if(!started || finished || boss==null || boss is FinalBoss || boss.fsm==null)return false;
                // The native finisher may be a multi-state move. Also reserve
                // the last attack index, even before the ultimate enters.
                if(boss.attackIndex<0 || boss.attackIndex>=boss.attackIndexCurrentMax-1)return false;
                var finisher=Ultimate.GetValue(boss) as Boss.BossUltimateState;
                return finisher!=null && !finisher.isUltimate && !finisher.queueUltimate &&
                    !ReferenceEquals(finisher,boss.fsm.currentState) && !(bool)Used.GetValue(boss);
            }
        }
        internal void Tint(){
            if(body==null || boss==null)return;
            var c=new Color(.79f,.77f,1,.72f+.07f*Mathf.Sin(elapsed*6));
            foreach(var r in body)if(r!=null && r.enabled && r.sprite!=null && r.color.a>.1f)r.color=c;
        }
        internal void Retire(){
            if(boss!=null){
                if(GameController.bosses!=null)GameController.bosses.Remove(boss.gameObject);
                if(GameController.enemies!=null)GameController.enemies.Remove(boss.gameObject);
                if(boss.healthBar!=null)UnityEngine.Object.Destroy(boss.healthBar.gameObject);
                if(boss.bossObjects!=null)UnityEngine.Object.Destroy(boss.bossObjects.gameObject);
            }
            if(partner!=null)UnityEngine.Object.Destroy(partner);
            if(root!=null){root.SetActive(false);UnityEngine.Object.Destroy(root);}
            if(ReferenceEquals(current,boss)){current=null;pillars.Clear();}
            boss=null;body=null;root=null;
        }
    }
    // Limit the speed-up to this echo. Shared tier stats and the run remain untouched.
    [HarmonyPatch]
    internal static class CouncilTempo {
        private static IEnumerable<MethodBase> TargetMethods(){
            yield return AccessTools.PropertyGetter(typeof(Boss.BossSkillState),"StdWindupTime");
            yield return AccessTools.PropertyGetter(typeof(Boss.BossSkillState),"StdExitTime");
        }
        private static void Postfix(Boss.BossSkillState __instance,ref float __result){
            Boss b=CouncilDuel.current;
            if(b!=null && !(b is FinalBoss) && ReferenceEquals(b,__instance.parent))
                __result/=CouncilDuel.Tempo;
        }
    }
    [HarmonyPatch(typeof(Enemy),"get_CurrentDifficulty")]
    internal static class CouncilDifficulty {
        private static void Postfix(Enemy __instance,ref int __result){
            if(ReferenceEquals(__instance,CouncilDuel.current))__result=2;
        }
    }
    [HarmonyPatch(typeof(FinalBoss),"InitFSM")]
    internal static class CouncilFinalForm {
        private static void Prefix(FinalBoss __instance){
            if(!ReferenceEquals(__instance,CouncilDuel.current))return;
            __instance.chaosMode=false;__instance.superMode=true;
        }
    }
}