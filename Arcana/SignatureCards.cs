using System.Collections.Generic;
using HarmonyLib;

namespace ChaosFlame
{
    internal static class SignatureCards
    {
        internal static bool Only(string id) => id==TimeIds.Genesis || id==TimeIds.D4C;
        [HarmonyPatch(typeof(SpellBookUI),"LoadEleSkillDict")]
        private static class Catalog
        {
            private static void Postfix(Dictionary<ElementType,List<Player.SkillState>> ___eleSpellDict)
            {
                if(___eleSpellDict!=null)foreach(var cards in ___eleSpellDict.Values)
                    cards.RemoveAll(s=>s!=null && Only(s.skillID));
            }
        }
        [HarmonyPatch(typeof(SpellBookUI),"LoadInfoSkills")]
        private static class EquipList
        {
            private static void Postfix(SpellBookUI.SkillEquipType skillType,List<Player.SkillState> ___infoSkillList, List<Tuple<ElementType,List<Player.SkillState>>> ___infoEleSkillTupleList)
            {
                if(skillType==SpellBookUI.SkillEquipType.Signature)return;
                if(___infoSkillList!=null)___infoSkillList.RemoveAll(s=>s!=null && Only(s.skillID));
                if(___infoEleSkillTupleList!=null)foreach(var group in ___infoEleSkillTupleList)
                    group.Second.RemoveAll(s=>s!=null && Only(s.skillID));
            }
        }
        // The native tome exchanges both cards when an equipped standard is promoted.
        // A signature-only card cannot take the vacated slot, but that slot must remain playable.
        private static bool Fits(Player.SkillState s,int slot)
        {
            if(s==null || !s.isUnlocked)return false;
            if(slot==3)return s.hasSignatureVariant && s.signatureUnlocked;
            if(Only(s.skillID))return false;
            if(slot==0)return s.isBasic;
            if(slot==1)return s.isDash;
            return !s.isBasic && !s.isDash;
        }
        private static Player.SkillState Replacement(Player player,int slot,Player.SkillState exclude=null)
        {
            var slots=player.assignedSkills;
            var old=slots[slot];
            if(old!=exclude && Fits(old,slot) && System.Array.LastIndexOf(slots,old)==System.Array.IndexOf(slots,old))return old;
            foreach(var s in player.skillsDict.Values)
                if(s!=exclude && Fits(s,slot) && System.Array.IndexOf(slots,s)<0)return s;
            return null;
        }
        [HarmonyPatch(typeof(Player),nameof(Player.AssignSkillSlot))]
        private static class Assignment
        {
            private static bool Prefix(Player __instance,int skillSlotNum,ref string skillID,ref bool setSignature,ref bool signatureStatus)
            {
                if(!Only(skillID) || TimeClone.IsClone(__instance))return true;
                if(skillSlotNum==3){setSignature=signatureStatus=true;return true;}
                if(skillSlotNum<0 || skillSlotNum>=__instance.assignedSkills.Length)return false;
                if(skillSlotNum>=4)return false;
                var card=Replacement(__instance,skillSlotNum);
                if(card==null)return false;
                skillID=card.skillID;setSignature=true;signatureStatus=false;return true;
            }
        }
        [HarmonyPatch(typeof(SpellBookUI),"SetEquipSlots")]
        private static class RepairOldLoadout
        {
            private static void Prefix(Player __0)
            {
                if(__0==null || __0.assignedSkills==null || __0.assignedSkills.Length<4 || __0.skillsDict==null)return;
                for(int i=0;i<4;i++){
                    var s=__0.assignedSkills[i];
                    if(s!=null && (i==3 || !Only(s.skillID)) && (i==3 || s!=__0.assignedSkills[3]))continue;
                    var card=Replacement(__0,i);
                    if(card!=null)__0.AssignSkillSlot(i,card.skillID,true,i==3);
                }
            }
        }
        [HarmonyPatch(typeof(SpellBookUI),"AssignPlayerSkill")]
        private static class Demote
        {
            private static bool Prefix(SpellBookUI.SBFocus __0,Player ___player,Player.SkillState ___currentSkill,SpellBookUI.SkillEquipType ___playerInfoSelectedType,ref bool __result)
            {
                var p=___player;var s=___currentSkill;
                if(p==null || s==null || p.assignedSkills.Length<4 || !s.isSignature || p.assignedSkills[3]!=s ||
                   !(__0==SpellBookUI.SBFocus.Spell || (__0==SpellBookUI.SBFocus.Player && ___playerInfoSelectedType==SpellBookUI.SkillEquipType.Optional)))return true;
                if(Only(s.skillID)){__result=false;return false;}
                var next=p.assignedSkills[2];
                if(!Fits(next,3))next=Replacement(p,3,s);
                if(next==null){__result=false;return false;}
                p.AssignSkillSlot(3,next.skillID,true,true);
                p.AssignSkillSlot(2,s.skillID,true,false);
                return true;
            }
        }
        [HarmonyPatch(typeof(Player),nameof(Player.PickUpSkill))]
        private static class Pickup
        {
            private static readonly System.Reflection.MethodInfo Drop=AccessTools.Method(typeof(Player),"HandleSkillDrop");
            private static void Prefix(Player __instance,string givenID,ref bool isSignature)
            {
                if(!Only(givenID))return;
                isSignature=true;
                var slots=__instance.assignedSkills;
                if(slots==null || slots.Length<=3 || __instance.skillsDict==null || !__instance.skillsDict.ContainsKey(givenID))return;
                var previous=slots[3];
                if(previous!=null && previous.skillID==givenID)return;
                if(previous!=null)Drop.Invoke(__instance,new object[]{previous});
                __instance.AssignSkillSlot(3,givenID,true,true);
            }
        }
    }
}
