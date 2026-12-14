using System;
using HarmonyLib;
using UnityEngine;

namespace ChaosFlame
{
    internal static class TimeRewards
    {
        // Native save flags keep progression with the active save, including the isolated test profile.
        private const string Prefix="ChaosFlame.SuperSura.";
        internal static readonly string[] Order={
            ChaosFlamePlugin.BasicId,TimeRelics.Bead,TimeRelics.Needleless,TimeIds.Anchor,TimeRelics.Pendulum,TimeIds.Sand,TimeRelics.Glass,
            TimeIds.Borrow,TimeRelics.Spring,TimeIds.Dial,TimeRelics.Gear,TimeIds.Replay,TimeRelics.Backward,
            TimeRelics.Mend,TimeRelics.Leaky,TimeRelics.Debt,TimeRelics.Spool,TimeRelics.Ember,TimeRelics.Knot,TimeRelics.Hilt,TimeRelics.Veil,TimeRelics.Lens,TimeRelics.SpiritTime,TimeRelics.SpiritChaos
        };
        internal static bool IsRelic(string id)=>Array.IndexOf(Order,id)>=0 && !TimeBook.IsTimeSkill(id);
        internal static bool Available(string id)=>true;
        private static bool Earned(string id)
        {
            var flags=GameDataManager.gameData?.npcDataDictionary;
            return flags!=null && flags.TryGetValue(Prefix+id,out var value) && value;
        }
        internal static void Award()
        {
            var data=GameDataManager.gameData;
            if (data==null || GameController.activePlayers==null || GameController.activePlayers.Length==0) return;
            foreach(string id in Order)
            {
                if(Earned(id))continue;
                data.npcDataDictionary[Prefix+id]=true;
                bool spell=TimeBook.IsTimeSkill(id);
                foreach(var player in GameController.activePlayers)
                {
                    if(player==null)continue;
                    if(spell)player.HandleSkillUnlock(id,player.GetSkill(id).hasSignatureVariant);
                    else
                    {
                        Item.IsUnlocked(id,true);
                        if(!player.inventory.ContainsItem(id))player.inventory.AddItem(id,true,true);
                    }
                }
                GameDataManager.Save();
                string bannerPrefix = TextManager.currentLanguage == ChaosLang.Chinese ? "时间试炼 · " : "Time Trials · ";
                GameController.stageTitleUI?.Announce(bannerPrefix+(spell?TextManager.GetSkillName(id):TextManager.GetItemName(id)),2f,33,Color.white,new Color(.65f,.4f,1f));
                break;
            }
        }
    }
    [HarmonyPatch(typeof(FinalBossRoomEventHandler),nameof(FinalBossRoomEventHandler.BossOutro))]
    internal static class SuperSuraReward
    {
        private static void Postfix(FinalBossRoomEventHandler __instance,bool ___thirdFormStarted,FinalBoss ___finalBoss)
        {
            if(!___thirdFormStarted || ___finalBoss==null || !___finalBoss.superMode || __instance.GetComponent<TimeRewardPaid>()!=null)return;
            __instance.gameObject.AddComponent<TimeRewardPaid>();TimeRewards.Award();
        }
    }
    internal sealed class TimeRewardPaid:MonoBehaviour {}
    [HarmonyPatch(typeof(RelicChestUI),"LoadPlayerRelics")]
    internal static class UnlockTimeCabinet
    {
        private static void Prefix()
        {
            var data=GameDataManager.gameData;
            if(data==null)return;
            bool changed=false;
            foreach(string id in TimeRewards.Order)
            {
                if(!TimeRewards.IsRelic(id) || data.CheckItemDataEntry(id))continue;
                data.UpdateItemDataEntry(id);
                changed=true;
            }
            if(changed)GameDataManager.Save(false);
        }
    }
}
