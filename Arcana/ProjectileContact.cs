using System;
using HarmonyLib;
using UnityEngine;

namespace ChaosFlame
{
    [HarmonyPatch(typeof(Attack), nameof(Attack.ExecuteAttack))]
    internal sealed class ProjectileContact
    {
        private static ProjectileContact current;
        private readonly ProjectileContact previous;
        private readonly Health target;
        private readonly AttackInfo attack;

        internal Projectile Projectile { get; }
        internal bool Reflected { get; set; }

        private ProjectileContact(Projectile projectile, Health target, AttackInfo attack)
        {
            Projectile = projectile;
            this.target = target;
            this.attack = attack;
            previous = current;
        }

        internal static ProjectileContact For(Health target, AttackInfo incoming)
        {
            if (current != null && current.target == target && current.Projectile != null
                && current.attack.atkObjID == incoming.atkObjID && current.attack.skillID == incoming.skillID)
            {
                return current;
            }
            return null;
        }

        internal static Entity Source(Entity source, AttackInfo attack, ProjectileContact contact)
        {
            if (source != null)
                return source;
            if (attack.entity != null)
                return attack.entity;
            if (contact != null)
            {
                Projectile projectile = contact.Projectile;
                if (projectile.parentEntity != null)
                    return projectile.parentEntity;
                if (projectile.parentObject != null)
                {
                    Entity launcher = projectile.parentObject.GetComponentInParent<Entity>();
                    if (launcher != null)
                        return launcher;
                }
            }
            return attack.gameObject != null ? attack.gameObject.GetComponentInParent<Entity>() : null;
        }

        private static void Prefix(Attack __instance, Collider2D col, out ProjectileContact __state)
        {
            __state = null;
            if (__instance.atkInfo == null || col == null || (!FlameWard.HasActiveWards && !BloodLink.HasLinks))
                return;

            Health target = col.GetComponentInParent<Health>();
            if (target == null)
                return;

            Projectile projectile = __instance.GetComponentInParent<Projectile>();
            if (projectile == null || projectile.attackBox != __instance)
                return;

            __state = new ProjectileContact(projectile, target, __instance.atkInfo);
            current = __state;
        }

        private static Exception Finalizer(Exception __exception, ProjectileContact __state)
        {
            if (__state != null)
            {
                current = __state.previous;
                if (__state.Reflected && __state.Projectile != null && __state.Projectile.gameObject.activeInHierarchy)
                    __state.Projectile.ResetProjectile();
            }
            return __exception;
        }
    }
}
