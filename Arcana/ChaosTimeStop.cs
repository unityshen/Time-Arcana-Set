using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace ChaosFlame
{
    // Keep Unity's clock running for the players, their input, and the camera.
    [DefaultExecutionOrder(-30000)]
    public sealed partial class ChaosTimeStop : MonoBehaviour
    {
        public const float Duration = 3f;
        private static ChaosTimeStop current;
        public static bool Active { get { return !ReferenceEquals(current, null) && current.running; } }
        internal static MonoBehaviour changingEnabled;
        private static readonly HashSet<Type> extraRoots = new HashSet<Type> {
            typeof(HazardTrigger), typeof(ProjectileHazard), typeof(FloorSpike), typeof(EarthFloorSpike),
            typeof(AirSlideTrap), typeof(IceTrap), typeof(FlameTrap), typeof(VortexTrap), typeof(VineTrap),
            typeof(BoulderDrop), typeof(FireBomb), typeof(IceBomb), typeof(ShockBomb), typeof(MagmaBomb),
            typeof(EarthSpikeBall), typeof(LaserBeam), typeof(Laser), typeof(Turret), typeof(ExplosiveBarrel),
            typeof(IonSpike), typeof(ChaosReturnOrb)
        };
        private static readonly HashSet<Type> summonTypes = new HashSet<Type> {
            typeof(BasicMinion), typeof(ChargeFamiliar), typeof(ProjectileFamiliar), typeof(ItemFamiliar),
            typeof(Seeker), typeof(Ward), typeof(Turret), typeof(DecoyDash), typeof(IceDecoy), typeof(Snowman),
            typeof(PhantomArcher), typeof(PhantomKnight), typeof(PhantomLancer), typeof(PhantomMage),
            typeof(PhantomOrb), typeof(PhantomRogue), typeof(PhantomSummoner), typeof(ChaosClone),
            typeof(Shark), typeof(AquaDragon)
        };
        private static readonly Dictionary<Type, bool> summonTypeCache = new Dictionary<Type, bool>();
        private const BindingFlags Declared = BindingFlags.DeclaredOnly | BindingFlags.Public | BindingFlags.NonPublic;
        private sealed class DeferredHit
        {
            internal Health Target;
            internal Entity Attacker;
            internal AttackInfo Raw;
            internal AttackInfo Calc;
            internal long TotalDamage;
            internal bool Resisted;
            internal int HitCount;
            internal bool AnyCrit;
            internal float BurnChance, FreezeChance, ShockChance, PoisonChance, ChaosChance;
            internal int BurnLevel, ShockLevel, PoisonLevel, ChaosLevel;
        }

        private readonly HashSet<MonoBehaviour> captured = new HashSet<MonoBehaviour>();
        private readonly HashSet<MonoBehaviour> pending = new HashSet<MonoBehaviour>();
        private readonly HashSet<Component> held = new HashSet<Component>();
        private readonly List<Action> restores = new List<Action>();
        private readonly Dictionary<int, ChaosTimeValues> clocks = new Dictionary<int, ChaosTimeValues>();
        private readonly Dictionary<Health, DeferredHit> deferred = new Dictionary<Health, DeferredHit>();
        private readonly List<DeferredHit> deferredOrder = new List<DeferredHit>();
        private static readonly Dictionary<Type, FieldInfo[]> timerFields = new Dictionary<Type, FieldInfo[]>();
        private static readonly Dictionary<Type, bool> knownRoots = new Dictionary<Type, bool>();
        private static readonly Dictionary<Type, bool> safeChild = new Dictionary<Type, bool>();
        private static readonly FieldInfo returnOrbReleasedAt = AccessTools.Field(typeof(ChaosReturnOrb), "releasedAt");
        private static int burstAtkId = -900000;
        private static int flushingDamage;
        internal static bool IsFlushingBurst { get { return flushingDamage > 0; } }
        private Player caster;
        private Scene scene;
        private bool running;
        private float expires, nextScan;

        internal static float Remaining => Active ? Mathf.Max(0f, current.expires - Time.time) : 0f;
        public static void Begin(Player caster) => Begin(caster, Duration);
        public static void Begin(Player caster, float baseSeconds) => BeginFor(caster, baseSeconds + TimeWardrobe.TimeStopBonus(caster));
        internal static void BeginFor(Player caster, float seconds)
        {
            if (caster == null || TimeClone.IsClone(caster) || !caster.gameObject.activeInHierarchy) return;
            float end = Time.time + seconds;
            if (Active)
            {
                return;
            }
            SuspendLocalForGlobal();
            var host = new GameObject("Chaos Time Stop");
            current = host.AddComponent<ChaosTimeStop>();
            current.caster = caster;
            current.scene = SceneManager.GetActiveScene();
            current.expires = end;
            current.running = true;
            if (TimeSpaceConfig.FreezeOtherPlayers && GameController.activePlayers != null)
                foreach (var peer in GameController.activePlayers)
                    if (peer != null && peer != caster && !peer.IsDead && !TimeClone.IsClone(peer))
                    {
                        PlayerCoreFreeze.Hold(peer, current.GetInstanceID());
                        current.frozenPeers.Add(peer);
                    }
            SceneManager.activeSceneChanged += current.SceneChanged;
            current.HoldTimers(null, typeof(Hazard));
            ChronoRoutine.PauseExisting();
            current.Scan(fullScan: true);
            host.AddComponent<ChronoStopEffect>().StartEffect(caster);
        }

        // A scripted pause shares the normal projectile, summon and timer snapshots.
        // Its duration is controlled by the cutscene, never by player relics or cooldowns.
        internal static ChaosTimeStop BeginInterlude(Player witness){
            if(Active || witness==null)return null;
            SuspendLocalForGlobal();
            var stop=new GameObject("Elder interlude").AddComponent<ChaosTimeStop>();
            current=stop;stop.caster=witness;stop.scene=SceneManager.GetActiveScene();
            stop.expires=Time.time+15f;stop.running=true;
            SceneManager.activeSceneChanged+=stop.SceneChanged;
            stop.HoldTimers(null,typeof(Hazard));
            ChronoRoutine.PauseExisting();stop.Scan(true);
            return stop;
        }
        internal void ReleaseInterlude(){if(current==this)Finish(false);}
        private readonly List<Player> frozenPeers = new List<Player>();
        private void SceneChanged(Scene oldScene, Scene newScene) { Finish(false); }
        private void OnDestroy() { Finish(false, false); }

        private void Finish(bool playRelease, bool removeHost = true)
        {
            if (!running) return;
            float releaseStart = Time.realtimeSinceStartup;
            int releasing = captured.Count;
            running = false;
            foreach (var peer in frozenPeers)
                if (peer != null) PlayerCoreFreeze.Release(peer, GetInstanceID());
            frozenPeers.Clear();
            SceneManager.activeSceneChanged -= SceneChanged;
            bool isGlobal = current == this;
            bool sameScene = SceneManager.GetActiveScene() == scene;
            List<DeferredHit> bursts = sameScene && deferredOrder.Count > 0 ? new List<DeferredHit>(deferredOrder) : null;
            deferred.Clear();
            deferredOrder.Clear();
            foreach (var pair in clocks)
            {
                ChaosTimeValues entry;
                if (ChaosStopwatch.entries != null && ChaosStopwatch.entries.TryGetValue(pair.Key, out entry) && ReferenceEquals(entry, pair.Value))
                    ChaosStopwatch.Resume(pair.Key);
            }
            for (int i = restores.Count - 1; i >= 0; --i) restores[i]();
            restores.Clear();
            captured.Clear();
            held.Clear();
            pending.Clear();
            clocks.Clear();
            if (isGlobal)
            {
                current = null;
                TimeClone.ReleaseGlobalHolds();
                ReapplyLocalAfterGlobal(sameScene);
            }
            if (bursts != null) FlushDeferred(bursts);
            var effect = GetComponent<ChronoStopEffect>();
            if (TimeSpaceConfig.EnableTimeStopDiagnostics)
                ChaosFlamePlugin.Log.LogInfo(string.Format("[TimeStopDiag] release objects={0} hits={1} cost={2:0.00}ms", releasing,
                    bursts == null ? 0 : bursts.Count, (Time.realtimeSinceStartup-releaseStart)*1000f));
            if (playRelease && effect != null) effect.FinishEffect();
            else if (removeHost) Destroy(gameObject);
        }

        private void Update()
        {
            if (!running) return;
            if (caster == null || !caster.gameObject.activeInHierarchy || caster.health == null
                || caster.health.CurrentHealthValue <= 0 || SceneManager.GetActiveScene() != scene)
            {
                Finish(false);
                return;
            }
            if (Time.time >= expires) { Finish(true); return; }
            HoldPending();
            if (Time.time >= nextScan) Scan(fullScan: false);
        }

        private void FixedUpdate() { if (running) HoldPending(); }

        private void Scan(bool fullScan)
        {
            // Pool and room scripts can activate existing instances without calling Start.
            // Full MonoBehaviour scan runs once on activation; periodic ticks scan targeted
            // combat collections to avoid per-0.2s scene-wide allocations.
            nextScan = Time.time + 0.20f;
            float t0 = TimeSpaceConfig.EnableTimeStopDiagnostics ? Time.realtimeSinceStartup : 0f;

            if (fullScan)
            {
                foreach (var behaviour in Object.FindObjectsOfType<MonoBehaviour>())
                    if (behaviour != null && IsRoot(behaviour.GetType())) Capture(behaviour);
            }
            else
            {
                if (GameController.enemies != null)
                {
                    for (int i = 0; i < GameController.enemies.Count; i++)
                    {
                        var go = GameController.enemies[i];
                        if (go == null) continue;
                        var ent = Entity.GetEntityFromObject(go);
                        if (ent != null) Capture(ent);
                    }
                }
                foreach (var shot in Object.FindObjectsOfType<Projectile>())
                    if (shot != null) Capture(shot);
                foreach (var haz in Object.FindObjectsOfType<Hazard>())
                    if (haz != null) Capture(haz);
                foreach (var wave in Object.FindObjectsOfType<Wave>())
                    if (wave != null) Capture(wave);
                foreach (var beam in Object.FindObjectsOfType<Beam>())
                    if (beam != null) Capture(beam);
            }

            if (TimeSpaceConfig.EnableTimeStopDiagnostics)
            {
                float ms = (Time.realtimeSinceStartup - t0) * 1000f;
                ChaosFlamePlugin.Log.LogInfo(string.Format("[TimeStopDiag] Scan(full={0}) captured={1} cost={2:0.00}ms",
                    fullScan, captured.Count, ms));
            }
        }

        internal static bool IsRoot(Type t)
        {
            bool result;
            if (knownRoots.TryGetValue(t, out result)) return result;
            result = typeof(Enemy).IsAssignableFrom(t) || typeof(Projectile).IsAssignableFrom(t)
                || typeof(Hazard).IsAssignableFrom(t) || typeof(Wave).IsAssignableFrom(t)
                || typeof(Beam).IsAssignableFrom(t) || extraRoots.Contains(t) || TimeFields.Types.Contains(t) || IsSummon(t);
            knownRoots.Add(t, result);
            return result;
        }

        internal static bool IsSummon(Type t)
        {
            bool result;
            if (summonTypeCache.TryGetValue(t, out result)) return result;
            for (var type = t; type != null && type != typeof(MonoBehaviour); type = type.BaseType)
            {
                if (summonTypes.Contains(type))
                {
                    result = true;
                    break;
                }
            }
            summonTypeCache[t] = result;
            return result;
        }

        // Generated AttackInfo for an allied minion frequently identifies the player as the
        // attacker. The projectile's real owner and the original summon skill take precedence.
        private static bool SummonSkill(Player player, string skillId)
        {
            Player.SkillState skill;
            return player != null && player.skillsDict != null && !string.IsNullOrEmpty(skillId)
                && player.skillsDict.TryGetValue(skillId, out skill) && skill.isSummonSkill;
        }

        private static bool PlayerCast(AttackInfo info, Entity physicalOwner = null)
        {
            if (physicalOwner != null && !(physicalOwner is Player)) return false;
            Player player = physicalOwner as Player;
            if (info != null && info.entity != null)
            {
                if (!(info.entity is Player)) return false;
                if (player == null) player = (Player)info.entity;
            }
            if (player == null && info != null) player = PlayerCategory(info.skillCategory);
            return player != null && !SummonSkill(player, info == null ? null : info.skillID);
        }

        private static Player PlayerCategory(string category)
        {
            if (string.IsNullOrEmpty(category) || !category.StartsWith("Player", StringComparison.Ordinal)) return null;
            if (Active && current.caster != null && current.caster.skillCategory == category) return current.caster;
            if (GameController.playerScripts == null) return null;
            foreach (var player in GameController.playerScripts)
                if (player != null && category == player.skillCategory) return player;
            return null;
        }

        private static bool WorldObject(MonoBehaviour root)
        {
            if (ArcanosBridge.Attached(root))return false;
            if (TimeFields.Types.Contains(root.GetType()) || root is Enemy || IsSummon(root.GetType()) || root is Projectile || root is ChaosReturnOrb
                || root is Hazard || root is HazardTrigger || root is FloorSpike || root is ExplosiveBarrel) return true;
            if (root is Beam && root.gameObject.name == "Chaos Bloodlust Laser") return false;
            var wave = root as Wave;
            if (wave != null)
            {
                var waveCaster = PlayerCategory(wave.waveSkillCategory);
                return !PlayerCast(wave.waveAtkInfo, waveCaster) || SummonSkill(waveCaster, wave.waveSkillID);
            }
            var attack = root.GetComponentInChildren<Attack>(true);
            if (attack != null && PlayerCast(attack.atkInfo, attack.entityScript)) return false;
            return root.GetComponentInParent<Player>() == null;
        }

        internal static bool WorldRoutine(MonoBehaviour owner)
        {
            if (owner == null) return false;
            if (IsRoot(owner.GetType())) return WorldObject(owner);
            var attack = owner as Attack;
            return attack != null && FrozenAttack(attack);
        }

        internal static bool FrozenAttack(Attack attack)
        {
            var shot = attack.GetComponentInParent<Projectile>();
            if (shot != null) return WorldObject(shot);
            if (attack.GetComponentInParent<ChaosReturnOrb>() != null) return true;
            var owner = attack.entityScript ?? attack.GetComponentInParent<Entity>();
            if (owner != null && (owner is Enemy || IsSummon(owner.GetType()))) return true;
            return FrozenDamage(attack.atkInfo, owner);
        }

        internal static bool FrozenDamage(AttackInfo info, Entity owner)
        {
            if (owner != null && (owner is Enemy || IsSummon(owner.GetType()))) return true;
            if (info == null) return false;
            if (info.entity != null && (info.entity is Enemy || IsSummon(info.entity.GetType()))) return true;
            if (info.skillID == ChaosFlamePlugin.ReflectionId || info.skillID == ChaosFlamePlugin.ArmorReflectionId) return true;
            if (info.gameObject != null)
            {
                var projectile = info.gameObject.GetComponentInParent<Projectile>();
                if (projectile != null && WorldObject(projectile)) return true;
            }
            var player = owner as Player ?? info.entity as Player ?? PlayerCategory(info.skillCategory);
            return SummonSkill(player, info.skillID) || (info.skillCategory != null &&
                info.skillCategory.StartsWith("Enemy", StringComparison.Ordinal));
        }

        internal static void Queue(MonoBehaviour b)
        {
            SandActors.Track(b);
            if (Active && b != null && IsRoot(b.GetType())) current.pending.Add(b);
        }

        internal static void Recapture(Projectile shot)
        {
            if (!Active || shot == null) return;
            if (shot.rigidbody2D != null) shot.rigidbody2D.position = shot.transform.position;
            current.captured.Remove(shot);
            current.pending.Add(shot);
        }

        private void HoldPending()
        {
            foreach (var obj in pending) if (obj != null && obj.gameObject.activeInHierarchy) Capture(obj);
            pending.Clear();
        }

        private void Capture(MonoBehaviour root, bool forceIndividual = false)
        {
            if (captured.Contains(root) || (!forceIndividual && !WorldObject(root) && !(this != current && SandActors.Eligible(root)))) return;
            captured.Add(root);
            ArcanosBridge.Hold(root,restores);
            var shot = root as Projectile;
            if (shot != null) shot.HandlePointTowardMoveVector();
            bool hittable = root is Entity || root.GetComponent<Health>() != null;
            var rootPlayer = root.GetComponentInParent<Player>();
            // Capture just this kinetic object, including its own hitboxes, particles and attachments.
            foreach (var behaviour in root.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (behaviour == null || behaviour is Player || behaviour is Health) continue;
                if (behaviour.GetComponentInParent<Player>() != rootPlayer) continue;
                HoldTimers(behaviour, behaviour.GetType());
                var entity = behaviour as Entity;
                var laser = behaviour as Laser;
                var fsm = entity != null ? entity.fsm : laser != null ? laser.fsm : null;
                if (fsm != null && fsm.currentState != null) HoldTimers(fsm.currentState, fsm.currentState.GetType());
                // Gate local boss ticks without cycling the boss component and its lifecycle callbacks.
                if (this != current && behaviour == root && (root is MiniBoss || root is Boss)) continue;
                if (behaviour.enabled && ShouldSuspend(behaviour) && held.Add(behaviour))
                {
                    var script = behaviour;
                    bool wasActive = script.gameObject.activeInHierarchy;
                    SetEnabled(script, false);
                    restores.Add(delegate {
                        if (script != null && !script.enabled)
                            SetEnabled(script, true, wasActive && script.gameObject.activeInHierarchy);
                    });
                }
            }
            foreach (var col in root.GetComponentsInChildren<Collider2D>(true))
            {
                if (col.GetComponentInParent<Player>() != rootPlayer) continue;
                // Keep enemy hurtboxes and solid body colliders available to the player.
                if (hittable && col.GetComponent<Attack>() == null) continue;
                if (!col.enabled || !held.Add(col)) continue;
                var collider = col;
                collider.enabled = false;
                restores.Add(delegate { if (collider != null) collider.enabled = true; });
            }
            foreach (var rb in root.GetComponentsInChildren<Rigidbody2D>(true))
            {
                if (rb.GetComponentInParent<Player>() != rootPlayer) continue;
                // Static room props are already stationary. Unity rejects motion writes on them.
                if (rb.bodyType==RigidbodyType2D.Static || !held.Add(rb)) continue;
                var body = rb;
                var constraints = body.constraints;
                var velocity = body.velocity;
                var angular = body.angularVelocity;
                var sleepMode = body.sleepMode;
                body.velocity = Vector2.zero;
                body.angularVelocity = 0f;
                body.constraints = RigidbodyConstraints2D.FreezeAll;
                if (hittable)
                {
                    body.sleepMode = RigidbodySleepMode2D.NeverSleep;
                    body.WakeUp();
                }
                restores.Add(delegate {
                    if (body == null || body.bodyType==RigidbodyType2D.Static) return;
                    body.sleepMode = sleepMode;
                    body.constraints = constraints;
                    body.velocity = velocity;
                    body.angularVelocity = angular;
                });
            }
            foreach (var anim in root.GetComponentsInChildren<Animator>(true))
            {
                if (anim.GetComponentInParent<Player>() != rootPlayer) continue;
                if (!held.Add(anim)) continue;
                var animator = anim;
                var speed = animator.speed;
                animator.speed = 0f;
                restores.Add(delegate { if (animator != null) animator.speed = speed; });
            }
            foreach (var ps in root.GetComponentsInChildren<ParticleSystem>(true))
            {
                if (ps.GetComponentInParent<Player>() != rootPlayer) continue;
                if (!ps.isPlaying || !held.Add(ps)) continue;
                var particles = ps;
                particles.Pause(false);
                restores.Add(delegate { if (particles != null && particles.isPaused) particles.Play(false); });
            }
            foreach (var src in root.GetComponentsInChildren<AudioSource>(true))
            {
                if (src.GetComponentInParent<Player>() != rootPlayer) continue;
                if (!src.isPlaying || !held.Add(src)) continue;
                var audio = src;
                audio.Pause();
                restores.Add(delegate { if (audio != null) audio.UnPause(); });
            }
            var returnOrb = root as ChaosReturnOrb;
            if (returnOrb != null && returnOrbReleasedAt != null)
            {
                float pausedAt = Time.time;
                restores.Add(delegate {
                    if (returnOrb != null)
                        returnOrbReleasedAt.SetValue(returnOrb, (float)returnOrbReleasedAt.GetValue(returnOrb) + Time.time - pausedAt);
                });
            }
        }

        [HarmonyPatch]
        internal static class Spawn
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                var roots = new HashSet<Type>(extraRoots) { typeof(Hazard), typeof(Wave), typeof(Beam) };
                foreach(var t in TimeFields.Types)roots.Add(t);
                foreach (var t in roots)
                {
                    var method = Callback(t, "Awake", false) ?? Callback(t, "Start", false);
                    if (method != null) yield return method;
                }
            }
            private static void Postfix(MonoBehaviour __instance) { SandActors.Track(__instance); Queue(__instance); }
        }

        private static MethodInfo Callback(Type type, string name, bool inherited = true)
        {
            for (var t = type; t != null && t != typeof(MonoBehaviour); t = inherited ? t.BaseType : null)
            {
                var method = t.GetMethod(name, Declared | BindingFlags.Instance, null, Type.EmptyTypes, null);
                if (method != null) return method;
            }
            return null;
        }

        private static bool ShouldSuspend(MonoBehaviour script)
        {
            var t = script.GetType();
            if (IsRoot(t)) return true;
            // Keep player-applied debuffs working on frozen enemies.
            if (t.Assembly != typeof(Entity).Assembly) return false;
            bool safe;
            if (!safeChild.TryGetValue(t, out safe))
            {
                safe = Callback(t, "OnDisable") == null && Callback(t, "OnEnable") == null;
                safeChild.Add(t, safe);
            }
            return safe;
        }

        private static void SetEnabled(MonoBehaviour script, bool enabled, bool suppressLifecycle = true)
        {
            changingEnabled = suppressLifecycle ? script : null;
            try { script.enabled = enabled; }
            finally { changingEnabled = null; }
        }

        private void HoldClock(int id)
        {
            ChaosTimeValues data;
            if (id <= 0 || !ChaosStopwatch.entries.TryGetValue(id, out data) || data.paused) return;
            clocks[id] = data;
            ChaosStopwatch.Pause(id);
        }

        private void HoldTimers(object owner, Type type)
        {
            bool isStatic = owner == null;
            for (var t = type; t != null && t != typeof(MonoBehaviour) && t != typeof(object); t = t.BaseType)
            {
                FieldInfo[] fields;
                if (!timerFields.TryGetValue(t, out fields))
                {
                    var matched = new List<FieldInfo>();
                    foreach (var f in t.GetFields(Declared | BindingFlags.Instance | BindingFlags.Static))
                    {
                        if ((f.FieldType == typeof(int) && f.Name.IndexOf("stopwatch", StringComparison.OrdinalIgnoreCase) >= 0)
                            || f.FieldType == typeof(ChaosQuickStopwatch) || f.FieldType == typeof(Cooldown)) matched.Add(f);
                    }
                    fields = matched.ToArray();
                    timerFields.Add(t, fields);
                }
                foreach (var f in fields)
                {
                    if (f.IsStatic != isStatic) continue;
                    var val = f.GetValue(owner);
                    if (val is int) HoldClock((int)val);
                    else if (val is ChaosQuickStopwatch) HoldClock(((ChaosQuickStopwatch)val).ID);
                    else if (val is Cooldown)
                    {
                        var cd = (Cooldown)val;
                        HoldClock(cd.remainingTimeStopwatchID);
                        HoldClock(cd.delayStopwatchID);
                    }
                }
            }
        }

        private static bool ShouldDefer(Health target, AttackInfo calcInfo)
        {
            if (target == null || calcInfo == null || calcInfo.damage <= 0 || target.CurrentHealthValue <= 0)
                return false;
            if (calcInfo.skillID == ChaosFlamePlugin.BloodDrainId || calcInfo.skillID == ChaosFlamePlugin.BloodLinkTickId)
                return false;
            var entity = target.entityScript;
            if (entity == null || entity is Player || entity is Destructible || IsSummon(entity.GetType()))
                return false;
            return GameController.allies == null || !GameController.allies.Contains(entity.gameObject);
        }

        internal static bool ApplyBurstDamage(AttackInfo attack)
        {
            if (flushingDamage <= 0 || attack == null) return false;
            attack.damage = flushingDamage;
            return true;
        }

        internal static bool DeferHit(Health target, AttackInfo rawInfo, AttackInfo calcInfo, Entity attacker)
        {
            if (!Active || IsFlushingBurst || !ShouldDefer(target, calcInfo)) return false;
            Entity source = attacker ?? calcInfo.entity;
            if (calcInfo.skillID == ChaosFlamePlugin.BloodId && source is Player)
                BloodLink.BindTarget(target, (Player)source, calcInfo.skillLevel == 2);

            DeferredHit entry;
            if (!current.deferred.TryGetValue(target, out entry))
            {
                entry = new DeferredHit { Target = target };
                current.deferred.Add(target, entry);
                current.deferredOrder.Add(entry);
            }
            entry.Attacker = source ?? entry.Attacker;
            entry.Raw = new AttackInfo(rawInfo ?? calcInfo);
            entry.Calc = new AttackInfo(calcInfo);
            entry.TotalDamage += calcInfo.damage;
            entry.Resisted |= ClockElderTrial.AffinityMultiplier(target,calcInfo.elementType)<1f;
            entry.HitCount++;
            if (calcInfo.isCritical) entry.AnyCrit = true;
            if (calcInfo.burnChance >= entry.BurnChance) { entry.BurnChance = calcInfo.burnChance; entry.BurnLevel = Mathf.Max(entry.BurnLevel, calcInfo.burnLevel); }
            if (calcInfo.freezeChance > entry.FreezeChance) entry.FreezeChance = calcInfo.freezeChance;
            if (calcInfo.shockChance >= entry.ShockChance) { entry.ShockChance = calcInfo.shockChance; entry.ShockLevel = Mathf.Max(entry.ShockLevel, calcInfo.shockLevel); }
            if (calcInfo.poisonChance >= entry.PoisonChance) { entry.PoisonChance = calcInfo.poisonChance; entry.PoisonLevel = Mathf.Max(entry.PoisonLevel, calcInfo.poisonLevel); }
            if (calcInfo.chaosChance >= entry.ChaosChance) { entry.ChaosChance = calcInfo.chaosChance; entry.ChaosLevel = Mathf.Max(entry.ChaosLevel, calcInfo.chaosLevel); }
            return true;
        }

        private static void FlushDeferred(List<DeferredHit> bursts)
        {
            Color burstColor = new Color32(208, 148, 255, 255);
            foreach (var entry in bursts)
            {
                var target = entry.Target;
                if (target == null || !target.gameObject.activeInHierarchy || target.CurrentHealthValue <= 0)
                    continue;
                int total = ClockElderTrial.BurstLimit(target,(int)Math.Min(int.MaxValue, entry.TotalDamage));
                if (total <= 0) continue;

                Transform anchorTrans = target.useHurtBoxTransform && target.entityScript != null && target.entityScript.hurtBoxTransform != null
                    ? target.entityScript.hurtBoxTransform : target.transform;
                Vector2 center = anchorTrans != null ? (Vector2)anchorTrans.position : entry.Calc.targetPosition;

                var burst = new AttackInfo(entry.Calc);
                burst.hitStunDurationModifier = entry.Raw.hitStunDurationModifier;
                burst.knockbackVector = entry.Raw.knockbackVector;
                burst.knockbackMultiplier = entry.Raw.knockbackMultiplier;
                burst.entity = entry.Attacker;
                burst.targetPosition = center;
                burst.damage = total;
                burst.isDamageOverride = true;
                burst.isCritical = entry.AnyCrit;
                burst.showDamageNumber = false;
                burst.showDamageEffect = true;
                burst.odSingleIncrease = false;
                burst.atkObjID = unchecked(--burstAtkId);
                burst.burnChance = entry.BurnChance;
                burst.burnLevel = entry.BurnLevel;
                burst.freezeChance = entry.FreezeChance;
                burst.shockChance = entry.ShockChance;
                burst.shockLevel = entry.ShockLevel;
                burst.poisonChance = entry.PoisonChance;
                burst.poisonLevel = entry.PoisonLevel;
                burst.chaosChance = entry.ChaosChance;
                burst.chaosLevel = entry.ChaosLevel;

                if (target.showDamageNumbers && OverheadNumberPool.damageNumberList != null)
                {
                    float scale = Mathf.Clamp(5f * total / Mathf.Max(1f, target.healthStat.ModifiedValue) * (entry.AnyCrit ? 1.5f : 1.15f), 1.15f, 1.5f);
                    OverheadNumberPool.DisplayOverheadNumber(total.ToString(), burst.attackerPosition,
                        entry.Resisted ? Health.reducedDmgColor : burstColor, OverheadNumber.defaultBorderColor,
                        center, anchorTrans, scale, entry.AnyCrit || entry.HitCount > 1,
                        entry.Resisted ? OverheadNumberIcon.DamageDown : OverheadNumberIcon.None);
                }
                ChaosBurst.Spawn(center, Mathf.Clamp(3 + entry.HitCount * 2, 5, 12));

                flushingDamage = total;
                try
                {
                    target.TakeDamage(burst, entry.Attacker, critPreCalculated: true);
                }
                finally
                {
                    flushingDamage = 0;
                }
            }
        }

        internal static bool CaptureSummon(MonoBehaviour summon)
        {
            if (!Active) return true;
            current.Capture(summon);
            return false;
        }

        internal static void HoldRoutine(IEnumerator routine)
        {
            if (Active) current.HoldTimers(routine, routine.GetType());
        }
    }

    [HarmonyPatch(typeof(GameController), "HandleTimeUpdate")]
    internal static class StoppedRunClock
    {
        private static void Prefix(out Vector2 __state)
        {
            __state = new Vector2(GameController.levelTime, GameController.totalTime);
        }
        private static void Postfix(Vector2 __state)
        {
            if (!ChaosTimeStop.Active) return;
            float scale = TimeSpaceConfig.TimeStopCounterSlowScale;
            GameController.levelTime = Mathf.Lerp(__state.x, GameController.levelTime, scale);
            GameController.totalTime = Mathf.Lerp(__state.y, GameController.totalTime, scale);
        }
    }

    [HarmonyPatch(typeof(ChaosReturnOrb), "Update")]
    internal static class TimeStopOrb
    {
        private static bool Prefix(ChaosReturnOrb __instance) { return ChaosTimeStop.CaptureSummon(__instance); }
    }

    [HarmonyPatch(typeof(Player.ProjectileAttackState), nameof(Player.ProjectileAttackState.FireProjectile))]
    internal static class TimeStopProjectileLaunch
    {
        private static void Postfix(Projectile projectile) { ChaosTimeStop.Recapture(projectile); }
    }

    // Allied summons use independent Update methods and can spawn while the
    // clock is already stopped. Capture on the very first update, before they can move.
    [HarmonyPatch]
    internal static class TimeStopSummonSpawn
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            var seen = new HashSet<MethodInfo>();
            foreach (var t in typeof(Entity).Assembly.GetTypes())
            {
                if (!ChaosTimeStop.IsSummon(t)) continue;
                foreach (var callback in new[] { "Update", "FixedUpdate" })
                {
                    var method = t.GetMethod(callback, BindingFlags.Instance | BindingFlags.DeclaredOnly |
                        BindingFlags.NonPublic | BindingFlags.Public, null, Type.EmptyTypes, null);
                    if (method != null && seen.Add(method)) yield return method;
                }
            }
        }

        private static bool Prefix(MonoBehaviour __instance) { return ChaosTimeStop.CaptureSummon(__instance); }
    }

    // Unity calls native OnDisable on a *component* toggle. In particular Projectile.OnDisable
    // clears its direction, and its OnEnable resets both lifetime clocks. Skip just our toggle.
    [HarmonyPatch]
    internal static class TimeStopLifecycle
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            var seen = new HashSet<MethodInfo>();
            foreach (var t in typeof(Entity).Assembly.GetTypes())
            {
                if (!ChaosTimeStop.IsRoot(t) && t != typeof(Entity)) continue;
                foreach (var name in new[] { "OnEnable", "OnDisable" })
                {
                    var m = t.GetMethod(name, BindingFlags.DeclaredOnly | BindingFlags.Instance |
                        BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null);
                    if (m != null && seen.Add(m)) yield return m;
                }
            }
        }
        private static bool Prefix(MonoBehaviour __instance) { return !ReferenceEquals(__instance, ChaosTimeStop.changingEnabled); }
        private static void Postfix(MonoBehaviour __instance, MethodBase __originalMethod)
        {
            if (ChaosTimeStop.changingEnabled == null && __originalMethod.Name == "OnEnable")
                ChaosTimeStop.Queue(__instance);
        }
    }

    [HarmonyPatch(typeof(Attack), nameof(Attack.ExecuteAttack))]
    internal static class TimeStopContact
    {
        [HarmonyPriority(Priority.First)]
        private static bool Prefix(Attack __instance)
        {
            return !ChaosTimeStop.Active || !ChaosTimeStop.FrozenAttack(__instance);
        }
    }

    [HarmonyPatch(typeof(Hazard), "HandleGlobalTime")]
    internal static class TimeStopHazardClock { private static bool Prefix() { return !ChaosTimeStop.Active; } }

    [HarmonyPatch(typeof(Health), "TakeDamage")]
    internal static class TimeStopHostileHit
    {
        [HarmonyPriority(Priority.First)]
        private static bool Prefix(Health __instance, AttackInfo givenAttackInfo, Entity attackEntity)
        {
            return !ChaosTimeStop.Active || !ChaosTimeStop.FrozenDamage(givenAttackInfo, attackEntity);
        }
    }

    // Prevent early TakeDamage hooks (such as DoubleAttackChance) from firing a second time when flushing deferred hits.
    [HarmonyPatch]
    internal static class TimeStopBurstDedupe
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(Health), nameof(Health.AnnounceTakeDamageEnter));
            yield return AccessTools.Method(typeof(Health), nameof(Health.AnnouncePreShieldEvent));
            yield return AccessTools.Method(typeof(Health), nameof(Health.AnnounceTakeDamageEvent));
        }
        private static bool Prefix() { return !ChaosTimeStop.IsFlushingBurst; }
    }
}
