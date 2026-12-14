using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace ChaosFlame
{
    internal static class TimeFields
    {
        internal static readonly HashSet<Type> Types = Discover();
        private static HashSet<Type> Discover()
        {
            return new HashSet<Type>{typeof(CastingCircle),typeof(MeteorRain),typeof(MeteorStrike),
                typeof(MeteorRainCloud),typeof(ChaosDrop),typeof(BoulderDrop),typeof(LightningStrike),
                typeof(LanceStrike),typeof(DragonGrade),typeof(DragonBreath),typeof(DragonStomp),typeof(ShockDragon),typeof(AquaDragon),
                typeof(ChaosCircle),typeof(ChaosPillar),typeof(ChaosExplosion),typeof(ChaosDropClone),typeof(ArrowShower),typeof(ShatterStone),typeof(ThunderBeacon),typeof(RockBarrage),typeof(EarthBossCube)};
        }
        // Some effects schedule destruction as soon as they spawn. Unity's delayed
        // Destroy uses the global clock even when their animator and script are paused.
        internal static void DestroyAfter(UnityEngine.Object target,float seconds)
        {
            var go=target as GameObject;
            if(go==null || !go.activeInHierarchy){UnityEngine.Object.Destroy(target,seconds);return;}
            go.AddComponent<FieldExpiry>().StartCoroutine(Wait(target,seconds));
        }
        private static IEnumerator Wait(UnityEngine.Object target,float seconds)
        {
            while(seconds>0 && target!=null){yield return null;if(!ChaosTimeStop.Active)seconds-=Time.deltaTime;}
            if(target!=null)UnityEngine.Object.Destroy(target);
        }
    }
    internal sealed class FieldExpiry:MonoBehaviour {}
    [HarmonyPatch(typeof(MeteorStrike), "DropMeteor")]
    internal static class FrozenMeteorDrop
    {
        private static bool Prefix(MeteorStrike __instance)
        {
            if (!ChaosTimeStop.Active) return true;
            var waiting = __instance.GetComponent<PendingMeteorDrop>();
            if (waiting == null) waiting = __instance.gameObject.AddComponent<PendingMeteorDrop>();
            waiting.Meteor = __instance;
            return false;
        }
    }
    internal sealed class PendingMeteorDrop : MonoBehaviour
    {
        internal MeteorStrike Meteor;
        private void OnDisable() { Meteor = null; }
        private void Update()
        {
            if (ChaosTimeStop.Active || Meteor == null) return;
            var meteor = Meteor;
            Meteor = null;
            meteor.DropMeteor();
        }
    }
    [HarmonyPatch]
    internal static class FreezeFieldUpdate
    {
        static IEnumerable<MethodBase> TargetMethods()
        {
            foreach(Type t in TimeFields.Types)
            if(t.Assembly==typeof(Enemy).Assembly)
            foreach(var name in new[]{"FixedUpdate","Update","LateUpdate"})
            {
                var m=t.GetMethod(name,BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.DeclaredOnly);
                if(m!=null) yield return m;
            }
        }
        static bool Prefix(MonoBehaviour __instance) {
            SandActors.Track(__instance);
            return ChaosTimeStop.CaptureSummon(__instance);
        }
    }
    [HarmonyPatch]
    internal static class FieldDestruction
    {
        static IEnumerable<MethodBase> TargetMethods()
        {
            foreach(Type t in TimeFields.Types)
                if(t==typeof(MeteorRain))
                    foreach(var m in t.GetMethods(BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static|BindingFlags.Instance|BindingFlags.DeclaredOnly))
                        if(m.GetMethodBody()!=null)yield return m;
        }
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> code)
        {
            var destroy=AccessTools.Method(typeof(UnityEngine.Object),"Destroy",new[]{typeof(UnityEngine.Object),typeof(float)});
            var replacement=AccessTools.Method(typeof(TimeFields),"DestroyAfter");
            foreach(var i in code){if(i.opcode==OpCodes.Call && Equals(i.operand,destroy))i.operand=replacement;yield return i;}
        }
    }
}
