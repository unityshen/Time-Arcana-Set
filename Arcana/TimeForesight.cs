using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ChaosFlame
{
    /// <summary>
    /// Only charged dashes leave attackable silhouettes. Striking one stops its attacker.
    /// </summary>
    public sealed class ForesightDashState : Player.BaseDashState
    {
        private Vector2 departure;
        private Vector2 destination;
        private float elapsed;
        private bool chargedDash, tailPlaced;
        private bool midDecoySpawned;
        private RainbowTrailController visualTrail;

        public ForesightDashState(FSM fsm, Player player) : base(TimeIds.Foresight, fsm, player)
        {
            isUnlocked = true;
            showEffects = false;
            playSFX = false;
            dashDuration = TimeSpaceConfig.ForesightDashDuration;
            InitChargeSkillSettings(2, 0f, skillData, this);
        }

        internal static SkillStats CreateStats() => new SkillStats
        {
            ID = new[] { TimeIds.Foresight },
            elementType = new[] { TimeBook.ElementName },
            subElementType = new[] { "Chaos" },
            targetNames = new[] { Globals.enemyHBStr },
            cooldown = new[] { TimeSpaceConfig.ForesightCooldownNormal, TimeSpaceConfig.ForesightCooldownEmpowered },
            duration = new[] { TimeSpaceConfig.ForesightDashDuration },
            damage = new[] { 0 }
        };

        public override void SetEmpowered(bool givenStatus, BoolVarStatMod givenMod)
        {
            base.SetEmpowered(givenStatus, givenMod);
            SetSkillLevel(IsEmpowered ? 2 : 1);
        }

        public override bool IsReady()
        {
            var armor = parent != null ? parent.GetComponent<ArmorMotion>() : null;
            return (armor == null || !armor.Rooted) && base.IsReady();
        }

        public override void OnEnter()
        {
            chargedDash = cooldownRef != null && cooldownRef.Ready;
            tailPlaced = false;
            base.OnEnter();
            if (!chargedDash) return;
            elapsed = 0f;
            midDecoySpawned = false;
            departure = parent.rigidbody2D.position;
            Vector2 dir = inputVector.sqrMagnitude > 0.01f
                ? inputVector.normalized
                : Entity.GetFacingDirectionVector(parent.facingDirection);
            destination = RiftDashState.FindDestination(departure, dir, TimeSpaceConfig.ForesightDashRange);
            parent.movement.EndMovement();

            // Pure visual rainbow trail (independent lifecycle from attackable decoys).
            StopVisualTrail();
            visualTrail = RainbowTrailController.Attach(parent, 0.032f, 0.22f);

            // Head decoy (Cyan)
            ForesightDecoy.Spawn(parent, departure, new Color(0.28f, 0.92f, 0.98f, 0.78f), IsEmpowered, "ForesightDecoy_Head");
            SoundManager.PlayWithDistAndSPR("Teleport", departure, 0.45f);
        }

        public override void FixedUpdate()
        {
            if (!chargedDash) { base.FixedUpdate(); return; }
            if (finishedDashing) return;
            elapsed += Time.fixedDeltaTime;
            float t = Mathf.Clamp01(elapsed / TimeSpaceConfig.ForesightDashDuration);
            parent.rigidbody2D.position = Vector2.Lerp(departure, destination, t);

            // Midpoint decoy (Emerald)
            if (!midDecoySpawned && t >= 0.5f)
            {
                midDecoySpawned = true;
                Vector2 mid = Vector2.Lerp(departure, destination, 0.5f);
                if (ChaosPlazaElders.IsWalkableFloor(mid))
                    ForesightDecoy.Spawn(parent, mid, new Color(0.32f, 0.95f, 0.58f, 0.78f), IsEmpowered, "ForesightDecoy_Mid");
            }

            if (elapsed >= TimeSpaceConfig.ForesightDashDuration)
                finishedDashing = true;
        }

        public override void DashFinished()
        {
            if (!chargedDash || tailPlaced) { base.DashFinished(); return; }
            tailPlaced = true;
            if (!finishedDashing && !Globals.CheckCircle(parent.rigidbody2D.position, 0.25f, ChaosCollisions.layerAllWallAndObst))
                parent.rigidbody2D.position = departure;

            StopVisualTrail();
            base.DashFinished();

            // Tail decoy (Violet)
            Vector2 endPos = parent.rigidbody2D.position;
            ForesightDecoy.Spawn(parent, endPos, new Color(0.75f, 0.42f, 1.00f, 0.78f), IsEmpowered, "ForesightDecoy_Tail");

            // Brief speed boost after dash
            ForesightSpeedBuff.Apply(parent, TimeSpaceConfig.ForesightSpeedBoost, TimeSpaceConfig.ForesightSpeedDuration);
            ChaosBurst.Spawn(endPos + Vector2.up * 0.4f, 4);
        }

        public override void OnExit()
        {
            StopVisualTrail();
            base.OnExit();
        }

        public override void ExitTransition()
        {
            if (parent.inputDevice != null && parent.HandleSkills(true, skillID))
                return;
            bool moving = parent.MovementEnabled && parent.inputDevice != null && parent.inputDevice.GetMoveVector() != Vector2.zero;
            fsm.ChangeState(moving ? "Run" : fsm.defaultStateName);
        }

        private void StopVisualTrail()
        {
            if (visualTrail != null)
            {
                visualTrail.StopAndDestroy();
                visualTrail = null;
            }
        }
    }

    internal sealed class ForesightSpeedBuff : MonoBehaviour
    {
        private Player owner;
        private readonly NumVarStatMod mod = new NumVarStatMod(TimeIds.Foresight + ".Speed", 0.30f, 12, VarStatModType.LateMultiplicative);
        private float expiresAt;
        private bool applied;

        internal static void Apply(Player player, float boost, float duration)
        {
            if (player == null || player.movement == null) return;
            var buff = player.GetComponent<ForesightSpeedBuff>() ?? player.gameObject.AddComponent<ForesightSpeedBuff>();
            buff.owner = player;
            buff.mod.modValue = boost;
            buff.expiresAt = Time.time + duration;
            if (!buff.applied)
            {
                player.movement.moveSpeedStat.AddMod(buff.mod);
                buff.applied = true;
            }
        }

        private void Update()
        {
            if (!applied) return;
            if (owner == null || owner.IsDead || Time.time >= expiresAt)
                Clear();
        }

        private void OnDisable() => Clear();
        private void OnDestroy() => Clear();

        internal void Clear()
        {
            if (!applied) return;
            applied = false;
            if (owner != null && owner.movement != null)
                owner.movement.moveSpeedStat.RemoveMod(mod);
        }
    }

    /// <summary>
    /// Attackable colored decoy left by T1 Foresight Dash.
    /// Registered in GameController.allies with an AllyHurtBox trigger collider so enemy AI targets and hits it.
    /// </summary>
    internal sealed class ForesightDecoy : MonoBehaviour
    {
        private static readonly HashSet<ForesightDecoy> ActiveDecoys = new HashSet<ForesightDecoy>();
        private Player owner;
        private bool empowered;
        private float expiresAt;
        private int hitsRemaining;
        private Scene activeScene;
        private SpriteRenderer bodyRenderer;
        private SpriteRenderer markerRenderer;

        internal static bool HasActive => ActiveDecoys.Count > 0;

        internal static ForesightDecoy Spawn(Player player, Vector2 position, Color tint, bool isEmpowered, string name)
        {
            if (player == null || player.spriteRenderer == null) return null;

            var go = UnityEngine.Object.Instantiate(IceDecoy.Prefab);
            go.name = name;
            var native = go.GetComponent<IceDecoy>();
            native.enabled = false; // Use the native target and hurtbox, with our own hit reaction and lifetime.
            foreach (var renderer in go.GetComponentsInChildren<Renderer>(true)) renderer.enabled = false;
            go.transform.position = position;
            go.layer = LayerMask.NameToLayer("Player");
            go.tag = "Ally";

            // Hurtbox child named Globals.allyHBStr so native enemy Attack.CheckCollision matches it.
            var hb = native.hurtBoxCollider;
            if (hb != null)
            {
                hb.gameObject.name = Globals.allyHBStr;
                hb.gameObject.tag = "Ally";
                hb.gameObject.layer = go.layer;
                hb.enabled = true;
            }

            // Sprite copy of player with rainbow hue tint
            var spriteObj = new GameObject("DecoySprite");
            spriteObj.transform.SetParent(go.transform, false);
            var sr = spriteObj.AddComponent<SpriteRenderer>();
            sr.sprite = player.spriteRenderer.sprite;
            sr.sharedMaterial = player.spriteRenderer.sharedMaterial;
            sr.transform.position = (Vector3)position + (player.spriteRenderer.transform.position - player.transform.position);
            sr.transform.localScale = player.spriteRenderer.transform.lossyScale;
            sr.flipX = player.spriteRenderer.flipX;
            sr.sortingLayerID = player.spriteRenderer.sortingLayerID;
            sr.sortingOrder = player.spriteRenderer.sortingOrder - 1;
            sr.color = tint;

            // Attackable ground marker ring so player clearly distinguishes decoys from pure trails
            var ring = TimeSkillIds.Art("DecoyRing", position, TimeArt.Sprite("reticle"),
                new Color(tint.r, tint.g, tint.b, 0.72f), 0.9f);
            ring.transform.SetParent(go.transform, true);
            ring.sortingLayerName = "FloorDoodad2";
            ring.sortingOrder = 16;

            var decoy = go.AddComponent<ForesightDecoy>();
            decoy.owner = player;
            decoy.empowered = isEmpowered;
            decoy.expiresAt = Time.time + TimeSpaceConfig.ForesightDecoyLifetime;
            decoy.hitsRemaining = TimeSpaceConfig.ForesightDecoyMaxHits;
            decoy.activeScene = SceneManager.GetActiveScene();
            decoy.bodyRenderer = sr;
            decoy.markerRenderer = ring;

            ActiveDecoys.Add(decoy);
            if (GameController.allies != null && !GameController.allies.Contains(go))
                GameController.allies.Add(go);
            return decoy;
        }

        internal static void ClearAllFor(Player player)
        {
            var copy = new List<ForesightDecoy>(ActiveDecoys);
            for (int i = 0; i < copy.Count; i++)
            {
                if (copy[i] != null && (player == null || copy[i].owner == player))
                    Destroy(copy[i].gameObject);
            }
        }

        internal void ProjectileHit(Projectile shot)
        {
            if(shot==null || !TimeRelics.Has(owner,TimeRelics.Lens))return;
            var source=shot.parentEntity ?? (shot.parentObject!=null?shot.parentObject.GetComponentInParent<Entity>():null);
            if(source==null && shot.attackBox!=null && shot.attackBox.atkInfo!=null)source=shot.attackBox.atkInfo.entity;
            if(!(source is Enemy || source is BasicMinion) || BorrowPositionState.Friendly(owner,source))return;
            var contact=shot.GetComponent<PrismContacts>() ?? shot.gameObject.AddComponent<PrismContacts>();
            if(contact.First(GetInstanceID()))OnAttackedBy(source);
        }
        internal void OnAttackedBy(Entity attacker)
        {
            if (hitsRemaining <= 0 || attacker == null || !(attacker is Enemy || attacker is BasicMinion) || attacker == owner) return;
            if (attacker.health == null || attacker.health.CurrentHealthValue <= 0) return;

            RiftBladeStunEffect.Apply(attacker,(empowered ? 3f : 2f) + TimeWardrobe.TimeStopBonus(owner));
            ChaosBurst.Spawn(transform.position + Vector3.up * 0.4f, 6);
            SoundManager.PlayWithDistAndSPR("ImpactReflect", transform.position, 0.55f);

            hitsRemaining--;
            if (hitsRemaining <= 0)
                Destroy(gameObject);
        }

        private void Update()
        {
            if (owner == null || owner.IsDead || Time.time >= expiresAt || SceneManager.GetActiveScene() != activeScene)
            {
                Destroy(gameObject);
                return;
            }
            if (markerRenderer != null)
                markerRenderer.transform.Rotate(0f, 0f, 90f * Time.deltaTime);
        }

        private void OnDestroy()
        {
            ActiveDecoys.Remove(this);
            if (GameController.allies != null)
                GameController.allies.Remove(gameObject);
        }
    }

    /// <summary>
    /// Detects enemy attacks contacting a ForesightDecoy hurtbox and applies attacker-only slow.
    /// </summary>
    [HarmonyPatch(typeof(Attack), nameof(Attack.OnTriggerEnter2D))]
    internal static class ForesightDecoyHitPatch
    {
        private static bool Prefix(Attack __instance, Collider2D col)
        {
            if (!ForesightDecoy.HasActive || __instance == null || col == null)
                return true;
            var decoy = col.GetComponentInParent<ForesightDecoy>();
            if (decoy == null)
                return true;

            var shot=__instance.GetComponentInParent<Projectile>() ?? (__instance.parentObject!=null?__instance.parentObject.GetComponentInParent<Projectile>():null);
            if(shot!=null){decoy.ProjectileHit(shot);return false;}
            AttackInfo info = __instance.atkInfo;
            if (info == null || info.targetNames == null || !(info.targetNames.Contains(Globals.allyHBStr) || info.targetNames.Contains("PlayerHurtBox")))
                return false;

            Entity attacker = __instance.entityScript ?? info.entity;
            if (attacker == null)
            {
                var proj = __instance.GetComponentInParent<Projectile>();
                if (proj != null) attacker = proj.parentEntity ?? (proj.parentObject != null ? proj.parentObject.GetComponentInParent<Entity>() : null);
            }
            if (attacker == null && __instance.parentObject != null)
                attacker = __instance.parentObject.GetComponentInParent<Entity>();

            decoy.OnAttackedBy(attacker);
            return false;
        }
    }
    internal sealed class PrismContacts:MonoBehaviour
    {
        private readonly HashSet<int> contacted=new HashSet<int>();
        internal bool First(int id)=>contacted.Add(id);
        private void OnDisable(){contacted.Clear();}
    }
    [HarmonyPatch(typeof(Projectile),"OnTriggerEnter2D")]
    internal static class PrismProjectileContact
    {
        private static void Prefix(Projectile __instance,Collider2D __0){
            if(ForesightDecoy.HasActive && __0!=null){
                var decoy=__0.GetComponentInParent<ForesightDecoy>();if(decoy!=null)decoy.ProjectileHit(__instance);
            }
        }
    }

}
