using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ChaosFlame
{
    /// <summary>
    /// S5: 折界 (Fold Gate) - Space Signature Arcana.
    /// Normal cast: places a pair of physical-thickness portals (Entry & Exit) oriented along aim.
    /// Both friendly and hostile projectiles colliding with front OR side transfer to the paired gate,
    /// emerging along the exit gate's facing while preserving ownership/allegiance and preventing infinite loops.
    /// Full Signature cast: spawns a dedicated Chaos Orb that visibly accelerates back and forth between
    /// the two gates before firing a piercing Chaos Lightning Cannon along aim:
    /// non-Boss enemies hit are executed; Boss/MiniBoss enemies are never unconditionally executed or phase-skipped.
    /// </summary>
    public sealed class FoldGateState : ChaosStandardState
    {
        public FoldGateState(FSM fsm, Player player) : base(TimeIds.FoldGate, fsm, player)
        {
            isProjectileSkill = true;
            hasSignatureVariant = true;
            signatureUnlocked = true;
        }

        internal static SkillStats CreateStats() => new SkillStats
        {
            ID = new[] { TimeIds.FoldGate },
            elementType = new[] { "Chaos" },
            subElementType = new[] { "Chaos" },
            targetNames = new[] { Globals.enemyHBStr },
            cooldown = new[] { TimeSpaceConfig.FoldGateCooldownNormal, TimeSpaceConfig.FoldGateCooldownEmpowered },
            duration = new[] { TimeSpaceConfig.FoldGateDurationNormal, TimeSpaceConfig.FoldGateDurationEmpowered },
            damage = new[] { 40, 55 }
        };

        public override bool IsOverdriveReady() => isSignature;

        public override void OnEnter()
        {
            base.OnEnter();
            if (!skillExecuted) ExecuteSkill();
        }

        protected override void Cast()
        {
            if (parent == null || parent.IsDead) return;
            Vector2 aim = BorrowPositionState.ResolveAimVector(parent, inputVector);
            bool signatureCannon = isSignature && isUltimate;
            FoldGatePair.Spawn(parent, parent.transform.position, aim, IsEmpowered, signatureCannon);
        }
    }

    /// <summary>
    /// Tag attached to projectiles transferred by FoldGate (and to the signature cannon orb)
    /// to prevent infinite portal loops AND prevent BorrowField from stealing the cannon orb.
    /// </summary>
    internal sealed class FoldGateProjectileTag : MonoBehaviour
    {
        internal float LastTransferTime = -999f;
        internal int TransferCount;
        internal bool IsSignatureCannonOrb;
        internal int BorrowClaimedFrame = -1;
        internal int GateClaimedFrame = -1;

        private void OnDisable()
        {
            // Reset pooled projectile state cleanly whenever returned to PoolManager!
            LastTransferTime = -999f;
            TransferCount = 0;
            IsSignatureCannonOrb = false;
            BorrowClaimedFrame = -1;
            GateClaimedFrame = -1;
        }

        internal static bool IsProtectedFromBorrow(Projectile shot)
        {
            if (shot == null) return false;
            var tag = shot.GetComponent<FoldGateProjectileTag>();
            if (tag == null) return false;
            return tag.IsSignatureCannonOrb
                || tag.GateClaimedFrame == Time.frameCount
                || (Time.time - tag.LastTransferTime) < 0.08f;
        }

        internal static void MarkClaimedByBorrow(Projectile shot)
        {
            if (shot == null) return;
            var tag = shot.GetComponent<FoldGateProjectileTag>() ?? shot.gameObject.AddComponent<FoldGateProjectileTag>();
            tag.BorrowClaimedFrame = Time.frameCount;
        }
    }

    internal static class FoldGateMath
    {
        /// <summary>
        /// Transforms an incoming projectile's velocity vector from entry gate local space to exit gate local space,
        /// preserving relative angle and speed magnitude (never snapping all trajectories to exit forward).
        /// </summary>
        internal static Vector2 TransformDirection(Vector2 inDir, Vector2 entryFacing, Vector2 exitFacing)
        {
            Vector2 eFwd = entryFacing.sqrMagnitude > 0.0001f ? entryFacing.normalized : Vector2.right;
            Vector2 xFwd = exitFacing.sqrMagnitude > 0.0001f ? exitFacing.normalized : Vector2.right;
            Vector2 eRight = new Vector2(-eFwd.y, eFwd.x);
            Vector2 xRight = new Vector2(-xFwd.y, xFwd.x);

            Vector2 v = inDir.sqrMagnitude > 0.0001f ? inDir.normalized : eFwd;
            float localFwd = Vector2.Dot(v, eFwd);
            float localSide = Vector2.Dot(v, eRight);

            // Preserve tangential angle; ensure positive outward normal so side/back entries exit cleanly without re-entering.
            float outFwd = localFwd > 0.15f ? localFwd : Mathf.Max(0.25f, Mathf.Abs(localFwd));
            Vector2 outDir = xFwd * outFwd + xRight * localSide;
            return outDir.sqrMagnitude > 0.0001f ? outDir.normalized : xFwd;
        }

        /// <summary>
        /// Computes geometric accelerating pass durations that sum cleanly to totalSeconds (~4.0s).
        /// </summary>
        internal static float[] ComputePassDurations(int passes, float totalSeconds, float accelRatio)
        {
            int n = Mathf.Max(1, passes);
            float[] result = new float[n];
            float r = Mathf.Clamp(accelRatio, 0.50f, 0.95f);
            float weightSum = 0f;
            for (int i = 0; i < n; i++)
            {
                result[i] = Mathf.Pow(r, i);
                weightSum += result[i];
            }
            float scale = Mathf.Max(0.2f, totalSeconds) / Mathf.Max(0.0001f, weightSum);
            for (int i = 0; i < n; i++)
                result[i] = Mathf.Max(0.05f, result[i] * scale);
            return result;
        }
    }

    internal sealed class FoldGatePair : MonoBehaviour
    {
        private Player owner;
        private Vector2 posA;
        private Vector2 posB;
        private Vector2 facingA;
        private Vector2 facingB;
        private float remaining;
        private bool empowered;
        private bool cannonRunning;
        private Scene activeScene;

        private SpriteRenderer gateAVisual;
        private SpriteRenderer gateBVisual;
        private readonly Collider2D[] scanBuf = new Collider2D[64];

        internal static FoldGatePair Spawn(Player player, Vector2 origin, Vector2 aim, bool isEmpowered, bool launchSignatureCannon)
        {
            var hostRef = player.GetComponent<FoldGateHostRef>();
            if (hostRef != null && hostRef.Active != null)
                Destroy(hostRef.Active.gameObject);

            Vector2 dir = aim.sqrMagnitude > 0.01f ? aim.normalized : Vector2.right;
            Vector2 posA = origin + dir * 1.45f;
            if (!Globals.CheckLine(origin, posA, ChaosCollisions.layerUpperWall))
                posA = origin + dir * 0.65f;

            Vector2 desiredB = posA + dir * TimeSpaceConfig.FoldGateSeparation;
            Vector2 posB = Globals.GetLinecastVector(posA, desiredB, ChaosCollisions.layerUpperWall) - dir * 0.45f;
            if ((posB - posA).sqrMagnitude < 1f)
            {
                Vector2 side = new Vector2(-dir.y, dir.x);
                Vector2 alternative = Globals.GetLinecastVector(origin, origin + side * 2.5f, ChaosCollisions.layerUpperWall);
                if ((alternative-posA).sqrMagnitude < 1f) return null;
                posB = alternative;
            }

            var go = new GameObject("SpaceFoldGatePair");
            go.transform.position = (posA + posB) * 0.5f;
            var pair = go.AddComponent<FoldGatePair>();
            pair.owner = player;
            pair.posA = posA;
            pair.posB = posB;
            pair.facingA = dir;
            pair.facingB = dir;
            pair.empowered = isEmpowered;
            pair.remaining = isEmpowered ? TimeSpaceConfig.FoldGateDurationEmpowered : TimeSpaceConfig.FoldGateDurationNormal;
            pair.activeScene = SceneManager.GetActiveScene();

            pair.gateAVisual = CreateGateVisual(go.transform, "FoldGateEntry", posA, dir, new Color(.49f,.78f,.99f,.94f));
            pair.gateBVisual = CreateGateVisual(go.transform, "FoldGateExit", posB, dir, new Color(.89f,.56f,.98f,.94f));

            if (hostRef == null) hostRef = player.gameObject.AddComponent<FoldGateHostRef>();
            hostRef.Active = pair;

            SoundManager.PlayWithDistAndSPR("Teleport", posA, 0.6f);
            if (launchSignatureCannon)
            {
                pair.cannonRunning = true;
                pair.StartCoroutine(pair.RunSignatureCannon());
            }
            return pair;
        }

        internal static SpriteRenderer CreateGateVisual(Transform parent, string name, Vector2 pos, Vector2 facing, Color tint)
        {
            bool entry=tint.b>tint.r+.18f;
            var sr = TimeSkillIds.Art(name, pos, RiftDoor.Frame(entry,0), Color.white, 1.74f);
            sr.transform.SetParent(parent, true);
            sr.sortingLayerName = "Overlay";
            sr.gameObject.AddComponent<RiftDoor>().Open(sr,entry);
            sr.sortingOrder = 22;
            sr.flipX=facing.x<0;
            return sr;
        }

        private void FixedUpdate()
        {
            if (owner == null || owner.IsDead || !owner.gameObject.activeInHierarchy
                || SceneManager.GetActiveScene() != activeScene)
            {
                Destroy(gameObject);
                return;
            }
            if (ChaosTimeStop.Active) return;

            if (!cannonRunning)
            {
                remaining -= Time.fixedDeltaTime;
                if (remaining <= 0f)
                {
                    Destroy(gameObject);
                    return;
                }
            }

            // Scan thick oriented box around Gate A and Gate B so both front and side collisions transfer.
            Vector2 steer = BorrowPositionState.ResolveAimVector(owner, Vector2.zero);
            if (steer.sqrMagnitude > .01f)
            {
                facingB = steer.normalized;
                gateBVisual.flipX=facingB.x<0;
            }
            ScanGate(posA, facingA, posB, facingB);
            ScanGate(posB, facingB, posA, facingA);
        }

        private void ScanGate(Vector2 entryPos, Vector2 entryFacing, Vector2 exitPos, Vector2 exitFacing)
        {
            Vector2 boxSize = new Vector2(TimeSpaceConfig.FoldGateThickness, TimeSpaceConfig.FoldGateWidth);
            float angleDeg = Mathf.Atan2(entryFacing.y, entryFacing.x) * Mathf.Rad2Deg;
            int count = Physics2D.OverlapBoxNonAlloc(entryPos, boxSize, angleDeg, scanBuf);
            float now = Time.time;

            for (int i = 0; i < count; i++)
            {
                Collider2D col = scanBuf[i];
                scanBuf[i] = null;
                if (col == null) continue;

                Projectile shot = col.GetComponentInParent<Projectile>();
                if (shot == null || !shot.isActiveAndEnabled || !shot.gameObject.activeInHierarchy)
                    continue;
                // Do not conflict with BorrowedShot or retired projectiles.
                if (shot.GetComponent<BorrowedShot>() != null)
                    continue;

                var tag = shot.GetComponent<FoldGateProjectileTag>();
                if (tag != null)
                {
                    if (tag.IsSignatureCannonOrb) continue;
                    if (tag.BorrowClaimedFrame == Time.frameCount) continue;
                    if (now - tag.LastTransferTime < TimeSpaceConfig.FoldGateTransferCooldown) continue;
                    if (tag.TransferCount >= TimeSpaceConfig.FoldGateMaxNormalTransfers) continue;
                }
                else
                {
                    tag = shot.gameObject.AddComponent<FoldGateProjectileTag>();
                }

                tag.GateClaimedFrame = Time.frameCount;
                tag.LastTransferTime = now;
                tag.TransferCount++;

                // Preserve projectile allegiance/ownership, relative entry angle, AND speed magnitude!
                Vector2 rawVel = (shot.rigidbody2D != null && shot.rigidbody2D.velocity.sqrMagnitude > 0.001f)
                    ? shot.rigidbody2D.velocity
                    : shot.moveVector;
                float preservedRbSpeed = shot.rigidbody2D != null ? shot.rigidbody2D.velocity.magnitude : 0f;
                float preservedMoveMag = shot.moveVector.magnitude;
                Vector2 outDir = FoldGateMath.TransformDirection(rawVel, entryFacing, exitFacing);

                Vector2 spawnOut = exitPos + exitFacing.normalized * (TimeSpaceConfig.FoldGateThickness * 0.65f);
                shot.transform.position = new Vector3(spawnOut.x, spawnOut.y, shot.transform.position.z);
                if (shot.rigidbody2D != null)
                {
                    shot.rigidbody2D.position = spawnOut;
                    if (preservedRbSpeed > 0.001f)
                        shot.rigidbody2D.velocity = outDir * preservedRbSpeed;
                }

                shot.moveVector = preservedMoveMag > 0.001f ? outDir * preservedMoveMag : outDir;
                if (shot.attackBox != null)
                    shot.attackBox.knockbackOverwriteVector = outDir;
                shot.HandlePointTowardMoveVector();

                ChaosBurst.Spawn(entryPos, 3);
                ChaosBurst.Spawn(spawnOut, 3);
                SoundManager.PlayWithDistAndSPR("Teleport", spawnOut, 0.35f);
            }
        }

        private IEnumerator RunSignatureCannon()
        {
            var orb = TimeSkillIds.Art("FoldGateCannonOrb", posA, FlameArt.MakeOrb(),
                new Color(0.92f, 0.62f, 1.00f, 1.00f), 0.72f);
            orb.transform.SetParent(transform, true);
            orb.sortingOrder = 26;

            try
            {
                float[] passTimes = FoldGateMath.ComputePassDurations(
                    TimeSpaceConfig.FoldGateCannonPasses,
                    TimeSpaceConfig.FoldGateCannonTotalTime,
                    TimeSpaceConfig.FoldGateCannonAccelRatio);
                for (int pass = 0; pass < passTimes.Length; pass++)
                {
                    if (owner == null || owner.IsDead || SceneManager.GetActiveScene() != activeScene)
                        yield break;

                    Vector2 from = (pass % 2 == 0) ? posA : posB;
                    Vector2 to = (pass % 2 == 0) ? posB : posA;
                    float passTime = passTimes[pass];
                    float t = 0f;

                    PoolManager.GetPoolItem<AnimEffect>("ChaosPortal")?.Play(from, "Spawn");
                    SoundManager.PlayWithDistAndSPR("ChaosBall", from, 0.45f + pass * 0.08f);

                    bool flashed=false;
                    Vector2 prev=from;
                    var struck=new HashSet<Entity>();
                    var candidates=TrialCombat.Nearby(owner,(from+to)*.5f,Vector2.Distance(from,to)*.5f+1.5f);
                    while (t < passTime)
                    {
                        if (owner == null || owner.IsDead || SceneManager.GetActiveScene() != activeScene)
                            yield break;
                        if (!ChaosTimeStop.Active)
                        {
                            t += Time.deltaTime;
                            float u = Mathf.Clamp01(t / passTime);
                            Vector2 cur = Vector2.Lerp(from, to, u);
                            foreach(var e in candidates) if(TrialCombat.Target(owner,e) && !struck.Contains(e) && TimeSkillIds.SegmentDistance(ChaosReturnOrb.Center(e),prev,cur)<.75f){
                                struck.Add(e);TrialCombat.Hit(owner,e,TimeIds.FoldGate,Mathf.RoundToInt((empowered?14:10)*Mathf.Pow(1.15f,pass)),prev,empowered);
                            }
                            SceneryHits.Strike(owner,prev,cur,.75f,TimeIds.FoldGate,empowered?2:1,Mathf.RoundToInt((empowered?14:10)*Mathf.Pow(1.15f,pass)),struck);
                            prev=cur;
                            if (orb != null)
                            {
                                orb.transform.position = cur;
                                orb.transform.localScale = Vector3.one * (0.72f + pass * 0.08f);
                            }
                            if(!flashed && u>.4f){flashed=true;
                                ArcanaPixels.PlasmaTrace(from,cur);
                            }
                        }
                        yield return null;
                    }
                    ChaosBurst.Spawn(to, 4 + pass);
                }

                // Fire piercing Chaos Lightning Cannon along player's current aim from exit gate!
                if (owner != null && !owner.IsDead && SceneManager.GetActiveScene() == activeScene)
                {
                    Vector2 aimDir = BorrowPositionState.ResolveAimVector(owner, facingB);
                    FirePiercingCannon(posB, aimDir);
                }
            }
            finally
            {
                if (orb != null) Destroy(orb.gameObject);
                cannonRunning = false;
                Destroy(gameObject);
            }
        }

        private void FirePiercingCannon(Vector2 origin, Vector2 aimDir)
        {
            Vector2 dir = aimDir.sqrMagnitude > 0.01f ? aimDir.normalized : Vector2.right;
            Vector2 end = Globals.GetLinecastVector(origin, origin + dir * TimeSpaceConfig.FoldGateCannonLength, ChaosCollisions.layerUpperWall);

            // Crisp piercing lightning beam visual
            BloodChain.EmitWire(origin, end, true);
            ArcanaPixels.CannonFlash(origin,end);
            PoolManager.GetPoolItem<ParticleEffect>("ChaosLightningBurst")?.Emit(6, origin);
            PoolManager.GetPoolItem<ParticleEffect>("ChaosLightningBurst")?.Emit(6, end);
            ChaosBurst.Spawn(origin, 10);
            SceneryHits.Strike(owner,origin,end,TimeSpaceConfig.FoldGateCannonWidth*.5f,TimeIds.FoldGate,empowered?2:1,empowered?160:120);
            ChaosBurst.Spawn(end, 10);
            CameraController.ShakeCamera(0.28f);
            SoundManager.PlayWithDistAndSPR("ImpactChaos", origin, 0.95f);

            var enemies = TimeCloneHooks.EnemiesOf(owner);
            if (enemies == null) return;
            var hitSet = new HashSet<Entity>();
            float halfW = TimeSpaceConfig.FoldGateCannonWidth * 0.5f;

            for (int i = 0; i < enemies.Count; i++)
            {
                GameObject go = enemies[i];
                if (go == null) continue;
                Entity e = Entity.GetEntityFromObject(go);
                if (e == null || !hitSet.Add(e) || !ChaosReturnOrb.IsEnemy(owner, e)) continue;
                if (e.health == null || e.health.CurrentHealthValue <= 0 || e.health.invulnerable) continue;

                Vector2 ePos = ChaosReturnOrb.Center(e);
                float distToBeam = TimeSkillIds.SegmentDistance(ePos, origin, end);
                if (distToBeam > halfW + 0.45f) continue;

                int damageToDeal;
                if (BossSafetyHelper.CanInstantKill(e))
                {
                    // Instant execute for non-Boss enemies hit by the piercing cannon.
                    damageToDeal = Mathf.Max(e.health.CurrentHealthValue + e.health.CurrentShieldValue + 999, 9999);
                }
                else if (BossSafetyHelper.IsBossOrMiniBoss(e))
                {
                    // NEVER unconditionally execute Boss/MiniBoss or skip invulnerability / phase transitions.
                    if (BossSafetyHelper.IsInProtectedPhaseOrState(e)) continue;
                    int maxHp = Mathf.Max(1, Mathf.RoundToInt(e.health.healthStat.ModifiedValue));
                    int minRemain = Mathf.Max(1, Mathf.CeilToInt(maxHp * TimeSpaceConfig.FoldGateBossMinHpPercent));
                    int maxAllowedToLeaveLowHp = Mathf.Max(0, e.health.CurrentHealthValue - minRemain);
                    damageToDeal = maxAllowedToLeaveLowHp;
                    if (damageToDeal <= 0) continue;
                }
                else
                {
                    damageToDeal = empowered ? 160 : 120;
                }

                var info = new AttackInfo
                {
                    entity = owner,
                    gameObject = owner.gameObject,
                    skillCategory = owner.skillCategory,
                    skillID = TimeIds.FoldGate,
                    skillLevel = empowered ? 2 : 1,
                    elementType = ElementType.Chaos,
                    subElementType = ElementType.Lightning,
                    attackerPosition = origin,
                    targetPosition = ePos,
                    attackingVector = dir,
                    knockbackVector = dir,
                    damage = damageToDeal,
                    isDamageOverride = true,
                    canHitStun = true,
                    shakeCamera = true,
                    odProgMultiplier = 0f
                };
                e.health.TakeDamage(info, owner, critPreCalculated: true);
                ChaosBurst.Spawn(ePos, 8);
            }
        }
    }

    internal sealed class FoldGateHostRef : MonoBehaviour
    {
        internal FoldGatePair Active;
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
