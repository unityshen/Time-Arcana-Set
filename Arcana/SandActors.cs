using System.Collections.Generic;
using UnityEngine;
using HarmonyLib;

namespace ChaosFlame
{
    // Stealthed enemies leave GameController.enemies and frozen shots disable their own colliders.
    // Keep world objects independently of those two transient lists while a field exists.
    [HarmonyPatch(typeof(Entity),nameof(Entity.Awake))]
    internal static class SandSpawnedUnit
    {
        private static void Postfix(Entity __instance)=>SandActors.Track(__instance);
    }
    internal static class SandActors
    {
        private static readonly HashSet<MonoBehaviour> tracked=new HashSet<MonoBehaviour>();
        private static int fields;
        internal static bool Opened=>fields>0;
        internal static void Open()
        {
            if(fields++!=0)return;
            foreach(var actor in Object.FindObjectsOfType<MonoBehaviour>())Track(actor);
        }
        internal static void Close()
        {
            if(--fields<=0){fields=0;tracked.Clear();}
        }
        internal static bool Eligible(MonoBehaviour actor)=>actor is Entity || actor is Projectile || actor is BorrowedShot || actor is ChaosReturnOrb ||
            ChaosTimeStop.IsSummon(actor.GetType()) || (TimeFields.Types.Contains(actor.GetType()) && !(actor is CastingCircle) && !ArcanosBridge.Attached(actor));
        internal static void Track(MonoBehaviour actor)
        {
            if(fields>0 && actor!=null && Eligible(actor))tracked.Add(actor);
        }
        internal static bool Exempt(MonoBehaviour actor,Player owner)=>actor==owner || (actor is Player player && !TimeClone.IsClone(player));
        internal static void Collect(Vector2 center,float radius,Player owner,HashSet<MonoBehaviour> found)
        {
            float radiusSq=radius*radius;
            foreach(var actor in tracked)
            {
                if(actor==null || Exempt(actor,owner) || !actor.gameObject.activeInHierarchy)continue;
                if(actor is Entity e && e.health!=null && e.health.CurrentHealthValue<=0)continue;
                if(((Vector2)actor.transform.position-center).sqrMagnitude<=radiusSq)found.Add(actor);
            }
        }
    }
}
