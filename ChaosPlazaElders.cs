using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace ChaosFlame
{
    public enum ChaosPactKind
    {
        Horde3xHalfHp,
        Atlas2xScale
    }

    public sealed class ChaosHordeRunMod : RunMod
    {
        public const string Id = "ChaosHorde3xHalfHpMod";
        public ChaosHordeRunMod() { modID = Id; }
    }

    public sealed class ChaosAtlasRunMod : RunMod
    {
        public const string Id = "ChaosAtlas2xScaleMod";
        public ChaosAtlasRunMod() { modID = Id; }
    }

    internal sealed class ChaosPactProcessed : MonoBehaviour { }

    public sealed class ChaosPactElderNpc : Npc
    {
        public const int GemCost = 10;
        internal ChaosPactKind Kind;

        private string ModId => Kind == ChaosPactKind.Horde3xHalfHp ? ChaosHordeRunMod.Id : ChaosAtlasRunMod.Id;
        private bool IsPurchased => GameController.runModifier != null && GameController.runModifier.HasMod(ModId);

        public override void Start()
        {
            useObjectNameAsDialogID = false;
            appendSceneNameToDialogID = false;
            ChaosPlazaElders.EnsureDialogsRegistered(TextManager.currentLanguage);
            base.Start();
        }

        public override bool HandleConditionalInteraction()
        {
            ChaosPlazaElders.EnsureDialogsRegistered(TextManager.currentLanguage);
            if (IsPurchased && CurrentDialogIndex < 4)
            {
                CurrentDialogIndex = 4;
                return false;
            }
            switch (CurrentDialogIndex)
            {
                case 3:
                    if (GameController.runModifier != null && Player.platWallet != null && Player.platWallet.balance >= GemCost)
                    {
                        Player.platWallet.Withdraw(GemCost);
                        CurrentDialogIndex = 4;
                        if (Kind == ChaosPactKind.Horde3xHalfHp)
                        {
                            GameController.runModifier.AddMod(new ChaosHordeRunMod());
                            AnnounceBanner(
                                TextManager.currentLanguage == ChaosLang.Chinese ? "群孽契约 · 本局房间敌人×3 生命减半" : "Horde Pact · 3x Room Enemies, 50% HP",
                                new Color(0.95f, 0.42f, 0.72f));
                        }
                        else
                        {
                            GameController.runModifier.AddMod(new ChaosAtlasRunMod());
                            AnnounceBanner(
                                TextManager.currentLanguage == ChaosLang.Chinese ? "迷界契约 · 本局地图房间与结构×2" : "Labyrinth Pact · 2x Map & Structure Scale",
                                new Color(0.45f, 0.76f, 1f));
                        }
                        SoundManager.PlayAudio("MenuBuy");
                    }
                    else
                    {
                        SoundManager.PlayAudio("MenuError");
                    }
                    break;
                case 4:
                    playerLeavingDialog = true;
                    return true;
            }
            return false;
        }

        private static void AnnounceBanner(string text, Color accent)
        {
            if (GameController.stageTitleUI != null)
                GameController.stageTitleUI.Announce(text, 2.2f, 32, Color.white, accent);
        }
    }

    internal static class ChaosPlazaElders
    {
        internal const string HordeSpeakerId = "ChaosHordeElder";
        internal const string AtlasSpeakerId = "ChaosAtlasElder";
        internal const string HordeDialogId = "ChaosHordeElder-Hub";
        internal const string AtlasDialogId = "ChaosAtlasElder-Hub";

        private static readonly NumVarStatMod HalfHealthMod =
            new NumVarStatMod(ChaosHordeRunMod.Id, -0.5f, 25, VarStatModType.LateMultiplicative);

        private static readonly FieldInfo RunModsField = AccessTools.Field(typeof(RunModifier), "runMods");
        private static readonly MethodInfo SetSpawnAreaExtentsMethod = AccessTools.Method(typeof(EnemyFactory), "SetSpawnAreaExtents");
        private static bool layermasksReady;
        private static readonly HashSet<int> sanitizedFactories = new HashSet<int>();
        private static void EnsureLayermasks() { if (!layermasksReady) { ChaosCollisions.InitializeLayermasks(); layermasksReady = true; } }
        private static readonly FieldInfo RoomScriptField = AccessTools.Field(typeof(SurvivalRoom), "roomScript");
        private static readonly FieldInfo SurvivalRoomsField = AccessTools.Field(typeof(SurvivalRoom), "survivalRooms");
        private static readonly FieldInfo RetractableWallsField = AccessTools.Field(typeof(SurvivalRoom), "retractableWalls");
        private static readonly FieldInfo NorthGateField = AccessTools.Field(typeof(SurvivalRoom), "northGate");
        private static readonly FieldInfo SouthGateField = AccessTools.Field(typeof(SurvivalRoom), "southGate");
        private static readonly FieldInfo EastGateField = AccessTools.Field(typeof(SurvivalRoom), "eastGate");
        private static readonly FieldInfo WestGateField = AccessTools.Field(typeof(SurvivalRoom), "westGate");
        private static readonly Dictionary<int, float> survivalWatchdogNextCheck = new Dictionary<int, float>();
        private static readonly Dictionary<int, float> pitStrandedSince = new Dictionary<int, float>();
        private static readonly Dictionary<int, float> inactiveEnemySince = new Dictionary<int, float>();
        private static float originalFailsafe = -1f;
        private static int spawnedHubSceneHash;
        private static float savedFullscreenOrthoSize = -1f;
        private static ChaosLang registeredDialogLang = (ChaosLang)(-1);

        internal static bool HordeActive =>
            GameController.runModifier != null && GameController.runModifier.HasMod(ChaosHordeRunMod.Id);

        internal static bool AtlasActive =>
            GameController.runModifier != null && GameController.runModifier.HasMod(ChaosAtlasRunMod.Id);

        internal static void ClearElderPactMods()
        {
            if (GameController.runModifier == null) return;
            var mods = RunModsField?.GetValue(GameController.runModifier) as Dictionary<string, RunMod>;
            if (mods == null) return;
            mods.Remove(ChaosHordeRunMod.Id);
            mods.Remove(ChaosAtlasRunMod.Id);
        }

        internal static void Register()
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
            LevelGenerator.levelGeneratedEventHandlers += () => AtlasDiagnostics.OnGenerateEnd(true, Level.GridRoomTupleList.Count);
            if (DialogManager.dialogDict != null && DialogManager.speakerDict != null)
                EnsureDialogsRegistered(TextManager.currentLanguage);
            TrySpawnInHub();
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            ExpandedCombatRoom.Clear();
            survivalWatchdogNextCheck.Clear();
            pitStrandedSince.Clear();
            inactiveEnemySince.Clear();

            string s = scene.name ?? string.Empty;
            AtlasDiagnostics.ResetFloor(s);
            // Vanilla GameController resets resetHubVars=false before RunModifier.OnLevelWasLoaded runs on PlayerRoom;
            // explicitly clear Elder pacts whenever returning to PlayerRoom, TitleScreen, Epilogue, or PvP so pacts never leak into normal runs.
            if (s == "PlayerRoom" || s == "TitleScreen" || s == "InitialLoad" || s == "Epilogue"
                || s.IndexOf("PvP", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                ClearElderPactMods();
                return;
            }
            if (s != "Hub") return;
            string from = GameController.prevLevelName;
            if (!string.IsNullOrEmpty(from) && from != "PlayerRoom" && from != "Hub")
            {
                // A direct dungeon-to-plaza return bypasses the game's PlayerRoom reset.
                ClearElderPactMods();
            }
            TrySpawnInHub();
        }

        internal static void TrySpawnInHub()
        {
            Scene active = SceneManager.GetActiveScene();
            if (active.name != "Hub")
                return;
            int hash = active.GetHashCode();
            if (spawnedHubSceneHash == hash && Object.FindObjectOfType<ChaosPactElderNpc>() != null)
                return;

            DifficultyNpc diffElder = Object.FindObjectOfType<DifficultyNpc>();
            EpicBeardWizardNpc stageElder = Object.FindObjectOfType<EpicBeardWizardNpc>();
            Npc primaryTemplate = (Npc)diffElder ?? stageElder;
            if (primaryTemplate == null)
                return;
            Npc secondaryTemplate = (Npc)stageElder ?? primaryTemplate;

            EnsureDialogsRegistered(TextManager.currentLanguage, diffElder, stageElder);

            var occupied = CollectHubOccupiedPositions();
            Vector2 posA = primaryTemplate.transform.position;
            Vector2 posB = secondaryTemplate != primaryTemplate
                ? (Vector2)secondaryTemplate.transform.position
                : posA + new Vector2(3f, 0f);

            bool aIsLeft = posA.x <= posB.x;
            Npc leftTemplate = aIsLeft ? primaryTemplate : secondaryTemplate;
            Npc rightTemplate = aIsLeft ? secondaryTemplate : primaryTemplate;
            Vector2 leftAnchor = leftTemplate.transform.position;
            Vector2 rightAnchor = rightTemplate.transform.position;

            Vector2 spot1 = FindElderSpot(leftAnchor, Vector2.left, occupied);
            occupied.Add(spot1);
            Vector2 spot2=FindElderSpot(rightAnchor,Vector2.right,occupied);
            occupied.Add(spot2);

            SpawnElderClone(leftTemplate, spot1, ChaosPactKind.Horde3xHalfHp, HordeDialogId,
                "ChaosHordeElderNpc", new Color(1f, 0.74f, 0.92f, 1f));
            SpawnElderClone(rightTemplate, spot2, ChaosPactKind.Atlas2xScale, AtlasDialogId,
                "ChaosAtlasElderNpc", new Color(0.74f, 0.88f, 1f, 1f));

            spawnedHubSceneHash = hash;
        }

        private static List<Vector2> CollectHubOccupiedPositions()
        {
            var occupied = new List<Vector2>();
            // Flags can hide a head even when the floor passes physics checks.
            foreach (var sr in Object.FindObjectsOfType<SpriteRenderer>())
            {
                string art = sr.sprite == null ? "" : sr.name + " " + sr.sprite.name;
                if (art.IndexOf("Flag", StringComparison.OrdinalIgnoreCase) < 0 &&
                    art.IndexOf("Banner", StringComparison.OrdinalIgnoreCase) < 0) continue;
                occupied.Add(sr.bounds.center);
                occupied.Add(new Vector2(sr.bounds.center.x, sr.bounds.min.y));
            }
            foreach (Npc npc in Object.FindObjectsOfType<Npc>())
                if (npc != null) occupied.Add(npc.transform.position);
            foreach (StoreItem item in Object.FindObjectsOfType<StoreItem>())
                if (item != null) occupied.Add(item.transform.position);
            foreach (Destructible dest in Object.FindObjectsOfType<Destructible>())
                if (dest != null) occupied.Add(dest.transform.position);
            foreach (NextLevelLoader portal in Object.FindObjectsOfType<NextLevelLoader>())
                if (portal != null) occupied.Add(portal.transform.position);
            return occupied;
        }

        private static Vector2 FindElderSpot(Vector2 anchor, Vector2 outwardDir, List<Vector2> occupied)
        {
            ChaosCollisions.InitializeLayermasks();
            Vector2[] preferredOffsets =
            {
                outwardDir * 1.8f,
                outwardDir * 2.25f,
                outwardDir * 2.75f,
                new Vector2(outwardDir.x * 2.1f, -1.35f),
                new Vector2(outwardDir.x * 2.1f, 1.35f),
                new Vector2(0f, -2.25f),
                new Vector2(0f, 2.25f),
                -outwardDir * 2.25f
            };
            foreach (Vector2 offset in preferredOffsets)
            {
                Vector2 candidate = SnapHalf(anchor + offset);
                if (IsValidElderSpot(anchor, candidate, occupied))
                    return candidate;
            }
            for (float radius = 2.0f; radius <= 5.0f; radius += 0.5f)
            {
                for (int step = 0; step < 16; step++)
                {
                    float angle = step * (360f / 16f) * Mathf.Deg2Rad;
                    Vector2 dir = new Vector2(Mathf.Cos(angle) * (outwardDir.x < 0f ? -1f : 1f), Mathf.Sin(angle));
                    Vector2 candidate = SnapHalf(anchor + dir * radius);
                    if (IsValidElderSpot(anchor, candidate, occupied))
                        return candidate;
                }
            }
            return anchor + outwardDir * 2.2f;
        }

        private static Vector2 SnapHalf(Vector2 v) =>
            new Vector2(Mathf.Round(v.x * 4f) * 0.25f, Mathf.Round(v.y * 4f) * 0.25f);

        private static bool IsValidElderSpot(Vector2 anchor, Vector2 candidate, List<Vector2> occupied)
        {
            if (Physics2D.OverlapCircle(candidate, 0.62f, ChaosCollisions.layerAll) != null)
                return false;
            // Ensure walkable space right in front of or beside the elder so players can stand and talk.
            bool approachable = Physics2D.OverlapCircle(candidate + Vector2.down * 1.05f, 0.42f, ChaosCollisions.layerAll) == null
                || Physics2D.OverlapCircle(candidate + Vector2.up * 1.05f, 0.42f, ChaosCollisions.layerAll) == null;
            if (!approachable)
                return false;
            if (Physics2D.Linecast(anchor + Vector2.up * 0.25f, candidate + Vector2.up * 0.25f, ChaosCollisions.layerAllWallAndObst).collider != null)
                return false;
            for (int i = 0; i < occupied.Count; i++)
            {
                if (Vector2.Distance(occupied[i], candidate) < 1.85f)
                    return false;
            }
            return true;
        }

        private static void SpawnElderClone(Npc template, Vector2 position, ChaosPactKind kind,
            string dialogId, string objName, Color robeTint)
        {
            var staging = new GameObject("ChaosElderStaging");
            staging.SetActive(false);
            try
            {
                GameObject clone = Object.Instantiate(template.gameObject, staging.transform);
                clone.name = objName;

                foreach (Npc existingNpc in clone.GetComponents<Npc>())
                    Object.DestroyImmediate(existingNpc);

                var elder = clone.AddComponent<ChaosPactElderNpc>();
                elder.Kind = kind;
                elder.myDialogID = dialogId;
                elder.useObjectNameAsDialogID = false;
                elder.appendSceneNameToDialogID = false;
                elder.autoFacePlayer = template.autoFacePlayer;
                elder.facingRight = template.facingRight;
                elder.flipAutoX = template.flipAutoX;
                elder.hidePrompt = template.hidePrompt;
                elder.headLeftSprite = template.headLeftSprite;
                elder.headRightSprite = template.headRightSprite;
                elder.headLeftOffset = template.headLeftOffset;
                elder.overheadPromptXOffset = template.overheadPromptXOffset;
                elder.overheadPromptYOffset = template.overheadPromptYOffset;
                elder.ignoreEnemiesInRange = true;
                elder.maxPlayerRange = 2.15f;
                elder.defaultEmote = EmoteType.Heart;

                clone.AddComponent<ElderLivery>().Initialize(elder,kind==ChaosPactKind.Atlas2xScale);
                clone.transform.SetParent(template.transform.parent, worldPositionStays: false);
                clone.transform.position = new Vector3(position.x, position.y, template.transform.position.z);
                clone.transform.localScale = template.transform.localScale;
                clone.SetActive(true);
            }
            finally
            {
                Object.Destroy(staging);
            }
        }

        internal static void EnsureDialogsRegistered(ChaosLang lang, Npc primaryElder = null, Npc secondaryElder = null)
        {
            if (DialogManager.speakerDict == null || DialogManager.dialogDict == null
                || (registeredDialogLang == lang && DialogManager.dialogDict.ContainsKey(HordeDialogId) && DialogManager.dialogDict.ContainsKey(AtlasDialogId))
                || !DialogManager.dialogDict.Values.Any(e => e.messages != null && e.messages.Length > 0))
                return;

            string portraitId = ResolveElderPortraitId(primaryElder, secondaryElder, out string borderId);
            bool zh = lang == ChaosLang.Chinese;

            DialogManager.speakerDict[HordeSpeakerId] = new DialogSpeakerInfo(
                speakerID: HordeSpeakerId,
                displayName: zh ? "群孽长老 · 玛拉科" : "Elder Malakor",
                nameColorHex: "#F094D4",
                portraitSpriteID: portraitId,
                fillColorHex: "#4B2246",
                borderSpriteID: borderId,
                messageBoxColorHex: "#4B2246");

            DialogManager.speakerDict[AtlasSpeakerId] = new DialogSpeakerInfo(
                speakerID: AtlasSpeakerId,
                displayName: zh ? "迷界长老 · 萨洛尔" : "Elder Thalor",
                nameColorHex: "#8FD4FF",
                portraitSpriteID: portraitId,
                fillColorHex: "#203B56",
                borderSpriteID: borderId,
                messageBoxColorHex: "#203B56");

            DialogManager.dialogDict[HordeDialogId] = BuildDialogEntry(
                HordeDialogId,
                HordeSpeakerId,
                zh ? "呵呵……年轻的法师，觉得试炼里的魔物还不够尽兴吗？"
                   : "Heh... Young wizard, do the trials feel too quiet for your liking?",
                zh ? "只要献上 10 颗混沌宝石，老夫便为你改写本局的群孽法则——每个房间生成的敌人数量翻 3 倍，但它们的生命值都会减半！"
                   : "Offer 10 Chaos Gems, and I shall invoke the Horde Pact for this run: every room spawns 3x as many foes, each with half health!",
                zh ? "如何？要用 10 颗混沌宝石，开启本局的三倍群孽试炼吗？"
                   : "What say you? Spend 10 Chaos Gems to unleash the 3x Horde Pact for this run?",
                zh ? "缔结契约（10宝石）" : "Accept (10 Gems)",
                zh ? "暂不需要" : "Decline",
                zh ? "唔……你身上的混沌宝石不足 10 颗。等攒够了再来找老夫吧。"
                   : "Hmm... You do not have 10 Chaos Gems yet. Return when your pouch is fuller.",
                zh ? "群孽契约已成！本局所有房间的魔物都将化作三倍狂潮，且生命减半——去尽情横扫它们吧！"
                   : "The Horde Pact is sealed! Rooms in this run will spawn 3x enemies at half health. Go sweep them aside!");

            DialogManager.dialogDict[AtlasDialogId] = BuildDialogEntry(
                AtlasDialogId,
                AtlasSpeakerId,
                zh ? "噢……看你的气魄，寻常规模的地牢已经容不下你的脚步了。"
                   : "Oh... By the look in your eyes, an ordinary dungeon can scarcely contain your stride.",
                zh ? "只要献上 10 颗混沌宝石，老夫便为你延展本局的混沌迷界——战斗房间数量与面积翻倍，每层集齐全部九种商人各一间，击败出口两位守关首领后开启九扇传送门直通各处！"
                   : "Offer 10 Chaos Gems, and I shall expand the Labyrinth: twice the combat rooms and area, all nine merchant rooms on every floor, and nine portals unlocked after defeating the two exit guardians!",
                zh ? "要不要用 10 颗混沌宝石，开启九商齐聚的双倍迷界试炼？"
                   : "Will you spend 10 Chaos Gems to double the labyrinth scale with all nine merchants and portals per floor?",
                zh ? "缔结契约（10宝石）" : "Accept (10 Gems)",
                zh ? "暂不需要" : "Decline",
                zh ? "你的混沌宝石还不到 10 颗……等集齐了再来开启宏伟迷界吧。"
                   : "You lack 10 Chaos Gems... Gather enough and return to unfold the grand labyrinth.",
                zh ? "迷界契约已成！每层九种商人齐聚，击败双首领即开九门任你通行！"
                   : "The Labyrinth Pact is sealed! All nine merchants await on each floor, with nine portals opening once the twin guardians fall!");
            registeredDialogLang = lang;
        }

        private static string ResolveElderPortraitId(Npc primaryElder, Npc secondaryElder, out string borderId)
        {
            borderId = "GrayPanelUnfilled";
            string[] dialogCandidates =
            {
                primaryElder != null ? primaryElder.myDialogID : null,
                secondaryElder != null ? secondaryElder.myDialogID : null,
                "Difficulty-Hub",
                "HardModeNpc-Hub",
                "EpicBeardWizard-Hub"
            };
            foreach (string dlgId in dialogCandidates)
            {
                if (string.IsNullOrEmpty(dlgId)) continue;
                DialogEntry entry;
                if (DialogManager.dialogDict.TryGetValue(dlgId, out entry) && entry.messages != null && entry.messages.Length > 0)
                {
                    string spkId = entry.messages[0].leftSpeakerID;
                    DialogSpeakerInfo spk;
                    if (!string.IsNullOrEmpty(spkId) && DialogManager.speakerDict.TryGetValue(spkId, out spk)
                        && !string.IsNullOrEmpty(spk.portraitSpriteID))
                    {
                        if (!string.IsNullOrEmpty(spk.borderSpriteID))
                            borderId = spk.borderSpriteID;
                        return spk.portraitSpriteID;
                    }
                }
            }
            foreach (var kv in DialogManager.speakerDict)
            {
                if (kv.Key.IndexOf("Difficulty", StringComparison.OrdinalIgnoreCase) >= 0
                    || kv.Key.IndexOf("OldWizard", StringComparison.OrdinalIgnoreCase) >= 0
                    || kv.Key.IndexOf("Beard", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    if (!string.IsNullOrEmpty(kv.Value.portraitSpriteID))
                    {
                        if (!string.IsNullOrEmpty(kv.Value.borderSpriteID))
                            borderId = kv.Value.borderSpriteID;
                        return kv.Value.portraitSpriteID;
                    }
                }
            }
            if (DialogManager.portraitSprites != null)
            {
                foreach (string key in DialogManager.portraitSprites.Keys)
                {
                    if (key.IndexOf("OldWizard", StringComparison.OrdinalIgnoreCase) >= 0
                        || key.IndexOf("Wizard", StringComparison.OrdinalIgnoreCase) >= 0
                        || key.IndexOf("Difficulty", StringComparison.OrdinalIgnoreCase) >= 0)
                        return key;
                }
            }
            return string.Empty;
        }

        private static DialogEntry BuildDialogEntry(string id, string speakerId,
            string line0, string line1, string promptLine, string confirm, string cancel,
            string notEnoughGemsLine, string activeLine)
        {
            var entry = new DialogEntry(-1)
            {
                ID = id,
                messages = new[]
                {
                    MakeMsg(speakerId, line0, 0, confirm, cancel),
                    MakeMsg(speakerId, line1, 0, confirm, cancel),
                    MakeMsg(speakerId, promptLine, 1, confirm, cancel),
                    MakeMsg(speakerId, notEnoughGemsLine, 0, confirm, cancel),
                    MakeMsg(speakerId, activeLine, 0, confirm, cancel)
                }
            };
            entry.Initialize();
            entry.Reset();
            return entry;
        }

        private static DialogMessage MakeMsg(string speakerId, string text, int showOpts, string confirm, string cancel)
        {
            var msg = new DialogMessage(DialogManager.dialogDict.Values.First(e => e.messages != null && e.messages.Length > 0).messages[0]);
            msg.leftActive = true;
            msg.leftSpeakerID = speakerId;
            msg.rightActive = true;
            msg.rightSpeakerID = "Player";
            msg.message = text;
            msg.showOptions = showOpts;
            msg.confirmText = confirm;
            msg.cancelText = cancel;
            return msg;
        }

        internal static bool EligibleCombatRoom(Room room)
        {
            if (room == null) return false;
            switch (room.type)
            {
                case RoomType.Start:
                case RoomType.ItemStore:
                case RoomType.SkillStore:
                case RoomType.Misc:
                case RoomType.Hallway:
                    return false;
                default:
                    return true;
            }
        }

        internal static void TripleEnemiesUnder(Transform enemiesRoot, bool updateGlobalCounter)
        {
            if (enemiesRoot == null) return;

            Enemy[] existingEnemies = enemiesRoot.GetComponentsInChildren<Enemy>(false);
            foreach (Enemy enemy in existingEnemies)
            {
                if (enemy == null || enemy is Boss || enemy is MiniBoss || enemy is TrainingDummy || enemy.GetComponent<ChaosPactProcessed>() != null)
                    continue;
                if (enemy.name.IndexOf("Mimic", StringComparison.OrdinalIgnoreCase) >= 0)
                    continue;
                enemy.gameObject.AddComponent<ChaosPactProcessed>();

                string key = ResolveEnemyKey(enemy);
                Vector2 origin = enemy.transform.position;
                for (int copy = 0; copy < 2; copy++)
                {
                    Vector2 pos = FindValidEnemyFloorSpot(origin, copy);
                    Enemy extra = !string.IsNullOrEmpty(key)
                        ? Enemy.Spawn(key, pos, enemiesRoot, enemy.dropLoot, alerted: false, spawnCard: false)
                        : CloneFallbackEnemy(enemy, pos, enemiesRoot);
                    if (extra != null)
                    {
                        extra.name += Globals.generatedPostfix;
                        if (extra.GetComponent<ChaosPactProcessed>() == null) extra.gameObject.AddComponent<ChaosPactProcessed>();
                        if (updateGlobalCounter)
                            Level.totalEnemyCount++;
                    }
                }
            }

            EnemyFactory[] factories = enemiesRoot.GetComponentsInChildren<EnemyFactory>(true);
            foreach (EnemyFactory factory in factories)
            {
                if (factory == null || (factory.enemyPrefabKey ?? "").StartsWith("Super", StringComparison.Ordinal) || factory.GetComponent<ChaosPactProcessed>() != null)
                    continue;
                factory.gameObject.AddComponent<ChaosPactProcessed>();
                int oldTotal = Mathf.Max(0, factory.maxSpawnCycles) * Mathf.Max(1, factory.enemiesPerCycle);
                factory.enemiesPerCycle = Mathf.Max(1, factory.enemiesPerCycle) * 3;
                factory.spawnArea = Vector2.Max(factory.spawnArea, new Vector2(1.4f, 1.4f));
                SetSpawnAreaExtentsMethod?.Invoke(factory, null);
                if (updateGlobalCounter && !factory.disableCountDeath && factory.maxSpawnCycles > 0)
                {
                    int newTotal = factory.maxSpawnCycles * factory.enemiesPerCycle;
                    Level.totalEnemyCount += newTotal - oldTotal;
                }
            }
        }

        private static string ResolveEnemyKey(Enemy enemy)
        {
            if (Enemy.enemyPrefabPaths == null) return null;
            string raw = enemy.gameObject.name;
            if (!string.IsNullOrEmpty(Globals.generatedPostfix))
                raw = raw.Replace(Globals.generatedPostfix, string.Empty);
            raw = raw.Replace("(Clone)", string.Empty).Trim();
            if (Enemy.enemyPrefabPaths.ContainsKey(raw))
                return raw;
            foreach (string key in Enemy.enemyPrefabPaths.Keys)
            {
                if (raw.StartsWith(key, StringComparison.Ordinal))
                    return key;
            }
            return null;
        }

        private static Enemy CloneFallbackEnemy(Enemy source, Vector2 pos, Transform parent)
        {
            GameObject copy = Object.Instantiate(source.gameObject, pos, Quaternion.identity, parent);
            return copy.GetComponent<Enemy>();
        }

        internal static void WorldToTile(Vector2 worldPos, out int row, out int col)
        {
            if (Entity.worldTransform != null)
            {
                row = Mathf.FloorToInt(Entity.worldTransform.position.y - worldPos.y);
                col = -Mathf.FloorToInt(Entity.worldTransform.position.x - worldPos.x) - 1;
            }
            else
            {
                row = Mathf.FloorToInt(-worldPos.y);
                col = Mathf.FloorToInt(worldPos.x);
            }
        }

        internal static Vector2 FindValidEnemyFloorSpot(Vector2 origin, int index, Room constrainToRoom = null)
        {
            EnsureLayermasks();
            float baseAngle = (index * 135f + Random.Range(-25f, 25f)) * Mathf.Deg2Rad;
            for (int attempt = 0; attempt < 8; attempt++)
            {
                float angle = baseAngle + attempt * (Mathf.PI * 0.25f);
                float dist = attempt < 4 ? Random.Range(0.65f, 1.35f) : Random.Range(0.35f, 0.75f);
                Vector2 candidate = origin + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * dist;
                if (IsWalkableFloor(candidate, constrainToRoom))
                    return candidate;
            }
            for (float radius = 1.5f; radius <= 6.0f; radius += 0.9f)
            {
                for (int step = 0; step < 16; step++)
                {
                    float angle = baseAngle + step * (Mathf.PI * 0.125f);
                    Vector2 candidate = origin + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
                    if (IsWalkableFloor(candidate, constrainToRoom))
                        return candidate;
                }
            }
            if (IsWalkableFloor(origin, constrainToRoom))
                return origin;
            Player fallbackPlayer = FindAlivePlayer();
            if (fallbackPlayer != null && IsWalkableFloor(fallbackPlayer.transform.position, constrainToRoom))
                return fallbackPlayer.transform.position;
            return origin;
        }

        internal static bool IsWalkableFloor(Vector2 worldPos, Room constrainToRoom = null)
        {
            EnsureLayermasks();
            if (Level.tileGrid != null)
            {
                WorldToTile(worldPos, out int row, out int col);
                if (row < 0 || col < 0 || row >= Level.tileGrid.RowCount || col >= Level.tileGrid.ColCount)
                    return false;
                Tile tile = Level.tileGrid[row, col];
                if (tile == null || tile.terrain != Tile.TerrainType.Floor || tile.obstacle)
                    return false;
                if (constrainToRoom != null && tile.roomStub != null
                    && !string.Equals(tile.roomStub.name, constrainToRoom.name, StringComparison.Ordinal))
                    return false;
            }
            return Physics2D.OverlapCircle(worldPos, 0.26f, ChaosCollisions.layerAllWallAndObst) == null;
        }

        private static Player FindAlivePlayer()
        {
            if (GameController.activePlayers != null)
            {
                foreach (Player p in GameController.activePlayers)
                    if (p != null && !p.IsDead) return p;
            }
            if (GameController.playerScripts != null)
            {
                foreach (Player p in GameController.playerScripts)
                    if (p != null && p.currentStateName != "Dead") return p;
            }
            return null;
        }

        internal static void ApplyHalfHealth(Enemy enemy)
        {
            if (enemy == null || enemy is Boss || enemy is MiniBoss || enemy is TrainingDummy || enemy.health == null || enemy.health.healthStat == null)
                return;
            // Never overwrite health back above 0 if the enemy was killed on its spawn frame before Start() ran.
            if (enemy.health.CurrentHealthValue <= 0
                || (enemy.fsm != null && (enemy.fsm.currentStateName.Contains("Dead")
                    || (!string.IsNullOrEmpty(enemy.fsm.queuedState) && enemy.fsm.queuedState.Contains("Dead")))))
                return;
            enemy.health.healthStat.minMaxVal = 1f;
            enemy.health.healthStat.Modify(HalfHealthMod, true);
            int halfMax = Mathf.Max(1, Mathf.RoundToInt(enemy.health.healthStat.ModifiedValue));
            if (enemy.health.CurrentHealthValue > halfMax)
                enemy.health.CurrentHealthValue = halfMax;
        }

        private static void PruneEmptySecondarySurvivalWaves(Transform root)
        {
            if (root == null) return;
            SurvivalRoom[] waves = root.GetComponentsInChildren<SurvivalRoom>(true);
            if (waves == null || waves.Length <= 1) return;
            foreach (SurvivalRoom sr in waves)
            {
                if (sr == null || sr.order <= 0) continue;
                EnemyFactory[] ownFactories = sr.GetComponentsInChildren<EnemyFactory>(true);
                if (ownFactories == null || ownFactories.Length == 0)
                    Object.DestroyImmediate(sr.gameObject);
            }
        }

        private static bool IsEnemyTrulyAlive(Enemy enemy)
        {
            if (enemy == null || enemy.gameObject == null || enemy.health == null)
                return false;
            int id = enemy.GetInstanceID();
            if (enemy.fsm != null && enemy.fsm.currentStateName.Contains("Dead"))
            {
                inactiveEnemySince.Remove(id);
                if (enemy.health.CurrentHealthValue > 0)
                    enemy.health.CurrentHealthValue = 0;
                return false;
            }
            if (!enemy.gameObject.activeInHierarchy)
            {
                // Enemies & Exit Room Mini-Bosses spawned via Enemy.Spawn(..., spawnCard: true) have gameObject.SetActive(false)
                // while their ~1s spawn card animation plays on the floor. Never treat a healthy spawning enemy as dead!
                if (enemy.health.CurrentHealthValue <= 0)
                {
                    inactiveEnemySince.Remove(id);
                    return false;
                }
                float now = Time.time;
                float since;
                if (!inactiveEnemySince.TryGetValue(id, out since))
                {
                    inactiveEnemySince[id] = now;
                    return true;
                }
                return now - since < 8.0f;
            }
            inactiveEnemySince.Remove(id);
            if (enemy.health.CurrentHealthValue <= 0)
            {
                if (!ChaosTimeStop.Active && enemy.fsm != null)
                {
                    if (ChaosTimeStop.HeldActor(enemy))
                        ChaosTimeStop.ReleaseAllAreas(enemy);
                    if (!enemy.enabled)
                        enemy.enabled = true;
                    if (!enemy.fsm.currentStateName.Contains("Fall"))
                    {
                        enemy.fsm.AnyStateUpdate();
                        if (!enemy.fsm.currentStateName.Contains("Dead") && enemy.fsm.HasState("Dead"))
                            enemy.fsm.ChangeState("Dead");
                    }
                    else
                    {
                        return true;
                    }
                }
                return enemy.fsm != null && !enemy.fsm.currentStateName.Contains("Dead") && ChaosTimeStop.Active;
            }
            return true;
        }

        private static void SanitizeSurvivalRoomBeforeActivate(SurvivalRoom sr)
        {
            if (sr == null) return;
            Room room = RoomScriptField?.GetValue(sr) as Room;
            if (room == null)
            {
                Transform p = sr.transform;
                while (room == null && p != null)
                {
                    room = p.GetComponentInChildren<Room>();
                    p = p.parent;
                }
            }
            if (sr.enemyFactories == null)
            {
                SurvivalRoom[] all = room != null ? room.GetComponentsInChildren<SurvivalRoom>() : sr.GetComponentsInChildren<SurvivalRoom>();
                sr.enemyFactories = (all != null && all.Length <= 1 && room != null)
                    ? room.GetComponentsInChildren<EnemyFactory>()
                    : sr.GetComponentsInChildren<EnemyFactory>();
            }
            if (sr.enemyFactories == null) return;

            foreach (EnemyFactory factory in sr.enemyFactories)
            {
                if (factory == null) continue;
                if (sanitizedFactories.Add(factory.GetInstanceID()))
                    SetSpawnAreaExtentsMethod?.Invoke(factory, null);
                if (factory.spawnedEnemies == null) continue;
                for (int i = factory.spawnedEnemies.Count - 1; i >= 0; i--)
                {
                    Enemy e = factory.spawnedEnemies[i];
                    if (e == null || e.gameObject == null)
                    {
                        factory.spawnedEnemies.RemoveAt(i);
                        continue;
                    }
                    if (Level.tileGrid != null)
                    {
                        WorldToTile(e.transform.position, out int r, out int c);
                        if (r >= 0 && c >= 0 && r < Level.tileGrid.RowCount && c < Level.tileGrid.ColCount)
                        {
                            e.lastTileRow = r;
                            e.lastTileCol = c;
                        }
                    }
                }
            }
        }

        private static bool AnyGateStillLocked(SurvivalRoom sr)
        {
            GameObject ng = NorthGateField?.GetValue(sr) as GameObject;
            GameObject sg = SouthGateField?.GetValue(sr) as GameObject;
            GameObject eg = EastGateField?.GetValue(sr) as GameObject;
            GameObject wg = WestGateField?.GetValue(sr) as GameObject;
            if ((ng != null && ng.activeSelf) || (sg != null && sg.activeSelf)
                || (eg != null && eg.activeSelf) || (wg != null && wg.activeSelf))
                return true;
            RetractableWall[] walls = RetractableWallsField?.GetValue(sr) as RetractableWall[];
            if (walls != null)
            {
                foreach (RetractableWall w in walls)
                    if (w != null && w.activated) return true;
            }
            return false;
        }

        private static void ForceOpenGates(SurvivalRoom sr)
        {
            RetractableWall[] walls = RetractableWallsField?.GetValue(sr) as RetractableWall[];
            if (walls != null)
            {
                foreach (RetractableWall w in walls)
                    if (w != null && w.activated) w.Disable();
            }
            sr.ToggleGates(enable: false);
            SoundManager.PlayAudio("RoomVictoryUnlock");
        }

        // --- Harmony Patches for Plaza Spawning & Dialogs ---

        [HarmonyPatch(typeof(DialogManager), nameof(DialogManager.InitDialogDicts))]
        private static class RegisterElderDialogsPatch
        {
            private static void Postfix(ChaosLang givenLang) => EnsureDialogsRegistered(givenLang);
        }

        [HarmonyPatch(typeof(DifficultyNpc), nameof(DifficultyNpc.Start))]
        private static class SpawnEldersBesideDifficultyNpcPatch
        {
            private static void Postfix() => TrySpawnInHub();
        }

        // --- Harmony Patches for Pact 1 & Room Softlock Prevention ---

        [HarmonyPatch(typeof(Room), nameof(Room.InitEntityLists))]
        private static class CraftedRoomTripleEnemiesPatch
        {
            private static void Prefix(Room __instance)
            {
                if ((!HordeActive && !AtlasActive) || __instance == null || !NextLevelLoader.InTierScene(string.Empty))
                    return;
                PruneEmptySecondarySurvivalWaves(__instance.transform);
                if (!HordeActive || !EligibleCombatRoom(__instance))
                    return;
                // Runs before InitEntityLists counts enemies & factories into Level.totalEnemyCount.
                TripleEnemiesUnder(__instance.EnemiesTrans, updateGlobalCounter: false);
            }
        }

        [HarmonyPatch(typeof(EnemyDecorator), nameof(EnemyDecorator.Decorate), new[] { typeof(TileGrid), typeof(Room) })]
        private static class ProceduralRoomTripleEnemiesPatch
        {
            private static void Postfix(Room room)
            {
                if ((!HordeActive && !AtlasActive) || room == null || !NextLevelLoader.InTierScene(string.Empty))
                    return;
                PruneEmptySecondarySurvivalWaves(room.EnemiesTrans);
                if (HordeActive)
                    TripleEnemiesUnder(room.EnemiesTrans, updateGlobalCounter: true);
            }
        }

        [HarmonyPatch(typeof(SurvivalRoom), nameof(SurvivalRoom.Activate))]
        private static class DynamicSurvivalRoomTriplePatch
        {
            private static void Prefix(SurvivalRoom __instance)
            {
                if ((!HordeActive && !AtlasActive) || __instance == null || !NextLevelLoader.InTierScene(string.Empty) || __instance.triggered)
                    return;
                float t0 = TimeSpaceConfig.EnableAtlasDiagnostics ? Time.realtimeSinceStartup : 0f;
                if (HordeActive)
                    TripleEnemiesUnder(__instance.transform, updateGlobalCounter: true);
                float t1 = TimeSpaceConfig.EnableAtlasDiagnostics ? Time.realtimeSinceStartup : 0f;
                SanitizeSurvivalRoomBeforeActivate(__instance);
                if (TimeSpaceConfig.EnableAtlasDiagnostics)
                {
                    float t2 = Time.realtimeSinceStartup;
                    int fCount = __instance.enemyFactories != null ? __instance.enemyFactories.Length : 0;
                    AtlasDiagnostics.OnRoomEntryFrame(__instance.name, (t2 - t0) * 1000f, (t1 - t0) * 1000f, (t2 - t1) * 1000f, fCount);
                }
            }
        }

        [HarmonyPatch(typeof(EnemyFactory), "GetRandomLocation")]
        private static class SafeFactorySpawnLocationPatch
        {
            private static void Postfix(EnemyFactory __instance, ref Vector3 __result)
            {
                if ((!HordeActive && !AtlasActive) || __instance == null || !NextLevelLoader.InTierScene(string.Empty))
                    return;
                Room room = __instance.GetComponentInParent<Room>();
                if (!IsWalkableFloor(__result, room))
                {
                    Vector2 safeOrigin = __instance.transform.TransformPoint(__instance.spawnOrigin);
                    __result = IsWalkableFloor(safeOrigin, room)
                        ? (Vector3)safeOrigin
                        : (Vector3)FindValidEnemyFloorSpot(safeOrigin, 0, room);
                }
            }
        }

        [HarmonyPatch(typeof(EnemyFactory), nameof(EnemyFactory.AllEnemiesCleared))]
        private static class RobustAllEnemiesClearedPatch
        {
            private static void Postfix(EnemyFactory __instance, ref bool __result)
            {
                if ((!HordeActive && !AtlasActive) || __result || __instance == null || !NextLevelLoader.InTierScene(string.Empty))
                    return;
                if (__instance.spawning)
                {
                    if (__instance.maxSpawnCycles > 0 && __instance.currentSpawnCycle >= __instance.maxSpawnCycles)
                    {
                        __instance.spawning = false;
                        __instance.wasActivated = true;
                    }
                    else
                    {
                        return;
                    }
                }
                if (!__instance.wasActivated)
                {
                    if (__instance.maxSpawnCycles == 0 && __instance.enemiesPerCycle <= 0)
                        __instance.wasActivated = true;
                    else
                        return;
                }
                if (__instance.spawnedEnemies == null || __instance.spawnedEnemies.Count == 0)
                {
                    if (__instance.maxSpawnCycles == 0 || __instance.enemiesPerCycle <= 0
                        || (__instance.maxSpawnCycles > 0 && __instance.currentSpawnCycle >= __instance.maxSpawnCycles))
                    {
                        __result = true;
                    }
                    return;
                }
                for (int i = 0; i < __instance.spawnedEnemies.Count; i++)
                {
                    if (IsEnemyTrulyAlive(__instance.spawnedEnemies[i]))
                        return;
                }
                __result = true;
            }
        }

        [HarmonyPatch(typeof(SurvivalRoom), nameof(SurvivalRoom.Update))]
        private static class SurvivalRoomSoftlockWatchdogPatch
        {
            private static void Postfix(SurvivalRoom __instance)
            {
                if ((!HordeActive && !AtlasActive) || __instance == null || !__instance.triggered || ChaosTimeStop.Active || !NextLevelLoader.InTierScene(string.Empty))
                    return;

                int srId = __instance.GetInstanceID();
                float now = Time.time;
                float nextCheck;
                if (survivalWatchdogNextCheck.TryGetValue(srId, out nextCheck) && now < nextCheck)
                    return;
                survivalWatchdogNextCheck[srId] = now + 0.35f;

                SurvivalRoom[] waves = SurvivalRoomsField?.GetValue(__instance) as SurvivalRoom[];
                if (__instance.roomCleared)
                {
                    // Guard against multi-wave rooms where all waves ended up cleared while skipGateLogic left gates shut.
                    if (waves != null && waves.Length > 1 && AnyGateStillLocked(__instance))
                    {
                        bool allWavesCleared = true;
                        for (int i = 0; i < waves.Length; i++)
                        {
                            if (waves[i] != null && !waves[i].roomCleared)
                            {
                                allWavesCleared = false;
                                break;
                            }
                        }
                        if (allWavesCleared)
                            ForceOpenGates(__instance);
                    }
                    return;
                }

                if (__instance.enemyFactories == null || __instance.enemyFactories.Length == 0)
                {
                    __instance.Disable(roomStatus: true, skipGateLogic: false);
                    return;
                }

                Room room = RoomScriptField?.GetValue(__instance) as Room;
                Player alivePlayer = FindAlivePlayer();

                foreach (EnemyFactory factory in __instance.enemyFactories)
                {
                    if (factory == null || factory.spawnedEnemies == null) continue;
                    for (int i = 0; i < factory.spawnedEnemies.Count; i++)
                    {
                        Enemy e = factory.spawnedEnemies[i];
                        if (!IsEnemyTrulyAlive(e))
                        {
                            if (e != null) pitStrandedSince.Remove(e.GetInstanceID());
                            continue;
                        }
                        // Do not relocate an enemy/Mini-Boss while its spawn card is still playing!
                        if (!e.gameObject.activeInHierarchy || Level.tileGrid == null) continue;

                        WorldToTile(e.transform.position, out int r, out int c);
                        bool outOfGrid = r < 0 || c < 0 || r >= Level.tileGrid.RowCount || c >= Level.tileGrid.ColCount;
                        Tile tile = outOfGrid ? null : Level.tileGrid[r, c];
                        bool inWallOrVoid = tile == null
                            || tile.terrain == Tile.TerrainType.None
                            || tile.terrain == Tile.TerrainType.Wall
                            || tile.terrain == Tile.TerrainType.Impassable;
                        bool outsideLockedRoom = !inWallOrVoid && room != null && tile.roomStub != null
                            && !string.Equals(tile.roomStub.name, room.name, StringComparison.Ordinal);
                        bool strandedOnPit = !inWallOrVoid && tile.terrain == Tile.TerrainType.Pit
                            && (e.airborneStat == null || !e.airborneStat.CurrentValue)
                            && (e.fsm == null || !e.fsm.currentStateName.Contains("Fall"));

                        int eid = e.GetInstanceID();
                        if (inWallOrVoid || outsideLockedRoom || strandedOnPit)
                        {
                            float since;
                            if (!pitStrandedSince.TryGetValue(eid, out since))
                            {
                                pitStrandedSince[eid] = now;
                            }
                            else if (now - since >= 1.2f)
                            {
                                pitStrandedSince.Remove(eid);
                                Vector2 anchor = alivePlayer != null
                                    ? (Vector2)alivePlayer.transform.position
                                    : (Vector2)__instance.transform.position;
                                Vector2 safePos = FindValidEnemyFloorSpot(anchor, i, room);
                                e.transform.position = safePos;
                                if (e.rigidbody2D != null)
                                {
                                    e.rigidbody2D.position = safePos;
                                    e.rigidbody2D.velocity = Vector2.zero;
                                }
                                WorldToTile(safePos, out e.lastTileRow, out e.lastTileCol);
                            }
                        }
                        else
                        {
                            pitStrandedSince.Remove(eid);
                        }
                    }
                }

                if (__instance.CheckSpawners())
                {
                    bool hasHigherUnfinishedWave = false;
                    if (waves != null)
                    {
                        for (int i = 0; i < waves.Length; i++)
                        {
                            if (waves[i] != null && waves[i].order > __instance.order && !waves[i].roomCleared)
                            {
                                hasHigherUnfinishedWave = true;
                                break;
                            }
                        }
                    }
                    __instance.Disable(roomStatus: true, skipGateLogic: hasHigherUnfinishedWave);
                    if (hasHigherUnfinishedWave)
                        __instance.EnableNextRooms();
                }
            }
        }

        [HarmonyPatch(typeof(Enemy), nameof(Enemy.Start))]
        private static class HalfEnemyHealthPatch
        {
            private static void Postfix(Enemy __instance)
            {
                if (!HordeActive || !NextLevelLoader.InTierScene(string.Empty))
                    return;
                ApplyHalfHealth(__instance);
            }
        }

        // --- Harmony Patches for Pact 2: 2x Dungeon Map Rooms, All 9 Merchants & 9 Exit Portals ---

        private struct MerchantPortalSpec
        {
            internal RoomType Type;
            internal string NameToken;
            internal string LabelZh;
            internal string LabelEn;
            internal Vector2 Offset;
            internal Color Color;

            internal MerchantPortalSpec(RoomType type, string token, string zh, string en, Vector2 offset, Color color)
            {
                Type = type; NameToken = token; LabelZh = zh; LabelEn = en; Offset = offset; Color = color;
            }
        }

        private static readonly MerchantPortalSpec[] NineMerchantSpecs =
        {
            new MerchantPortalSpec(RoomType.ItemStore,  "",              "遗物商", "Relics",    new Vector2(-6.5f, 1.5f), new Color(0.18f, 0.95f, 0.42f, 1f)),
            new MerchantPortalSpec(RoomType.SkillStore, "",              "奥术商", "Arcana",    new Vector2( 6.5f, 1.5f), new Color(0.95f, 0.30f, 0.92f, 1f)),
            new MerchantPortalSpec(RoomType.Misc,       "CursedStore",   "诅咒商", "Cursed",    new Vector2(-6.5f, 4.2f), new Color(0.86f, 0.14f, 0.22f, 1f)),
            new MerchantPortalSpec(RoomType.Misc,       "NurseRoom",     "医生",   "Doctor",    new Vector2( 6.5f, 4.2f), new Color(1.00f, 0.54f, 0.70f, 1f)),
            new MerchantPortalSpec(RoomType.Misc,       "TailorRoom",    "裁缝",   "Tailor",    new Vector2(-4.0f, 2.2f), new Color(1.00f, 0.84f, 0.25f, 1f)),
            new MerchantPortalSpec(RoomType.Misc,       "CollectorRoom", "收藏家", "Collector", new Vector2( 4.0f, 2.2f), new Color(0.20f, 0.92f, 0.84f, 1f)),
            new MerchantPortalSpec(RoomType.Misc,       "SlotsRoom",     "洗牌商", "Shuffler",  new Vector2(-4.0f, 5.0f), new Color(0.66f, 0.42f, 1.00f, 1f)),
            new MerchantPortalSpec(RoomType.Misc,       "BankerRoom",    "银行家", "Banker",    new Vector2( 4.0f, 5.0f), new Color(0.35f, 0.72f, 1.00f, 1f)),
            new MerchantPortalSpec(RoomType.Misc,       "PinataRoom",    "皮纳塔", "Pinata",    new Vector2( 0.0f, 2.6f), new Color(1.00f, 0.52f, 0.16f, 1f)),
        };

        private static readonly FieldInfo PortalDictField = AccessTools.Field(typeof(PortalManager), "portDict");
        private static Font portalLabelFont;

        private static void SpawnNineMerchantPortals(ExitRoomEventHandler handler, Vector2 exitCenter)
        {
            if (handler == null || Level.GridRoomTupleList == null) return;
            bool zh = TextManager.currentLanguage == ChaosLang.Chinese;
            var usedRooms = new HashSet<Room>();

            for (int i = 0; i < NineMerchantSpecs.Length; i++)
            {
                MerchantPortalSpec spec = NineMerchantSpecs[i];
                Room matched = null;
                for (int r = 0; r < Level.GridRoomTupleList.Count; r++)
                {
                    Room candidate = Level.GridRoomTupleList[r]?.Second;
                    if (candidate == null || usedRooms.Contains(candidate) || candidate.type != spec.Type)
                        continue;
                    if (string.IsNullOrEmpty(spec.NameToken)
                        || candidate.name.IndexOf(spec.NameToken, StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        matched = candidate;
                        break;
                    }
                }
                if (matched == null)
                {
                    for (int r = 0; r < Level.GridRoomTupleList.Count; r++)
                    {
                        Room candidate = Level.GridRoomTupleList[r]?.Second;
                        if (candidate != null && !usedRooms.Contains(candidate)
                            && (candidate.type == RoomType.ItemStore || candidate.type == RoomType.SkillStore || candidate.type == RoomType.Misc))
                        {
                            matched = candidate;
                            break;
                        }
                    }
                }
                if (matched == null) continue;
                usedRooms.Add(matched);

                Transform portalTrans = matched.transform.Find("Interactables/Portal");
                Transform spawnNode = portalTrans != null ? portalTrans.Find("Spawn") : null;
                Transform exitNode = portalTrans != null ? portalTrans.Find("Exit") : null;
                Vector2 targetIn = spawnNode != null ? (Vector2)spawnNode.position : (Vector2)matched.transform.position + new Vector2(6f, -6f);
                Vector2 targetOut = exitNode != null ? (Vector2)exitNode.position : targetIn;

                foreach (Portal stray in Object.FindObjectsOfType<Portal>())
                {
                    if (stray != null && !stray.createReturnPortal && Vector2.Distance(stray.transform.position, targetOut) < 1.2f)
                        stray.gameObject.SetActive(false);
                }

                Vector2 hubSlotPos = exitCenter + spec.Offset;
                Portal portal = Globals.ChaosInst<Portal>(Portal.Prefab, handler.transform.parent, hubSlotPos);
                portal.targetLocation = targetOut;
                portal.targetSpawnOffset = targetIn - targetOut;
                portal.color = spec.Color;
                portal.createReturnPortal = true;
                portal.returnPortalSpawnOffset = PortalManager.exitOffset;

                AnimEffect fx = PoolManager.GetPoolItem<AnimEffect>("TeleportEffect");
                if (fx != null)
                    fx.Play(hubSlotPos + Vector2.up * 0.5f, string.Empty, 0.125f, default(Vector2), 1f, 1f);

                AttachPortalLabel(portal.transform, zh ? spec.LabelZh : spec.LabelEn, spec.Color);
            }
        }

        private static void AttachPortalLabel(Transform portalTrans, string text, Color color)
        {
            if (portalLabelFont == null)
                portalLabelFont = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei", "SimHei", "Arial" }, 28);
            if (portalLabelFont == null) return;

            Color bright = Color.Lerp(color, Color.white, 0.42f);
            bright.a = 1f;
            CreateLabelMesh(portalTrans, text, new Vector3(0.03f, 1.12f, 0f), new Color(0f, 0f, 0f, 0.92f), 39);
            CreateLabelMesh(portalTrans, text, new Vector3(0f, 1.15f, 0f), bright, 40);
        }

        private static void CreateLabelMesh(Transform parent, string text, Vector3 localOffset, Color color, int order)
        {
            var go = new GameObject("PortalLabel");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localOffset;
            var tm = go.AddComponent<TextMesh>();
            tm.font = portalLabelFont;
            tm.text = text;
            tm.fontSize = 28;
            tm.characterSize = 0.085f;
            tm.anchor = TextAnchor.LowerCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = color;
            var mr = go.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sharedMaterial = portalLabelFont.material;
                mr.sortingLayerName = "Overlay";
                mr.sortingOrder = order;
            }
        }

        [HarmonyPatch(typeof(LevelGenerator), nameof(LevelGenerator.Generate))]
        private static class ExpandedFloorGenerationTimeout
        {
            private static void Prefix(ref int width, ref int height, ref float ___failsafeTime)
            {
                sanitizedFactories.Clear();
                if (originalFailsafe >= 0f)
                {
                    ___failsafeTime = originalFailsafe;
                    originalFailsafe = -1f;
                }
                if (Level.isBossRushMode || !NextLevelLoader.InTierScene()) return;
                AtlasDiagnostics.OnGenerateBegin(width, height, AtlasActive, HordeActive);
                if (!AtlasActive) return;
                originalFailsafe = ___failsafeTime;
                ___failsafeTime = Mathf.Max(45f, ___failsafeTime);
            }
        }

        [HarmonyPatch(typeof(LayoutGenerator), "SetGenerationVars")]
        private static class DoubleRoomBudget
        {
            private static void Postfix(ref int ___roomsRemaining, List<RoomStub> ___createdRoomsList,
                List<RoomStub> ___mainMiscList, ref List<RoomStub> ___availableMiscList,
                RoomStub ___shufflerRoom, RoomStub ___doctorRoom, RoomStub ___collectorRoom,
                RoomStub ___tailorRoom, RoomStub ___bankerRoom, RoomStub ___pinataRoom, RoomStub ___cursedStoreRoom)
            {
                AtlasDiagnostics.LayoutAttempt();
                ExpandedCombatRoom.Clear();
                if (!AtlasActive || Level.isBossRushMode) return;
                pendingTrades.Clear();
                combatRoomsPlaced = failedPlacements = 0;
                foreach (var merchant in new[] { ___doctorRoom, ___tailorRoom, ___collectorRoom, ___shufflerRoom, ___bankerRoom })
                    if (merchant != null) pendingTrades.Enqueue(merchant);
                if (___cursedStoreRoom != null) pendingTrades.Enqueue(___cursedStoreRoom);
                ___roomsRemaining = ___roomsRemaining * 2 + pendingTrades.Count;
                if (___createdRoomsList != null)
                {
                    ___createdRoomsList.Remove(___shufflerRoom);
                    ___createdRoomsList.Remove(___doctorRoom);
                    ___createdRoomsList.Remove(___collectorRoom);
                    ___createdRoomsList.Remove(___tailorRoom);
                    ___createdRoomsList.Remove(___bankerRoom);
                    ___createdRoomsList.Remove(___pinataRoom);
                }
                if (___mainMiscList != null)
                    ___availableMiscList = new List<RoomStub>(___mainMiscList);
            }
        }

        private static readonly Queue<RoomStub> pendingTrades = new Queue<RoomStub>();
        private static int combatRoomsPlaced, failedPlacements;

        // Place extra merchants as branches while the architect can still create new exits.
        // The final native phase only has to place its usual shops, misc room and exit.
        [HarmonyPatch(typeof(LayoutGenerator), "PlaceRoom")]
        private static class MerchantBranches
        {
            private static void Postfix(bool __result, RoomStub givenRoom, List<RoomStub> ___priorityRoomGenList)
            {
                if (!AtlasActive || Level.isBossRushMode) return;
                if (!__result)
                {
                    if (++failedPlacements >= 160) LayoutGenerator.forceQuitGenerate = true;
                    return;
                }
                failedPlacements = 0;
                if (givenRoom != null || pendingTrades.Count == 0) return;
                if (++combatRoomsPlaced % 2 == 0) ___priorityRoomGenList.Add(pendingTrades.Dequeue());
            }
        }

        [HarmonyPatch(typeof(LayoutGenerator), "GetMiscRoom")]
        private static class PickTradeRoom
        {
            private static bool Prefix(RoomStub ___pinataRoom, RoomStub ___cursedStoreRoom, ref RoomStub __result)
            {
                if (!AtlasActive || Level.isBossRushMode) return true;
                __result = ___pinataRoom ?? ___cursedStoreRoom;
                return false;
            }
        }

        [HarmonyPatch(typeof(CompassIndicator), nameof(CompassIndicator.SetLevelVars))]
        private static class AccurateMultiMiscPortalPatch
        {
            private static void Prefix(CompassIndicator __instance, bool found)
            {
                if (!AtlasActive || Level.isBossRushMode || !found || __instance == null || Level.GridRoomTupleList == null)
                    return;
                if (__instance.indicatorID == Compass.CompassIndicatorType.Exit
                    || __instance.indicatorID == Compass.CompassIndicatorType.ItemMerchant
                    || __instance.indicatorID == Compass.CompassIndicatorType.SpellMerchant)
                    return;

                Room bestRoom = null;
                float bestDist = float.PositiveInfinity;
                for (int i = 0; i < Level.GridRoomTupleList.Count; i++)
                {
                    Room r = Level.GridRoomTupleList[i]?.Second;
                    if (r == null || r.type != RoomType.Misc) continue;
                    Transform pt = r.transform.Find("Interactables/Portal");
                    Vector3 anchor = pt != null ? pt.position : r.transform.position;
                    float d = (anchor - __instance.targetPosition).sqrMagnitude;
                    if (d < bestDist) { bestDist = d; bestRoom = r; }
                }
                if (bestRoom != null)
                {
                    Transform pt = bestRoom.transform.Find("Interactables/Portal");
                    Transform sp = pt != null ? pt.Find("Spawn") : null;
                    Transform ex = pt != null ? pt.Find("Exit") : null;
                    if (sp != null) Level.miscRoomPortalInPosition = sp.position;
                    if (ex != null) Level.miscRoomPortalOutPosition = ex.position;
                    var dict = PortalDictField?.GetValue(null) as Dictionary<Portal.PortalType, Portal>;
                    Portal prev;
                    if (dict != null && dict.TryGetValue(Portal.PortalType.Misc, out prev) && prev != null)
                        prev.SetPortalStatus(givenStatus: false);
                }
            }
        }

        [HarmonyPatch(typeof(ExitRoomEventHandler), "HandlePortalCreation")]
        private static class SuppressVanillaFourPortalsPatch
        {
            private static bool Prefix()
            {
                return !(AtlasActive && !Level.isBossRushMode && NextLevelLoader.InTierScene(string.Empty));
            }
        }

        [HarmonyPatch(typeof(ExitRoomEventHandler), "Update")]
        private static class SpawnNineExitPortalsOnClearPatch
        {
            private static void Prefix(bool ___exitSpawned, out bool __state)
            {
                __state = ___exitSpawned;
            }

            private static void Postfix(ExitRoomEventHandler __instance, bool ___exitSpawned, Vector2 ___currentPosition, bool __state)
            {
                if (!__state && ___exitSpawned && AtlasActive && !Level.isBossRushMode && NextLevelLoader.InTierScene(string.Empty))
                    SpawnNineMerchantPortals(__instance, ___currentPosition);
            }
        }

        [HarmonyPatch(typeof(LayoutGenerator), "PlaceTileGrid")]
        private static class EnlargeCombatRoom
        {
            private static void Prefix(bool isRoom, RoomStub givenStub, ref TileGrid givenGrid, out ExpandedCombatRoom __state)
            {
                __state = null;
                if (!isRoom || !AtlasActive || Level.isBossRushMode) return;
                switch (givenStub.type)
                {
                    case RoomType.Standard: case RoomType.FloorPlan: case RoomType.RandomSurvival:
                    case RoomType.Survival: case RoomType.Challenge: case RoomType.Treasure:
                        __state = ExpandedCombatRoom.Get(givenGrid);
                        givenGrid = __state.Grid;
                        break;
                }
            }

            private static void Postfix(bool __result, bool ___queueLoadRoom, ExpandedCombatRoom __state)
            {
                if (__result && ___queueLoadRoom && __state != null && Level.GridRoomTupleList != null && Level.GridRoomTupleList.Count > 0)
                    __state.Apply(Level.GridRoomTupleList[Level.GridRoomTupleList.Count - 1].Second);
            }
        }

        [HarmonyPatch(typeof(ExitRoomEventHandler), "CreateSurvivalRoom")]
        private static class AddSecondGuardian
        {
            private static void Postfix(SurvivalRoom __result)
            {
                if (!AtlasActive || Level.isBossRushMode || !NextLevelLoader.InTierScene() || __result == null) return;
                var guardian = __result.GetComponentsInChildren<EnemyFactory>(true)
                    .FirstOrDefault(f => (f.enemyPrefabKey ?? "").StartsWith("Super", StringComparison.Ordinal));
                if (guardian == null) return;
                var second = Object.Instantiate(guardian, __result.transform);
                var origin = guardian.transform.position;
                guardian.transform.position = origin + Vector3.left;
                second.transform.position = origin + Vector3.right;
            }
        }

        [HarmonyPatch(typeof(MinimapFullscreen), nameof(MinimapFullscreen.Activate))]
        private static class AdaptFullscreenMapZoomPatch
        {
            private static void Postfix(MinimapFullscreen __instance)
            {
                if (__instance == null || __instance.minimapCamera == null)
                    return;
                if (AtlasActive && NextLevelLoader.InTierScene(string.Empty))
                {
                    if (savedFullscreenOrthoSize <= 0f)
                        savedFullscreenOrthoSize = __instance.minimapCamera.orthographicSize;
                    float widthSpan = Mathf.Abs(Level.maxTileGridPosition.x - Level.minTileGridPosition.x) + 24f;
                    float heightSpan = Mathf.Abs(Level.maxTileGridPosition.y - Level.minTileGridPosition.y) + 24f;
                    float aspect = Mathf.Max(1.2f, __instance.minimapCamera.aspect);
                    float needed = Mathf.Max(heightSpan * 0.55f, (widthSpan * 0.55f) / aspect);
                    __instance.minimapCamera.orthographicSize = Mathf.Max(savedFullscreenOrthoSize, needed);
                }
                else if (savedFullscreenOrthoSize > 0f)
                {
                    __instance.minimapCamera.orthographicSize = savedFullscreenOrthoSize;
                    savedFullscreenOrthoSize = -1f;
                }
            }
        }

        [HarmonyPatch(typeof(MinimapFullscreen), "LateUpdate")]
        private static class AdaptFullscreenMapCenterPatch
        {
            private static void Postfix(MinimapFullscreen __instance)
            {
                if (!AtlasActive || __instance == null || !__instance.IsActive || !NextLevelLoader.InTierScene(string.Empty))
                    return;
                Vector2 avg = Level.AvgTileGridPosition;
                Vector2 cam = Camera.main != null ? (Vector2)Camera.main.transform.position : avg;
                Vector2 target = avg * 0.8f + cam * 0.2f;
                __instance.transform.position = new Vector3(target.x, target.y, __instance.transform.position.z);
            }
        }
    }
}
