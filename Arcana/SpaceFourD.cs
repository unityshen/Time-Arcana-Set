using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ChaosFlame
{
    /// <summary>
    /// S6: 四维空间 (4D Space) - Un-empowerable Space Signature Arcana.
    /// Records the caster's movement, dashes, and safe skill casts from the moment pressed.
    /// Spawns sequential phantoms from the recording origin that replay the entire route and attacks
    /// in order with progressively lower damage per wave.
    /// Strictly non-recursive: never hijacks the real player's FSM, never replays itself / summons / clones,
    /// and generates zero overdrive charge.
    /// </summary>
    public sealed class FourDSpaceState : ChaosStandardState
    {
        public FourDSpaceState(FSM fsm, Player player) : base(TimeIds.FourD, fsm, player)
        {
            isBuffSkill = true;
            hasSignatureVariant = true;
            signatureUnlocked = true;
        }

        internal static SkillStats CreateStats() => new SkillStats
        {
            ID = new[] { TimeIds.FourD },
            elementType = new[] { "Chaos" },
            subElementType = new[] { "Chaos" },
            targetNames = new[] { Globals.enemyHBStr },
            cooldown = new[] { TimeSpaceConfig.FourDCooldown,TimeSpaceConfig.FourDCooldown },
            duration = new[] { TimeSpaceConfig.FourDRecordDuration },
            damage = new[] { 0 }
        };

        internal static float[] Waves(bool empowered,bool signature,bool ultimate)
        {
            if(signature && ultimate)return new[]{.5f,.25f,.25f,.25f,.25f,.25f,.25f,.25f};
            return empowered || signature ? new[]{.5f,.25f,.25f,.25f} : TimeSpaceConfig.FourDDamageMultipliers;
        }

        public override bool IsOverdriveReady() => isSignature && !FourDController.IsBusy(parent);

        public override void OnEnter()
        {
            base.OnEnter();
            if (!skillExecuted) ExecuteSkill();
        }

        protected override void Cast()
        {
            if (parent == null || parent.IsDead || TimeClone.IsClone(parent)) return;
            if (ArcanaExecutionGuard.IsFourDActive || ArcanaExecutionGuard.IsMirrorActive || ArcanaExecutionGuard.IsYesterdayActive) return;
            var growth = parent.GetComponent<TimeSkillGrowth>();
            if (growth != null && growth.IgnoreCast) return;
            FourDController.For(parent)?.BeginRecording(Waves(IsEmpowered,isSignature,isUltimate));
        }
    }

    internal sealed class FourDTimeline
    {
        internal struct MoveSample
        {
            internal float TimeOffset;
            internal Vector2 Position;
            internal bool FlipX;
            internal Sprite Pose;
        }

        internal struct ActionSample
        {
            internal float TimeOffset;
            internal string SkillId;
            internal Vector2 Position;
            internal Vector2 Aim;
            internal float AimDistance;
            internal bool Empowered;
            internal bool IsDash;
            internal bool Ultimate;
        }

        internal Vector2 Origin;
        internal float Duration;
        internal float[] Waves;
        internal readonly List<MoveSample> Moves = new List<MoveSample>();
        internal readonly List<ActionSample> Actions = new List<ActionSample>();
    }

    internal sealed class FourDController : MonoBehaviour
    {
        private Player owner;
        private bool recording;
        private float recordElapsed;
        private float nextSampleAt;
        private FourDTimeline currentTimeline;
        private readonly List<TimeClone> activePhantoms = new List<TimeClone>();
        private readonly List<Coroutine> activeRoutines = new List<Coroutine>();
        private Scene activeScene;
        private bool subscribed,streamStarted;

        internal static bool IsBusy(Player player)
        {
            if (player == null) return false;
            var ctrl = player.GetComponent<FourDController>();
            return ctrl != null && (ctrl.recording || ctrl.activePhantoms.Count > 0);
        }

        internal static FourDController For(Player player)
        {
            if (player == null || TimeClone.IsClone(player)) return null;
            var ctrl = player.GetComponent<FourDController>() ?? player.gameObject.AddComponent<FourDController>();
            ctrl.owner = player;
            return ctrl;
        }

        private void Awake()
        {
            activeScene = SceneManager.GetActiveScene();
            SceneManager.activeSceneChanged += OnSceneChanged;
            RunData.runResetEventHandlers += StopAllAndClean;
            RunData.runStartEventHandlers += StopAllAndClean;
        }

        private void OnDestroy()
        {
            SceneManager.activeSceneChanged -= OnSceneChanged;
            RunData.runResetEventHandlers -= StopAllAndClean;
            RunData.runStartEventHandlers -= StopAllAndClean;
            StopAllAndClean();
        }

        private void OnDisable() => StopAllAndClean();

        private void OnSceneChanged(Scene oldScene, Scene newScene)
        {
            activeScene = newScene;
            StopAllAndClean();
        }

        internal void BeginRecording(float[] waves)
        {
            if (owner == null || owner.IsDead || recording) return;
            StopAllAndClean();

            activeScene = SceneManager.GetActiveScene();
            recording = true;streamStarted=false;
            recordElapsed = 0f;
            nextSampleAt = 0f;
            currentTimeline = new FourDTimeline
            {
                Origin = owner.rigidbody2D != null ? owner.rigidbody2D.position : (Vector2)owner.transform.position,
                Waves=waves,
                Duration = TimeSpaceConfig.FourDRecordDuration
            };

            currentTimeline.Moves.Add(new FourDTimeline.MoveSample {
                Position = currentTimeline.Origin, TimeOffset = 0f,
                Pose=owner.spriteRenderer==null ? null : owner.spriteRenderer.sprite,
                FlipX = owner.spriteRenderer != null && owner.spriteRenderer.flipX });
            if (!subscribed)
            {
                owner.skillExecEventHandlers += OnSkillExecuted;
                owner.skillEnterEventHandlers += OnSkillEntered;
                subscribed = true;
            }

            ChaosBurst.Spawn(currentTimeline.Origin + Vector2.up * 0.4f, 6);
            SoundManager.PlayWithDistAndSPR("ChaosBeamStart", currentTimeline.Origin, 0.55f);
        }

        private void OnSkillEntered(Player.SkillState skill)
        {
            if (!recording || skill == null || !skill.isDash) return;
            RecordAction(skill, isDash: true);
        }

        private void OnSkillExecuted(Player.SkillState skill)
        {
            if (!recording || skill == null || skill.isDash) return;
            RecordAction(skill, isDash: false);
        }

        private void RecordAction(Player.SkillState skill, bool isDash)
        {
            if (owner == null || currentTimeline == null) return;
            if (ArcanaExecutionGuard.IsFourDActive || ArcanaExecutionGuard.IsMirrorActive) return;
            // Never record self, summons, D4C, Mirror, Yesterday, or non-recursive skills.
            if ((!isDash && skill.isSummonSkill) || ArcanaExecutionGuard.IsNonRecursiveForbiddenSkill(skill.skillID))
                return;

            Vector2 pos = owner.rigidbody2D != null ? owner.rigidbody2D.position : (Vector2)owner.transform.position;
            Vector2 aim = skill.inputVector.sqrMagnitude > 0.001f
                ? skill.inputVector.normalized
                : BorrowPositionState.ResolveAimVector(owner, Vector2.zero);
            float aimDist = 5f;
            if (owner.inputDevice != null && owner.inputDevice.IsMouseAim && Camera.main != null)
            {
                Vector2 mouseW = Camera.main.ScreenToWorldPoint(Input.mousePosition);
                aimDist = Mathf.Clamp(Vector2.Distance(pos, mouseW), 0.75f, 12f);
            }

            currentTimeline.Actions.Add(new FourDTimeline.ActionSample
            {
                TimeOffset = recordElapsed,
                SkillId = skill.skillID,
                Position = pos,
                Aim = aim,
                AimDistance = aimDist,
                Empowered = skill.IsEmpowered,
                Ultimate=skill.isUltimate, IsDash = isDash
            });
        }

        private void Update()
        {
            if (!recording) return;
            if (owner == null || owner.IsDead || SceneManager.GetActiveScene() != activeScene)
            {
                StopAllAndClean();
                return;
            }
            if (ChaosTimeStop.Active) return;

            recordElapsed += Time.deltaTime;
            float elapsed = Mathf.Min(recordElapsed, currentTimeline.Duration);
            if (elapsed >= nextSampleAt || elapsed >= currentTimeline.Duration)
            {
                nextSampleAt = elapsed + TimeSpaceConfig.FourDSampleInterval;
                Vector2 pos = owner.rigidbody2D != null ? owner.rigidbody2D.position : (Vector2)owner.transform.position;
                currentTimeline.Moves.Add(new FourDTimeline.MoveSample
                {
                    TimeOffset = elapsed,
                    Position = pos,
                    Pose=owner.spriteRenderer==null ? null : owner.spriteRenderer.sprite,
                FlipX = owner.spriteRenderer != null && owner.spriteRenderer.flipX
                });
            }

            if(!streamStarted && elapsed>=1f){streamStarted=true;activeRoutines.Add(StartCoroutine(SpawnWaves(currentTimeline)));}
            if (elapsed >= currentTimeline.Duration)
            {
                FinishRecordingAndReplay();
            }
        }

        private void FinishRecordingAndReplay()
        {
            recording = false;
            Unsubscribe();
            currentTimeline=null;
        }

        private IEnumerator SpawnWaves(FourDTimeline timeline)
        {
            float[] mults=timeline.Waves;
            Color[] tints =
            {
                new Color(0.32f, 0.92f, 0.98f, 0.62f),
                new Color(0.35f, 0.95f, 0.62f, 0.56f),
                new Color(0.45f, 0.68f, 1.00f, 0.50f),
                new Color(0.78f, 0.48f, 1.00f, 0.44f)
            };

            for (int wave = 0; wave < mults.Length; wave++)
            {
                if (owner == null || owner.IsDead || SceneManager.GetActiveScene() != activeScene)
                    yield break;

                Coroutine c = StartCoroutine(ReplaySinglePhantom(timeline, mults[wave], tints[wave % tints.Length]));
                activeRoutines.Add(c);

                if (wave < mults.Length - 1)
                {
                    float wait = TimeSpaceConfig.FourDWaveStagger;
                    while (wait > 0f)
                    {
                        if (owner == null || owner.IsDead || SceneManager.GetActiveScene() != activeScene)
                            yield break;
                        if (!ChaosTimeStop.Active) wait -= Time.deltaTime;
                        yield return null;
                    }
                }
            }
        }

        private IEnumerator ReplaySinglePhantom(FourDTimeline timeline, float damageScale, Color tint)
        {
            var opts = new TimeCloneOptions
            {
                SkipRelics = true,
                Untargetable = true,
                NoOverdrive = true,
                DamageScale = damageScale,
                IsFourD = true,
                CustomTint = tint
            };

            TimeClone phantom = TimeClone.SpawnConfigured(owner, timeline.Origin, false,
                Mathf.Max(1, Mathf.RoundToInt(owner.health.healthStat.ModifiedValue)), opts);
            if (phantom == null) yield break;
            activePhantoms.Add(phantom);

            try
            {
                // StartCoroutine runs immediately. Let Unity run ComponentBase.Start
                // before a time-zero melee attack, without advancing replay time.
                yield return null;
                float elapsed = 0f;
                int moveIdx = 0;
                int actionIdx = 0;

                while (elapsed <= timeline.Duration)
                {
                    if (owner == null || owner.IsDead || phantom == null || phantom.Actor == null
                        || SceneManager.GetActiveScene() != activeScene)
                        yield break;

                    if (!ChaosTimeStop.Active)
                    {
                        elapsed += Mathf.Min(Time.deltaTime, 0.05f);

                        // Advance recorded position along exact recorded route
                        while (moveIdx + 1 < timeline.Moves.Count && timeline.Moves[moveIdx + 1].TimeOffset <= elapsed)
                            moveIdx++;

                        Vector2 targetPos = timeline.Moves[moveIdx].Position;
                        if (moveIdx + 1 < timeline.Moves.Count)
                        {
                            var a = timeline.Moves[moveIdx];
                            var b = timeline.Moves[moveIdx + 1];
                            float span = Mathf.Max(0.001f, b.TimeOffset - a.TimeOffset);
                            float u = Mathf.Clamp01((elapsed - a.TimeOffset) / span);
                            targetPos = Vector2.Lerp(a.Position, b.Position, u);
                        }

                        targetPos+=phantom.SwapOffset;
                        if(!phantom.PlayingDash){
                        phantom.EndDashInput();
                        phantom.transform.position=targetPos;
                        if(phantom.Actor.rigidbody2D!=null)phantom.Actor.rigidbody2D.position=targetPos;
                        if(phantom.Actor.spriteRenderer!=null)
                            phantom.Pose(timeline.Moves[moveIdx].Pose,timeline.Moves[moveIdx].FlipX);
                    }

                    // Execute recorded dashes and safe attacks at exact recorded timestamps
                        while (actionIdx < timeline.Actions.Count && timeline.Actions[actionIdx].TimeOffset <= elapsed)
                        {
                            var act = timeline.Actions[actionIdx++];
                            ArcanaExecutionGuard.FourDDepth++;
                            ArcanaExecutionGuard.SuppressOverdriveDepth++;
                            try
                            {
                                // BaseDash announces entry before it resolves mouse-vs-stick aim.
                            // Recover the actual travel direction from the next recorded samples.
                            Vector2 heading=act.Aim;
                            if(act.IsDash)for(int j=moveIdx;j<timeline.Moves.Count;j++){
                                var point=timeline.Moves[j];
                                if(point.TimeOffset<=act.TimeOffset)continue;
                                if(point.TimeOffset-act.TimeOffset>.19f)break;
                                var delta=point.Position-act.Position;
                                if(delta.sqrMagnitude>.04f){heading=delta.normalized;break;}
                            }
                            phantom.ExecuteMirroredCast(act.SkillId, act.Position+phantom.SwapOffset, heading, act.AimDistance, act.Empowered,act.Ultimate);
                            }
                            finally
                            {
                                ArcanaExecutionGuard.SuppressOverdriveDepth--;
                                ArcanaExecutionGuard.FourDDepth--;
                            }
                        }
                    }
                    yield return null;
                }
            }
            finally
            {
                if (phantom != null)
                {
                    activePhantoms.Remove(phantom);
                    phantom.FinishRecording();
                }
            }
        }

        private void Unsubscribe()
        {
            if (subscribed && owner != null)
            {
                owner.skillExecEventHandlers -= OnSkillExecuted;
                owner.skillEnterEventHandlers -= OnSkillEntered;
            }
            subscribed = false;
        }

        internal void StopAllAndClean()
        {
            recording = false;
            currentTimeline = null;
            Unsubscribe();
            for (int i = 0; i < activeRoutines.Count; i++)
            {
                if (activeRoutines[i] != null)
                    StopCoroutine(activeRoutines[i]);
            }
            activeRoutines.Clear();
            for (int i = 0; i < activePhantoms.Count; i++)
            {
                if (activePhantoms[i] != null)
                    activePhantoms[i].Despawn();
            }
            activePhantoms.Clear();
        }
    }
}
