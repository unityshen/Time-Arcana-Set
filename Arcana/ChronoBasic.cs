using HarmonyLib;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ChaosFlame
{
    public sealed class ChronoCrushState : Player.NegMeleeState
    {
        private float releasedDebt;
        public ChronoCrushState(FSM fsm, Player player) : base(ChaosFlamePlugin.BasicId, fsm, player)
        {
            isUnlocked = true;
            isBasic = true;
            isMeleeSkill = true;
            isProjectileSkill = true;
            setParent = false;
            destroyAttackObjectOnExit = false;
            flipObjectForBackhand = false;
            maxComboCount = 3;
            animStartTime = 0f;
            animHoldTime = 0.01f;
            animExecTime = 0f;
            baseCancelThreshold = 0.45f;
            finalCancelThreshold = 0.6f;
            baseRunThreshold = 0.7f;
            finalRunThreshold = 0.8f;
            attackMoveSpeedMod = new NumVarStatMod(atkMoveModStr, 10f, 10, VarStatModType.OverrideWithMods);
            finalAttackMoveSpeedMod = new NumVarStatMod(atkMoveModStr, 16f, 10, VarStatModType.OverrideWithMods);
            chargeTimeStat.SetInitialBaseValue(4f);
        }

        // Both tiers use the same native integer stat. Empowered hits share their fractional damage below.
        internal static SkillStats CreateStats() => new SkillStats
        {
            ID = new[] { ChaosFlamePlugin.BasicId },
            elementType = new[] { "Chaos" },
            targetNames = new[] { Globals.enemyHBStr, "DestructibleHurtBox" },
            hitStunDurationModifier = new[] { 1f },
            knockbackMultiplier = new[] { 10f },
            knockbackOverwrite = new[] { true },
            damage = new[] { 1, 1 },
            overdriveProgressMultiplier = new[] { 0.75f },
            overdriveSingleIncrease = new[] { true }
        };

        public override void SetEmpowered(bool status, BoolVarStatMod modifier)
        {
            base.SetEmpowered(status, modifier);
            chargeTimeStat.BaseValue = IsEmpowered ? 3f : 4f;
            chargeTimeStat.Recalculate();
        }

        public override void OnEnter()
        {
            releasedDebt=0f;
            bool canCharge=allowCharge;
            if(ChaosTimeStop.Active || TimeClone.IsClone(parent)) allowCharge=false;
            try { base.OnEnter(); } finally { allowCharge=canCharge; }
        }

        public override void HandleHoldButton()
        {
            if(ChaosTimeStop.Active || TimeClone.IsClone(parent))
            {
                isCharged=false;
                releasedDebt=0f;
                holdReleased=true;
                return;
            }
            base.HandleHoldButton();
            // A tap remains a normal shot even with Dawn Debt. Hold at least 0.35s to borrow time.
            float elapsed=chargeTimeStat.CurrentValue*ChargePercentage;
            if(holdReleased && !isCharged && elapsed>=.35f && !ChaosTimeStop.Active && TimeRelics.Has(parent,TimeRelics.Debt))
                releasedDebt=Mathf.Max(0f,chargeTimeStat.CurrentValue-elapsed);
        }

        internal static int OrbCount(bool enhanced,int pieces)=>(3+pieces)*(enhanced?2:1);

        public override void ExecuteAttack()
        {
            parent.movement.EndMovement();
            HandleComboCount(comboCounter);
            HandleSelfTransition(comboCounter);
            AnnounceSkillExecuteEvent();

            Vector2 aim = inputVector.sqrMagnitude > 0.001f ? inputVector.normalized :
                Entity.GetFacingDirectionVector(parent.facingDirection);
            Vector2 origin = parent.attackOriginTrans.position;
            int count = OrbCount(IsEmpowered,ChronoBeads.Count(parent));
            var volley = new ChronoCrushHoming[count];
            var progress=TimeSkillGrowth.For(parent);
            bool echo=progress.Ticks>=4;
            if(echo) progress.Ticks=0;
            var stamp=new TimeCrushVolley(progress);
            for (int i = 0; i < count; i++)
            {
                FireOrb(origin, aim, i, volley);
                volley[i].Volley=stamp;
                if(volley[i].Target!=null) stamp.Required.Add(volley[i].Target.GetInstanceID());
            }
            if(echo)
            {
                var targets=new Entity[count];
                for(int i=0;i<count;i++) targets[i]=volley[i].Target;
                parent.StartCoroutine(Echo(origin,aim,targets));
            }
            SoundManager.PlayWithDistAndSPR("ChaosBall", origin, 0.52f);

            if (!TimeClone.IsClone(parent) && !ChaosTimeStop.Active && !useBaseMAS && (isCharged || releasedDebt>0f))
            {

                ChaosTimeStop.Begin(parent);
                fsm.ChangeState(fsm.defaultStateName);
            }
        }

        private IEnumerator Echo(Vector2 origin,Vector2 aim,Entity[] targets)
        {
            yield return new WaitForSeconds(.22f);
            if(parent==null || parent.IsDead) yield break;
            var volley=new ChronoCrushHoming[targets.Length];
            bool retarget=TimeRelics.Has(parent,TimeRelics.Gear);
            for(int i=0;i<volley.Length;i++)
            {
                FireOrb(origin,aim,i,volley);
                volley[i].SetEchoTarget(targets[i],aim,retarget);
            }
        }

        private static readonly int subIdle=Animator.StringToHash("IdleSub");
        private void FireOrb(Vector2 origin, Vector2 aim, int index, ChronoCrushHoming[] volley)
        {
            var orb = ChaosInst<ChaosBall>(ChaosBall.Prefab, origin);
            orb.parentObject = parent.gameObject;
            orb.parentEntity = parent;
            // Use the native small chaos sphere without creating its parent or orbiting satellites.
            orb.isMain = false;
            orb.isSubBall = true;
            orb.subProjCount = 0;
            orb.useArc = false;
            orb.goThroughWalls = false;
            orb.disableOnHit = true;
            orb.destroyOnDisable = true;
            orb.moveSpeed = ChronoCrushHoming.Speed * (IsEmpowered ? 2f : 1f);
            orb.flyTime = orb.lifeTime = ChronoCrushHoming.FlightTime;
            var animator=orb.anim;
            if(animator!=null && animator.isActiveAndEnabled && animator.runtimeAnimatorController!=null &&
                animator.layerCount>0 && animator.HasState(0,subIdle))animator.Play(subIdle,0,0f);
            orb.EnableColliders();
            orb.attackBox.SetAttackInfo(parent.skillCategory, skillID, IsEmpowered ? 2 : 1);
            orb.attackBox.atkInfo=new AttackInfo(orb.attackBox.atkInfo);
            var names=new List<string>(orb.attackBox.atkInfo.targetNames);
            if(!names.Contains(Globals.destHBStr))names.Add(Globals.destHBStr);
            orb.attackBox.atkInfo.targetNames=names;
            orb.attackBox.atkInfo.entity = parent;
            orb.attackBox.atkInfo.gameObject = orb.gameObject;
            orb.attackBox.parentObject = parent.gameObject;
            orb.alwaysWinCollision = parent.inventory.ContainsItem(MeleeBasicNegatesProjectiles.staticID);
            var seeker = orb.gameObject.AddComponent<ChronoCrushHoming>();
            volley[index] = seeker;
            seeker.Launch(parent, orb, aim, index, volley);
        }
    }

    internal sealed class ChronoCrushHoming : MonoBehaviour
    {
        private Player owner;
        internal const float Speed = 18f;
        internal const float FlightTime = 1.25f;
        private ChaosBall projectile;
        private ChronoCrushHoming[] volley;
        internal Entity Target { get; private set; }
        private float nextSearch;
        internal TimeCrushVolley Volley;
        private bool echoFixed,spentOnScenery;
        internal void SetEchoTarget(Entity assigned,Vector2 aim,bool canRetarget)
        {
            echoFixed=!canRetarget;
            if(Eligible(assigned)) Target=assigned;
            else if(!canRetarget) Target=null;
            SetDirection(Target!=null ? (ChaosReturnOrb.Center(Target)-(Vector2)transform.position).normalized : aim);
        }

        internal void Launch(Player player, ChaosBall orb, Vector2 aim, int index, ChronoCrushHoming[] siblings)
        {
            owner = player;
            projectile = orb;
            volley = siblings;
            Vector2 origin = orb.transform.position;
            Target = FindTarget(origin);
            float reach=Target==null?4f:Mathf.Min(4f,Vector2.Distance(origin,ChaosReturnOrb.Center(Target)));
            var prop=SceneryHits.AimedProp(origin,aim.normalized,reach);
            if(prop!=null)Target=prop;
            Vector2 toward = Target != null ? ChaosReturnOrb.Center(Target) - origin : aim;
            if (toward.sqrMagnitude > 0.0001f) aim = toward.normalized;
            float lane = index - (siblings.Length - 1) * 0.5f;
            Vector2 side = new Vector2(-aim.y, aim.x);
            Vector2 start = origin + aim * 0.12f + side * lane * 0.29f;
            if (Globals.CheckLine(origin, start, ChaosCollisions.layerUpperWallAndObst))
                orb.rigidbody2D.position = start;
            SetDirection(Quaternion.Euler(0f, 0f, lane * 12f) * aim);
        }

        // Use the hurtbox and faction list that combat actually uses. Hostile minions and
        // turrets are Entity subclasses that do not derive from Enemy.
        private bool Eligible(Entity entity)
        {
            if (entity == null || entity == owner || entity.health == null || entity.health.invulnerable
                || entity.health.CurrentHealthValue <= 0 || entity.hurtBoxCollider == null
                || !entity.hurtBoxCollider.enabled || !entity.hurtBoxCollider.gameObject.activeInHierarchy)
                return false;
            if(SceneryHits.Valid(entity))return true;
            return entity.hurtBoxCollider.name == Globals.enemyHBStr &&
                (GameController.allies == null || !GameController.allies.Contains(entity.gameObject));
        }

        private Entity FindTarget(Vector2 origin)
        {
            Entity best = null;
            int bestAssigned = int.MaxValue;
            float range = projectile.moveSpeed * FlightTime;
            float bestDistance = range * range;
            foreach (GameObject obj in GameController.enemies)
            {
                var entity = obj != null ? Entity.GetEntityFromObject(obj) : null;
                if (!Eligible(entity)) continue;
                Vector2 point = ChaosReturnOrb.Center(entity);
                float distance = (point - origin).sqrMagnitude;
                if (distance > range * range) continue;
                int assigned = 0;
                if (volley.Length > 1)
                {
                    foreach (var other in volley)
                        if (other != null && other != this && other.Target == entity && other.isActiveAndEnabled)
                            assigned++;
                }
                if (assigned > bestAssigned || (assigned == bestAssigned && distance >= bestDistance)
                    || !Globals.CheckLine(origin, point, ChaosCollisions.layerUpperWallAndObst)) continue;
                best = entity;
                bestDistance = distance;
                bestAssigned = assigned;
            }
            return best;
        }

        private void FixedUpdate()
        {
            if (owner == null || projectile == null || !projectile.enabled || projectile.parentEntity != owner)
                return;
            Vector2 origin = projectile.rigidbody2D.position;
            if(spentOnScenery)return;
            if(!ChaosTimeStop.Active){
                var next=origin+projectile.moveVector.normalized*projectile.moveSpeed*Time.fixedDeltaTime;
                var info=projectile.attackBox.atkInfo;
                if(SceneryHits.Strike(owner,origin,next,.18f,ChaosFlamePlugin.BasicId,info.skillLevel,info.damage,null,true,info)){
                    spentOnScenery=true;
                    projectile.gameObject.SetActive(false);
                    Destroy(projectile.gameObject);
                    return;
                }
            }
            if (!Eligible(Target))
            {
                Target = null;
                if(echoFixed) return;
                if (Time.time < nextSearch) return;
                nextSearch = Time.time + .08f * Speed / projectile.moveSpeed;
                Target = FindTarget(origin);
                if (Target == null) return;
            }
            Vector2 toward = ChaosReturnOrb.Center(Target) - origin;
            if (toward.sqrMagnitude < 0.0025f)
                return;
            SetDirection(Vector3.RotateTowards(projectile.moveVector, toward.normalized,
                Mathf.PI * 7f * (projectile.moveSpeed / Speed) * Time.fixedDeltaTime, 0f));
        }

        private void SetDirection(Vector2 direction)
        {
            projectile.moveVector = direction.normalized;
            projectile.attackBox.knockbackOverwriteVector = projectile.moveVector;
        }

        internal bool CanHit(Collider2D col)
        {
            // Scenery is resolved by the swept projectile path, even for chests named EnemyHurtBox.
            if(col.GetComponentInParent<Destructible>()!=null)return false;
            if (projectile.parentEntity != owner || !Eligible(Target) || col.name != Globals.enemyHBStr)
                return true;
            return Target == col.GetComponentInParent<Entity>();
        }
    }

    // Preserve half a point between connected hits, including hits on different enemies.
    // Roll crits and attacker modifiers first, then apply the result to shields and health.
    [HarmonyPatch(typeof(Health),nameof(Health.AnnouncePreShieldEvent))]
    internal static class EmpoweredOrbDamage
    {
        static void Postfix(Health __instance,AttackInfo givenAtkInfo,Entity attackEntity,ref bool ___minDmgRequired)
        {
            if(givenAtkInfo.skillID!=ChaosFlamePlugin.BasicId || givenAtkInfo.skillLevel!=2 || givenAtkInfo.damage<=0 ||
                __instance.invulnerable || __instance.CurrentHealthValue<=0 || ChaosTimeStop.IsFlushingBurst)return;
            var owner=attackEntity as Player ?? givenAtkInfo.entity as Player;
            if(owner==null)return;
            var progress=TimeSkillGrowth.For(owner);
            int damage=givenAtkInfo.damage;
            int halves=(damage&1)+progress.HalfOrbRemainder;
            givenAtkInfo.damage=(damage>>1)+(halves>>1);
            progress.HalfOrbRemainder=halves&1;
            ___minDmgRequired=givenAtkInfo.damage>0;
        }
    }

    internal sealed class TimeCrushVolley
    {
        internal readonly HashSet<int> Required=new HashSet<int>();
        private readonly HashSet<int> hits=new HashSet<int>();
        private readonly TimeSkillGrowth growth;
        private bool credited;
        internal TimeCrushVolley(TimeSkillGrowth progress) { growth=progress; }
        internal void Hit(Entity target)
        {
            if(credited || growth==null || target==null || !Required.Contains(target.GetInstanceID())) return;
            hits.Add(target.GetInstanceID());
            if(hits.Count==Required.Count)
            {
                credited=true;
                growth.Ticks=Mathf.Min(4,growth.Ticks+1);
                if(growth.Ticks==4) ChaosBurst.Spawn(growth.transform.position,6);
            }
        }
    }

    [HarmonyPatch(typeof(Health), nameof(Health.AnnounceTakeDamageActual))]
    internal static class TimeCrushHit
    {
        private static void Postfix(Health __instance,AttackInfo __0)
        {
            if(__0.skillID!=ChaosFlamePlugin.BasicId || (__0.damage<=0 && __0.skillLevel!=2) || __0.gameObject==null) return;
            var orb=__0.gameObject.GetComponentInParent<ChronoCrushHoming>();
            if(!(__instance.entityScript is Destructible) && orb!=null && orb.Volley!=null) orb.Volley.Hit(__instance.entityScript);
        }
    }

    // Keep the other two shots from being consumed by a front enemy in a line of three.
    [HarmonyPatch(typeof(Attack), nameof(Attack.CheckCollision))]
    internal static class ChronoCrushHitFilter
    {
        private static void Postfix(Attack __instance, Collider2D col, ref bool __result)
        {
            if (!__result || __instance.atkInfo.skillID != ChaosFlamePlugin.BasicId) return;
            var seeker = __instance.GetComponentInParent<ChronoCrushHoming>();
            if (seeker != null) __result = seeker.CanHit(col);
        }
    }
}
