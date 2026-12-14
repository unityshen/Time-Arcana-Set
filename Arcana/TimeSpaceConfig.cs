using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ChaosFlame
{
    /// <summary>
    /// Centralized tunable parameters for the 8 Time/Space arcana and legacy-issue fixes.
    /// Initial values are conservative first-test baselines; adjust here without editing skill logic.
    /// </summary>
    internal static class TimeSpaceConfig
    {
        // --- T1: 预知过去 (Foresight Dash) ---
        internal const float ForesightDashRange = 6.5f;            // Slightly above vanilla 6u dash for clean 3-decoy spacing
        internal const float ForesightDashDuration = 0.14f;        // Snappy decoy-dash cadence
        internal const float ForesightCooldownNormal = 5.5f;       // Single cooldown for the entire dash
        internal const float ForesightCooldownEmpowered = 4.2f;
        internal const float ForesightSpeedBoost = 0.30f;          // +30% brief move speed after dash
        internal const float ForesightSpeedDuration = 1.25f;
        internal const float ForesightDecoyLifetime = 3.2f;        // Attackable decoy lifetime (separate from visual trail)




        internal const int ForesightDecoyMaxHits = 2;              // Decoy absorbs up to 2 hits before shattering

        // --- T2: D4C 正义群殴 (D4C: Justice Gang-Up) ---
        internal const float D4COverdriveChargeMultiplier = 0.45f; // Slower than normal signature charge (Bloodlust is 0.50)
        internal const int D4CCloneCount = 4;                      // 4 weakened phantoms
        internal const float D4CDamageScaleNormal = 0.30f;         // Weakened phantom damage multiplier
        internal const float D4CDamageScaleEmpowered = 0.40f;
        internal const float D4CFollowStartDist = 3.2f;            // Distance at which idle clones follow player
        internal const float D4CMaxLeashDist = 7f;              // Teleport back near player if stuck behind doors
        internal const int D4CUsesPerFloor = 1;                    // Limited to once per dungeon floor

        // --- S1: 裂空刃 (Rift Blade) ---
        internal const float RiftBladeHoldThreshold = 0.18f;       // Hold >= 0.18s enters expanding field; tap < 0.18s slashes
        internal const float RiftBladeChargeMaxTime = 1.15f;       // Time to reach max field radius (still waits for release!)
        internal const float RiftBladeMinRadius = 1.6f;
        internal const float RiftBladeMaxRadiusNormal = 4.8f;
        internal const float RiftBladeMaxRadiusEmpowered = 5.8f;

        internal const float RiftBladeTapRange = 2.35f;









        // --- S2: 借位 (Borrow Position) ---
        internal const int BorrowPosChargesNormal = 2;
        internal const int BorrowPosChargesEmpowered = 2;          // Normal & Empowered both cap at 2 charges
        internal const float BorrowPosCooldownNormal = 4.0f;
        internal const float BorrowPosCooldownEmpowered = 3.0f;
        internal const float BorrowPosMaxRange = 11.5f;
        internal const float BorrowPosAimConeDeg = 32f;            // Max angular tolerance from aim line

        // --- S3: 咫尺天涯 (Mirror Domain) ---
        internal const float MirrorCooldownNormal = 9.0f;
        internal const float MirrorCooldownEmpowered = 7.0f;
        internal const float MirrorDurationNormal = 5.5f;
        internal const float MirrorDurationEmpowered = 7.0f;
        internal const float MirrorCircleRadiusNormal = 4.16f;
        internal const float MirrorCircleRadiusEmpowered = 4.94f;
        internal const float MirrorCenterOffsetFactor = 1.15f;     // Center-to-center = radius * 1.15 => clear overlap lens
        internal const float MirrorDamageScaleNormal = 0.65f;      // Dual hit in overlap is strong without instant-melting
        internal const float MirrorDamageScaleEmpowered = 0.80f;

        // --- S4: 创世纪 (Genesis: Supernova / Black Hole) ---


























        // --- S5: 折界 (Fold Gate) ---
        internal const float FoldGateCooldownNormal = 9.0f;
        internal const float FoldGateCooldownEmpowered = 7.5f;
        internal const float FoldGateDurationNormal = 7.5f;
        internal const float FoldGateDurationEmpowered = 9.5f;
        internal const float FoldGateWidth = 1.35f;                // Portal face width
        internal const float FoldGateThickness = 0.55f;            // Physical thickness (front + side entry)
        internal const float FoldGateSeparation = 5.2f;            // Distance between entry & exit gate
        internal const float FoldGateTransferCooldown = 0.18f;     // Prevents immediate re-entry loop
        internal const int FoldGateMaxNormalTransfers = 2;         // Hard cap against infinite projectile loops
        internal const int FoldGateCannonPasses = 12;              // Visible accelerating passes (~4.0s total)
        internal const float FoldGateCannonTotalTime = 1.35f;       // ~4s visible back-and-forth acceleration before firing
        internal const float FoldGateCannonAccelRatio = 0.80f;     // Geometric speed-up factor per pass
        internal const float FoldGateCannonWidth = 1.45f;
        internal const float FoldGateCannonLength = 18.0f;
        internal const float FoldGateBossMinHpPercent = 0.05f;     // Boss left with at least 5% HP (min 1 HP)


        // --- S6: 四维空间 (4D Space, Un-empowerable Signature) ---
        internal const float FourDCooldown = 14.0f;
        internal const float FourDRecordDuration = 3.2f;           // Records move, dash, and casts from press
        internal const float FourDSampleInterval = 0.04f;          // 25 Hz position sampling
        internal const float FourDWaveStagger = 0.55f;             // Delay between the 4 sequential phantoms
        internal static readonly float[] FourDDamageMultipliers = { 0.50f, 0.25f, 0.125f, 0.0625f }; // Halves each round

        // --- Legacy Issues & Diagnostics ---
        internal static bool EnableTimeStopDiagnostics;     // Set true in test profile to log Scan/Capture ms
        internal static readonly bool EnableAtlasDiagnostics = false;         // Separates map retry vs. room-entry first-frame ms
        internal const float TimeStopCounterSlowScale = 0.25f;     // Slow factor for visible game counter if located
        internal static bool FreezeOtherPlayers;

        internal const float BorrowedTimeRefundDelay = 2.0f;       // Configurable delay for BorrowedTimeRefundTracker
    }

    /// <summary>
    /// Shared re-entrancy and cross-skill recursion guard for Mirror, 4D Replay, D4C, and Yesterday.
    /// </summary>
    internal static class ArcanaExecutionGuard
    {
        internal static int MirrorDepth;
        internal static int FourDDepth;
        internal static int YesterdayDepth;
        internal static int SuppressOverdriveDepth;

        internal static bool IsMirrorActive => MirrorDepth > 0;
        internal static bool IsFourDActive => FourDDepth > 0;
        internal static bool IsYesterdayActive => YesterdayDepth > 0;
        internal static bool IsOverdriveSuppressed => SuppressOverdriveDepth > 0 || IsMirrorActive || IsFourDActive;

        internal static bool IsNonRecursiveForbiddenSkill(string skillId)
        {
            if (string.IsNullOrEmpty(skillId)) return true;
            return skillId == TimeIds.D4C
                || skillId == TimeIds.MirrorDomain
                || skillId == TimeIds.FourD
                || skillId == TimeIds.Replay
                || skillId == TimeIds.BorrowPos;
        }

        internal static bool ShouldSkipReplayRecording(Player owner, Player.SkillState skill)
        {
            if (owner == null || skill == null) return true;
            if (IsMirrorActive || IsFourDActive) return true;
            var clone = TimeClone.For(owner);
            if (clone != null && (clone.IsReplay || clone.IsD4C || clone.IsMirror || clone.IsFourD))
                return true;
            return false;
        }
    }

    /// <summary>
    /// Shared Boss / MiniBoss / Invulnerable / Phase-transition safety checks.
    /// </summary>
    internal static class BossSafetyHelper
    {
        private static readonly string[] TransitionTokens =
        {
            "Dead", "Fall", "Intro", "Outro", "Phase", "Transform", "Cutscene", "Despawn", "Spawn", "Teleport"
        };

        internal static bool IsBossOrMiniBoss(Entity entity)
        {
            return entity is Boss || entity is MiniBoss || ClockElderTrial.IsKeeper(entity);
        }

        internal static bool IsNormalEnemy(Player owner, Entity entity)
        {
            if (entity == null || entity == owner || !entity.gameObject.activeInHierarchy)
                return false;
            if (entity is Boss || entity is MiniBoss || entity is TrainingDummy || entity is Destructible || entity is Player)
                return false;
            if (!(entity is Enemy))
                return false;
            if (entity.health == null || entity.health.CurrentHealthValue <= 0 || entity.health.invulnerable)
                return false;
            if (entity.hurtBoxCollider == null || !entity.hurtBoxCollider.isActiveAndEnabled)
                return false;
            return GameController.allies == null || !GameController.allies.Contains(entity.gameObject);
        }

        internal static bool IsInProtectedPhaseOrState(Entity entity)
        {
            if (entity == null || !entity.gameObject.activeInHierarchy || entity.health == null)
                return true;
            if (entity.health.CurrentHealthValue <= 0 || entity.health.invulnerable)
                return true;
            if (entity.fsm != null && !string.IsNullOrEmpty(entity.fsm.currentStateName))
            {
                string state = entity.fsm.currentStateName;
                for (int i = 0; i < TransitionTokens.Length; i++)
                {
                    if (state.IndexOf(TransitionTokens[i], StringComparison.OrdinalIgnoreCase) >= 0)
                        return true;
                }
            }
            return false;
        }

        internal static bool CanPullOrStun(Player owner, Entity entity, bool empowered)
        {
            if (entity == null || entity == owner || !entity.gameObject.activeInHierarchy)
                return false;
            if (entity is TrainingDummy || entity is Destructible || entity is Player)
                return false;
            if (!(entity is Enemy))
                return false;
            if (IsInProtectedPhaseOrState(entity))
                return false;
            if (entity.hurtBoxCollider == null || !entity.hurtBoxCollider.isActiveAndEnabled)
                return false;
            if (GameController.allies != null && GameController.allies.Contains(entity.gameObject))
                return false;
            if (IsBossOrMiniBoss(entity))
                return empowered;
            return true;
        }

        internal static bool CanInstantKill(Entity entity)
        {
            if (entity == null || IsBossOrMiniBoss(entity) || entity is TrainingDummy || entity is Player || entity is Destructible)
                return false;
            return entity is Enemy && !IsInProtectedPhaseOrState(entity);
        }
    }

    /// <summary>
    /// Shared low-opacity rainbow afterimage trail (cyan / emerald / blue / violet).
    /// Reused by Chaos Chrono Crush Time Stop and T1 Foresight Dash.
    /// Pure visual trail: cleans itself up independently of any gameplay decoys.
    /// </summary>
    internal sealed class RainbowTrailController : MonoBehaviour
    {
        internal static readonly Color[] Palette =
        {
            new Color(0.28f, 0.91f, 0.96f, 0.42f), // Cyan
            new Color(0.32f, 0.93f, 0.60f, 0.42f), // Emerald
            new Color(0.35f, 0.61f, 1.00f, 0.42f), // Blue
            new Color(0.73f, 0.41f, 1.00f, 0.42f)  // Violet
        };

        private Player target;
        private float interval = 0.055f;
        private float ghostLifetime = 0.24f;
        private float nextEmit;
        private int colorIndex;
        private Vector2 lastPos;
        private bool emitting;
        private Scene activeScene;

        internal static RainbowTrailController Attach(Player player, float emitInterval = 0.055f, float lifetime = 0.24f)
        {
            if (player == null) return null;
            var host = new GameObject("ChaosRainbowTrail");
            var ctrl = host.AddComponent<RainbowTrailController>();
            ctrl.target = player;
            ctrl.interval = Mathf.Max(0.025f, emitInterval);
            ctrl.ghostLifetime = Mathf.Max(0.08f, lifetime);
            ctrl.lastPos = player.transform.position;
            ctrl.activeScene = SceneManager.GetActiveScene();
            ctrl.emitting = true;
            return ctrl;
        }

        internal void StopAndDestroy()
        {
            emitting = false;
            Destroy(gameObject);
        }

        private void Update()
        {
            if (!emitting) return;
            if (target == null || !target.gameObject.activeInHierarchy || target.health == null
                || target.health.CurrentHealthValue <= 0 || SceneManager.GetActiveScene() != activeScene)
            {
                StopAndDestroy();
                return;
            }
            if (Time.time < nextEmit) return;
            Vector2 pos = target.transform.position;
            if ((pos - lastPos).sqrMagnitude < 0.015f) return;
            lastPos = pos;
            nextEmit = Time.time + interval;
            SpawnVisualAfterimage(target, Palette[colorIndex % Palette.Length], ghostLifetime);
            colorIndex++;
        }

        internal static void SpawnVisualAfterimage(Player player, Color tint, float lifetime)
        {
            if (player == null || player.spriteRenderer == null || player.spriteRenderer.sprite == null)
                return;
            var go = new GameObject("RainbowAfterimage");
            var sr = go.AddComponent<SpriteRenderer>();
            var src = player.spriteRenderer;
            go.transform.position = src.transform.position;
            go.transform.rotation = src.transform.rotation;
            go.transform.localScale = src.transform.lossyScale;
            sr.sprite = src.sprite;
            sr.sharedMaterial = src.sharedMaterial;
            sr.flipX = src.flipX;
            sr.flipY = src.flipY;
            sr.sortingLayerID = src.sortingLayerID;
            sr.sortingOrder = src.sortingOrder - 1;
            sr.color = tint;
            var fade = go.AddComponent<TransientSpriteFade>();
            fade.Init(sr, tint, lifetime);
        }
    }

    internal sealed class TransientSpriteFade : MonoBehaviour
    {
        private SpriteRenderer sr;
        private Color startColor;
        private float duration;
        private float elapsed;

        internal void Init(SpriteRenderer renderer, Color color, float lifetime)
        {
            sr = renderer;
            startColor = color;
            duration = Mathf.Max(0.05f, lifetime);
        }

        private void Update()
        {
            elapsed += Time.deltaTime;
            if (elapsed >= duration || sr == null)
            {
                Destroy(gameObject);
                return;
            }
            float t = 1f - elapsed / duration;
            sr.color = new Color(startColor.r, startColor.g, startColor.b, startColor.a * t);
        }
    }

    /// <summary>
    /// Safe radial pull helper for S4 Genesis Black Hole and S1 Rift Blade.
    /// UNVERIFIED NATIVE HOOK: Wind Sovereign Shuu's native pull API could not be inspected
    /// without Assembly-CSharp.dll. Once verified in Visual Studio / dnSpy, wire TryNativePull here.
    /// </summary>
    internal static class GravityPullUtility
    {
        internal static bool TryPullStep(Entity target, Vector2 center, float speed, float dt, bool allowWallsCheck = true)
        {
            if (target == null || !target.gameObject.activeInHierarchy || dt <= 0f)
                return false;
            Vector2 pos = target.rigidbody2D != null ? target.rigidbody2D.position : (Vector2)target.transform.position;
            Vector2 delta = center - pos;
            float dist = delta.magnitude;
            if (dist <= 0.12f) return false;
            Vector2 step = delta.normalized * Mathf.Min(dist, speed * dt);
            Vector2 next = pos + step;
            if (allowWallsCheck)
            {
                if (!Globals.CheckLine(pos, next, ChaosCollisions.layerAllWallAndObst))
                    return false;
                if (CrossesFloorEdge(pos, next))
                    return false;
            }
            if (target.rigidbody2D != null)
                target.rigidbody2D.position = next;
            target.transform.position = new Vector3(next.x, next.y, target.transform.position.z);
            return true;
        }

        // A spawn point needs clearance on all sides. A short gravity step only needs
        // clearance in its direction of travel, even when the actor is beside a wall.
        private static bool CrossesFloorEdge(Vector2 from, Vector2 to)
        {
            var grid = Level.tileGrid;
            if (grid == null) return false;
            ChaosPlazaElders.WorldToTile(from,out int r,out int c);
            ChaosPlazaElders.WorldToTile(to,out int nr,out int nc);
            if (r==nr && c==nc) return false;
            if (r<0 || c<0 || r>=grid.RowCount || c>=grid.ColCount) return false;
            var start=grid[r,c];
            if (start==null || start.terrain!=Tile.TerrainType.Floor) return false;
            if (nr<0 || nc<0 || nr>=grid.RowCount || nc>=grid.ColCount) return true;
            var end=grid[nr,nc];
            return end==null || end.terrain!=Tile.TerrainType.Floor || end.obstacle;
        }

        internal static bool TryPushDisplacement(Entity target, Vector2 origin, float maxDistance)
        {
            if (target == null || !target.gameObject.activeInHierarchy)
                return false;
            if (BossSafetyHelper.IsBossOrMiniBoss(target) && target.health.IgnoreKnockback) return false;
            Vector2 pos = target.transform.position;
            Vector2 dir = pos-origin;
            if (dir.sqrMagnitude<.0001f) dir=Vector2.right;
            dir.Normalize();
            Vector2 safe=pos;
            // Walk the ray rather than rejecting the entire throw if its endpoint hits a wall.
            int steps=Mathf.CeilToInt(maxDistance/.12f);
            for (int i=1;i<=steps;i++)
            {
                Vector2 next=pos+dir*Mathf.Min(i*.12f,maxDistance);
                if (CrossesFloorEdge(safe,next) || !Globals.CheckLine(safe,next+dir*.16f,ChaosCollisions.layerAllWallAndObst)) break;
                safe=next;
            }
            if (safe==pos) return false;
            if (target.rigidbody2D!=null) target.rigidbody2D.position=safe;
            target.transform.position=new Vector3(safe.x,safe.y,target.transform.position.z);
            return true;
        }
    }

    /// <summary>
    /// Clean, deduped actual-HP-loss refund tracker for the Borrowed-Time Pact requirement.
    /// Note: 1.8.2 source has no "借时契约" NPC/RunMod yet (MendingWatch is an existing relic).
    /// This tracker enforces: no missed refunds, no duplicate refunds per hit, never exceeds max HP,
    /// and cleanly clears pending refunds on death or floor transition.
    /// </summary>
    internal sealed class BorrowedTimeRefundTracker : MonoBehaviour
    {
        private struct PendingRefund
        {
            internal int Amount;
            internal float ReadyAt;
        }

        private Player owner;
        private readonly List<PendingRefund> pending = new List<PendingRefund>();
        private Scene activeScene;
        internal bool PactEnabled { get; set; }

        internal static BorrowedTimeRefundTracker For(Player player)
        {
            if (player == null) return null;
            var tracker = player.GetComponent<BorrowedTimeRefundTracker>()
                ?? player.gameObject.AddComponent<BorrowedTimeRefundTracker>();
            tracker.owner = player;
            return tracker;
        }

        private void Awake()
        {
            activeScene = SceneManager.GetActiveScene();
            SceneManager.activeSceneChanged += OnSceneChanged;
        }

        private void OnDestroy()
        {
            SceneManager.activeSceneChanged -= OnSceneChanged;
            ClearAll();
        }

        private void OnDisable() => ClearAll();

        private void OnSceneChanged(Scene oldScene, Scene newScene)
        {
            activeScene = newScene;
            ClearAll();
        }

        internal void ClearAll()
        {
            pending.Clear();
        }

        internal void RecordActualHpLoss(int lostHp, AttackInfo hit)
        {
            if (!PactEnabled || lostHp <= 0 || owner == null || owner.health == null || owner.health.CurrentHealthValue <= 0)
                return;
            pending.Add(new PendingRefund
            {
                Amount = lostHp,
                ReadyAt = Time.time + TimeSpaceConfig.BorrowedTimeRefundDelay
            });
        }

        private void Update()
        {
            if (pending.Count == 0) return;
            if (owner == null || owner.health == null || owner.health.CurrentHealthValue <= 0)
            {
                ClearAll();
                return;
            }
            if (ChaosTimeStop.Active) return;
            float now = Time.time;
            for (int i = pending.Count - 1; i >= 0; i--)
            {
                if (now < pending[i].ReadyAt) continue;
                int amount = pending[i].Amount;
                pending.RemoveAt(i);
                RestoreClampedToMax(owner.health, amount);
            }
        }

        /// <summary>
        /// Restores HP strictly clamped to [CurrentHealthValue, MaxHealth], never overhealing.
        /// </summary>
        internal static int RestoreClampedToMax(Health health, int amount)
        {
            if (health == null || amount <= 0 || health.CurrentHealthValue <= 0)
                return 0;
            int maxHp = Mathf.Max(1, Mathf.RoundToInt(health.healthStat.ModifiedValue));
            int missing = Mathf.Max(0, maxHp - health.CurrentHealthValue);
            int actual = Mathf.Min(amount, missing);
            if (actual > 0)
                health.RestoreHealth(actual, playSound: false);
            return actual;
        }
    }

    /// <summary>
    /// Diagnostic instrumentation separating Labyrinth Pact floor-generation retries
    /// from combat-room first-frame entry hitches.
    /// </summary>
    internal static class AtlasDiagnostics
    {
        private static int generationAttempt;
        private static float generationStartRealtime;
        private static string lastSceneName;

        internal static void ResetFloor(string sceneName)
        {
            lastSceneName = sceneName;
            generationAttempt = 0;
            generationStartRealtime = 0f;
        }

        internal static void OnGenerateBegin(int width, int height, bool atlasActive, bool hordeActive)
        {
            if (!TimeSpaceConfig.EnableAtlasDiagnostics) return;
            generationAttempt = 0;
            generationStartRealtime = Time.realtimeSinceStartup;
            ChaosFlamePlugin.Log?.LogInfo(
                "[AtlasDiag][GenStart] scene=" + (lastSceneName ?? SceneManager.GetActiveScene().name)
                + " attempt=" + generationAttempt
                + " grid=" + width + "x" + height
                + " atlas=" + atlasActive + " horde=" + hordeActive);
        }

        internal static void LayoutAttempt() { generationAttempt++; }

        internal static void OnGenerateEnd(bool success, int roomCount)
        {
            if (!TimeSpaceConfig.EnableAtlasDiagnostics || generationStartRealtime <= 0f) return;
            float ms = (Time.realtimeSinceStartup - generationStartRealtime) * 1000f;
            generationStartRealtime=0f;
            ChaosFlamePlugin.Log?.LogInfo(
                "[AtlasDiag][GenEnd] attempt=" + generationAttempt
                + " success=" + success + " rooms=" + roomCount
                + " elapsedMs=" + ms.ToString("F1"));
        }

        internal static void OnRoomEntryFrame(string roomName, float totalMs, float tripleMs, float sanitizeMs, int factoryCount)
        {
            if (!TimeSpaceConfig.EnableAtlasDiagnostics) return;
            if (totalMs >= 8f)
            {
                ChaosFlamePlugin.Log?.LogWarning(
                    "[AtlasDiag][RoomEntryHitch] room=" + (roomName ?? "?")
                    + " totalMs=" + totalMs.ToString("F2")
                    + " tripleMs=" + tripleMs.ToString("F2")
                    + " sanitizeMs=" + sanitizeMs.ToString("F2")
                    + " factories=" + factoryCount);
            }
        }
    }
}
