using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ChaosFlame
{
    /// <summary>
    /// T2: D4C 正义群殴 (D4C: Justice Gang-Up) - Time Signature Arcana.
    /// Full signature gauge required to cast; charges slower than normal (via BloodlustChargePatch).
    /// Summons 4 weakened, untargetable allied phantoms (reusing TimeClone appearance) that fight enemies
    /// and follow the player when clear. Limited to once per dungeon floor and reclaimed at floor end.
    /// Clones do NOT inherit player relics, generate zero overdrive charge, and cannot recurse.
    /// </summary>
    public sealed class D4CState : ChaosStandardState
    {
        public D4CState(FSM fsm, Player player) : base(TimeIds.D4C, fsm, player)
        {
            isSummonSkill = true;
            hasSignatureVariant = true;
            signatureUnlocked = true;
        }

        internal static SkillStats CreateStats() => new SkillStats
        {
            ID = new[] { TimeIds.D4C },
            elementType = new[] { TimeBook.ElementName },
            subElementType = new[] { "Chaos" },
            targetNames = new[] { Globals.enemyHBStr },
            cooldown = new[] { 20f, 16f },
            duration = new[] { 0f },
            damage = new[] { 0 }
        };

        private bool CanSummonNow()
        {
            if (parent == null || parent.IsDead || TimeClone.IsClone(parent)) return false;
            if (!isSignature) return false;
            if (!parent.overdriveReady && parent.OverdriveProgress < 100f && !isUltimate) return false;
            var ctrl = D4CController.For(parent);
            return ctrl != null && ctrl.CanCastOnCurrentFloor;
        }

        public override bool IsReady() => CanSummonNow() && base.IsReady();

        public override bool IsOverdriveReady() => CanSummonNow();

        public override void OnEnter()
        {
            base.OnEnter();
            if (!skillExecuted) ExecuteSkill();
        }

        protected override void Cast()
        {
            if (!CanSummonNow()) return;
            var ctrl = D4CController.For(parent);
            if (ctrl == null) return;
            parent.ForceOverdriveExpire();
            parent.OverdriveProgress = 0f;
            ctrl.SummonSquad(IsEmpowered);
        }
    }

    internal sealed class D4CController : MonoBehaviour
    {
        private Player owner;
        private readonly List<TimeClone> squad = new List<TimeClone>();
        internal IEnumerable<TimeClone> Companions => squad;
        private int usesThisFloor;
        private Scene activeScene;

        internal bool CanCastOnCurrentFloor => usesThisFloor < TimeSpaceConfig.D4CUsesPerFloor && squad.Count == 0;

        internal static D4CController For(Player player)
        {
            if (player == null || TimeClone.IsClone(player)) return null;
            var ctrl = player.GetComponent<D4CController>() ?? player.gameObject.AddComponent<D4CController>();
            ctrl.owner = player;
            return ctrl;
        }

        private void Awake()
        {
            activeScene = SceneManager.GetActiveScene();
            SceneManager.activeSceneChanged += OnSceneChanged;
            RunData.runResetEventHandlers += ResetFloorUsage;
            RunData.runStartEventHandlers += ResetFloorUsage;
        }

        private void OnDestroy()
        {
            SceneManager.activeSceneChanged -= OnSceneChanged;
            RunData.runResetEventHandlers -= ResetFloorUsage;
            RunData.runStartEventHandlers -= ResetFloorUsage;
            ReclaimSquad();
        }

        private void OnDisable() => ReclaimSquad();

        private void OnSceneChanged(Scene oldScene, Scene newScene)
        {
            activeScene = newScene;
            ReclaimSquad();
            usesThisFloor = 0;
        }

        private void ResetFloorUsage()
        {
            ReclaimSquad();
            usesThisFloor = 0;
        }

        internal void SummonSquad(bool empowered)
        {
            ReclaimSquad();
            if (owner == null || owner.IsDead) return;
            usesThisFloor++;
            activeScene = SceneManager.GetActiveScene();

            Vector2 center = owner.transform.position;
            float dmgScale = empowered ? TimeSpaceConfig.D4CDamageScaleEmpowered : TimeSpaceConfig.D4CDamageScaleNormal;
            Color[] tints =
            {
                new Color(0.55f, 0.85f, 1.00f, 0.68f),
                new Color(0.75f, 0.65f, 1.00f, 0.68f),
                new Color(0.52f, 0.95f, 0.82f, 0.68f),
                new Color(0.95f, 0.68f, 0.96f, 0.68f)
            };

            Vector2[] offsets =
            {
                new Vector2(-1.2f, 0.8f),
                new Vector2( 1.2f, 0.8f),
                new Vector2(-1.2f,-0.8f),
                new Vector2( 1.2f,-0.8f)
            };

            for (int i = 0; i < TimeSpaceConfig.D4CCloneCount; i++)
            {
                Vector2 spot = center + offsets[i % offsets.Length];
                if (!ChaosPlazaElders.IsWalkableFloor(spot))
                    spot = ChaosPlazaElders.FindValidEnemyFloorSpot(center, i);

                var opts = new TimeCloneOptions
                {
                    SkipRelics = true,
                    Untargetable = true,
                    NoOverdrive = true,
                    DamageScale = dmgScale,
                    IsD4C = true,
                    CustomTint = tints[i % tints.Length]
                };

                var clone = TimeClone.SpawnConfigured(owner, spot, false,
                    Mathf.Max(1, Mathf.RoundToInt(owner.health.healthStat.ModifiedValue * 0.25f)), opts);
                if (clone != null)
                {
                    squad.Add(clone);
                    ChaosBurst.Spawn(spot + Vector2.up * 0.4f, 5);
                }
            }

            SoundManager.PlayWithDistAndSPR("ChaosBeamStart", center, 0.7f);
            CameraController.ShakeCamera(0.16f);
        }

        private void Update()
        {
            if (squad.Count == 0) return;
            if (owner == null || owner.IsDead || !owner.gameObject.activeInHierarchy
                || SceneManager.GetActiveScene() != activeScene)
            {
                ReclaimSquad();
                return;
            }

            Vector2 playerPos = owner.transform.position;
            float leashSq = TimeSpaceConfig.D4CMaxLeashDist * TimeSpaceConfig.D4CMaxLeashDist;
            object ownerRoom = GenesisSupernovaField.ResolveRoomStub(playerPos);

            for (int i = squad.Count - 1; i >= 0; i--)
            {
                TimeClone clone = squad[i];
                if (clone == null || clone.Actor == null)
                {
                    squad.RemoveAt(i);
                    continue;
                }
                // If a clone got stuck behind a closed room gate (different roomStub on same floor) or beyond leash, warp it cleanly.
                Vector2 cPos = clone.transform.position;
                object cloneRoom = ownerRoom != null ? GenesisSupernovaField.ResolveRoomStub(cPos) : null;
                bool wrongRoom = ownerRoom != null && !ReferenceEquals(ownerRoom, cloneRoom);
                if (wrongRoom || (cPos - playerPos).sqrMagnitude > leashSq)
                {
                    clone.Recall();
                }
            }
        }

        internal void ReclaimSquad()
        {
            for (int i = 0; i < squad.Count; i++)
            {
                if (squad[i] != null)
                    squad[i].Despawn();
            }
            squad.Clear();
        }
    }
}
