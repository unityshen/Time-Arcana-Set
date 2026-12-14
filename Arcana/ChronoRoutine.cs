using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace ChaosFlame
{
    // Disabling a MonoBehaviour alone does not pause an already-running Unity coroutine.
    // Wrap the native combat routines at creation so both their execution and relative waits
    // can be suspended without cancelling a boss attack or restarting a pooled projectile.
    internal static class ChronoRoutine
    {
        private static readonly List<WeakReference> active = new List<WeakReference>();
        private static readonly FieldInfo waitDuration = AccessTools.Field(typeof(WaitForSeconds), "m_Seconds");
        private static int creationCount;

        internal sealed class Gate : IEnumerator, IDisposable
        {
            internal readonly IEnumerator Original;
            private readonly IEnumerator frames;
            private readonly MonoBehaviour owner;
            internal bool Suspended { get { return (ChaosTimeStop.Active && ChaosTimeStop.WorldRoutine(owner)) || ChaosTimeStop.LocallyHeld(owner); } }
            public bool Done { get; private set; }
            internal Gate(MonoBehaviour owner, IEnumerator routine)
            {
                this.owner = owner;
                Original = routine;
                frames = Run();
            }
            public object Current { get { return frames.Current; } }
            public bool MoveNext()
            {
                if (Done) return false;
                try
                {
                    bool running = frames.MoveNext();
                    if (!running) Dispose();
                    return running;
                }
                catch
                {
                    Dispose();
                    throw;
                }
            }
            public void Reset() { throw new NotSupportedException(); }
            public void Dispose()
            {
                if (Done) return;
                Done = true;
                try { ((IDisposable)frames).Dispose(); }
                finally
                {
                    var disposable = Original as IDisposable;
                    if (disposable != null) disposable.Dispose();
                }
            }
            private IEnumerator Run()
            {
                while (owner != null)
                {
                    if (Suspended)
                    {
                        ChaosTimeStop.HoldRoutine(Original);
                        do { yield return null; } while (Suspended);
                    }
                    if (!Original.MoveNext()) yield break;
                    var yielded = Original.Current;
                    if (yielded is WaitForSeconds && waitDuration != null)
                    {
                        float left = (float)waitDuration.GetValue(yielded);
                        do
                        {
                            yield return null;
                            if (!Suspended) left -= Time.deltaTime;
                        } while (left > 0f);
                    }
                    else if (yielded is IEnumerator && !(yielded is CustomYieldInstruction))
                        yield return Track(owner, (IEnumerator)yielded);
                    else yield return yielded;
                }
            }
        }

        private static Gate Track(MonoBehaviour owner, IEnumerator original)
        {
            if ((++creationCount & 63) == 0)
                for (int i = active.Count - 1; i >= 0; i--) if (!active[i].IsAlive) active.RemoveAt(i);
            var gate = new Gate(owner, original);
            active.Add(new WeakReference(gate));
            return gate;
        }

        internal static void PauseExisting()
        {
            for (int i = active.Count - 1; i >= 0; i--)
            {
                var gate = active[i].Target as Gate;
                if (gate == null || gate.Done) active.RemoveAt(i);
                else if (gate.Suspended) ChaosTimeStop.HoldRoutine(gate.Original);
            }
        }

        [HarmonyPatch(typeof(MonoBehaviour), "StartCoroutine", typeof(IEnumerator))]
        internal static class Start
        {
            private static void Prefix(MonoBehaviour __instance, ref IEnumerator routine)
            {
                if (routine == null || routine is Gate) return;
                if (ChaosTimeStop.IsRoot(__instance.GetType()) || __instance is Attack)
                    routine = Track(__instance, routine);
            }
        }

        [HarmonyPatch(typeof(MonoBehaviour), "StopCoroutine", typeof(IEnumerator))]
        internal static class Stop
        {
            private static void Prefix(ref IEnumerator routine)
            {
                for (int i = active.Count - 1; i >= 0; i--)
                {
                    var gate = active[i].Target as Gate;
                    if (gate == null) { active.RemoveAt(i); continue; }
                    if (ReferenceEquals(gate.Original, routine)) { routine = gate; return; }
                }
            }
        }
    }
}
