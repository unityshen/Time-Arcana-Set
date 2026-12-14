using UnityEngine;
using UnityEngine.SceneManagement;

namespace ChaosFlame
{
    /// <summary>
    /// Intersecting seals copy offensive casts, including eligible signatures, from independent origins.
    /// </summary>
    public sealed class MirrorDomainState : ChaosStandardState
    {
        public MirrorDomainState(FSM fsm, Player player) : base(TimeIds.MirrorDomain, fsm, player)
        {
            isBuffSkill = true;
        }

        internal static SkillStats CreateStats() => new SkillStats
        {
            ID = new[] { TimeIds.MirrorDomain },
            elementType = new[] { "Chaos" },
            subElementType = new[] { "Chaos" },
            targetNames = new[] { Globals.enemyHBStr },
            cooldown = new[] { TimeSpaceConfig.MirrorCooldownNormal, TimeSpaceConfig.MirrorCooldownEmpowered },
            duration = new[] { TimeSpaceConfig.MirrorDurationNormal, TimeSpaceConfig.MirrorDurationEmpowered },
            damage = new[] { 0 }
        };

        public override void OnEnter()
        {
            base.OnEnter();
            if (!skillExecuted) ExecuteSkill();
        }

        protected override void Cast()
        {
            if (ArcanaExecutionGuard.IsMirrorActive || ArcanaExecutionGuard.IsFourDActive || TimeClone.IsClone(parent))
                return;
            Vector2 aim = BorrowPositionState.ResolveAimVector(parent, inputVector);
            MirrorDomainController.Spawn(parent, aim, IsEmpowered);
        }
    }

    internal sealed class MirrorDomainController : MonoBehaviour
    {
        private Player owner;
        private Vector2 centerA;
        private Vector2 centerB;
        private Vector2 midpoint;
        private float radius;
        private float remaining;
        private float damageScale;
        private bool empowered;
        private Scene activeScene;

        private TimeClone mirrorActor,secondActor;
        private Vector2 centerC;
        private bool subscribed;

        internal static MirrorDomainController Spawn(Player player, Vector2 aim, bool isEmpowered)
        {
            if (player == null || player.IsDead) return null;
            // Replace any previous active MirrorDomain for this player cleanly.
            var existing = player.GetComponent<MirrorDomainHostRef>();
            if (existing != null && existing.Active != null)
                Destroy(existing.Active.gameObject);

            float r = isEmpowered ? TimeSpaceConfig.MirrorCircleRadiusEmpowered : TimeSpaceConfig.MirrorCircleRadiusNormal;
            Vector2 cA = player.transform.position;
            Vector2 dir = aim.sqrMagnitude > 0.01f ? aim.normalized : Vector2.right;
            Vector2 cB = cA + dir * (r * TimeSpaceConfig.MirrorCenterOffsetFactor);

            var host = new GameObject("SpaceMirrorDomain");
            host.transform.position = (cA + cB) * 0.5f;
            var ctrl = host.AddComponent<MirrorDomainController>();
            ctrl.owner = player;
            ctrl.centerA = cA;
            ctrl.centerB = cB;
            ctrl.centerC = cA+(Vector2)(Quaternion.Euler(0,0,60)*(cB-cA));
            ctrl.midpoint = (cA + cB) * 0.5f;
            ctrl.radius = r;
            ctrl.empowered = isEmpowered;
            ctrl.damageScale = isEmpowered ? TimeSpaceConfig.MirrorDamageScaleEmpowered : TimeSpaceConfig.MirrorDamageScaleNormal;
            ctrl.remaining = isEmpowered ? TimeSpaceConfig.MirrorDurationEmpowered : TimeSpaceConfig.MirrorDurationNormal;
            ctrl.activeScene = SceneManager.GetActiveScene();

            ctrl.BuildVisuals();
            ctrl.SpawnMirrorActor();

            player.skillExecEventHandlers += ctrl.OnOwnerSkillExecuted;
            ctrl.subscribed = true;

            if (existing == null) existing = player.gameObject.AddComponent<MirrorDomainHostRef>();
            existing.Active = ctrl;

            SoundManager.PlayWithDistAndSPR("ChaosBeamStart", ctrl.midpoint, 0.55f);
            return ctrl;
        }

        private void BuildVisuals()
        {
            DrawSeal(centerA,new Color(.73f,.84f,1,.82f));
            DrawSeal(centerB,new Color(.87f,.68f,1,.82f));
            if(empowered)DrawSeal(centerC,new Color(.99f,.80f,.69f,.8f));
        }

        private void DrawSeal(Vector2 center,Color tint)
        {
            var sr=TimeSkillIds.Art("Echo seal",center,TrialFrames.First("Seal",12),tint,radius*2);
            sr.transform.SetParent(transform,true); sr.sortingLayerName="FloorDoodad2";sr.sortingOrder=15;
            TrialFrames.Play(sr,"Seal",12,2.4f,true);
        }

        private void SpawnMirrorActor()
        {
            mirrorActor=SpawnAt(centerB);
            if(empowered)secondActor=SpawnAt(centerC);
        }

        private TimeClone SpawnAt(Vector2 center)
        {
            return TimeClone.SpawnConfigured(owner,center,false,Mathf.Max(1,owner.health.CurrentHealthValue),
                new TimeCloneOptions {SkipRelics=true,Untargetable=true,NoOverdrive=true,DamageScale=damageScale,
                IsMirror=true,CustomTint=new Color(.8f,.68f,1,.65f)});
        }

        private Vector2 MirrorPosition(Vector2 playerPos)
        {
            // Point reflection across the midpoint maps Circle A identically onto Circle B.
            return midpoint * 2f - playerPos;
        }

        private bool OwnerInsideCircleA()
        {
            if (owner == null) return false;
            return ((Vector2)owner.transform.position - centerA).sqrMagnitude <= radius * radius;
        }

        private void Update()
        {
            if (owner == null || owner.IsDead || !owner.gameObject.activeInHierarchy
                || SceneManager.GetActiveScene() != activeScene)
            {
                Destroy(gameObject);
                return;
            }
            if (ChaosTimeStop.Active) return;

            remaining -= Time.deltaTime;
            if (remaining <= 0f)
            {
                Destroy(gameObject);
                return;
            }

            SyncActor(mirrorActor,centerB);
            SyncActor(secondActor,centerC);
        }

        private void SyncActor(TimeClone actor,Vector2 center)
        {
            if(actor==null||actor.Actor==null)return;
            bool visible=OwnerInsideCircleA();
            actor.Actor.spriteRenderer.enabled=visible;
            if(!visible)return;
            Vector2 pos=center+centerA-(Vector2)owner.transform.position+actor.SwapOffset;
            actor.transform.position=pos;actor.Actor.rigidbody2D.position=pos;
            actor.Pose(owner.spriteRenderer.sprite,owner.spriteRenderer.flipX);
        }

        private void OnOwnerSkillExecuted(Player.SkillState skill)
        {
            if (skill == null || owner == null || mirrorActor == null || mirrorActor.Actor == null)
                return;
            if (ArcanaExecutionGuard.IsMirrorActive || ArcanaExecutionGuard.IsFourDActive || ArcanaExecutionGuard.IsYesterdayActive)
                return;
            var growth = owner.GetComponent<TimeSkillGrowth>();
            if (growth != null && growth.IgnoreCast)
                return;
            if (!OwnerInsideCircleA())
                return;
            // Exclude dashes, buffs, summons, and non-recursive special skills.
            if (skill.isDash || skill.isBuffSkill || skill.isSummonSkill
                || ArcanaExecutionGuard.IsNonRecursiveForbiddenSkill(skill.skillID))
                return;

            // Compute exact same world target point that the player aimed at (no auto-aim!).
            Vector2 playerPos = owner.transform.position;
            Vector2 aimDir = skill.inputVector.sqrMagnitude > 0.001f
                ? skill.inputVector.normalized
                : BorrowPositionState.ResolveAimVector(owner, Vector2.zero);
            Vector2 worldTarget = playerPos + aimDir * 4.5f;
            if (owner.inputDevice != null && owner.inputDevice.IsMouseAim && Camera.main != null)
                worldTarget = Camera.main.ScreenToWorldPoint(Input.mousePosition);
            Echo(mirrorActor,skill,MirrorPosition(playerPos),worldTarget,aimDir);
            Echo(secondActor,skill,centerC+centerA-playerPos,worldTarget,aimDir);
        }

        private void Echo(TimeClone actor,Player.SkillState skill,Vector2 mirrorPos,Vector2 worldTarget,Vector2 aimDir)
        {
            if(actor==null)return;
            mirrorPos+=actor.SwapOffset;
            Vector2 mirrorAim = (worldTarget - mirrorPos);
            if (mirrorAim.sqrMagnitude < 0.0001f) mirrorAim = -aimDir;
            mirrorAim.Normalize();

            ArcanaExecutionGuard.MirrorDepth++;
            ArcanaExecutionGuard.SuppressOverdriveDepth++;
            try
            {
                actor.ExecuteMirroredCast(skill.skillID, mirrorPos, mirrorAim,
                    Vector2.Distance(mirrorPos, worldTarget), skill.IsEmpowered,skill.isUltimate);
            }
            finally
            {
                ArcanaExecutionGuard.SuppressOverdriveDepth--;
                ArcanaExecutionGuard.MirrorDepth--;
            }
        }

        private void OnDestroy()
        {
            if (subscribed && owner != null)
                owner.skillExecEventHandlers -= OnOwnerSkillExecuted;
            subscribed = false;
            if(secondActor!=null)secondActor.Despawn();
            if (mirrorActor != null)
            {
                mirrorActor.Despawn();
                mirrorActor = null;
            }
        }
    }

    internal sealed class MirrorDomainHostRef : MonoBehaviour
    {
        internal MirrorDomainController Active;
        private void OnDisable()
        {
            if (Active != null)
            {
                Destroy(Active.gameObject);
                Active = null;
            }
        }
    }
}
