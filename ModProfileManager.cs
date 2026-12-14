using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using BepInEx;
using HarmonyLib;
using UnityEngine;

namespace ChaosFlame
{
    internal static class ModProfileManager
    {
        private const string FolderName = "ChaosFlame.ModSaves";
        private const string SeedMarker = "seeded_from_vanilla.v1";
        private static readonly string[] SaveFiles = { "GameData.gd", "GameDataChaos.gd", "GameSettings.gs", "GameVars.gv" };
        private static readonly FieldInfo OutfitBackingDictField =
            AccessTools.Field(typeof(Outfit), "outfitDict");
        private static readonly FieldInfo BasePathField =
            AccessTools.Field(typeof(GameDataManager), "basePathStr");
        private static readonly string[] ModOutfitIds = { BloodRobe.Id, TimeWardrobe.Id, TimeWardrobe.EchoRobe, SpiritCourt.Id };

        internal static bool IsIsolated { get; private set; }
        internal static string IsolatedPath { get; private set; }
        internal static string VanillaPath { get; private set; }

        internal static void Boot()
        {
            IsIsolated = false;
            try
            {
                VanillaPath = Application.persistentDataPath;
                string modSaveDir = Path.Combine(Paths.ConfigPath, FolderName);
                Directory.CreateDirectory(modSaveDir);

                string markerPath = Path.Combine(modSaveDir, SeedMarker);
                if (!File.Exists(markerPath) && !string.IsNullOrEmpty(VanillaPath) && Directory.Exists(VanillaPath))
                {
                    CopySaveFilesOnce(VanillaPath, modSaveDir);
                    foreach (string subDir in Directory.GetDirectories(VanillaPath))
                    {
                        string subName = Path.GetFileName(subDir);
                        if (!string.IsNullOrEmpty(subName))
                            CopySaveFilesOnce(subDir, Path.Combine(modSaveDir, subName));
                    }
                    File.WriteAllText(markerPath,
                        "ChaosFlame isolated save profile. Vanilla saves in Application.persistentDataPath are never modified.");
                }

                string normalized = modSaveDir.TrimEnd('/', '\\') + "/";
                IsolatedPath = normalized;

                if (BasePathField == null)
                {
                    ChaosFlamePlugin.Log?.LogError(
                        "ModProfileManager.Boot: GameDataManager.basePathStr field not found! Blocking mod saves to protect vanilla save files.");
                    return;
                }

                BasePathField.SetValue(null, normalized);
                string readBack = BasePathField.GetValue(null) as string;
                if (string.Equals(readBack, normalized, StringComparison.OrdinalIgnoreCase))
                {
                    IsIsolated = true;
                    ChaosFlamePlugin.Log?.LogInfo("ModProfileManager: Isolated save active at " + normalized);
                }
                else
                {
                    ChaosFlamePlugin.Log?.LogError(
                        "ModProfileManager.Boot: basePathStr read-back mismatch (" + readBack + " != " + normalized + "). Vanilla save protection engaged.");
                }
            }
            catch (Exception ex)
            {
                IsIsolated = false;
                ChaosFlamePlugin.Log?.LogError("ModProfileManager.Boot failed: " + ex);
            }
        }

        internal static bool VerifySavePathBeforeWrite()
        {
            if (!IsIsolated || BasePathField == null || string.IsNullOrEmpty(IsolatedPath))
            {
                ChaosFlamePlugin.Log?.LogError("ModProfileManager: Blocked save write because isolated save profile is not verified.");
                return false;
            }
            try
            {
                string current = BasePathField.GetValue(null) as string;
                if (!string.Equals(current, IsolatedPath, StringComparison.OrdinalIgnoreCase))
                {
                    // Re-apply once if game reset basePathStr during lifecycle, then verify again.
                    BasePathField.SetValue(null, IsolatedPath);
                    current = BasePathField.GetValue(null) as string;
                    if (!string.Equals(current, IsolatedPath, StringComparison.OrdinalIgnoreCase))
                    {
                        ChaosFlamePlugin.Log?.LogError("ModProfileManager: Blocked save write — basePathStr reverted to " + current);
                        return false;
                    }
                }
                if (!string.IsNullOrEmpty(VanillaPath))
                {
                    string normVanilla = VanillaPath.TrimEnd('/', '\\') + "/";
                    if (string.Equals(current, normVanilla, StringComparison.OrdinalIgnoreCase))
                    {
                        ChaosFlamePlugin.Log?.LogError("ModProfileManager: Blocked save write pointing at vanilla persistentDataPath!");
                        return false;
                    }
                }
                return true;
            }
            catch (Exception ex)
            {
                ChaosFlamePlugin.Log?.LogError("ModProfileManager: VerifySavePathBeforeWrite error: " + ex.Message);
                return false;
            }
        }

        private static void CopySaveFilesOnce(string sourceDir, string targetDir)
        {
            bool hasAnySave = false;
            for (int i = 0; i < SaveFiles.Length; i++)
            {
                if (File.Exists(Path.Combine(sourceDir, SaveFiles[i])))
                {
                    hasAnySave = true;
                    break;
                }
            }
            if (!hasAnySave)
                return;

            Directory.CreateDirectory(targetDir);
            for (int i = 0; i < SaveFiles.Length; i++)
            {
                string src = Path.Combine(sourceDir, SaveFiles[i]);
                string dst = Path.Combine(targetDir, SaveFiles[i]);
                if (File.Exists(src) && !File.Exists(dst))
                    File.Copy(src, dst, overwrite: false);
            }
        }

        internal static void EnsureAllModContentUnlocked(GameData data)
        {
            if (data != null)
            {
                if (data.outfitDataDictionary != null)
                {
                    for (int i = 0; i < ModOutfitIds.Length; i++)
                        data.outfitDataDictionary[ModOutfitIds[i]] = true;
                }

                if (data.skillDataDictionary != null)
                {
                    for (int i = 0; i < ChaosFlamePlugin.SkillIds.Length; i++)
                    {
                        string skillId = ChaosFlamePlugin.SkillIds[i];
                        GameData.StoredSkillData entry;
                        if (!data.skillDataDictionary.TryGetValue(skillId, out entry) || entry == null)
                        {
                            entry = new GameData.StoredSkillData();
                            data.skillDataDictionary[skillId] = entry;
                        }
                        entry.isUnlocked = true;
                        if (ChaosFlamePlugin.IsSignatureUnlockedId(skillId))
                            entry.signatureUnlocked = true;
                    }
                }

                for (int i = 0; i < TimeRewards.Order.Length; i++)
                {
                    string id = TimeRewards.Order[i];
                    if (data.npcDataDictionary != null)
                        data.npcDataDictionary["ChaosFlame.SuperSura." + id] = true;
                    if (TimeRewards.IsRelic(id) && !data.CheckItemDataEntry(id))
                        data.UpdateItemDataEntry(id, true);
                }
            }

            var liveOutfits = OutfitBackingDictField?.GetValue(null) as Dictionary<string, Outfit>;
            if (liveOutfits != null)
            {
                for (int i = 0; i < ModOutfitIds.Length; i++)
                {
                    Outfit outfit;
                    if (liveOutfits.TryGetValue(ModOutfitIds[i], out outfit) && outfit != null)
                        outfit.unlocked = true;
                }
            }

            if (GameController.activePlayers != null)
            {
                foreach (Player player in GameController.activePlayers)
                {
                    if (player == null || player.skillsDict == null) continue;
                    for (int i = 0; i < ChaosFlamePlugin.SkillIds.Length; i++)
                    {
                        string skillId = ChaosFlamePlugin.SkillIds[i];
                        Player.SkillState state;
                        if (player.skillsDict.TryGetValue(skillId, out state) && state != null)
                        {
                            state.isUnlocked = true;
                            if (ChaosFlamePlugin.IsSignatureUnlockedId(skillId))
                                state.signatureUnlocked = true;
                        }
                    }
                }
            }
        }
    }

    internal static class SaveIsolationGuardPatch
    {
        internal static void Install()
        {
            var harmony = new Harmony(ChaosFlamePlugin.PluginId + ".saveguard");
            var guard = new HarmonyMethod(typeof(SaveIsolationGuardPatch), nameof(Prefix));
            guard.priority = Priority.First;
            foreach (var name in new[] { "Save", "SaveSettings", "SaveGameVars", "LoadChaosData", "ResetAllData" })
                harmony.Patch(AccessTools.Method(typeof(GameDataManager), name), prefix: guard);
        }

        [HarmonyPriority(Priority.First)]
        private static bool Prefix() => ModProfileManager.VerifySavePathBeforeWrite();
    }

    [HarmonyPatch(typeof(GameData), nameof(GameData.UnlockStartingSkillsAndItems))]
    internal static class UnlockModStartingContentPatch
    {
        private static void Postfix(GameData __instance) => ModProfileManager.EnsureAllModContentUnlocked(__instance);
    }

    [HarmonyPatch(typeof(GameData), nameof(GameData.PullOutfitData))]
    internal static class UnlockModOutfitsPatch
    {
        private static void Postfix(GameData __instance) => ModProfileManager.EnsureAllModContentUnlocked(__instance);
    }

    [HarmonyPatch(typeof(GameDataManager), nameof(GameDataManager.LoadChaosData))]
    internal static class UnlockModContentOnLoadChaosPatch
    {
        private static void Postfix() => ModProfileManager.EnsureAllModContentUnlocked(GameDataManager.gameData);
    }

    [HarmonyPatch(typeof(GameDataManager), nameof(GameDataManager.Load))]
    internal static class UnlockModContentOnLoadPatch
    {
        private static void Postfix() => ModProfileManager.EnsureAllModContentUnlocked(GameDataManager.gameData);
    }

    [HarmonyPatch(typeof(WardrobeUI), "LoadOutfits")]
    internal static class UnlockModWardrobeBeforeOpenPatch
    {
        private static void Prefix()
        {
            TimeWardrobe.SyncNames();
            ModProfileManager.EnsureAllModContentUnlocked(GameDataManager.gameData);
        }
    }
}
