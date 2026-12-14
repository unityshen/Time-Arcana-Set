using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ChaosFlame
{
    /// <summary>
    /// Draws spatial cuts across a target or sends a blade echo through a snapshot of marked enemies.
    /// </summary>
    public sealed class RiftBladeState : Player.NegMeleeState
    {
        private float holdElapsed;
        private bool chargingField;
        private bool released;
        private RiftBladeFieldVisual fieldVisual;

        public RiftBladeState(FSM fsm, Player player) : base(TimeIds.RiftBlade, fsm, player)
        {
            isUnlocked = true;
            isBasic = true;
            isMeleeSkill = true;
            setParent = false;
            destroyAttackObjectOnExit = false;
            flipObjectForBackhand = false;
            maxComboCount = 3;
            animStartTime = 0f;
            animHoldTime = 0.01f;
            animExecTime = 0f;
            baseCancelThreshold = 0.42f;
            finalCancelThreshold = 0.58f;
            baseRunThreshold = 0.68f;
            finalRunThreshold = 0.78f;
            attackMoveSpeedMod = new NumVarStatMod(atkMoveModStr, 10f, 10, VarStatModType.OverrideWithMods);
            finalAttackMoveSpeedMod = new NumVarStatMod(atkMoveModStr, 15f, 10, VarStatModType.OverrideWithMods);
            chargeTimeStat.SetInitialBaseValue(TimeSpaceConfig.RiftBladeChargeMaxTime);
        }

        internal static SkillStats CreateStats() => new SkillStats
        {
            ID = new[] { TimeIds.RiftBlade },
            elementType = new[] { "Chaos" },
            subElementType = new[] { "Chaos" },
            targetNames = new[] { Globals.enemyHBStr, "DestructibleHurtBox" },
            hitStunDurationModifier = new[] { 1.0f, 1.25f },
            knockbackMultiplier = new[] { 4f, 5f },
            knockbackOverwrite = new[] { true },
            damage = new[] { 14, 18 },
            overdriveProgressMultiplier = new[] { 0.75f },
            overdriveSingleIncrease = new[] { true }
        };

        private bool LongBlade => TimeRelics.Has(parent,TimeRelics.Hilt);
        private float CurrentRadius()
        {
            float maxR = IsEmpowered ? TimeSpaceConfig.RiftBladeMaxRadiusEmpowered : TimeSpaceConfig.RiftBladeMaxRadiusNormal;
            float t = Mathf.Clamp01((holdElapsed - TimeSpaceConfig.RiftBladeHoldThreshold)
                / Mathf.Max(0.1f, TimeSpaceConfig.RiftBladeChargeMaxTime - TimeSpaceConfig.RiftBladeHoldThreshold));
            return Mathf.Lerp(TimeSpaceConfig.RiftBladeMinRadius, maxR, t)*(LongBlade?2f:1f);
        }

        public override void OnEnter()
        {
            holdElapsed = 0f;
            chargingField = false;
            released = false;
            CleanupVisual();
            allowCharge = true;
            useCastBar=parent.hud!=null && parent.hud.castBar!=null && !TimeClone.IsClone(parent);
            base.OnEnter();
            holdReleased = false;
        }

        public override void Update()
        {
            if (!released)
            {
                HandleHoldButton();
                if (!released) return;
            }
            base.Update();
        }

        public override void OnExit()
        {
            CleanupVisual();
            base.OnExit();
        }

        public override void HandleHoldButton()
        {
            string button = "Skill" + skillSlot;
            bool down = parent != null && parent.inputDevice != null && parent.inputDevice.GetButton(button);
            if (down && !released)
            {
                holdElapsed += Time.deltaTime*(LongBlade?.5f:1f);
                isCharged = holdElapsed >= TimeSpaceConfig.RiftBladeChargeMaxTime;
                holdReleased = false;

                // Start expanding purple field once past tap threshold; never auto-fire at max radius.
                if (holdElapsed >= TimeSpaceConfig.RiftBladeHoldThreshold)
                {
                    chargingField = true;
                    if (fieldVisual == null && parent != null)
                        fieldVisual = RiftBladeFieldVisual.Create(parent, IsEmpowered);
                    if (fieldVisual != null)
                        fieldVisual.Refresh(parent.transform.position, CurrentRadius(), IsEmpowered);
                }
                return;
            }

            released = true;
            holdReleased = true;
        }

        public override void ExecuteAttack()
        {
            parent.movement.EndMovement();
            HandleComboCount(comboCounter);
            HandleSelfTransition(comboCounter);
            AnnounceSkillExecuteEvent();

            Vector2 aim = inputVector.sqrMagnitude > 0.001f
                ? inputVector.normalized
                : Entity.GetFacingDirectionVector(parent.facingDirection);
            Vector2 origin = parent.attackOriginTrans != null ? (Vector2)parent.attackOriginTrans.position : (Vector2)parent.transform.position;

            if (!chargingField || holdElapsed < TimeSpaceConfig.RiftBladeHoldThreshold)
            {
                CleanupVisual();
                ExecuteTapSlash(origin, aim);
                return;
            }

            float finalRadius = CurrentRadius();
            SceneryHits.Strike(parent,parent.transform.position,parent.transform.position,finalRadius,skillID,IsEmpowered?2:1,IsEmpowered?50:40);
            CleanupVisual();

            // Snapshot valid enemies strictly inside the circle at the moment of release.
            List<Entity> pulled = CollectPullableEnemies(parent, parent.transform.position, finalRadius, IsEmpowered);
            RiftAssault.Begin(parent,aim,IsEmpowered,pulled);
        }

        private int cuts;
        private void ExecuteTapSlash(Vector2 origin,Vector2 aim)
        {
            float length=LongBlade?2f:1f;
            float reach=TimeSpaceConfig.RiftBladeTapRange*length;
            var candidates=TrialCombat.Nearby(parent,origin,reach+2.2f*length);
            Entity pivot=null;float best=float.MaxValue;
            foreach(var e in candidates){
                Vector2 delta=ChaosReturnOrb.Center(e)-origin;
                if(delta.magnitude>reach || Vector2.Dot(delta.normalized,aim)<.48f ||
                   !Globals.CheckLine(origin,ChaosReturnOrb.Center(e),ChaosCollisions.layerUpperWall))continue;
                if(delta.sqrMagnitude<best){pivot=e;best=delta.sqrMagnitude;}
            }
            var prop=SceneryHits.AimedProp(origin,aim,pivot==null?reach:Mathf.Min(reach,Mathf.Sqrt(best)));
            if(prop!=null)pivot=prop;
            Vector2 center=pivot==null ? origin+aim*1.1f : ChaosReturnOrb.Center(pivot);
            float angle=(cuts++%3==0 ? 51f : cuts%3==2 ? -43f : 12f);
            Vector2 edge=Quaternion.Euler(0,0,angle)*aim;
            SpawnSlashArc(center,edge,4.0f*length,ElderContrast.Hostile(parent)?new Color(1,.48f,.29f):Color.white);
            SceneryHits.Strike(parent,center-edge*1.9f*length,center+edge*1.9f*length,.43f,skillID,IsEmpowered?2:1,IsEmpowered?18:14,sightFrom:origin);
            foreach(var e in candidates){
                Vector2 p=ChaosReturnOrb.Center(e);
                if(TimeSkillIds.SegmentDistance(p,center-edge*1.9f*length,center+edge*1.9f*length)>.43f ||
                    !Globals.CheckLine(origin,p,ChaosCollisions.layerUpperWall))continue;
                TrialCombat.Hit(parent,e,TimeIds.RiftBlade,IsEmpowered?18:14,origin,IsEmpowered);
            }
            SoundManager.PlayWithDistAndSPR("ImpactChaos",center,.48f);
        }

        internal static List<Entity> CollectPullableEnemies(Player owner,Vector2 center,float radius,bool empowered)
        {
            var targets=TrialCombat.Nearby(owner,center,radius);
            targets.RemoveAll(e=>!Globals.CheckLine(center,ChaosReturnOrb.Center(e),ChaosCollisions.layerUpperWall));
            targets.Sort((a,b)=>(ChaosReturnOrb.Center(a)-center).sqrMagnitude.CompareTo((ChaosReturnOrb.Center(b)-center).sqrMagnitude));
            return targets;
        }

        internal static void SpawnSlashArc(Vector2 pos,Vector2 dir,float scale,Color tint)
        {
            var sr=TimeSkillIds.Art("Spatial cut",pos,TrialFrames.First("Cut",8),tint,scale);
            sr.sortingLayerName="Overlay";sr.sortingOrder=23;
            sr.transform.rotation=Quaternion.Euler(0,0,Mathf.Atan2(dir.y,dir.x)*Mathf.Rad2Deg);
            TrialFrames.Play(sr,"Cut",8,.33f,false,true);
        }

        private void CleanupVisual()
        {
            if (fieldVisual != null)
            {
                Object.Destroy(fieldVisual.gameObject);
                fieldVisual = null;
            }
        }
    }

    internal sealed class RiftBladeFieldVisual : MonoBehaviour
    {
        private Player owner;
        private bool empowered;
        private SpriteRenderer ring;
        private float nextMark;
        private readonly Dictionary<Entity, SpriteRenderer> markers = new Dictionary<Entity, SpriteRenderer>();
        private readonly HashSet<Entity> seen = new HashSet<Entity>();
        private Scene activeScene;

        internal static RiftBladeFieldVisual Create(Player owner, bool empowered)
        {
            var go = new GameObject("RiftBladeChargeField");
            var vis = go.AddComponent<RiftBladeFieldVisual>();
            vis.owner = owner;
            vis.empowered = empowered;
            vis.activeScene = SceneManager.GetActiveScene();
            vis.ring = go.AddComponent<SpriteRenderer>();
            vis.ring.sprite = TrialFrames.First("Field",12);
            TrialFrames.Play(vis.ring,"Field",12,1.0f,true);
            vis.ring.color = new Color(0.68f, 0.30f, 0.98f, 0.76f);
            vis.ring.sortingLayerName = "FloorDoodad2";
            vis.ring.sortingOrder = 15;
            return vis;
        }

        internal void Refresh(Vector2 center, float radius, bool isEmpowered)
        {
            empowered = isEmpowered;
            transform.position = center;
            if (ring != null && ring.sprite != null && ring.sprite.bounds.size.x > 0f)
                transform.localScale = Vector3.one * (radius * 2f / ring.sprite.bounds.size.x);

            if(Time.time<nextMark)return;
            nextMark=Time.time+.09f;
            seen.Clear();
            foreach(var e in RiftBladeState.CollectPullableEnemies(owner,center,radius,isEmpowered))
            {
                    seen.Add(e);
                    SpriteRenderer marker;
                    if (!markers.TryGetValue(e, out marker) || marker == null)
                    {
                        marker = TimeSkillIds.Art("RiftPullFootMark", e.transform.position, TrialFrames.First("Mark",8),
                            new Color(0.86f, 0.48f, 1f, 0.85f), 0.95f);
                        marker.sortingLayerName = "FloorDoodad2";
                        marker.sortingOrder = 22;
                        markers[e] = marker;
                    }
                    marker.transform.position = e.transform.position;
            }

            var toRemove = new List<Entity>();
            foreach (var kv in markers)
            {
                if (kv.Key == null || !seen.Contains(kv.Key))
                {
                    if (kv.Value != null) Destroy(kv.Value.gameObject);
                    toRemove.Add(kv.Key);
                }
            }
            for (int i = 0; i < toRemove.Count; i++)
                markers.Remove(toRemove[i]);
        }

        private void Update()
        {
            if (owner == null || owner.IsDead || SceneManager.GetActiveScene() != activeScene)
                Destroy(gameObject);
        }

        private void OnDestroy()
        {
            foreach (var kv in markers)
                if (kv.Value != null) Destroy(kv.Value.gameObject);
            markers.Clear();
        }
    }

    /// <summary>
    /// Short bounded stun that uses ChaosTimeStop's safe ref-counted individual freeze,
    /// immediately releasing on boss phase transition, invulnerability, death, or scene change.
    /// </summary>
    internal sealed class RiftBladeStunEffect : MonoBehaviour
    {
        private Entity target;
        private float expiresAt;
        private int holdToken;
        private bool holding;
        private Scene activeScene;

        internal static void Apply(Entity target, float duration)
        {
            if (target == null || duration <= 0f || BossSafetyHelper.IsInProtectedPhaseOrState(target))
                return;
            var existing = target.GetComponent<RiftBladeStunEffect>();
            if (existing != null)
            {
                // Do not infinitely refresh boss stun; only extend up to max remaining
                if (BossSafetyHelper.IsBossOrMiniBoss(target)) return;
                existing.expiresAt = Mathf.Max(existing.expiresAt, Time.time + duration);
                return;
            }
            var stun = target.gameObject.AddComponent<RiftBladeStunEffect>();
            stun.target = target;
            stun.expiresAt = Time.time + duration;
            stun.holdToken = stun.GetInstanceID();
            stun.activeScene = SceneManager.GetActiveScene();
            stun.holding = ChaosTimeStop.HoldActorIndividual(target, stun.holdToken, allowPlayer: false);
        }

        private void Update()
        {
            if (!holding) { Destroy(this); return; }
            if (target == null || Time.time >= expiresAt || BossSafetyHelper.IsInProtectedPhaseOrState(target)
                || SceneManager.GetActiveScene() != activeScene)
            {
                Release();
                Destroy(this);
            }
        }

        private void OnDisable() => Release();
        private void OnDestroy() => Release();

        private void Release()
        {
            if (!holding) return;
            holding = false;
            if (!ReferenceEquals(target, null))
                ChaosTimeStop.ReleaseArea(target, holdToken);
        }
    }
}
