using System;
using System.Collections;
using System.Collections.Generic;
using BepInEx;
using HarmonyLib;
using LegendAPI;
using UnityEngine;

namespace ChaosFlame
{
    [BepInPlugin(PluginId, "Time Arcana Set", "2.0.0")]
    [BepInDependency("xyz.yekoc.wizardoflegend.LegendAPI", "2.2.1")]
    public sealed class ChaosFlamePlugin : BaseUnityPlugin
    {
        public const string PluginId = "wizardoflegend.chaosarcana";
        public const string SkillId = "PersonalChaosReversalFlame";
        public const string ArmorId = "PersonalChaosSuperArmor";
        public const string BloodId = "PersonalChaosBloodlust";
        // Several native relics and the combat statistics identify these tags inside the skill ID.
        public const string DashId = "PersonalChaosRiftDash";
        public const string BasicId = "PersonalChaosChronoCrushBasic";
        internal const string ReflectionId = SkillId + "Reflect";
        internal const string ArmorReflectionId = ArmorId + "Reflect";
        internal const string BloodDrainId = BloodId + "Drain";
        internal const string BloodLinkTickId = BloodId + "LinkTick";
        internal static BepInEx.Logging.ManualLogSource Log;

        internal static readonly string[] SkillIds =
        {
            SkillId, ArmorId, BloodId, DashId, BasicId,
            TimeIds.Anchor, TimeIds.Borrow, TimeIds.Sand, TimeIds.Replay, TimeIds.Dial,
            TimeIds.Foresight, TimeIds.D4C,
            TimeIds.RiftBlade, TimeIds.BorrowPos, TimeIds.MirrorDomain,
            TimeIds.Genesis, TimeIds.FoldGate, TimeIds.FourD
        };

        private static readonly string[] ChineseNames =
        {
            "混沌逆焰", "混沌霸体", "混沌嗜血", "混沌瞬隙", "混沌时碾",
            "归零步", "借来的三秒", "砂中刻痕", "昨日重演", "时间罗盘",
            "预知过去", "D4C：正义群殴",
            "裂空刃", "借位", "咫尺天涯",
            "创世纪", "折界", "四维空间"
        };

        private static readonly string[] EnglishNames =
        {
            "Chaos Reversal Flame",
            "Chaos Super Armor",
            "Chaos Bloodlust",
            "Chaos Rift Stride",
            "Chaos Chrono Crush",
            "Zero Step",
            "Three Borrowed Seconds",
            "Sand Inscription",
            "Yesterday Replayed",
            "Clockwork Compass",
            "Foresight of the Past",
            "D4C: Righteous Jump",
            "Rift Blade",
            "Borrow Position",
            "Worlds Apart",
            "Genesis",
            "Fold Gate",
            "Fourth Dimension"
        };

        private static readonly string[] ChineseDescriptions =
        {
            "燃烧生命抵御僵直。每秒消耗10生命，至少保留1点。受击充能，追踪弹命中回血。",
            "原地格挡，以追踪弹反击200%伤害。解除架势后短暂免伤并加速。",
            "以光束锁住敌人，削弱并吸取其生命。攻击相连的敌人必定暴击。",
            "穿越裂隙，冲向远处。现身时短暂易伤。",
            "射出分头追敌的混沌球。按住蓄力，蓄满后停住时间。",
            "冲刺留下残影。长按冲刺键返回残影，短暂无敌。",
            "定住飞弹，再令它们追击敌人。每捕获一枚，范围便会扩大。",
            "以时砂定住敌人与飞弹。停留越久，破阵伤害越高。半径最多成长80%，冷却9秒。",
            "从当前位置重放上一次施展的标准或特殊奥术。",
            "召出三根钟针扫击敌人。以奥术击败敌人可扩大钟面。",
            "冲刺时留下残影。攻击残影的敌人会被定住。",
            "消耗一层充能，召来四名平行世界的自己并肩作战。",
            "轻点斩出裂痕。按住蓄力，松手突袭阵中敌人，定住目标后归位。",
            "与目标交换位置。伤害敌人并定住普通敌人，落坑前也能借位脱险。",
            "展开交叠的镜域，召出模仿你攻击的幻影。",
            "交替召唤七星环绕的恒星和吞噬万物的黑洞。行星螺旋坠入黑洞，消散时射出飞弹。",
            "开辟两扇相通的门，增强穿过的飞弹。满能量时射出贯穿雷炮。",
            "让未来的残影重演你的攻击。满能量时重演更多次。"
        };

        private static readonly string[] EnglishDescriptions =
        {
            "Resist stagger at a cost of 10 HP per second, down to 1 HP. Taking damage charges your signature and fires orbs that heal you on hit.",
            "Block in place and return 200% of incoming damage as homing orbs. Gain brief protection and speed when the stance ends.",
            "Drain and weaken foes with a tethering beam. Strikes against linked foes always crit.",
            "Dash through a rift. You take extra damage just after emerging.",
            "Fire a volley of seeking orbs. Hold to charge a time stop.",
            "Dash to leave an echo. Hold dash to return to it with brief invulnerability.",
            "Suspend projectiles, then send them after foes. Each catch widens the field.",
            "Freeze foes and shots. Longer holds deal more damage. Radius grows by up to 80%. Cooldown 9s.",
            "Recast your last standard or signature spell from your current position.",
            "Summon three sweeping clock hands. Arcana kills expand the dial.",
            "Dash through time, leaving echoes that freeze their attackers.",
            "Spend a charge to summon four alternate selves to fight alongside you.",
            "Tap to slash. Hold and release to ambush foes in the field, freeze them and return.",
            "Trade places with a target, hurting foes and freezing lesser enemies. Swap to escape a fall.",
            "Create overlapping mirror fields where echoes copy your attacks.",
            "Alternate between a sun with seven orbiting worlds and a black hole that draws in planets and scatters projectiles.",
            "Open linked gates that empower passing shots. At full charge, fire a piercing plasma beam.",
            "Future echoes repeat your attacks. A full charge grants more echoes."
        };

        private const string SignatureChinese = "以光束吸取生命。满能量时吸取全屏敌人的生命，提升本局生命上限。";
        private const string SignatureEnglish = "Drain foes with a beam. At full charge, drain all foes on screen and gain max health for this run.";
        private const string ReplaySignatureChinese = "重放上一次标准或特殊奥术。满能量时依次重放最近两招。";
        private const string ReplaySignatureEnglish = "Recast your last standard or signature spell. At full charge, replay the last two in order.";

        private static readonly HashSet<string> SpaceSkillIds = new HashSet<string>
        {
            TimeIds.RiftBlade, TimeIds.BorrowPos, TimeIds.MirrorDomain,
            TimeIds.Genesis, TimeIds.FoldGate, TimeIds.FourD
        };

        private static readonly Dictionary<string, string> TimeArtIconKeys = new Dictionary<string, string>
        {
            { TimeIds.Anchor, "anchor" },
            { TimeIds.Borrow, "borrow" },
            { TimeIds.Sand, "sand" },
            { TimeIds.Replay, "replay" },
            { TimeIds.Dial, "dial" },
            { TimeIds.Foresight, "foresight" },
            { TimeIds.D4C, "d4c" },
            { TimeIds.RiftBlade, "rift_blade" },
            { TimeIds.BorrowPos, "borrow_pos" },
            { TimeIds.MirrorDomain, "mirror_domain" },
            { TimeIds.Genesis, "genesis_sun" },
            { TimeIds.FoldGate, "fold_gate_icon" },
            { TimeIds.FourD, "four_d" }
        };

        internal static bool IsSpaceSkill(string id) => !string.IsNullOrEmpty(id) && SpaceSkillIds.Contains(id);

        internal static bool IsSignatureUnlockedId(string id)
        {
            return id == BloodId || id == TimeIds.Genesis || id == TimeIds.Replay || id == TimeIds.D4C
                || id == TimeIds.FoldGate || id == TimeIds.FourD;
        }

        private void Start(){ArcanosBridge.Install();}
        private void Awake()
        {
            Log = Logger;
            gameObject.AddComponent<ElderRun>();
#if ELDER_TEST
            gameObject.AddComponent<ArcanaTestPanel>();
            gameObject.AddComponent<ClockElderVisit>();
#endif
            TimeSpaceConfig.EnableTimeStopDiagnostics = Config.Bind("Testing","TimeStopTimings",false,
                "Log the scan and release times of a global stop.").Value;
            TimeSpaceConfig.FreezeOtherPlayers = Config.Bind("Time stop", "FreezeOtherLocalPlayers", false,
                "Also freeze other local human players during a global time stop.").Value;
            #if ELDER_TEST
            const bool isolateDefault=true;
#else
            const bool isolateDefault=false;
#endif
            if(Config.Bind("Saves","UseIsolatedSave",isolateDefault,"Use the legacy profile-local mod save instead of your regular game save.").Value)
            {
                SaveIsolationGuardPatch.Install();
                ModProfileManager.Boot();
                if(!ModProfileManager.IsIsolated)return;
            }
            else Logger.LogInfo("Using the game's active save slot.");
            StartCoroutine(InitializeWhenReady());
        }

        private IEnumerator InitializeWhenReady()
        {
            while (!ChaosBundle.bundleLoaded) yield return null;
            var harmony = new Harmony(PluginId);
            try { harmony.PatchAll(typeof(ChaosFlamePlugin).Assembly); }
            catch (Exception ex) { Logger.LogError(ex); throw; }
            TimeBook.Register();
            TimeWardrobe.Register();
            BloodRobe.Register();
            BloodGrowth.Register();
            Register<ChaosFlameState>(SkillId, "Chaos Reversal Flame", new[] { 28f, 18f }, new[] { 8f, 12f }, 0);
            Register<ChaosArmorState>(ArmorId, "Chaos Super Armor", new[] { 7f, 5f }, new[] { 0.6f, 1f }, 0);
            Register<ChaosBloodState>(BloodId, "Chaos Bloodlust", new[] { 8f, 7f }, new[] { BloodLink.Duration, BloodLink.Duration }, 32);
            Register<RiftDashState>(DashId, "Chaos Rift Stride", new[] { 0f }, new[] { 0.075f }, 0);
            Register<ChronoCrushState>(BasicId, "Chaos Chrono Crush", ChronoCrushState.CreateStats());
            Register<ZeroStepState>(TimeIds.Anchor, "Zero Step", TimeSkillStats.Create(TimeIds.Anchor));
            Register<BorrowedSecondsState>(TimeIds.Borrow, "Three Borrowed Seconds", TimeSkillStats.Create(TimeIds.Borrow));
            Register<SandMarkState>(TimeIds.Sand, "Sand Inscription", TimeSkillStats.Create(TimeIds.Sand));
            Register<YesterdayState>(TimeIds.Replay, "Yesterday Replayed", TimeSkillStats.Create(TimeIds.Replay));
            Register<TimeDialState>(TimeIds.Dial, "Clockwork Compass", new SkillStats
            {
                ID = new[] { TimeIds.Dial },
                elementType = new[] { "Chaos" },
                targetNames = new[] { Globals.enemyHBStr },
                damage = new[] { 13, 19 },
                cooldown = new[] { 12f, 10f },
                duration = new[] { 5f, 6f }
            });

            // 8 new Time & Space arcana
            Register<ForesightDashState>(TimeIds.Foresight, "Foresight of the Past", ForesightDashState.CreateStats());
            Register<D4CState>(TimeIds.D4C, "D4C: Righteous Jump", D4CState.CreateStats());
            Register<RiftBladeState>(TimeIds.RiftBlade, "Rift Blade", RiftBladeState.CreateStats());
            Register<BorrowPositionState>(TimeIds.BorrowPos, "Borrow Position", BorrowPositionState.CreateStats());
            Register<MirrorDomainState>(TimeIds.MirrorDomain, "Worlds Apart", MirrorDomainState.CreateStats());
            Register<GenesisState>(TimeIds.Genesis, "Genesis", GenesisState.CreateStats());
            Register<FoldGateState>(TimeIds.FoldGate, "Fold Gate", FoldGateState.CreateStats());
            Register<FourDSpaceState>(TimeIds.FourD, "Fourth Dimension", FourDSpaceState.CreateStats());

            StartCoroutine(ArcanaPixels.WarmGenesis());
            TimeRelics.Register();
            TimeShop.Register();
            ChaosPlazaElders.Register();
            StartCoroutine(RegisterLocalization(harmony));
            ModProfileManager.EnsureAllModContentUnlocked(GameDataManager.gameData);
            Logger.LogInfo("Registered time and space arcana, relics and the Time Elder.");
        }

        private static void Register<T>(string skillId, string name,
            float[] cooldown, float[] duration, int damage) where T : Player.SkillState
        {
            Register<T>(skillId, name, new SkillStats
            {
                ID = new[] { skillId },
                elementType = new[] { "Chaos" },
                subElementType = new[] { "Chaos" },
                targetNames = new[] { Globals.enemyHBStr },
                damage = new[] { damage },
                duration = duration,
                cooldown = cooldown
            });
        }

        private static Sprite ResolveIcon(string skillId)
        {
            string artKey;
            if (TimeArtIconKeys.TryGetValue(skillId, out artKey))
                return TimeArt.Sprite(artKey);
            int idx = IndexOf(skillId);
            return idx >= 0 && idx < 5 ? FlameArt.MakeIcon(idx) : TimeArt.Sprite("anchor");
        }

        private static void Register<T>(string skillId, string name, SkillStats stats) where T : Player.SkillState
        {
            if (TimeBook.IsTimeSkill(skillId))
            {
                stats.elementType = new[] { TimeBook.ElementName };
                stats.subElementType = new[] { "Chaos" };
            }
            Skills.Register(new SkillInfo
            {
                ID = skillId,
                displayName = name,
                description = EnglishDescriptions[IndexOf(skillId)],
                stateType = typeof(T),
                tier = 3,
                icon = ResolveIcon(skillId),
                unlockCondition = () => true,
                skillStats = stats
            });
        }

        internal static int IndexOf(string id) => Array.IndexOf(SkillIds, id);

        private static IEnumerator RegisterLocalization(Harmony harmony)
        {
            // TextManager loads fonts during static initialization.
            while (!ChaosBundle.bundleLoaded)
                yield return null;
            harmony.Patch(AccessTools.Method(typeof(TextManager), nameof(TextManager.GetSkillName)),
                postfix: new HarmonyMethod(typeof(ChaosFlamePlugin), nameof(LocalizeName)));
            harmony.Patch(AccessTools.Method(typeof(TextManager), nameof(TextManager.GetSkillDescription)),
                postfix: new HarmonyMethod(typeof(ChaosFlamePlugin), nameof(LocalizeDescription)));
        }

        private static void LocalizeName(string givenID, ref string __result)
        {
            int index = IndexOf(givenID);
            if (index >= 0)
                __result = TextManager.currentLanguage == ChaosLang.Chinese ? ChineseNames[index] : EnglishNames[index];
        }

        private static void LocalizeDescription(string givenID, bool empowered, ref string __result)
        {
            int index = IndexOf(givenID);
            if (index < 0)
                return;
            bool zh = TextManager.currentLanguage == ChaosLang.Chinese;
            string body;
            if(givenID==ArmorId && empowered)
                body=zh?"格挡1秒，追踪弹反击450%伤害。解定后免伤0.3秒，移速提高50%。":"Block for 1s and return 450% damage as homing orbs. Gain 0.3s of protection and +50% movement speed on release.";
            else if (givenID == BloodId && empowered)
                body = zh ? SignatureChinese : SignatureEnglish;
            else if (givenID == TimeIds.Replay && empowered)
                body = zh ? ReplaySignatureChinese : ReplaySignatureEnglish;
            else
                body = zh ? ChineseDescriptions[index] : EnglishDescriptions[index];

            if (!IsSpaceSkill(givenID) && TimeBook.IsTimeSkill(givenID))
                __result = (zh ? "【时间】" : "[Time] ") + body;
            else if (IsSpaceSkill(givenID))
                __result = (zh ? "【空间】" : "[Space] ") + body;
            else
                __result = body;
        }
    }

    public abstract class ChaosStandardState : Player.SkillState
    {
        protected ChaosStandardState(string skillId, FSM fsm, Player player) : base(skillId, fsm, player)
        {
            isUnlocked = true;
            disableStartCooldown = true;
            SetAnimTimes(0.12f, 0.15f, 0.24f, 0.44f, 0.50f, 0.60f);
        }

        public override void OnEnter()
        {
            base.OnEnter();
            if ((TimeBook.IsTimeSkill(skillID) || skillID==ChaosFlamePlugin.SkillId) && !skillExecuted) ExecuteSkill();
        }

        public override string OnEnterAnimStr =>
            parent.GetSkill(Player.UseAquaCooling.staticID)?.OnEnterAnimStr ?? base.OnEnterAnimStr;

        public override void SetEmpowered(bool givenStatus, BoolVarStatMod givenMod)
        {
            base.SetEmpowered(givenStatus, givenMod);
            SetSkillLevel(IsEmpowered ? 2 : 1);
        }

        public override void ExecuteSkill()
        {
            base.ExecuteSkill();
            if(SpendCooldownOnExecute)StartCooldownTimer();
            Cast();
        }

        protected virtual bool SpendCooldownOnExecute => true;
        protected abstract void Cast();
    }

    public sealed class ChaosFlameState : ChaosStandardState
    {
        public ChaosFlameState(FSM fsm, Player player) : base(ChaosFlamePlugin.SkillId, fsm, player)
        {
            isBuffSkill = true;
            isMeleeSkill = true;
            isProjectileSkill = true;
        }

        protected override void Cast() => FlameWard.For(parent).BeginFlame(parent, IsEmpowered);
    }

    public sealed class ChaosArmorState : ChaosStandardState
    {
        public ChaosArmorState(FSM fsm, Player player) : base(ChaosFlamePlugin.ArmorId, fsm, player)
        {
            isBuffSkill = true;
            isMeleeSkill = true;
            isProjectileSkill = true;
        }

        public override void OnEnter()
        {
            base.OnEnter();
            if(!skillExecuted)ExecuteSkill();
        }

        protected override void Cast() => FlameWard.For(parent).BeginArmor(parent, IsEmpowered);
    }

    public sealed class ChaosBloodState : ChaosStandardState
    {
        public ChaosBloodState(FSM fsm, Player player) : base(ChaosFlamePlugin.BloodId, fsm, player)
        {
            isProjectileSkill = true;
            hasSignatureVariant = true;
            signatureUnlocked = true;
        }

        public override bool IsOverdriveReady() => isSignature && !BloodRitual.IsActive(parent);

        public override void OnEnter()
        {
            base.OnEnter();
            if (isUltimate && isSignature && !skillExecuted)
                ExecuteSkill();
        }

        protected override void Cast()
        {
            if (isUltimate && isSignature)
                BloodRitual.Begin(parent);
            else
                BloodLaser.Fire(parent, inputVector, skillData, currentLevel, IsEmpowered);
        }
    }

    [HarmonyPatch(typeof(Player), nameof(Player.OverdriveProgress), MethodType.Setter)]
    internal static class BloodlustChargePatch
    {
        private static void Prefix(Player __instance, ref float value)
        {
            float before = __instance.OverdriveProgress;
            if (value <= before) return;

            if (ChaosTimeStop.Active || ArcanaExecutionGuard.IsOverdriveSuppressed)
            {
                value = before;
                return;
            }
            if (TimeClone.Executing != null && TimeClone.Executing.NoOverdrive)
            {
                value = before;
                return;
            }
            var selfClone = TimeClone.For(__instance);
            if (selfClone != null && selfClone.NoOverdrive)
            {
                value = before;
                return;
            }

            var sig = __instance.GetSignatureSkill();
            if (sig is ChaosBloodState)
                value = before + (value - before) * 0.5f;
            else if (sig is D4CState)
                value = before + (value - before) * TimeSpaceConfig.D4COverdriveChargeMultiplier;
        }
    }

    internal sealed class FlameWard : MonoBehaviour
    {
        private struct ArmorWindow
        {
            internal float RootExpires;
            internal float Expires;
            internal int ReturnPercent;
        }

        private static readonly Dictionary<Health, FlameWard> ActiveWards = new Dictionary<Health, FlameWard>();
        private readonly List<ArmorWindow> armor = new List<ArmorWindow>();
        private readonly BoolVarStatMod ignoreHurt = new BoolVarStatMod(ChaosFlamePlugin.SkillId, true);
        private readonly NumVarStatMod speed = new NumVarStatMod(ChaosFlamePlugin.SkillId, 0.50f, 10, VarStatModType.LateMultiplicative);
        private readonly NumVarStatMod palette = new NumVarStatMod(ChaosFlamePlugin.SkillId, 23f, 2, VarStatModType.Override);
        private Player player;
        private Health health;
        private NevesAura aura;
        private ArmorMotion armorMotion;
        private float flameExpires;
        private float nextFlameDrain;
        private float nextBurst;
        private bool speedApplied;
        private bool paletteApplied;

        internal static bool HasActiveWards => ActiveWards.Count != 0;

        internal static bool HasArmor(Health target)
        {
            FlameWard ward;
            return ActiveWards.TryGetValue(target, out ward) && ward.ArmorReturnPercent(Time.time) > 0;
        }

        internal static FlameWard For(Player player)
        {
            FlameWard ward = player.GetComponent<FlameWard>();
            return ward != null ? ward : player.gameObject.AddComponent<FlameWard>();
        }

        internal void BeginFlame(Player owner, bool enhanced)
        {
            StartWard(owner);
            flameExpires = Time.time + (enhanced ? 12f : 8f);
            nextFlameDrain = Time.time + 1f;
            player.movement.moveSpeedStat.Modify(speed, enhanced);
            speedApplied = enhanced;
            WardLight.Cast(owner,0,.48f);
            Flash();
        }

        internal void BeginArmor(Player owner, bool enhanced)
        {
            StartWard(owner);
            armorMotion = ArmorMotion.For(owner);
            float rootExpires = Time.time + (enhanced ? 1f : 0.6f);
            armorMotion.Hold(owner, rootExpires, enhanced);
            WardLight.Cast(owner,1,enhanced?1.3f:.75f);
            armor.Add(new ArmorWindow
            {
                RootExpires = rootExpires,
                Expires = rootExpires + (enhanced ? 0.3f : 0.15f),
                ReturnPercent = enhanced ? 450 : 200
            });
            Flash();
        }

        private void StartWard(Player owner)
        {
            if (player != null)
                return;
            player = owner;
            health = owner.health;
            ActiveWards[health] = this;
            health.ToggleIgnoreHurt(ignoreHurt);
            player.SetPlayerOutfitColor(palette);
            paletteApplied = true;
            Transform sprite = player.spriteRenderer.transform;
            foreach (NevesAura existing in sprite.GetComponentsInChildren<NevesAura>())
            {
                if (existing.auraObjArray!=null && existing.auraObjArray.Length>5 && existing.auraObjArray[5]!=null && existing.auraObjArray[5].activeInHierarchy)
                    return;
            }
            aura = NevesAura.Create(player, sprite, ElementType.Chaos);
            aura.gameObject.name = "Chaos Reversal Flame";
            aura.SetStatus(true);
            SoundManager.PlayWithDistAndSPR("ImpactChaos", player.transform.position, 0.8f);
        }

        private void Flash()
        {
            if (Time.time < nextBurst)
                return;
            nextBurst = Time.time + 0.12f;
            ChaosBurst.Spawn(player.spriteRenderer.transform.position + Vector3.up * 0.60f, 8);
        }

        internal static void OnDamage(Health target, AttackInfo attack, Entity source)
        {
            FlameWard ward;
            if (attack.damage <= 0 || target.CurrentHealthValue <= 0
                || !ActiveWards.TryGetValue(target, out ward) || Time.time >= ward.flameExpires)
                return;
            ward.player.OverdriveProgress += attack.damage;
            ward.Counter(attack, source, 100, 25, 24, ChaosFlamePlugin.ReflectionId);
        }

        internal static bool OnBlockedDamage(Health target, AttackInfo attack, Entity source)
        {
            FlameWard ward;
            if (!ActiveWards.TryGetValue(target, out ward))
                return false;
            int percent = ward.ArmorReturnPercent(Time.time);
            if (percent == 0)
                return false;
            if (attack.damage > 0)
                ward.Counter(attack, source, percent, 10, 96, ChaosFlamePlugin.ArmorReflectionId);
            return true;
        }

        private int ArmorReturnPercent(float now)
        {
            int result = 0;
            foreach (ArmorWindow window in armor)
            {
                if (now < window.Expires)
                    result += window.ReturnPercent;
            }
            return result;
        }

        private void Counter(AttackInfo attack, Entity source, int percent, int orbDamage,
            int maxOrbs, string skillId)
        {
            Flash();
            if (attack.skillID == ChaosFlamePlugin.ReflectionId || attack.skillID == ChaosFlamePlugin.ArmorReflectionId)
                return;

            ProjectileContact contact = ProjectileContact.For(health, attack);
            Entity attacker = ChaosReturnOrb.ResolveEnemy(player, ProjectileContact.Source(source, attack, contact));
            Vector2 aim = attack.attackerPosition - (Vector2)player.hurtBoxTransform.position;
            if (contact != null)
            {
                Projectile projectile = contact.Projectile;
                aim = -projectile.moveVector;
                if (ChaosReturnOrb.CanIntercept(projectile, player))
                {
                    contact.Reflected = true;
                    SoundManager.PlayWithDistAndSPR("ImpactReflect", projectile.transform.position);
                }
            }
            long returnedDamage = ((long)attack.damage * percent + 99) / 100;
            ChaosReturnOrb.Fire(player, attacker, aim, returnedDamage, orbDamage, maxOrbs, skillId);
        }

        private void Update()
        {
            if (player == null)
                return;
            if (health == null || health.CurrentHealthValue <= 0)
            {
                Stop();
                return;
            }
            float now = Time.time;
            while (nextFlameDrain > 0 && nextFlameDrain <= flameExpires && now >= nextFlameDrain)
            {
                if(!ArcanaTestPanel.Invincible) health.CurrentHealthValue = Mathf.Max(1, health.CurrentHealthValue - 10);
                nextFlameDrain += 1f;
            }
            if (now >= flameExpires && speedApplied)
            {
                player.movement.moveSpeedStat.RemoveMod(speed);
                speedApplied = false;
            }
            bool rooted = false;
            for (int i = armor.Count - 1; i >= 0; i--)
            {
                if (now >= armor[i].Expires)
                    armor.RemoveAt(i);
                else if (now < armor[i].RootExpires)
                    rooted = true;
            }
            if (!rooted && armorMotion != null)
            {
                armorMotion.Release(grantSprint: true);
                armorMotion = null;
            }
            if (now >= flameExpires && armor.Count == 0)
                Stop();
        }

        private void OnDisable() => Stop();

        internal void Stop()
        {
            if (!ReferenceEquals(health, null))
            {
                ActiveWards.Remove(health);
                if (health != null)
                    health.ToggleIgnoreHurt(ignoreHurt, false);
            }
            if (speedApplied && player != null && player.movement != null)
                player.movement.moveSpeedStat.RemoveMod(speed);
            speedApplied = false;
            if (armorMotion != null)
            {
                armorMotion.Stop();
                armorMotion = null;
            }
            if (paletteApplied && player != null && player.spriteRenderer != null)
                player.SetPlayerOutfitColor(palette, false);
            paletteApplied = false;
            if (aura != null)
            {
                aura.SetStatus(false);
                aura.Reset();
            }
            aura = null;
            health = null;
            player = null;
            flameExpires = 0;
            nextFlameDrain = 0;
            nextBurst = 0;
            armor.Clear();
        }
    }

    [HarmonyPatch(typeof(Health), nameof(Health.AnnounceTakeDamageActual))]
    internal static class ActualDamagePatch
    {
        private static void Postfix(Health __instance, AttackInfo givenAtkInfo, Entity attackEntity)
        {
            if(__instance==null || givenAtkInfo==null)return;
            FlameWard.OnDamage(__instance, givenAtkInfo, attackEntity);
            var attacker = (attackEntity ?? givenAtkInfo.entity) as Player;
            if (attacker == null || givenAtkInfo.damage <= 0 || __instance.entityScript == attacker)
                return;
            if (givenAtkInfo.skillID == ChaosFlamePlugin.BloodDrainId || givenAtkInfo.skillID == ChaosFlamePlugin.BloodLinkTickId)
                return;
            if (givenAtkInfo.skillID == ChaosFlamePlugin.ReflectionId
                && ChaosReturnOrb.ResolveEnemy(attacker, __instance.entityScript) != null)
            {
                BloodLink.Heal(attacker, givenAtkInfo.damage);
            }
            BloodLink.OnHit(__instance, attacker, givenAtkInfo);
        }
    }

    [HarmonyPatch(typeof(Player), nameof(Player.ResetPlayer))]
    internal static class ResetWardPatch
    {
        private static void Prefix(Player __instance)
        {
            FlameWard ward = __instance.GetComponent<FlameWard>();
            if (ward != null)
                ward.Stop();
            __instance.GetComponent<ArmorMotion>()?.Stop();
            BloodLink.ClearOwner(__instance);
            BloodRitual.StopFor(__instance);

            // Cleanup all 8 new Time & Space arcana controllers safely on reset/run-end
            ForesightDecoy.ClearAllFor(__instance);
            __instance.GetComponent<ForesightSpeedBuff>()?.Clear();
            var d4c = __instance.GetComponent<D4CController>();
            if (d4c != null) UnityEngine.Object.Destroy(d4c);
            var mirrorRef = __instance.GetComponent<MirrorDomainHostRef>();
            if (mirrorRef != null && mirrorRef.Active != null)
            {
                UnityEngine.Object.Destroy(mirrorRef.Active.gameObject);
                mirrorRef.Active = null;
            }
            var genesis = __instance.GetComponent<GenesisTracker>();
            if (genesis != null) genesis.ResetProgress();
            PlayerCoreFreeze.ForceReleaseAll(__instance);
            var gateRef = __instance.GetComponent<FoldGateHostRef>();
            if (gateRef != null && gateRef.Active != null)
            {
                UnityEngine.Object.Destroy(gateRef.Active.gameObject);
                gateRef.Active = null;
            }
            __instance.GetComponent<FourDController>()?.StopAllAndClean();
            __instance.GetComponent<BorrowedTimeRefundTracker>()?.ClearAll();
        }
    }

    [HarmonyPatch(typeof(GameData), nameof(GameData.PullSkillData))]
    internal static class UnlockArcanaPatch
    {
        private static void Postfix()
        {
            foreach (Player player in GameController.activePlayers)
            {
                if (player == null)
                    continue;
                foreach (Player.SkillState skill in player.skillsDict.Values)
                {
                    if (ChaosFlamePlugin.IndexOf(skill.skillID) >= 0)
                        skill.isUnlocked = true;
                    if (ChaosFlamePlugin.IsSignatureUnlockedId(skill.skillID))
                        skill.signatureUnlocked = true;
                }
            }
        }
    }

    [HarmonyPatch(typeof(SpellBookUI), "LoadEleSkillDict")]
    internal static class SpellBookOrderPatch
    {
        private static void Postfix(Dictionary<ElementType, List<Player.SkillState>> ___eleSpellDict,
            Dictionary<ElementType, List<Player.SkillState>> ___eleOverdriveDict)
        {
            List<Player.SkillState> chaos = ___eleSpellDict[ElementType.Chaos];
            int write = 0;
            for (int i = 0; i < chaos.Count; i++)
            {
                if (ChaosFlamePlugin.IndexOf(chaos[i].skillID) >= 0)
                {
                    Player.SkillState skill = chaos[i];
                    chaos.RemoveAt(i);
                    chaos.Insert(write++, skill);
                }
            }
            List<Player.SkillState> signatures = ___eleOverdriveDict[ElementType.Chaos];
            int index = signatures.FindIndex(skill => skill.skillID == ChaosFlamePlugin.BloodId);
            if (index > 0)
            {
                Player.SkillState blood = signatures[index];
                signatures.RemoveAt(index);
                signatures.Insert(0, blood);
            }
        }
    }
}
