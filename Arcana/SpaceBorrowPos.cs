using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ChaosFlame
{
    /// <summary>
    /// Standard two-charge swap with a live same-room target and validated landing positions.
    /// </summary>
    public sealed class BorrowPositionState : ChaosStandardState
    {
        private Component lockedTarget;
        private float nextKnot;
        private int successfulCasts;
        private int lastSwapFrame=-1;

        public BorrowPositionState(FSM fsm, Player player) : base(TimeIds.BorrowPos, fsm, player)
        {
            isUnlocked = true;
            isProjectileSkill = true;
            SetAnimTimes(0,0,.02f,.06f,.08f,.10f);
            startCooldownOnEnter = false;
            disableStartCooldown = true;
            InitChargeSkillSettings(TimeSpaceConfig.BorrowPosChargesNormal, 0f, skillData, this);
            BorrowPosReticle.Attach(player, this);
        }

        internal static SkillStats CreateStats() => new SkillStats
        {
            ID = new[] { TimeIds.BorrowPos },
            elementType = new[] { "Chaos" },
            subElementType = new[] { "Chaos" },
            targetNames = new[] { Globals.enemyHBStr },
            cooldown = new[] { TimeSpaceConfig.BorrowPosCooldownNormal, TimeSpaceConfig.BorrowPosCooldownEmpowered },
            duration = new[] { 0.06f },
            damage = new[] { 35, 35 }
        };

        public override void SetEmpowered(bool givenStatus, BoolVarStatMod givenMod)
        {
            int prevMax = cooldownRef != null && cooldownRef.isChargeSkill
                ? cooldownRef.MaxChargeCount
                : TimeSpaceConfig.BorrowPosChargesNormal;
            base.SetEmpowered(givenStatus, givenMod);
            SetSkillLevel(IsEmpowered ? 2 : 1);
            if (cooldownRef != null && cooldownRef.isChargeSkill)
            {
                int targetMax = IsEmpowered ? TimeSpaceConfig.BorrowPosChargesEmpowered : TimeSpaceConfig.BorrowPosChargesNormal;
                cooldownRef.MaxChargeCount = targetMax;
                if (targetMax > prevMax)
                    cooldownRef.chargeCount = Mathf.Min(targetMax, cooldownRef.chargeCount + (targetMax - prevMax));
                else
                    cooldownRef.chargeCount = Mathf.Min(targetMax, cooldownRef.chargeCount);
            }
        }

        public override bool IsReady()
        {
            var armor = parent != null ? parent.GetComponent<ArmorMotion>() : null;
            if (armor != null && armor.Rooted) return false;
            if(!base.IsReady())return false;
            lockedTarget=FindValidSwapTarget(parent,ResolveAimVector(parent,Vector2.zero));
            return lockedTarget!=null;
        }

        protected override bool SpendCooldownOnExecute => false;
        public override bool IsOverdriveReady() => false;

        protected override void Cast()
        {
            Vector2 aim = ResolveAimVector(parent, inputVector);
            Component selected=lockedTarget;
            lockedTarget=null;
            if(!CanSwap(parent,selected))selected=FindValidSwapTarget(parent,aim);
            var target=selected as Entity;
            var anchor=selected as ZeroStepAnchor;
            if (selected == null)
            {
                // Invalid target or unsafe landing spot: refuse swap and do NOT consume a charge.
                SoundManager.PlayAudio("MenuError");
                return;
            }

            Vector2 playerPos = parent.rigidbody2D.position;
            Vector2 enemyPos = Foot(selected);
            Vector2 landing=ReturnLanding(parent,playerPos);
            if (!ValidateSwapSpots(landing, enemyPos))
            {
                SoundManager.PlayAudio("MenuError");
                return;
            }

            // Spend 1 charge only after swap is validated!
            StartCooldownTimer(-1f,true);
            successfulCasts++;
            lastSwapFrame=Time.frameCount;
            parent.movement.EndMovement();
            parent.rigidbody2D.velocity=Vector2.zero;
            parent.rigidbody2D.position = enemyPos;
            parent.transform.position = new Vector3(enemyPos.x, enemyPos.y, parent.transform.position.z);

            if (target!=null && target.rigidbody2D != null)
            {
                target.rigidbody2D.position = landing;
                target.rigidbody2D.velocity = Vector2.zero;
            }
            var echo=target==null?null:TimeClone.For(target);
            if(echo!=null && (echo.IsFourD || (echo.IsMirror && echo.Source!=parent)))
                echo.SwapOffset+=landing-enemyPos;
            if(anchor!=null)anchor.MoveFoot(landing);
            else target.transform.position = new Vector3(landing.x, landing.y, target.transform.position.z);

            if(anchor!=null || IsCompanion(parent,target)){
                if(Time.time>=nextKnot && TimeRelics.Has(parent,TimeRelics.Knot)){
                    nextKnot=Time.time+8f;BloodLink.Heal(parent,6);
                    var friend=anchor!=null ? anchor.GetComponent<Player>() as Entity : target;
                    if(friend!=null && friend!=parent && friend.health!=null && friend.health.CurrentHealthValue>0)
                        friend.health.RestoreHealth(6,playSound:false);
                }
            }else{
                TrialCombat.Hit(parent,target,TimeIds.BorrowPos,35,playerPos,IsEmpowered);
                if(!BossSafetyHelper.IsBossOrMiniBoss(target))RiftBladeStunEffect.Apply(target,(IsEmpowered?3f:2f)+TimeWardrobe.TimeStopBonus(parent));
            }

            // Dual-flash spatial swap VFX
            BloodChain.EmitWire(playerPos, enemyPos, true);
            ChaosBurst.Spawn(playerPos + Vector2.up * 0.45f, 5);
            ChaosBurst.Spawn(enemyPos + Vector2.up * 0.45f, 5);
            PoolManager.GetPoolItem<AnimEffect>("ChaosPortal")?.Play(playerPos + Vector2.up * 0.35f, "Depart");
            PoolManager.GetPoolItem<AnimEffect>("ChaosPortal")?.Play(enemyPos + Vector2.up * 0.35f, "Spawn");
            SoundManager.PlayWithDistAndSPR("Teleport", enemyPos, 0.7f);
        }

        internal static Vector2 ResolveAimVector(Player player, Vector2 fallbackInput)
        {
            if (player == null) return Vector2.right;
            if (!TimeClone.IsClone(player) && player.inputDevice != null && player.inputDevice.IsMouseAim && Camera.main != null)
            {
                Vector2 worldMouse = Camera.main.ScreenToWorldPoint(Input.mousePosition);
                Vector2 delta = worldMouse - (Vector2)player.transform.position;
                if (delta.sqrMagnitude > 0.01f) return delta.normalized;
            }
            if (fallbackInput.sqrMagnitude > 0.01f) return fallbackInput.normalized;
            if (player.inputDevice != null)
            {
                Vector2 aim = player.inputDevice.GetAimVector();
                if (aim.sqrMagnitude > 0.01f) return aim.normalized;
            }
            return Entity.GetFacingDirectionVector(player.facingDirection);
        }

        internal bool TryAtLedge()
        {
            if(lastSwapFrame==Time.frameCount || parent==null || parent.IsDead || parent.fsm.currentStateName=="Fall" ||
                !parent.MovementEnabled || parent.GetComponent<SingularityCapture>()!=null)return false;
            int before=successfulCasts;
            if(!Transition())return false;
            return before!=successfulCasts;
        }

        internal static bool Friendly(Player p,Entity e)=>IsCompanion(p,e);
        private static bool IsCompanion(Player p,Entity e)
        {
            if(e==null || e==p)return false;
            var clone=TimeClone.For(e);
            if(clone!=null)return !clone.Hostile;
            if(e is Player || e.GetComponent<ForesightDecoy>()!=null)return true;
            if(GameController.allies!=null && GameController.allies.Contains(e.gameObject))return true;
            if(e is BasicMinion minion && minion.parentTrans!=null && minion.parentTrans.GetComponentInParent<Player>()!=null)return true;
            var party=GameController.activePlayers;
            if(party!=null)foreach(var player in party)if(player!=null && player.playerSummonsList!=null && player.playerSummonsList.Contains(e.gameObject))return true;
            return false;
        }
        internal static Vector2 Foot(Component selected){
            if(selected is ZeroStepAnchor a)return a.SwapFoot;
            var e=(Entity)selected;
            return e.rigidbody2D==null?(Vector2)e.transform.position:e.rigidbody2D.position;
        }
        internal static Vector2 Center(Component selected) => selected is ZeroStepAnchor ? Foot(selected) : ChaosReturnOrb.Center((Entity)selected);
        private static bool CanSwap(Player p,Component selected)
        {
            if(selected==null || !selected.gameObject.activeInHierarchy)return false;
            if(selected is ZeroStepAnchor a)return a.CanSwap;
            var e=selected as Entity;
            if(e==null || e==p || e is TrainingDummy || e is Destructible)return false;
            if(e.GetComponent<SingularityCapture>()!=null || e.GetComponent<RiftAssault>()!=null)return false;
            if(BossSafetyHelper.IsBossOrMiniBoss(e) && (BossSafetyHelper.IsInProtectedPhaseOrState(e) ||
                e.health.ignoreHurtVarStat.CurrentValue || e.health.IgnoreKnockback))return false;
            if(e is Player pl)return !pl.IsDead;
            if(e is BasicMinion || e is IceDecoy)return e.isActiveAndEnabled || e.GetComponent<ForesightDecoy>()!=null;
            return (IsCompanion(p,e) && e.health!=null && e.health.CurrentHealthValue>0) || TrialCombat.Target(p,e);
        }

        private static Vector2 ReturnLanding(Player p,Vector2 pos)
        {
            var marker=p.GetComponent<BorrowPosReticle>();
            return ChaosPlazaElders.IsWalkableFloor(pos) || marker==null ? pos : marker.LastSafe(pos);
        }

        internal static Component FindValidSwapTarget(Player owner, Vector2 aim)
        {
            if (owner == null || owner.rigidbody2D == null) return null;
            var enemies = TimeCloneHooks.EnemiesOf(owner);

            Vector2 origin = owner.rigidbody2D.position;
            bool mouseAim = !TimeClone.IsClone(owner) && owner.inputDevice != null && owner.inputDevice.IsMouseAim && Camera.main != null;
            Vector2 cursorWorld = mouseAim ? (Vector2)Camera.main.ScreenToWorldPoint(Input.mousePosition) : origin + aim * 4f;

            float maxRangeSq = Mathf.Pow(TimeSpaceConfig.BorrowPosMaxRange * (owner.GetSkill(TimeIds.BorrowPos).IsEmpowered ? 1.4f : 1f), 2);
            float cosMin = Mathf.Cos(TimeSpaceConfig.BorrowPosAimConeDeg * Mathf.Deg2Rad);
            Component best = null;
            float bestScore = float.PositiveInfinity;

            Vector2 landing=ReturnLanding(owner,origin);
            foreach(var e in SwapCandidates(owner,enemies))
            {
                if(!CanSwap(owner,e))continue;
                Vector2 ePos=Foot(e);
                Vector2 toEnemy = ePos - origin;
                float distSq = toEnemy.sqrMagnitude;
                if (distSq < 0.09f || distSq > maxRangeSq) continue;

                float dot = Vector2.Dot(toEnemy.normalized, aim);
                if (dot < cosMin) continue;



                // Prioritize closest to crosshair when mouse-aiming, or tightest angle + distance on gamepad
                float score = mouseAim
                    ? (Center(e) - cursorWorld).sqrMagnitude
                    : (1.15f - dot) * 20f + Mathf.Sqrt(distSq);
                if (score < bestScore && ValidateSwapSpots(landing,ePos))
                {
                    bestScore = score;
                    best = e;
                }
            }
            return best;
        }

        private static BasicMinion[] minions;
        private static TimeClone[] clones;
        private static IceDecoy[] decoys;
        private static float nextRegistryRefresh;
        private static IEnumerable<Component> SwapCandidates(Player p,List<GameObject> enemies)
        {
            if(enemies!=null)foreach(var go in enemies)if(go!=null)yield return Entity.GetEntityFromObject(go);
            if(Time.unscaledTime>=nextRegistryRefresh || minions==null){
                nextRegistryRefresh=Time.unscaledTime+.25f;
                minions=Object.FindObjectsOfType<BasicMinion>();
                clones=Object.FindObjectsOfType<TimeClone>();
                decoys=Object.FindObjectsOfType<IceDecoy>();
            }
            foreach(var m in minions)if(m!=null)yield return m;
            foreach(var c in clones)if(c!=null)yield return c.Actor;
            foreach(var d in decoys)if(d!=null)yield return d;
            var party=GameController.activePlayers;
            if(party==null)yield break;
            foreach(var player in party){
                if(player==null)continue;
                yield return player;
                var anchor=player.GetComponent<ZeroStepAnchor>();if(anchor!=null && anchor.CanSwap)yield return anchor;
                if(player.playerSummonsList!=null)foreach(var go in player.playerSummonsList)
                    if(go!=null)yield return go.GetComponentInParent<Entity>() ?? go.GetComponentInChildren<Entity>();
            }
        }

        internal static bool ValidateSwapSpots(Vector2 posA, Vector2 posB)
        {
            if (!ChaosPlazaElders.IsWalkableFloor(posA) || !ChaosPlazaElders.IsWalkableFloor(posB))
                return false;
            if (!Globals.CheckCircle(posA, 0.24f, ChaosCollisions.layerAllWallAndObst))
                return false;
            if (!Globals.CheckCircle(posB, 0.24f, ChaosCollisions.layerAllWallAndObst))
                return false;

            // Fail-closed same-room containment: without reliable room evidence, refuse swap without spending a charge.
            if (Level.tileGrid == null)
                return false;

            ChaosPlazaElders.WorldToTile(posA, out int rA, out int cA);
            ChaosPlazaElders.WorldToTile(posB, out int rB, out int cB);
            if (rA < 0 || cA < 0 || rA >= Level.tileGrid.RowCount || cA >= Level.tileGrid.ColCount) return false;
            if (rB < 0 || cB < 0 || rB >= Level.tileGrid.RowCount || cB >= Level.tileGrid.ColCount) return false;

            Tile tA = Level.tileGrid[rA, cA];
            Tile tB = Level.tileGrid[rB, cB];
            if (tA == null || tB == null || tA.terrain != Tile.TerrainType.Floor || tB.terrain != Tile.TerrainType.Floor)
                return false;
            object room = GenesisSupernovaField.ResolveRoomStub(posA);
            if(room!=null)return ReferenceEquals(room,GenesisSupernovaField.ResolveRoomStub(posB));
            var scene=SceneManager.GetActiveScene().name;
            return (scene=="Hub" || scene=="PlayerRoom") && Globals.CheckLine(posA,posB,ChaosCollisions.layerUpperWall);
        }
    }

    internal sealed class BorrowPosReticle : MonoBehaviour
    {
        private Player owner;
        private BorrowPositionState skill;
        private SpriteRenderer indicator;
        private Scene activeScene;
        private float nextScan;
        private Component candidate;
        private Vector2 safeFoot;
        private float safeAt=-100f,pressedAt=-100f;
        internal Vector2 LastSafe(Vector2 now)
        {
            return Time.time-safeAt<=.28f && (now-safeFoot).sqrMagnitude<2.25f ? safeFoot : now;
        }
        internal bool Rescue()
        {
            if(owner==null || owner.inputDevice==null || skill==null || owner.assignedSkills==null ||
                System.Array.IndexOf(owner.assignedSkills,skill)<0 || SceneManager.GetActiveScene()!=activeScene)return false;
            if(!owner.inputDevice.GetButtonDown("Skill"+skill.skillSlot) && Time.time-pressedAt>.14f)return false;
            pressedAt=-100f;
            return skill.TryAtLedge();
        }

        internal static void Attach(Player player, BorrowPositionState state)
        {
            if (player == null || TimeClone.IsClone(player)) return;
            var existing = player.GetComponent<BorrowPosReticle>();
            if (existing == null) existing = player.gameObject.AddComponent<BorrowPosReticle>();
            existing.owner = player;
            existing.skill = state;
            existing.activeScene = SceneManager.GetActiveScene();
        }

        private void Update()
        {
            if (owner == null || owner.IsDead || skill == null || System.Array.IndexOf(owner.assignedSkills,skill)<0
                || SceneManager.GetActiveScene() != activeScene)
            {
                HideIndicator();safeAt=pressedAt=-100f;
                if (SceneManager.GetActiveScene() != activeScene)
                    activeScene = SceneManager.GetActiveScene();
                return;
            }

            Vector2 foot=owner.rigidbody2D.position;
            if(ChaosPlazaElders.IsWalkableFloor(foot)){safeFoot=foot;safeAt=Time.time;}
            if(owner.inputDevice!=null && owner.inputDevice.GetButtonDown("Skill"+skill.skillSlot))pressedAt=Time.time;
            Vector2 aim = BorrowPositionState.ResolveAimVector(owner, Vector2.zero);
            if(Time.time>=nextScan){nextScan=Time.time+.035f;candidate=BorrowPositionState.FindValidSwapTarget(owner,aim);}
            Component target = candidate;
            if (target == null)
            {
                HideIndicator();
                return;
            }

            if (indicator == null)
            {
                indicator = TimeSkillIds.Art("BorrowPosReticle", BorrowPositionState.Center(target),
                    TrialFrames.First("Mark",8), Color.white, 2.2f);
                indicator.sortingLayerName = "Overlay";
                indicator.sortingOrder = 25;
                TrialFrames.Play(indicator,"Mark",8,.7f,true);
            }
            indicator.enabled = true;
            indicator.transform.position = BorrowPositionState.Center(target);
            
        }

        private void HideIndicator()
        {
            if (indicator != null) indicator.enabled = false;
        }

        private void OnDisable() => DestroyIndicator();
        private void OnDestroy() => DestroyIndicator();

        private void DestroyIndicator()
        {
            if (indicator != null)
            {
                Destroy(indicator.gameObject);
                indicator = null;
            }
        }
    }
    [HarmonyPatch(typeof(Fall),"TransitionToFall")]
    internal static class LedgeSwap
    {
        private static bool Prefix(Fall __instance)
        {
            var buffer=__instance.GetComponentInParent<BorrowPosReticle>();
            return buffer==null || !buffer.Rescue();
        }
    }
}
