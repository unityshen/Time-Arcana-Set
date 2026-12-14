using System.Collections.Generic;
using UnityEngine;
using HarmonyLib;
using System.Reflection;
using UnityEngine.SceneManagement;

namespace ChaosFlame
{
    public sealed partial class ChaosTimeStop
    {
        internal static bool HeldActor(MonoBehaviour actor) => actor != null && local.TryGetValue(actor,out var hold) && hold!=null && hold.running;
        private static readonly Dictionary<MonoBehaviour, ChaosTimeStop> local = new Dictionary<MonoBehaviour, ChaosTimeStop>();
        private static readonly Dictionary<MonoBehaviour, HashSet<int>> suspendedLocal = new Dictionary<MonoBehaviour, HashSet<int>>();
        private static readonly HashSet<MonoBehaviour> individualActors = new HashSet<MonoBehaviour>();
        private readonly HashSet<int> fields = new HashSet<int>();

        internal static bool LocallyHeld(MonoBehaviour owner)
        {
            if (local.Count == 0 || owner == null) return false;
            foreach (var entry in local)
                if (entry.Key != null && (owner == entry.Key || owner.transform.IsChildOf(entry.Key.transform))) return true;
            return false;
        }

        internal static void HoldArea(MonoBehaviour target, int field)
        {
            if (target == null || ClockElderTrial.Protected(target) || !SandActors.Eligible(target)) return;
            if (Active)
            {
                RecordSuspended(target, field);
                return;
            }
            ChaosTimeStop hold;
            if (!local.TryGetValue(target, out hold))
            {
                hold = new GameObject("时间砂停滞").AddComponent<ChaosTimeStop>();
                hold.enabled = false;
                hold.scene = SceneManager.GetActiveScene();
                hold.running = true;
                local.Add(target, hold);
                hold.Capture(target);
            }
            hold.fields.Add(field);
        }

        /// <summary>
        /// Ref-counted individual local time stop used by Genesis Black Hole core and Rift Blade stun.
        /// Safely coexists with Global Time Stop regardless of which starts or ends first.
        /// </summary>
        internal static bool HoldActorIndividual(MonoBehaviour target, int field, bool allowPlayer)
        {
            if (target == null || ClockElderTrial.Protected(target) || !target.gameObject.activeInHierarchy) return false;
            if (!allowPlayer && target is Player && !TimeClone.IsClone(target as Entity)) return false;

            individualActors.Add(target);
            if (Active)
            {
                RecordSuspended(target, field);
                return true;
            }

            ChaosTimeStop hold;
            if (!local.TryGetValue(target, out hold))
            {
                hold = new GameObject("局部时停个体").AddComponent<ChaosTimeStop>();
                hold.enabled = false;
                hold.scene = SceneManager.GetActiveScene();
                hold.running = true;
                local.Add(target, hold);
                hold.Capture(target, forceIndividual: true);
            }
            hold.fields.Add(field);
            return true;
        }

        internal static void ReleaseArea(MonoBehaviour target, int field)
        {
            if (ReferenceEquals(target, null)) return;

            HashSet<int> pendingFields;
            if (suspendedLocal.TryGetValue(target, out pendingFields))
            {
                pendingFields.Remove(field);
                if (pendingFields.Count == 0)
                {
                    suspendedLocal.Remove(target);
                    if (!local.ContainsKey(target))
                        individualActors.Remove(target);
                }
            }

            ChaosTimeStop hold;
            if (!local.TryGetValue(target, out hold)) return;
            hold.fields.Remove(field);
            if (hold.fields.Count != 0) return;
            local.Remove(target);
            if (!suspendedLocal.ContainsKey(target))
                individualActors.Remove(target);
            if (hold != null) hold.Finish(false);
        }

        internal static void ReleaseAllAreas(MonoBehaviour target)
        {
            if (ReferenceEquals(target, null)) return;
            suspendedLocal.Remove(target);
            individualActors.Remove(target);
            ChaosTimeStop hold;
            if (!local.TryGetValue(target, out hold)) return;
            local.Remove(target);
            if (hold != null) hold.Finish(false);
        }

        private static void RecordSuspended(MonoBehaviour target, int field)
        {
            HashSet<int> set;
            if (!suspendedLocal.TryGetValue(target, out set))
            {
                set = new HashSet<int>();
                suspendedLocal.Add(target, set);
            }
            set.Add(field);
        }

        /// <summary>
        /// Suspends active local holds when Global Time Stop starts while preserving their
        /// ref-counted tokens so still-active Black Hole / Sand holds seamlessly resume if Global ends first.
        /// </summary>
        private static void SuspendLocalForGlobal()
        {
            foreach (var pair in local)
            {
                if (pair.Key != null && pair.Value != null && pair.Value.fields.Count > 0)
                {
                    HashSet<int> set;
                    if (!suspendedLocal.TryGetValue(pair.Key, out set))
                    {
                        set = new HashSet<int>();
                        suspendedLocal.Add(pair.Key, set);
                    }
                    foreach (int token in pair.Value.fields)
                        set.Add(token);
                }
                if (pair.Value != null)
                    pair.Value.Finish(false);
            }
            local.Clear();
        }

        private static void ReapplyLocalAfterGlobal(bool sameScene)
        {
            if (!sameScene)
            {
                suspendedLocal.Clear();
                individualActors.Clear();
                return;
            }
            if (suspendedLocal.Count == 0) return;

            var snapshot = new List<KeyValuePair<MonoBehaviour, HashSet<int>>>(suspendedLocal);
            suspendedLocal.Clear();

            for (int i = 0; i < snapshot.Count; i++)
            {
                var target = snapshot[i].Key;
                var tokens = snapshot[i].Value;
                if (target == null || !target.gameObject.activeInHierarchy || tokens == null || tokens.Count == 0)
                {
                    individualActors.Remove(target);
                    continue;
                }
                bool isIndiv = individualActors.Contains(target);
                foreach (int token in tokens)
                {
                    if (isIndiv) HoldActorIndividual(target, token, allowPlayer: false);
                    else HoldArea(target, token);
                }
            }
        }
    }

    [HarmonyPatch]
    internal static class LocalBossClock
    {
        private static IEnumerable<MethodBase> TargetMethods(){
            yield return AccessTools.DeclaredMethod(typeof(Entity),"Update");
            yield return AccessTools.DeclaredMethod(typeof(Entity),"LateUpdate");
            yield return AccessTools.DeclaredMethod(typeof(Enemy),"FixedUpdate");
        }
        private static bool Prefix(Entity __instance){
            return !BossSafetyHelper.IsBossOrMiniBoss(__instance) || !ChaosTimeStop.HeldActor(__instance)
                || BossSafetyHelper.IsInProtectedPhaseOrState(__instance);
        }
    }
}
