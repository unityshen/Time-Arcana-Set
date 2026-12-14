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
    internal struct TimeCloneOptions
    {
        internal bool HideBar;
        internal bool SkipRelics;
        internal bool Untargetable;
        internal bool NoOverdrive;
        internal float DamageScale;
        internal bool ElderMirror;
        internal int Flank;
        internal bool IsD4C;
        internal bool IsMirror;
        internal bool IsFourD;
        internal Color? CustomTint;
    }

    // Native player arcana require a Player as their caster. These actors have their own
    // FSM, cooldowns, input, stats and inventory, without consuming either human player slot.
    [DefaultExecutionOrder(-500)]
    internal sealed class TimeClone : MonoBehaviour
    {
        internal Player Actor { get; private set; }
        internal Health Health { get { return Actor.health; } }
        internal bool Hostile { get; private set; }
        internal bool IsReplay { get; private set; }
        internal bool SkipRelics { get; private set; }
        internal bool Untargetable { get; private set; }
        internal bool NoOverdrive { get; private set; }
        internal float DamageScale { get; private set; }
        private bool elderMirror,enraged;
        private KeeperRhythm rhythm;
        private int chain;
        private float pause;
        private bool Recovering(){
            bool idle=Actor.fsm.currentStateName=="Idle" || Actor.fsm.currentStateName=="Run";
            if(chain>=(enraged?5:4) && idle && pause<=0){
                pause=enraged?.48f:.60f;chain=0;
                rhythm.Protect(Actor,false);
                Walk=Vector2.zero;Actor.movement.EndMovement();
                if(Actor.fsm.currentStateName=="Run")Actor.fsm.ChangeState("Idle");
            }
            if(pause<=0)return false;
            Walk=Vector2.zero;
            if(rhythm.Advance(Actor,Time.deltaTime,.96f))pause=.03f;
            else pause-=Time.deltaTime;
            if(pause<=0)rhythm.Protect(Actor,true);
            return true;
        }
        internal bool ElderMirror=>elderMirror;
        private SpriteRenderer crest;
        private Color crestTint;
        private float lastCast=-10;
        private int flank;
        internal void Enrage(){
            if(enraged || Actor==null || !elderMirror)return;
            enraged=true;
            Actor.movement.moveSpeedStat.AddMod(new NumVarStatMod("Elder.Frenzy",.5f,10,VarStatModType.LateMultiplicative));
            nextAction=Time.time+.18f;
        }
        internal bool IsD4C { get; private set; }
        internal bool IsMirror { get; private set; }
        internal bool IsFourD { get; private set; }
        internal bool IsExternallyControlled { get { return IsMirror || IsFourD; } }
        internal Player Source { get; private set; }
        internal Vector2 SwapOffset { get; set; }
        internal Vector2 Aim { get; private set; }
        internal Vector2 Walk { get; private set; }
        internal float AimDistance { get; private set; }
        internal bool CastingButton(string button) { return button == "Skill" + heldSlot && Time.time < releaseButton; }
        internal bool ReleasedButton(string button) { return button == "Skill" + heldSlot && Time.time >= releaseButton; }
        private static int serial;
        private static readonly Dictionary<Player, TimeClone> actors = new Dictionary<Player, TimeClone>();
        private static readonly Dictionary<string, TimeClone> categories = new Dictionary<string, TimeClone>();
        private static readonly Dictionary<int, TimeClone> ids = new Dictionary<int, TimeClone>();
        private static readonly MethodInfo duplicate = typeof(object).GetMethod("MemberwiseClone", BindingFlags.NonPublic | BindingFlags.Instance);
        internal static TimeClone GivingItems;
        internal static TimeClone Executing;
        private Action<TimeClone> defeated;
        private Scene room;
        private bool ready, closing, replayCast;
        private int nextSlot, heldSlot = -1;
        private float releaseButton, nextAction, started, replayExpires;
        private string replayId;
        private bool replayUltimate;
        private Color? customTint;
        private HealthBar bar;
        private Entity victim;
        internal GoldWallet Gold, Debt;
        internal PlatWallet Gems;
        internal Player[] Party;
        private bool heldByStop;
        private float previousAnimSpeed;
        private RigidbodyConstraints2D previousConstraints;
        private Vector2 previousVelocity;

        internal static TimeClone For(Entity ent)
        {
            var player = ent as Player;
            TimeClone clone;
            return !ReferenceEquals(player, null) && actors.TryGetValue(player, out clone) ? clone : null;
        }
        internal static bool IsClone(Entity ent) { return !ReferenceEquals(For(ent), null); }
        internal static bool TryCategory(string category, out TimeClone clone)
        {
            clone = null;
            return category != null && categories.TryGetValue(category, out clone);
        }
        internal static bool TryId(int id, out TimeClone clone) { return ids.TryGetValue(id, out clone); }

        internal static TimeClone Spawn(Player source, Vector2 position, bool hostile, int maxHealth, Action<TimeClone> onDefeated = null)
        {
            return Create(source, position, hostile, maxHealth, onDefeated, null, Vector2.zero, false, default(TimeCloneOptions));
        }

        internal static TimeClone SpawnConfigured(Player source, Vector2 position, bool hostile, int maxHealth, TimeCloneOptions options, Action<TimeClone> onDefeated = null)
        {
            return Create(source, position, hostile, maxHealth, onDefeated, null, Vector2.zero, false, options);
        }

        internal static TimeClone Replay(Player source, Vector2 position, Vector2 aim, string skillId, bool ultimate)
        {
            if (source == null || source.GetSkill(skillId) == null) return null;
            var original = For(source);
            return Create(source, position, original != null && original.Hostile, Mathf.CeilToInt(source.health.healthStat.ModifiedValue), null, skillId, aim, ultimate, default(TimeCloneOptions));
        }

        private static TimeClone Create(Player source, Vector2 position, bool hostile, int hp,
            Action<TimeClone> onDefeated, string replay, Vector2 aim, bool ultimate, TimeCloneOptions options)
        {
            var original = For(source);
            if (source == null || (original != null && (replay == null || original.IsReplay))) return null;
            var obj = Object.Instantiate(Player.PlayerPrefab, position, Quaternion.identity);
            var c = obj.AddComponent<TimeClone>();
            c.Actor = obj.GetComponent<Player>();
            c.Source = source;
            c.Hostile = hostile;
            c.replayId = replay;
            c.IsReplay = replay != null;
            c.replayUltimate = ultimate;
            c.SkipRelics = options.SkipRelics;
            c.Untargetable = options.Untargetable || c.IsReplay;
            c.NoOverdrive = options.NoOverdrive;
            c.DamageScale = options.DamageScale > 0f ? options.DamageScale : 1f;
            if(source.outfitID==TimeWardrobe.EchoRobe && (options.IsD4C||options.IsFourD||options.IsMirror))
                c.DamageScale*=source.outfitEnhanced?1.35f:1.20f;
            c.IsD4C = options.IsD4C;c.elderMirror=options.ElderMirror;c.flank=options.Flank;
            c.IsMirror = options.IsMirror;
            c.IsFourD = options.IsFourD;
            c.customTint = options.CustomTint;
            c.defeated = onDefeated;
            c.Aim = aim == Vector2.zero ? Entity.GetFacingDirectionVector(source.facingDirection) : aim.normalized;
            c.AimDistance = 6f;
            c.room = SceneManager.GetActiveScene();
            var a = c.Actor;
            int id = GameController.maxPlayerCount;
            while (ids.ContainsKey(id)) ++id;
            if (DoctorPlacebo.placeboStatus.Length <= id) Array.Resize(ref DoctorPlacebo.placeboStatus, id + 1);
            DoctorPlacebo.placeboStatus[id] = false;
            a.playerID = id;
            a.skillCategory = (hostile ? "EnemyTimeEcho" : "PlayerTimeEcho") + (++serial) + "X";
            obj.name = a.skillCategory;
            actors.Add(a, c); ids.Add(id, c); categories.Add(a.skillCategory, c);
            try
            {
                c.Initialize(Mathf.Max(1, hp),options.HideBar);
                c.ready = true;
                c.started = Time.time;
                c.nextAction = Time.time + (c.IsReplay || c.IsExternallyControlled ? 0f : c.elderMirror?(position.x<0?.24f:.48f):UnityEngine.Random.Range(0.22f, 0.54f));
                c.nextSlot = c.IsReplay ? 0 : (serial % 2 == 0 ? 0 : 2);
                SceneManager.activeSceneChanged += c.OnRoomChanged;
                return c;
            }
            catch
            {
                c.Despawn();
                throw;
            }
        }

        private void Initialize(int hp,bool hideBar)
        {
            var a = Actor;
            var original = For(Source);
            Gold = new GoldWallet(original != null ? original.Gold.balance : Player.goldWallet.balance);
            Debt = new GoldWallet(original != null ? original.Debt.balance : Player.goldDebtWallet.balance);
            Gems = new PlatWallet(original != null ? original.Gems.balance : Player.platWallet.balance);
            Party = new[] { a };
            // A mirror can receive a cast during its creation frame, before Movement.Start.
            if(a.movement.rigidbody2D==null)a.movement.rigidbody2D=a.GetComponent<Rigidbody2D>();
            a.inputDevice = new ChaosInputDevice(null, a);
            a.playerData = new PlayerData
            {
                name = Source.playerData.name,
                skills = (string[])Source.playerData.skills.Clone(),
                signatureSkillIndex = Source.playerData.signatureSkillIndex,
                outfitName = Source.outfitID
            };
            a.stats = new PlayerEndStats();
            a.spawnGhostOnDeath = false;
            a.lineOfSightLayerMask = ChaosCollisions.layerAllWall;
            a.cameraLockTransform = transform.Find("CameraLockPosition");
            a.hurtBoxObj = transform.Find("AllyHurtBox").gameObject;
            a.attackOriginTrans = transform.Find("PlayerAttackOrigin");
            a.targetLine = transform.Find("TargetLine").GetComponent<TargetLine>();
            a.leftHandTransform = transform.Find("LeftHand");
            a.rightHandTransform = transform.Find("RightHand");
            a.dashTrails = transform.Find("DashTrails").gameObject;
            a.hud = Object.Instantiate(Player.PlayerHUDPrefab, a.playerObjTrans).GetComponent<PlayerHUD>();
            a.hud.parentPlayer = a.gameObject;
            a.fall.playerHUD = a.hud;
            a.deathMenu = a.hud.transform.Find("PlayerDeathMenu").gameObject;
            a.deathMenu.SetActive(false);
            a.throwScript.spriteTrans = a.spriteRenderer.transform;
            a.throwScript.floorContact = a.floorContact;
            a.overheadPrompt = Globals.ChaosInst<OverheadPrompt>(OverheadPrompt.Prefab, a.playerObjTrans);
            a.overheadPrompt.Initialize(transform, a.inputDevice.inputScheme, 2.75f);
            a.newItemNoticeUI = Globals.ChaosInst<NewItemNoticeUI>(NewItemNoticeUI.Prefab, a.playerObjTrans);
            a.newItemNoticeUI.parentTrans = transform;
            a.outfitID = Source.outfitID;
            a.equippedOutfit = Source.equippedOutfit;
            a.spriteRenderer.sharedMaterial = Source.spriteRenderer.sharedMaterial;
            a.spriteMaterial = a.spriteRenderer.material;
            a.anim.runtimeAnimatorController = Source.anim.runtimeAnimatorController;
            a.anim.enabled = true; a.anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            a.spriteRenderer.gameObject.SetActive(true);
            a.spriteRenderer.gameObject.layer = Source.spriteRenderer.gameObject.layer;
            a.spriteRenderer.sortingLayerID = Source.spriteRenderer.sortingLayerID;
            a.spriteRenderer.sortingOrder = Source.spriteRenderer.sortingOrder + 1;
            a.spriteRenderer.sprite = Source.spriteRenderer.sprite;
            a.spriteRenderer.color = Color.white;
            a.outfitColorIndex = elderMirror ? 0 : 23;
            a.spriteMaterial.SetFloat("_PaletteIndex", a.outfitColorIndex);
            a.capeColor = elderMirror?new Color(.96f,.19f,.14f):new Color(0.64f, 0.31f, 0.93f);
            a.overdriveEffects = Globals.ChaosInst<OverdriveEffects>(OverdriveEffects.Prefab, a.playerObjTrans);
            a.overdriveEffects.Initialize(a.capeColor, transform, a.spriteMaterial);
            var dust = Globals.ChaosInst<DustEmitter>(DustEmitter.Prefab, a.playerObjTrans);
            dust.Initialize(transform);
            AccessTools.Field(typeof(Player), "dustEmitter").SetValue(a, dust);
            var trail = Globals.ChaosInst<SpriteTrail>(SpriteTrail.Prefab, a.playerObjTrans);
            trail.InitRenderers(a.spriteRenderer); trail.Toggle(false);
            AccessTools.Field(typeof(Player), "spriteTrail").SetValue(a, trail);
            a.health.showDamageNumbers = !Untargetable;
            a.health.ignorePlayerEndStats = true;
            a.health.healthStat.SetInitialBaseValue(hp);
            a.health.CurrentHealthValue = hp;
            a.lastCheckpoint = transform.position;
            // Allocate skill stats on first use so replaying a single spell does not copy
            // the many hundreds of unrelated entries installed by expansion packs.
            StatManager.data["Skills"][a.skillCategory] = new Dictionary<string, StatData>();
            a.fsm = new FSM { defaultStateName = "Idle" };
            a.fsm.AddState(new Player.IdleState("Idle", a.fsm, a));
            a.fsm.AddState(new Player.RunState("Run", a.fsm, a));
            a.fsm.AddState(new Player.PlayerHurtState("Hurt", a.fsm, a));
            a.fsm.AddState(new Player.PlayerFrozenState("Frozen", a.fsm, a));
            a.fsm.AddState(new Player.SlideState(a.fsm, a));
            a.fsm.AddState(new Player.ParryState(a.fsm, a));
            a.fsm.AddState(new Player.PausedState("Paused", a.fsm, a));
            a.fsm.AddState(new Player.PlayerTeleToLocState("TeleToLoc", a.fsm, a));
            a.fsm.AddState(new EndState("Fall", a.fsm, a));
            a.fsm.AddState(new EndState("Dead", a.fsm, a));
            a.assignedSkills = new Player.SkillState[6];

            if (IsD4C || elderMirror)
            {
                PopulateD4CSkills(a);
                if(elderMirror){
                    foreach(var id in new[]{TimeIds.Dial,"UseChaosBall","UseChaosLunge",ChaosFlamePlugin.BasicId}){
                        int slot=System.Array.IndexOf(a.assignedSkills,null);
                        if(slot<0 || a.skillsDict.ContainsKey(id))continue;
                        var spell=Learn(Source.GetSkill(id));
                        if(spell==null)continue;
                        spell.isSignature=false;spell.skillSlot=slot;a.assignedSkills[slot]=spell;
                    }
                }
            }
            else if (!IsExternallyControlled)
            {
                string[] kit = { ChaosFlamePlugin.BasicId, TimeIds.Anchor, TimeIds.Sand, TimeIds.Dial, TimeIds.Borrow };
                for (int i = 0; i < kit.Length; i++)
                {
                    var learned = Source.GetSkill(kit[i]); if (learned == null) continue;
                    var skill = Learn(learned); skill.isSignature = false; skill.skillSlot = i;
                    a.assignedSkills[i] = skill;
                }
            }

            if (IsReplay && a.GetSkill(replayId) != null)
            {
                var skill = a.GetSkill(replayId); a.assignedSkills[5] = skill; skill.skillSlot = 5;
            }
            a.skillIDs = new List<string>(a.skillsDict.Keys).ToArray();
            a.skillStates = new List<Player.SkillState>(a.skillsDict.Values).ToArray();
            a.fsm.ChangeState("Idle");
            a.health.parentFSM = a.fsm;
            a.health.entityScript = a;
            a.health.deathEventHandlers += OnDeath;
            a.hurtBoxObj.name = Hostile ? Globals.enemyHBStr : Globals.allyHBStr;
            a.hurtBoxObj.tag = Hostile ? "Untagged" : "Ally";
            a.hurtBoxObj.layer = LayerMask.NameToLayer(Hostile ? "Enemy" : "Player");
            a.floorContact.name = Hostile ? Globals.enemyFCStr : "TimeCloneFloorContact";
            a.floorContact.layer = LayerMask.NameToLayer(Hostile ? "EnemyFloorContact" : "AllyFloorContact");
            a.floorContact.tag = "Untagged";
            a.gameObject.tag = "Untagged";
            a.floorContact.SetActive(true);

            if (Untargetable)
            {
                a.hurtBoxObj.SetActive(false);
                if (IsReplay || IsExternallyControlled || IsD4C)
                    a.floorContact.SetActive(false);
                a.spriteRenderer.color = customTint.HasValue ? customTint.Value : new Color(0.8f, 0.7f, 1f, 0.48f);
            }
            else
            {
                (Hostile ? GameController.enemies : GameController.allies).Add(a.gameObject);
                if(!elderMirror && !hideBar){
                bar = Globals.ChaosInst<HealthBar>(HealthBar.Prefab, a.playerObjTrans);
                bar.parentHealth = a.health;
                bar.parentTrans = a.transform;
                bar.SetBarDimensions(0.425f, 0.575f, 0.68f, 0.705f);
                bar.SetBarColor(Hostile ? new Color(0.85f, 0.22f, 0.55f) : new Color(0.3f, 0.78f, 0.73f));
                }
                if(elderMirror){
                    crest=ElderContrast.Mark(transform);
                    crestTint=customTint.HasValue && customTint.Value.b>.8f?new Color(1,.58f,1):new Color(1,.96f,.76f);
                }
                if (customTint.HasValue)
                    a.spriteRenderer.color = customTint.Value;
            }

            if (!SkipRelics)
                CopyRelics();
            CopyModifiers(Source, a);
            CopyModifiers(Source.movement, a.movement);
            CopyModifiers(Source.health, a.health);
            a.OverdriveProgress = NoOverdrive ? 0f : Source.OverdriveProgress;
            a.health.healthStat.SetInitialBaseValue(hp);
            a.health.CurrentHealthValue = (int)a.health.healthStat.ModifiedValue;
            if(elderMirror){a.movement.moveSpeedStat.AddMod(new NumVarStatMod("Elder.Haste",.2f,10,VarStatModType.LateMultiplicative));rhythm=new KeeperRhythm();rhythm.Protect(a,true);}
            a.spriteRenderer.enabled = true;
            a.shadowSprite.enabled = true;
            a.playerLight.enabled = !Untargetable;
            a.playerMarker.gameObject.SetActive(false);
            if (!Untargetable)
            {
                var rim = new GameObject("混沌分身足印").AddComponent<SpriteRenderer>();
                rim.transform.SetParent(transform, false); rim.sprite = TimeArt.Sprite("face");
                rim.transform.localScale = new Vector3(1.35f, .64f, 1f);
                rim.sortingLayerName = "FloorDoodad2"; rim.sortingOrder = 30;
                rim.color = Hostile ? new Color(1f, .28f, .48f) : new Color(.45f, .83f, 1f);
                ChaosBurst.Spawn(transform.position, 9);
            }
        }

        private void PopulateD4CSkills(Player a)
        {
            int slot = 0;
            if (Source.assignedSkills != null)
            {
                for (int i = 0; i < Source.assignedSkills.Length && slot < a.assignedSkills.Length; i++)
                {
                    var srcSkill = Source.assignedSkills[i];
                    if (srcSkill == null || RejectField(srcSkill.skillID)) continue;
                    if (srcSkill.isSummonSkill || srcSkill.isBuffSkill) continue;
                    if (ArcanaExecutionGuard.IsNonRecursiveForbiddenSkill(srcSkill.skillID)) continue;
                    var learned = Learn(srcSkill.isDash && !elderMirror ? Source.GetSkill(ChaosFlamePlugin.DashId) : srcSkill);
                    if (learned == null) continue;
                    learned.isSignature = false;
                    learned.skillSlot = slot;
                    a.assignedSkills[slot++] = learned;
                }
            }
            if (slot == 0)
            {
                var fallback = Source.GetSkill(ChaosFlamePlugin.BasicId);
                if (fallback != null)
                {
                    var learned = Learn(fallback);
                    if (learned != null)
                    {
                        learned.isSignature = false;
                        learned.skillSlot = 0;
                        a.assignedSkills[0] = learned;
                    }
                }
            }
        }

        private bool RejectField(string id) => (IsD4C || elderMirror) && (id==TimeIds.Sand || id==TimeIds.Borrow);
        internal static bool NoFields(Player player){
            var copy=For(player);
            return copy!=null && (copy.IsD4C || copy.elderMirror);
        }

        internal Player.SkillState Learn(Player.SkillState learned)
        {
            if (learned == null || RejectField(learned.skillID)) return null;
            Player.SkillState skill;
            if (Actor.skillsDict.TryGetValue(learned.skillID, out skill)) return skill;
            var type = learned.GetType();
            var constructor = type.GetConstructor(new[] { typeof(FSM), typeof(Player) });
            skill = (Player.SkillState)(constructor != null
                ? constructor.Invoke(new object[] { Actor.fsm, Actor })
                : Activator.CreateInstance(type, learned.skillID, Actor.fsm, Actor));
            // Phantoms have no HUD. A native charged melee otherwise tries to start a missing CastBar.
            if(skill is Player.NegMeleeState melee)melee.useCastBar=false;
            Actor.fsm.AddState(skill);
            skill.isSignature = learned.isSignature;
            skill.signatureUnlocked = learned.signatureUnlocked;
            skill.isUnlocked = true;
            skill.SetEmpowered(learned.IsEmpowered, EmpowerStatMods.DefaultEmpowerMod);
            skill.SetSkillLevel(Mathf.Max(1, learned.currentLevel));
            return skill;
        }

        internal bool ExecuteMirroredCast(string skillId, Vector2 worldPos, Vector2 aimDir, float aimDistance, bool empowered,bool ultimate=false)
        {
            if (!ready || closing || Actor == null || Source == null || string.IsNullOrEmpty(skillId))
                return false;
            if(ArcanaExecutionGuard.IsNonRecursiveForbiddenSkill(skillId))return false;
            var srcSkill=Source.GetSkill(skillId);
            if(srcSkill==null)return false;
            bool dash=IsFourD && srcSkill.isDash;
            if(!dash && (srcSkill.isDash || srcSkill.isSummonSkill || srcSkill.isBuffSkill))return false;

            var skill = Learn(srcSkill);
            if (skill == null) return false;

            transform.position = worldPos;
            if (Actor.rigidbody2D != null)
                Actor.rigidbody2D.position = worldPos;

            Aim = aimDir.sqrMagnitude > 0.0001f ? aimDir.normalized : Vector2.right;
            AimDistance = Mathf.Max(0.5f, aimDistance);
            Walk = dash ? Aim : Vector2.zero;
            if(dash){
                Actor.assignedSkills[1]=skill;
                skill.skillSlot=1;

            }

            skill.isSignature = ultimate || (SignatureCards.Only(skillId) && srcSkill.isSignature);
            skill.isUltimate = ultimate;
            skill.disableStartCooldown = true;
            if(!dash)skill.skillSlot = 5;
            skill.SetEmpowered(empowered, EmpowerStatMods.DefaultEmpowerMod);

            bool entered=Cast(skill, ultimate);
            if(dash && !entered)Walk=Vector2.zero;
            return entered;
        }

        private static void CopyModifiers(object source, object destination)
        {
            foreach (var field in source.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                // Health capacity is supplied by the encounter. Each actor keeps its own
                // damage, speed and healing modifiers, including current outfit bonuses.
                if (field.Name == "healthStat" || field.Name == "shieldStat") continue;
                if (typeof(NumVarStat).IsAssignableFrom(field.FieldType))
                    CopyMissing(field.GetValue(source) as NumVarStat, field.GetValue(destination) as NumVarStat);
                else if (typeof(BoolVarStat).IsAssignableFrom(field.FieldType))
                    CopyMissing(field.GetValue(source) as BoolVarStat, field.GetValue(destination) as BoolVarStat);
            }
        }

        private static void CopyMissing<T>(VarStat<T> source, VarStat<T> destination)
        {
            if (source == null || destination == null || source.modifiers == null) return;
            foreach (var mod in source.modifiers)
                if (destination.GetModIndex(mod.ID) < 0)
                    destination.AddMod((VarStatMod<T>)duplicate.Invoke(mod, null));
        }

        internal StatData CopySkillStats(string skillId)
        {
            var cache = StatManager.data["Skills"][Actor.skillCategory];
            StatData copy;
            if (cache.TryGetValue(skillId, out copy)) return copy;
            var original = StatManager.GetSkillData(Source.skillCategory, skillId);
            if (original == null) return null;
            copy = (StatData)duplicate.Invoke(original, null);
            copy.category = Actor.skillCategory;
            copy.statDict = new Dictionary<string, object>();
            foreach (var field in original.statDict)
            {
                var list = field.Value as IList;
                copy.statDict[field.Key] = list == null ? field.Value : Activator.CreateInstance(list.GetType(), new object[] { list });
            }
            copy.numVarStatDict = new Dictionary<string, SyncedNumVarStat>();
            foreach (var field in original.numVarStatDict)
            {
                var stat = new SyncedNumVarStat(field.Value.BaseValue);
                CopyMissing(field.Value, stat);
                copy.numVarStatDict.Add(field.Key, stat);
            }
            copy.boolVarStatDict = new Dictionary<string, BoolVarStat>();
            foreach (var field in original.boolVarStatDict)
            {
                var stat = new BoolVarStat(field.Value.BaseValue);
                CopyMissing(field.Value, stat);
                copy.boolVarStatDict.Add(field.Key, stat);
            }
            if (Hostile && (For(Source) == null || !For(Source).Hostile))
            {
                var targets = (List<string>)copy.statDict[StatData.targetStr];
                for (int i = 0; i < targets.Count; i++)
                {
                    if (targets[i] == Globals.enemyHBStr) targets[i] = Globals.allyHBStr;
                    else if (targets[i] == Globals.enemyFCStr) targets[i] = Globals.allyFCStr;
                }
            }
            cache.Add(skillId, copy);
            return copy;
        }

        private void CopyRelics()
        {
            var inv = Actor.inventory;
            // Add the already-combined loadout without playing inventory acquisition events
            // or marking a shared item as seen in the real player's collection.
            foreach (var item in Source.inventory.itemDict.Values)
            {
                if(item==null || string.IsNullOrEmpty(item.ID) || inv.itemDict.ContainsKey(item.ID))continue;
                try {
                    var copy = (Item)Activator.CreateInstance(item.GetType());
                    copy.ID = item.ID;
                    if(copy is ChronoBeads stack && item is ChronoBeads original)stack.Pieces=original.Pieces;
                    copy.parentEntity = Actor; copy.parentPlayer = Actor;
                    copy.SetParentSkillCategory();
                    inv.itemDict.Add(copy.ID, copy);
                }catch(Exception ex){
                    // A third-party item with no default constructor must not discard the rest of the loadout.
                    ChaosFlamePlugin.Log.LogWarning("Echo relic skipped "+item.ID+": "+ex.GetBaseException().Message);
                }
            }
            AccessTools.Field(typeof(Inventory), "count").SetValue(inv, inv.itemDict.Count);
            var before = GivingItems; GivingItems = this;
            try
            {
                foreach (var copy in new List<Item>(inv.itemDict.Values))
                {
                    try { copy.Activate(); }
                    catch (Exception e) { ChaosFlamePlugin.Log.LogWarning("Echo relic " + copy.ID + ": " + e.GetBaseException().Message); }
                }
            }
            finally { GivingItems = before; }
        }

        private void Update()
        {
            if (!ready || closing) return;
            if(tailRemaining>0){
                if(!ChaosTimeStop.Active)tailRemaining-=Time.deltaTime;
                if(tailRemaining<=0 || Source==null || LoadingScreen.loading)Despawn();
                return;
            }
            if (!Untargetable && Health.CurrentHealthValue <= 0) { OnDeath(Actor); return; }
            if (Source == null || !Source.gameObject.activeInHierarchy || Source.health.CurrentHealthValue <= 0 || LoadingScreen.loading)
            { Despawn(); return; }
            if (Time.deltaTime <= 0) return;
            if (PlayerCoreFreeze.IsFrozen(Actor) || HoldTimeStop() || ChaosTimeStop.HeldActor(Actor)) return;
            if (IsExternallyControlled) return;
            if (IsReplay)
            {
                if (!replayCast)
                {
                    replayCast = true;
                    Cast(Actor.GetSkill(replayId), replayUltimate);
                    replayExpires = Time.time + 16f;
                }
                else if (Time.time > started + 0.5f && Actor.fsm.currentStateName == "Idle")
                {
                    Actor.spriteRenderer.enabled = false;
                    Walk = Vector2.zero;
                }
                if (Time.time > replayExpires) Despawn();
                return;
            }
            if(elderMirror && Recovering())return;
            if(elderMirror && Actor.anim!=null)Actor.anim.speed=enraged?1.8f:1.2f;
            victim = Closest();
            Vector2 offset;
            if (victim == null)
            {
                offset = Formation()-(Vector2)transform.position;
                if(flank!=0 && offset.sqrMagnitude<.16f){Walk=Vector2.zero;return;}
                float followSq = flank!=0?.16f:IsD4C ? (TimeSpaceConfig.D4CFollowStartDist * TimeSpaceConfig.D4CFollowStartDist) : 7f;
                Walk = !Hostile && offset.sqrMagnitude > followSq ? offset.normalized : Vector2.zero;
                if(IsD4C && Walk!=Vector2.zero && !Globals.CheckLine(transform.position,Source.transform.position,ChaosCollisions.layerUpperWall)) Recall();
                return;
            }
            offset = ChaosReturnOrb.Center(victim) - (Vector2)Actor.attackOriginTrans.position;
            AimDistance = offset.magnitude; Aim = offset.normalized;
            Walk = AimDistance > (elderMirror?2.15f:3.0f) ? Aim : Vector2.zero;
            if(flank!=0){
                Vector2 displacement=Formation()-(Vector2)transform.position;
                Walk=displacement.sqrMagnitude>.16f?displacement.normalized:Vector2.zero;
                if(displacement.sqrMagnitude>49)Recall();
            }
            if (Time.time < nextAction || (Actor.fsm.currentStateName != "Idle" && Actor.fsm.currentStateName != "Run")) return;
            for (int i = 0; i < Actor.assignedSkills.Length; i++)
            {
                var skill = Actor.assignedSkills[(nextSlot + i) % Actor.assignedSkills.Length];
                if (skill == null || (flank!=0 && skill.isDash) || (skill.isDash && AimDistance < 3f) || (!skill.isDash && AimDistance > 13f) || !skill.IsReady()) continue;
                bool useUlt = !NoOverdrive && skill.isSignature && Actor.OverdriveProgress >= 99f;
                if (!Cast(skill, useUlt)) continue;
                nextSlot = (skill.skillSlot + 1) % Actor.assignedSkills.Length;
                nextAction = Time.time + (elderMirror?(enraged?.0667f:.10f):UnityEngine.Random.Range(0.42f, 0.7f));
                break;
            }
        }

        internal bool IsTimeCaster()
        {
            var running = (ChaosTimeStop)AccessTools.Field(typeof(ChaosTimeStop), "current").GetValue(null);
            return running != null && (Player)AccessTools.Field(typeof(ChaosTimeStop), "caster").GetValue(running) == Actor;
        }

        internal static void ReleaseGlobalHolds(){
            // Restore the actual baseline before any paused local hold captures it again.
            foreach(var clone in actors.Values){
                if(clone==null || !clone.heldByStop || clone.Actor==null || clone.Actor.anim==null ||
                    clone.Actor.rigidbody2D==null)continue;
                clone.HoldTimeStop();
            }
        }
        internal bool HoldTimeStop()
        {
            bool stop = ChaosTimeStop.Active && !IsReplay && !IsTimeCaster();
            if (stop && !heldByStop)
            {
                heldByStop = true;
                previousAnimSpeed = Actor.anim.speed;
                previousConstraints = Actor.rigidbody2D.constraints;
                previousVelocity = Actor.rigidbody2D.velocity;
                Actor.anim.speed = 0f;
                Actor.rigidbody2D.velocity = Vector2.zero;
                Actor.rigidbody2D.constraints = RigidbodyConstraints2D.FreezeAll;
            }
            else if (!stop && heldByStop)
            {
                heldByStop = false;
                Actor.anim.speed = previousAnimSpeed;
                Actor.rigidbody2D.constraints = previousConstraints;
                Actor.rigidbody2D.velocity = previousVelocity;
            }
            return stop;
        }

        private Entity Closest()
        {
            var group = Hostile ? GameController.allies : GameController.enemies;
            Entity best = null;
            float shortest = float.MaxValue;
            var camera=IsD4C ? Camera.main : null;
            foreach (var obj in group)
            {
                var entity = obj == null ? null : Entity.GetEntityFromObject(obj);
                if (entity == null || entity == Actor || entity.health == null || entity.health.CurrentHealthValue <= 0
                    || entity.hurtBoxCollider == null || !entity.hurtBoxCollider.isActiveAndEnabled) continue;
                if(IsD4C){
                    if(camera!=null){var v=camera.WorldToViewportPoint(obj.transform.position);if(v.z<=0 || v.x<0 || v.y<0 || v.x>1 || v.y>1)continue;}
                    if(!Globals.CheckLine(Source.transform.position,obj.transform.position,ChaosCollisions.layerUpperWall))continue;
                }
                float d = (obj.transform.position - transform.position).sqrMagnitude;
                if (d < shortest) { best = entity; shortest = d; }
            }
            return best;
        }

        private bool Cast(Player.SkillState skill, bool ultimate)
        {
            if (skill == null || RejectField(skill.skillID)) return false;
            heldSlot = skill.skillSlot;
            releaseButton = Time.time + (skill is ChronoCrushState ? 0.08f : 0.18f);
            skill.isUltimate = ultimate;
            if (ultimate) Actor.OverdriveProgress = 0;
            Actor.FaceTarget((Vector2)transform.position + Aim);
            var previous = Executing;
            Executing = this;
            if (NoOverdrive) ArcanaExecutionGuard.SuppressOverdriveDepth++;
            try { bool cast=skill.Transition();if(cast && elderMirror){lastCast=Time.time;chain++;}return cast; }
            finally
            {
                if (NoOverdrive) ArcanaExecutionGuard.SuppressOverdriveDepth--;
                Executing = previous;
            }
        }

        private Vector2 Formation(){
            Vector2 at=Source.transform.position;
            if(flank==0)return at;
            Vector2 aim=at+new Vector2(1.25f*flank,.48f);
            if(ChaosPlazaElders.IsWalkableFloor(aim) && Globals.CheckLine(at,aim,ChaosCollisions.layerUpperWall))return aim;
            aim=at+new Vector2(0,1.16f*flank);
            return ChaosPlazaElders.IsWalkableFloor(aim) && Globals.CheckLine(at,aim,ChaosCollisions.layerUpperWall)?aim:at+Vector2.right*.2f*flank;
        }
        internal void Recall()
        {
            if(Source==null||Actor==null)return;
            Vector2 pos=Formation();
            Actor.rigidbody2D.position=pos;transform.position=pos;Actor.rigidbody2D.velocity=Vector2.zero;
            Actor.fsm.ChangeState("Idle");Walk=Vector2.zero;
        }

        private Vector2 lastPosePosition;
        private Sprite recordedPose;
        private bool recordedFlip;
        internal bool PlayingDash=>IsFourD && Actor!=null && Actor.fsm!=null &&
            Actor.assignedSkills!=null && Actor.assignedSkills.Length>1 && Actor.assignedSkills[1]!=null &&
            Actor.fsm.currentStateName==Actor.assignedSkills[1].skillID;
        internal void EndDashInput(){if(IsFourD)Walk=Vector2.zero;}
        internal void Pose(Sprite sprite,bool flip){recordedPose=sprite;recordedFlip=flip;}
        private void LateUpdate()
        {
            if(!ready || tailRemaining>0 || Actor==null || Actor.spriteRenderer==null || ChaosTimeStop.Active)return;
            if(crest!=null){
                float cast=Mathf.Clamp01((Time.time-lastCast)/.29f);
                var bounds=Actor.spriteRenderer.bounds;
                var root=transform.position;
                float top=Mathf.Clamp(bounds.max.y-root.y,1.45f,2.25f);
                crest.transform.position=root+Vector3.up*(top+.28f+.10f*(1-cast));
                crest.color=crestTint*new Color(1,.76f+.24f*cast,1,Actor.spriteRenderer.enabled?1:0);
            }
            if(IsExternallyControlled && recordedPose!=null && !PlayingDash){
                Actor.spriteRenderer.sprite=recordedPose;Actor.spriteRenderer.flipX=recordedFlip;
            } else if(!IsExternallyControlled && Actor.fsm!=null) {
                Vector2 pos=transform.position;
                if((pos-lastPosePosition).sqrMagnitude>.00001f && Actor.fsm.currentStateName=="Idle" && Walk.sqrMagnitude>.01f)
                    Actor.fsm.ChangeState("Run");
                lastPosePosition=pos;
            }
        }

        private void OnDeath(Entity ignored)
        {
            if (closing) return;
            var callback = defeated;
            Despawn();
            if (callback != null) callback(this);
        }

        private void OnRoomChanged(Scene previous, Scene next) { if (!room.Equals(next)) Despawn(); }

        // Traps, arrows and bombs resolve their stats from the caster after a delay.
        // Hide an expired recording now, but keep its private stat table alive for the tail.
        private float tailRemaining;
        internal void FinishRecording(){
            if(!IsFourD || Actor==null || closing || Source==null || LoadingScreen.loading || !room.Equals(SceneManager.GetActiveScene())){
                Despawn();return;
            }
            if(tailRemaining>0)return;
            tailRemaining=4.5f;
            if(Actor.fsm!=null && Actor.fsm.currentStateName!="Idle")Actor.fsm.ChangeState("Idle");
            Actor.enabled=false;Walk=Vector2.zero;
            if(Actor.rigidbody2D!=null){Actor.rigidbody2D.velocity=Vector2.zero;Actor.rigidbody2D.constraints=RigidbodyConstraints2D.FreezeAll;}
            foreach(var r in GetComponentsInChildren<Renderer>(true))r.enabled=false;
            foreach(var col in GetComponentsInChildren<Collider2D>(true))col.enabled=false;
        }

        internal void Despawn()
        {
            if (closing) return;
            closing = true;
            defeated = null;
            if (Actor != null)
            {
                GameController.enemies.Remove(gameObject); GameController.allies.Remove(gameObject);
                if (Actor.hurtBoxObj != null) Actor.hurtBoxObj.SetActive(false);
                if (Actor.floorContact != null) Actor.floorContact.SetActive(false);
                Actor.enabled = false;
            }
            Destroy(gameObject);
        }

        internal void Cleanup()
        {
            if (ReferenceEquals(Actor, null) || !actors.ContainsKey(Actor)) return;
            SceneManager.activeSceneChanged -= OnRoomChanged;
            GameController.enemies.Remove(gameObject); GameController.allies.Remove(gameObject);
            var prior = GivingItems; GivingItems = this;
            try
            {
                if (Actor.inventory != null)
                    foreach (var item in new List<Item>(Actor.inventory.itemDict.Values))
                        try { item.Deactivate(); } catch (Exception e) { ChaosFlamePlugin.Log.LogWarning("Echo relic cleanup " + item.ID + ": " + e.Message); }
                if (Actor.playerSummonsList != null)
                    foreach (var obj in Actor.playerSummonsList)
                        if (obj != null && obj != gameObject) Destroy(obj);
                if (Actor.playerObjTrans != null) Destroy(Actor.playerObjTrans.gameObject);
                LevelGenerator.levelGeneratedEventHandlers -= Actor.OnLevelGenerated;
                if (Actor.health != null) Actor.health.evadeEventHandlers -= Actor.OnEvade;
            }
            finally
            {
                GivingItems = prior;
                if (StatManager.data.ContainsKey("Skills")) StatManager.data["Skills"].Remove(Actor.skillCategory);
                categories.Remove(Actor.skillCategory); ids.Remove(Actor.playerID); actors.Remove(Actor);
            }
        }

        private sealed class EndState : State<Player>
        {
            internal EndState(string name, FSM fsm, Player player) : base(name, fsm, player) { }
            public override void OnEnter() { var clone = For(parent); if (clone != null) { if(clone.IsD4C && parent.fsm.currentStateName=="Fall")clone.Recall(); else clone.OnDeath(parent); } }
        }
    }
}
