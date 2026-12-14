using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ChaosFlame
{
    internal sealed class ChaosReturnOrb : MonoBehaviour
    {
        private const float Speed = 17f;
        private const float SeekRadius = 14f;
        private static readonly Collider2D[] nearby = new Collider2D[96];
        private static Sprite sprite;

        private Player owner;
        private Entity enemy;
        private Projectile incoming;
        private Vector2 direction;
        private float releasedAt,echoDistance;
        private float nextSearch;
        private int damage;
        private string skillId;

        internal static void Fire(Player owner, Entity enemy, Vector2 aim, long returnedDamage, int orbDamage,
            int maxOrbs, string skillId)
        {
            int count = (int)Math.Min(maxOrbs, 1 + (returnedDamage - 1) / orbDamage);
            if (aim.sqrMagnitude < 0.001f)
                aim = enemy != null ? Center(enemy) - (Vector2)owner.hurtBoxTransform.position : Vector2.up;
            float startAngle = Mathf.Atan2(aim.y, aim.x) * Mathf.Rad2Deg;
            Vector3 origin = Center(owner);
            if (sprite == null)
                sprite = FlameArt.MakeOrb();
            owner.StartCoroutine(LaunchVolley(owner, enemy, orbDamage, skillId, count, startAngle, origin));
        }

        private static IEnumerator LaunchVolley(Player owner, Entity enemy, int orbDamage, string skillId,
            int count, float startAngle, Vector3 origin)
        {
            Scene scene = SceneManager.GetActiveScene();
            for (int i = 0; i < count; i++)
            {
                if (i > 0 && i % 48 == 0)
                {
                    do { yield return null; }
                    while (Time.deltaTime == 0f && SceneManager.GetActiveScene().Equals(scene));
                    if (owner == null || owner.health.CurrentHealthValue <= 0 || !SceneManager.GetActiveScene().Equals(scene))
                        yield break;
                }
                Vector2 outward = (Vector2)(Quaternion.Euler(0f, 0f, startAngle + i * 360f / count) * Vector3.right);
                var obj = new GameObject("Chaos Reversal Orb");
                obj.transform.position = origin + (Vector3)outward * 0.40f;
                SpriteRenderer renderer = obj.AddComponent<SpriteRenderer>();
                renderer.sprite = sprite;
                renderer.sortingLayerID = owner.spriteRenderer.sortingLayerID;
                renderer.sortingOrder = owner.spriteRenderer.sortingOrder + 1;
                var orb = obj.AddComponent<ChaosReturnOrb>();
                orb.owner = owner;
                orb.enemy = enemy;
                orb.direction = outward;
                orb.releasedAt = Time.time;
                orb.damage = orbDamage;
                orb.skillId = skillId;
            }
        }

        internal static Entity ResolveEnemy(Player owner, Entity source) => IsEnemy(owner, source) ? source : null;

        internal static bool IsEnemy(Player owner, Entity candidate)
        {
            if (candidate == null || candidate == owner || !candidate.gameObject.activeInHierarchy
                || candidate.health == null || candidate.health.CurrentHealthValue <= 0)
            {
                return false;
            }
            if (candidate is Player)
                return GameController.pvpOn;
            return candidate is Enemy && (GameController.allies == null || !GameController.allies.Contains(candidate.gameObject));
        }

        internal static bool CanIntercept(Projectile projectile, Player owner)
        {
            if (projectile == null || !projectile.gameObject.activeInHierarchy || projectile.ignoreNegate
                || projectile.ignoreReflect || projectile.forcedReturn || projectile.attackBox == null
                || !projectile.attackBox.gameObject.activeInHierarchy || projectile.attackBox.atkInfo == null)
            {
                return false;
            }
            AttackInfo attack = projectile.attackBox.atkInfo;
            if (projectile.parentEntity == owner || projectile.parentObject == owner.gameObject
                || attack.entity == owner || attack.skillCategory == owner.skillCategory
                || (!GameController.pvpOn && (projectile.parentEntity is Player || attack.entity is Player)))
            {
                return false;
            }
            return attack.targetNames != null && (attack.targetNames.Contains(Globals.allyHBStr)
                || attack.targetNames.Contains(Globals.allyFCStr)
                || (GameController.pvpOn && attack.targetNames.Contains(Globals.ffaHBStr)));
        }

        private void Update()
        {
            Vector2 position = transform.position;
            float age = Time.time - releasedAt;
            if (owner == null || !owner.gameObject.activeInHierarchy || owner.health.CurrentHealthValue <= 0
                || age >= 4.5f)
            {
                Destroy(gameObject);
                return;
            }
            if (HorizonShots.CatchReturn(this,damage,direction) || BorrowField.CatchReturn(this,damage,direction)) { enabled=false; Destroy(this); return; }
            if (Time.deltaTime <= 0f)
                return;

            if (!IsEnemy(owner, enemy))
                enemy = null;
            if (incoming != null && !CanIntercept(incoming, owner))
                incoming = null;
            if (enemy == null && incoming == null && Time.time >= nextSearch)
            {
                nextSearch = Time.time + 0.15f;
                incoming = FindProjectile(position);
                if (incoming == null)
                    enemy = FindEnemy(position);
            }

            bool fromTwin=TimeClone.For(owner)?.ElderMirror==true;
            float step = Speed * Time.deltaTime*(fromTwin?.5f:1);
            if(fromTwin && (echoDistance+=step)>=6f){Destroy(gameObject);return;}
            if (age >= 0.10f && (enemy != null || incoming != null))
            {
                Vector2 destination = enemy != null ? Center(enemy) : (Vector2)incoming.attackBox.transform.position;
                Vector2 offset = destination - position;
                float radius = enemy != null ? HitRadius(enemy) : 0.38f;
                if (offset.sqrMagnitude <= (radius + step) * (radius + step)
                    && Physics2D.Linecast(position, destination, ChaosCollisions.layerAllWall).collider == null)
                {
                    Impact(position);
                    return;
                }
                float cross = direction.x * offset.y - direction.y * offset.x;
                float angle = Mathf.Atan2(cross, Vector2.Dot(direction, offset)) * Mathf.Rad2Deg;
                direction = (Vector2)(Quaternion.Euler(0f, 0f, Mathf.Clamp(angle, -900f * Time.deltaTime, 900f * Time.deltaTime)) * direction);
            }

            Vector2 next = position + direction * step;
            if(SceneryHits.Strike(owner,position,next,.18f,skillId,1,damage,null,true)){Destroy(gameObject);return;}
            if (Physics2D.Linecast(position, next, ChaosCollisions.layerAllWall).collider != null)
            {
                Destroy(gameObject);
                return;
            }
            transform.position = next;
        }

        private Projectile FindProjectile(Vector2 position)
        {
            Projectile closest = null;
            float bestDistance = SeekRadius * SeekRadius;
            int count = Physics2D.OverlapCircleNonAlloc(position, SeekRadius, nearby, ~0);
            for (int i = 0; i < count; i++)
            {
                Projectile candidate = nearby[i].GetComponentInParent<Projectile>();
                nearby[i] = null;
                if (!CanIntercept(candidate, owner))
                    continue;
                Vector2 target = candidate.attackBox.transform.position;
                float distance = (position - target).sqrMagnitude;
                if (distance < bestDistance && Physics2D.Linecast(position, target, ChaosCollisions.layerAllWall).collider == null)
                {
                    bestDistance = distance;
                    closest = candidate;
                }
            }
            return closest;
        }

        private Entity FindEnemy(Vector2 position)
        {
            Entity closest = null;
            float bestDistance = SeekRadius * SeekRadius;
            foreach (GameObject obj in GameController.enemies)
            {
                if (obj == null)
                    continue;
                Entity candidate = obj.GetComponent<Entity>();
                if (!IsEnemy(owner, candidate))
                    continue;
                Vector2 target = Center(candidate);
                float distance = (position - target).sqrMagnitude;
                if (distance < bestDistance && Physics2D.Linecast(position, target, ChaosCollisions.layerAllWall).collider == null)
                {
                    bestDistance = distance;
                    closest = candidate;
                }
            }
            return closest;
        }

        private void Impact(Vector2 position)
        {
            if (enemy != null)
            {
                enemy.health.TakeDamage(new AttackInfo
                {
                    entity = owner,
                    gameObject = owner.gameObject,
                    skillCategory = owner.skillCategory,
                    skillID = skillId,
                    elementType = ElementType.Chaos,
                    subElementType = ElementType.Chaos,
                    attackerPosition = position,
                    targetPosition = Center(enemy),
                    damage = damage,
                    isDamageOverride = true,
                    canHitStun = false,
                    shakeCamera = false,
                    odProgMultiplier = 0f
                }, owner, critPreCalculated: true);
            }
            else
            {
                incoming.ResetProjectile();
                SoundManager.PlayWithDistAndSPR("ImpactReflect", position);
            }
            ChaosBurst.Spawn(position, 4);
            Destroy(gameObject);
        }

        internal static Vector2 Center(Entity entity)
        {
            if (entity.hurtBoxCollider != null && entity.hurtBoxCollider.isActiveAndEnabled)
                return entity.hurtBoxCollider.bounds.center;
            return entity.hurtBoxTransform != null ? entity.hurtBoxTransform.position : entity.transform.position;
        }

        private static float HitRadius(Entity entity) => entity.hurtBoxCollider != null
            ? Mathf.Clamp(entity.hurtBoxCollider.bounds.extents.x, 0.30f, 0.72f) : 0.35f;
    }
}
