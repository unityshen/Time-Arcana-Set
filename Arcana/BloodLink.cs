using System.Collections.Generic;
using UnityEngine;

namespace ChaosFlame
{
    internal sealed class BloodLink : MonoBehaviour
    {
        internal const float Duration = 4f;
        private sealed class Binding
        {
            internal Player Owner;
            internal float Expires;
            internal float NextDrain;
            internal float Reduction;
            internal float Lifesteal;
            internal float HealRemainder;
            internal BloodChain Visual;
        }

        private static readonly Dictionary<Health, BloodLink> Links = new Dictionary<Health, BloodLink>();
        private readonly List<Binding> bindings = new List<Binding>();
        private readonly NumVarStatMod slow = new NumVarStatMod(ChaosFlamePlugin.BloodId, 0f, 10, VarStatModType.LateMultiplicative);
        private Entity target;
        private Health health;
        private float slowApplied;

        internal static bool HasLinks => Links.Count != 0;

        internal static void BindTarget(Health hurt, Player owner, bool enhanced)
        {
            if (hurt == null || owner == null || hurt.CurrentHealthValue <= 0 || !ChaosReturnOrb.IsEnemy(owner, hurt.entityScript))
                return;
            BloodLink link;
            if (!Links.TryGetValue(hurt, out link))
            {
                link = hurt.entityScript.gameObject.AddComponent<BloodLink>();
                link.target = hurt.entityScript;
                link.health = hurt;
                Links.Add(hurt, link);
            }
            link.Bind(owner, enhanced);
        }

        internal static void OnHit(Health hurt, Player owner, AttackInfo attack)
        {
            if (attack.skillID == ChaosFlamePlugin.BloodId)
                BindTarget(hurt, owner, attack.skillLevel == 2);
            BloodLink link;
            if (!Links.TryGetValue(hurt, out link))
                return;
            foreach (Binding binding in link.bindings)
            {
                if (binding.Owner != owner || !IsActive(binding))
                    continue;
                float healing = binding.HealRemainder + attack.damage * binding.Lifesteal;
                int points = Mathf.FloorToInt(healing + 0.0001f);
                binding.HealRemainder = healing - points;
                Heal(owner, points);
                return;
            }
        }

        internal static void Heal(Player owner, int points)
        {
            if (points > 0 && owner.health != null && owner.health.CurrentHealthValue > 0 && (owner.health.HealthPercentage < 1f || owner.health.allowOverheal.CurrentValue))
                owner.health.RestoreHealth(points, playSound: false);
        }

        private void Bind(Player owner, bool enhanced)
        {
            Binding binding = bindings.Find(entry => entry.Owner == owner);
            if (binding == null)
            {
                binding = new Binding { Owner = owner, Visual = BloodChain.Create(owner, target) };
                bindings.Add(binding);
            }
            float now = Time.time;
            if (binding.Expires <= now)
                binding.NextDrain = now + 1f;
            binding.Expires = now + Duration;
            binding.Reduction = enhanced ? 0.45f : 0.35f;
            binding.Lifesteal = enhanced ? 0.60f : 0.30f;
            UpdateSlow();
        }

        internal static void ApplyDamageRules(Health victim, ref AttackInfo attack, Entity source)
        {
            if (attack == null || attack.damage <= 0 || attack.skillID == ChaosFlamePlugin.BloodLinkTickId
                || (!HasLinks && attack.skillID != ChaosFlamePlugin.BloodId))
                return;

            Entity attacker = ProjectileContact.Source(source, attack, ProjectileContact.For(victim, attack));
            BloodLink sourceLink;
            float reduction = attacker != null && attacker.health != null && Links.TryGetValue(attacker.health, out sourceLink)
                ? sourceLink.StrongestReduction() : 0f;
            var player = attacker as Player;
            BloodLink victimLink;
            bool boost = player != null && ChaosReturnOrb.IsEnemy(player, victim.entityScript)
                && !attack.isDamageOverride && !attack.isStatusEffect
                && (attack.skillID == ChaosFlamePlugin.BloodId
                    || (Links.TryGetValue(victim, out victimLink)
                        && victimLink.bindings.Exists(entry => entry.Owner == player && IsActive(entry))));
            if (!boost && reduction <= 0f)
                return;

            attack = new AttackInfo(attack);
            if (boost)
            {
                attack.damage = Mathf.FloorToInt(attack.damage * 1.5f);
                if (!attack.isCritical)
                {
                    Attack.globalCritEventHandlers?.Invoke(attack, attacker, victim.entityScript);
                    attack.isCritical = true;
                    if (attack.critDmgModifier <= 0f)
                        attack.critDmgModifier = 1.5f;
                    attack.damage = Mathf.FloorToInt(attack.damage * attack.critDmgModifier);
                }
                attack.critHitChance = 0f;
            }
            attack.damage = Mathf.CeilToInt(attack.damage * (1f - reduction) - 0.0001f);
        }

        internal static void ClearOwner(Player owner)
        {
            foreach (BloodLink link in Links.Values)
                link.RemoveExpired(owner);
        }

        private static bool CanDrain(Binding binding) => binding.Owner != null
            && binding.Owner.gameObject.activeInHierarchy && binding.Owner.health != null
            && binding.Owner.health.CurrentHealthValue > 0;

        private static bool IsActive(Binding binding) => Time.time < binding.Expires && CanDrain(binding);

        private float StrongestReduction()
        {
            float result = 0f;
            foreach (Binding binding in bindings)
            {
                if (IsActive(binding))
                    result = Mathf.Max(result, binding.Reduction);
            }
            return result;
        }

        private void UpdateSlow()
        {
            float reduction = StrongestReduction();
            if (slowApplied == reduction || target == null || target.movement == null)
                return;
            target.movement.moveSpeedStat.RemoveMod(slow);
            slowApplied = reduction;
            if (reduction > 0f)
            {
                slow.modValue = -reduction;
                target.movement.moveSpeedStat.AddMod(slow);
            }
        }

        private void RemoveExpired(Player owner = null)
        {
            for (int i = bindings.Count - 1; i >= 0; i--)
            {
                Binding binding = bindings[i];
                if (IsActive(binding) && (owner == null || binding.Owner != owner))
                    continue;
                if (binding.Visual != null)
                    Destroy(binding.Visual.gameObject);
                bindings.RemoveAt(i);
            }
            UpdateSlow();
        }

        private void Update()
        {
            if (health == null || health.CurrentHealthValue <= 0)
            {
                Destroy(this);
                return;
            }
            float now = Time.time;
            for (int i = 0; i < bindings.Count; i++)
            {
                Binding binding = bindings[i];
                while (binding.NextDrain <= binding.Expires && binding.NextDrain <= now
                    && CanDrain(binding) && health != null && health.CurrentHealthValue > 0)
                {
                    binding.NextDrain += 1f;
                    Drain(binding.Owner);
                }
            }
            RemoveExpired();
            if (bindings.Count == 0)
                Destroy(this);
        }

        private void Drain(Player owner)
        {
            int before = health.CurrentHealthValue;
            health.TakeDamage(new AttackInfo
            {
                entity = owner,
                gameObject = owner.gameObject,
                skillCategory = owner.skillCategory,
                skillID = ChaosFlamePlugin.BloodLinkTickId,
                elementType = ElementType.Chaos,
                subElementType = ElementType.Chaos,
                attackerPosition = ChaosReturnOrb.Center(owner),
                targetPosition = ChaosReturnOrb.Center(target),
                damage = 10,
                isDamageOverride = true,
                isStatusEffect = true,
                canHitStun = false,
                showDamageEffect = false,
                shakeCamera = false,
                odProgMultiplier = 0f
            }, owner, critPreCalculated: true);
            Heal(owner, Mathf.Clamp(before - health.CurrentHealthValue, 0, 10));
        }

        private void OnDisable()
        {
            if (!ReferenceEquals(health, null))
                Links.Remove(health);
            foreach (Binding binding in bindings)
            {
                if (binding.Visual != null)
                    Destroy(binding.Visual.gameObject);
            }
            bindings.Clear();
            UpdateSlow();
        }
    }

    internal static class BloodLaser
    {
        private const float Range = 12f;
        private const int NormalLevel = 1;

        internal static void Fire(Player owner, Vector2 direction, StatData data, int level, bool enhanced)
        {
            if (direction.sqrMagnitude < 0.001f)
                direction = Vector2.down;
            direction.Normalize();
            Vector2 origin = owner.attackOriginTrans.position;
            RaycastHit2D wall = Physics2D.Raycast(origin, direction, Range, ChaosCollisions.layerUpperWallAndObst);
            float length = wall.collider == null ? Range : wall.distance;
            WardLight.Cast(owner,2,.37f);
            float width = enhanced ? 0.88f : 0.48f;
            DrawBeam(origin, direction, length, width);
            SceneryHits.Strike(owner,origin,origin+direction*length,width,ChaosFlamePlugin.BloodId,enhanced?2:1,data.GetValue<int>(StatData.damageStr,level));

            var targets = new List<Entity>();
            foreach (GameObject candidate in GameController.enemies)
            {
                if (candidate != null)
                    AddTarget(targets, candidate.GetComponent<Entity>(), owner, origin, direction, length, width);
            }
            if (GameController.pvpOn)
            {
                foreach (Player candidate in GameController.activePlayers)
                    AddTarget(targets, candidate, owner, origin, direction, length, width);
            }
            foreach (Entity target in targets)
            {
                if (!ChaosReturnOrb.IsEnemy(owner, target))
                    continue;
                Vector2 center = ChaosReturnOrb.Center(target);
                target.health.TakeDamage(new AttackInfo
                {
                    entity = owner,
                    gameObject = owner.gameObject,
                    skillCategory = owner.skillCategory,
                    skillID = ChaosFlamePlugin.BloodId,
                    skillLevel = enhanced ? 2 : NormalLevel,
                    elementType = ElementType.Chaos,
                    subElementType = ElementType.Chaos,
                    attackerPosition = origin,
                    targetPosition = center,
                    damage = data.GetValue<int>(StatData.damageStr, level),
                    critDmgModifier = data.GetValue<float>(StatData.critDmgStr, level),
                    canHitStun = false,
                    shakeCamera = false
                }, owner, critPreCalculated: true);
                ChaosBurst.Spawn(center, 5);
            }
        }

        private static void AddTarget(List<Entity> result, Entity candidate, Player owner,
            Vector2 origin, Vector2 direction, float length, float width)
        {
            if (!ChaosReturnOrb.IsEnemy(owner, candidate) || result.Contains(candidate))
                return;
            Vector2 offset = ChaosReturnOrb.Center(candidate) - origin;
            float forward = Vector2.Dot(offset, direction);
            float across = Mathf.Abs(direction.x * offset.y - direction.y * offset.x);
            float radius = candidate.hurtBoxCollider != null
                ? Mathf.Clamp(candidate.hurtBoxCollider.bounds.extents.x, 0.3f, 0.75f) : 0.35f;
            if (forward >= 0 && forward - radius <= length && across <= width * 0.5f + radius
                && Physics2D.Linecast(origin, ChaosReturnOrb.Center(candidate), ChaosCollisions.layerUpperWallAndObst).collider == null)
                result.Add(candidate);
        }

        private static void DrawBeam(Vector2 start, Vector2 direction, float length, float width)
        {
            var beam = Globals.ChaosInst<ChaosBeam>(ChaosBeam.Prefab, null, start, Globals.GetRotationQuaternion(direction));
            beam.gameObject.name = "Chaos Bloodlust Laser";
            // Keep the vanilla emitter/animator, while the arcana applies its single hit itself.
            beam.attack.gameObject.SetActive(false);
            beam.beamThickness = width;
            beam.travelSpeed = 96f;
            beam.attackDuration = 0.42f;
            beam.hitInterval = 0.06f;
            beam.maxRange = length;
        }
    }
}
