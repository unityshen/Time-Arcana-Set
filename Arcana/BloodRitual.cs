using System;
using System.Collections;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ChaosFlame
{
    internal sealed class BloodRitual : MonoBehaviour
    {
        private Player owner;
        private Coroutine ticking;

        internal static bool IsActive(Player player)
        {
            var ritual = player.GetComponent<BloodRitual>();
            return ritual != null && ritual.ticking != null;
        }

        internal static void Begin(Player player)
        {
            var ritual = player.GetComponent<BloodRitual>();
            if (ritual == null)
                ritual = player.gameObject.AddComponent<BloodRitual>();
            if (ritual.ticking != null)
                return;
            ritual.owner = player;
            BloodGrowth.For(player).Increase();
            WardLight.Cast(player,2,.7f);
            ChaosBurst.Spawn(player.spriteRenderer.transform.position, 16);
            SoundManager.PlayWithDistAndSPR("ChaosBeamStart", player.transform.position);
            ritual.ticking = ritual.StartCoroutine(ritual.Tick());
        }

        internal static void StopFor(Player player)
        {
            var ritual = player.GetComponent<BloodRitual>();
            if (ritual != null)
                ritual.Stop();
        }

        private void OnDisable() => Stop();

        private void Stop()
        {
            if (ticking == null)
                return;
            StopCoroutine(ticking);
            ticking = null;
        }

        private IEnumerator Tick()
        {
            Scene scene = SceneManager.GetActiveScene();
            float start = Time.time;
            for (int tick = 1; tick <= 7; tick++)
            {
                while (Time.time < start + tick)
                {
                    if (owner == null || owner.health.CurrentHealthValue <= 0 || !SceneManager.GetActiveScene().Equals(scene))
                    {
                        ticking = null;
                        yield break;
                    }
                    yield return null;
                }
                Siphon();
            }
            ticking = null;
        }

        private void Siphon()
        {
            Vector2 center = ChaosReturnOrb.Center(owner);
            Camera camera = Camera.main;
            int healed = 0;
            foreach (GameObject obj in GameController.enemies.ToArray())
            {
                if (obj == null)
                    continue;
                Entity enemy = obj.GetComponent<Entity>();
                if (!ChaosReturnOrb.IsEnemy(owner, enemy))
                    continue;

                Vector2 target = ChaosReturnOrb.Center(enemy);
                if (!Visible(camera, target))
                    continue;
                int before = enemy.health.CurrentHealthValue;
                enemy.health.TakeDamage(new AttackInfo
                {
                    entity = owner,
                    gameObject = owner.gameObject,
                    skillCategory = owner.skillCategory,
                    skillID = ChaosFlamePlugin.BloodDrainId,
                    isUltimate = true,
                    elementType = ElementType.Chaos,
                    subElementType = ElementType.Chaos,
                    attackerPosition = center,
                    targetPosition = target,
                    damage = Mathf.Max(1, Mathf.CeilToInt(enemy.health.healthStat.ModifiedValue * 0.10f)),
                    isDamageOverride = true,
                    canHitStun = false,
                    shakeCamera = false,
                    odProgMultiplier = 0f
                }, owner, critPreCalculated: true);
                int lost = Mathf.Max(0, before - enemy.health.CurrentHealthValue);
                if (lost > 0)
                {
                    BloodChain.EmitWire(target, center, true);
                    ChaosBurst.Spawn(target, 4);
                    healed += lost;
                }
            }
            BloodLink.Heal(owner, healed);
        }

        private static bool Visible(Camera camera, Vector2 target)
        {
            if (camera == null)
                return false;
            Vector3 viewport = camera.WorldToViewportPoint(target);
            return viewport.z >= 0 && viewport.x >= 0 && viewport.x <= 1 && viewport.y >= 0 && viewport.y <= 1;
        }
    }

    internal sealed class BloodGrowth : MonoBehaviour
    {
        private static readonly Dictionary<int,int> casts = new Dictionary<int,int>();
        private readonly NumVarStatMod growth = new NumVarStatMod(ChaosFlamePlugin.BloodDrainId, 0, 20, VarStatModType.LateMultiplicative);
        private Player owner;
        internal static void Register()
        {
            RunData.runStartEventHandlers += Clear;
            RunData.runResetEventHandlers += Clear;
        }
        internal static void Clear()
        {
            casts.Clear();
            foreach (var entry in UnityEngine.Object.FindObjectsOfType<BloodGrowth>())
                if (entry.owner != null && entry.owner.health != null) entry.owner.health.healthStat.RemoveMod(entry.growth);
        }
        internal static BloodGrowth For(Player player)
        {
            var entry = player.GetComponent<BloodGrowth>();
            if (entry != null) return entry;
            entry = player.gameObject.AddComponent<BloodGrowth>();
            entry.owner = player;
            if (!TimeClone.IsClone(player) && casts.TryGetValue(player.playerID, out int count)) entry.Apply(count);
            return entry;
        }
        internal void Increase()
        {
            if (TimeClone.IsClone(owner)) return;
            casts.TryGetValue(owner.playerID, out int count);
            casts[owner.playerID] = ++count;
            Apply(count);
        }
        private void Apply(int count)
        {
            var stat = owner.health.healthStat;
            double baseHealth = stat.ModifiedValue / (stat.GetModIndex(growth.ID)>=0 ? 1d+growth.modValue : 1d);
            growth.modValue = (float)(Math.Min(Math.Pow(1.02,count), 2000000000d/Math.Max(1d,baseHealth))-1d);
            stat.AddMod(growth);
        }
    }
    [HarmonyPatch(typeof(RunData),nameof(RunData.EndRun))]
    internal static class EndBloodGrowth
    {
        private static void Postfix()=>BloodGrowth.Clear();
    }

    [HarmonyPatch(typeof(Player), nameof(Player.Start))]
    internal static class RestoreBloodGrowthPatch
    {
        private static void Postfix(Player __instance)
        {
            if (__instance.health != null)
                BloodGrowth.For(__instance);
        }
    }
}
