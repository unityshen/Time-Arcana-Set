using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ChaosFlame
{
    // The rewind lives in the current run. Never serialize the temporary opening loadout.
    internal sealed class ElderLoadout
    {
        private readonly string[] cards;
        private readonly bool[] empowered,signature;
        private readonly string outfit,stock;
        private readonly bool tailored;
        private readonly List<Item> items;
        private readonly int hp,beads;
        private readonly float baseHP,charge,shield;

        internal ElderLoadout(Player p){
            cards=p.assignedSkills.Select(s=>s?.skillID??"").ToArray();
            signature=p.assignedSkills.Select(s=>s!=null && s.isSignature).ToArray();
            empowered=p.assignedSkills.Select(s=>s!=null && s.IsEmpowered).ToArray();
            stock=p.stockSkill?.skillID;
            outfit=p.outfitID;tailored=p.outfitEnhanced;
            items=p.inventory.itemDict.Values.ToList();
            hp=p.health.CurrentHealthValue;baseHP=p.health.healthStat.BaseValue;
            shield=p.health.shieldStat.CurrentValue;
            charge=p.OverdriveProgress;beads=ChronoBeads.Count(p);
        }
        internal void Apply(Player p,bool restoreVitals,bool reuseItems){
            var wanted=new HashSet<string>(items.Select(item=>item.ID));
            foreach(string id in p.inventory.itemDict.Keys.ToArray())
                if(!wanted.Contains(id))p.inventory.RemoveItem(id,true,false);
            if(!string.IsNullOrEmpty(outfit) && p.outfitID!=outfit)p.EquipOutfit(outfit);
            p.outfitEnhanced=tailored;
            ApplyCards(p);
            foreach(var item in items){
                if(p.inventory.ContainsItem(item.ID))continue;
                if(reuseItems)p.inventory.AddItem(item,true,false);
                else p.inventory.AddItem(item.ID,true,false);
            }
            if(p.inventory.GetItem(TimeRelics.Bead) is ChronoBeads ring)ring.Pieces=Mathf.Max(1,beads);
            if(restoreVitals && !p.IsDead){
                p.health.healthStat.BaseValue=baseHP;
                p.health.CurrentHealthValue=Mathf.Clamp(hp,1,(int)p.health.healthStat.ModifiedValue);
                p.health.shieldStat.CurrentValue=shield;
                p.OverdriveProgress=charge;
            }
        }
        internal bool StartedWith(string id,bool practice){
            int n=practice?Mathf.Min(4,cards.Length):cards.Length;
            for(int i=0;i<n;i++)if(cards[i]==id)return true;
            return false;
        }
        internal void DressForMuseum(Player p){
            if(!string.IsNullOrEmpty(outfit) && p.outfitID!=outfit)p.EquipOutfit(outfit);
            p.outfitEnhanced=tailored;
            ApplyCards(p);
            if(p.lowerHUD!=null && p.lowerHUD.cooldownUI!=null)p.lowerHUD.cooldownUI.RefreshEntries();
        }
        internal void ApplyCards(Player p){
            int length=Mathf.Min(cards.Length,p.assignedSkills.Length);
            for(int i=0;i<length;i++){
                var old=p.assignedSkills[i];
                if(old!=null && old.skillID!=cards[i]){
                    old.skillSlot=-1;old.isSignature=false;
                    p.AssignSkillSlot(i,"",false,false);
                }
            }
            for(int i=0;i<length;i++){
                string id=cards[i];
                if(string.IsNullOrEmpty(id) || !p.skillsDict.ContainsKey(id))continue;
                p.AssignSkillSlot(i,id,true,signature[i]);
                p.GetSkill(id).SetEmpowered(empowered[i],EmpowerStatMods.DefaultEmpowerMod);
            }
            p.stockSkill=string.IsNullOrEmpty(stock)?null:p.GetSkill(stock);
        }
    }

    internal sealed class ElderRun:MonoBehaviour
    {
        private static readonly Dictionary<int,ElderLoadout> opening=new Dictionary<int,ElderLoadout>();
        private static readonly Dictionary<int,ElderLoadout> battle=new Dictionary<int,ElderLoadout>();
        private static readonly Dictionary<int,ElderLoadout> carry=new Dictionary<int,ElderLoadout>();
        private static readonly HashSet<int> returned=new HashSet<int>();
        internal static bool RolledBack{get;private set;}
        private float next;
        private void Awake(){SpiritCourt.Register();RunData.runStartEventHandlers+=StartRun;SceneManager.activeSceneChanged+=SceneChanged;}
        private void OnDestroy(){SpiritCourt.Unregister();RunData.runStartEventHandlers-=StartRun;SceneManager.activeSceneChanged-=SceneChanged;}
        private static void SceneChanged(Scene oldScene,Scene newScene){
            if(newScene.name=="TitleScreen"){carry.Clear();opening.Clear();returned.Clear();}
            if(newScene.name=="PlayerRoom"){returned.Clear();opening.Clear();}
            if(oldScene.name=="FinalBossLevel"){RolledBack=false;battle.Clear();originals.Clear();taken.Clear();}
        }
        private static void StartRun(){
            opening.Clear();
            foreach(var p in GameController.activePlayers){
                if(p==null)continue;
                if(carry.TryGetValue(p.playerID,out var gear))gear.Apply(p,false,false);
                opening[p.playerID]=new ElderLoadout(p);
            }
            carry.Clear();returned.Clear();
        }
        private static readonly string[] practiceCards={ChaosFlamePlugin.BasicId,TimeIds.Anchor,
            TimeIds.Sand,TimeIds.D4C,TimeIds.Dial,TimeIds.Borrow};
        private static readonly Dictionary<int,ElderLoadout> originals=new Dictionary<int,ElderLoadout>();
        private static readonly Dictionary<int,HashSet<string>> taken=new Dictionary<int,HashSet<string>>();
        internal static bool Withheld=>taken.Count!=0;
        internal static string TakeLast(Player p){
            if(!opening.TryGetValue(p.playerID,out var first))return null;
            for(int i=p.assignedSkills.Length-1;i>=2;i--){
                var card=p.assignedSkills[i];
                if(i==3 || card==null || card.isBasic || card.isDash || card.isSignature ||
                    first.StartedWith(card.skillID,Practicing))continue;
                if(!taken.TryGetValue(p.playerID,out var set))taken[p.playerID]=set=new HashSet<string>();
                set.Add(card.skillID);
                Remove(p,i);
                return card.skillID;
            }
            return null;
        }
        private static void Remove(Player p,int i){
            var card=p.assignedSkills[i];
            card.skillSlot=-1;
            p.AssignSkillSlot(i,"",false,false);
        }
        private static void KeepTaken(Player p){
            if(!taken.TryGetValue(p.playerID,out var set))return;
            for(int i=2;i<p.assignedSkills.Length;i++){
                var card=p.assignedSkills[i];
                if(i!=3 && card!=null && set.Contains(card.skillID))Remove(p,i);
            }
        }
        internal static bool Practicing=>originals.Count!=0;
        internal static void RestoreCards(){
            if(Withheld && !Practicing)foreach(var p in GameController.activePlayers)
                if(p!=null && battle.TryGetValue(p.playerID,out var before))before.ApplyCards(p);
            taken.Clear();
            if(!Practicing)return;
            foreach(var p in GameController.activePlayers)
                if(p!=null && originals.TryGetValue(p.playerID,out var original))original.ApplyCards(p);
            originals.Clear();
        }
        private static void EquipPractice(Player p){
            if(p.assignedSkills.Length<practiceCards.Length || !System.Array.TrueForAll(practiceCards,p.skillsDict.ContainsKey))return;
            var backup=originals[p.playerID]=new ElderLoadout(p);
            // Preserve actual skill instances, upgrades and hotkeys, including vanilla cards.
            var used=new HashSet<string>(p.assignedSkills.Where(c=>c!=null).Select(c=>c.skillID));
            try{
                for(int i=0;i<practiceCards.Length;i++){
                    if(p.assignedSkills[i]!=null)continue;
                    string id=practiceCards[i];
                    if(used.Contains(id) && i>=2 && i!=3)
                        id=new[]{TimeIds.Dial,TimeIds.Borrow,TimeIds.Sand,TimeIds.MirrorDomain,TimeIds.Replay}
                            .FirstOrDefault(x=>!used.Contains(x) && p.skillsDict.ContainsKey(x));
                    if(id!=null && used.Add(id))p.AssignSkillSlot(i,id,true,i==3);
                }
            }catch(System.Exception e){
                backup.ApplyCards(p);originals.Remove(p.playerID);
                ChaosFlamePlugin.Log.LogWarning("Practice deck unavailable: "+e.Message);
            }
        }
        internal static void Enter(bool practice){
            taken.Clear();battle.Clear();
            foreach(var p in GameController.activePlayers)if(p!=null){
                // The shortcut may skip Player.Spawn. Aim/range queries dereference the
                // input device's player even for keyboard casts. Never steal a bound device.
                if(p.inputDevice!=null && p.inputDevice.player==null)p.inputDevice.SetPlayer(p);
                if(practice)EquipPractice(p);
                battle[p.playerID]=new ElderLoadout(p);
                if(practice || !opening.ContainsKey(p.playerID))opening[p.playerID]=battle[p.playerID];
            }
        }
        internal static void Rewind(){
            RolledBack=true;
            foreach(var p in GameController.activePlayers)
                if(p!=null && !p.IsDead && opening.TryGetValue(p.playerID,out var loadout)){

                    loadout.Apply(p,true,false);
                    if(Practicing && battle.TryGetValue(p.playerID,out var current))current.ApplyCards(p);
                    KeepTaken(p);
                }
        }
        internal static IEnumerable<string> Confiscated(Player p){
            if(p!=null && taken.TryGetValue(p.playerID,out var ids))return ids;
            return new string[0];
        }
        internal static void ReturnSpells(){
            if(!Withheld)return;
            foreach(var p in GameController.activePlayers)
                if(p!=null && taken.ContainsKey(p.playerID) && battle.TryGetValue(p.playerID,out var before))before.ApplyCards(p);
            taken.Clear();
        }
        internal static void Restore(){
            if(!RolledBack)return;
            foreach(var p in GameController.activePlayers)
                if(p!=null && battle.TryGetValue(p.playerID,out var loadout)){loadout.Apply(p,!p.IsDead,true);KeepTaken(p);}
            RolledBack=false;
        }
        internal static void Victory(){
            Restore();RestoreCards();carry.Clear();returned.Clear();
            var data=GameDataManager.gameData;
            if(data!=null && !TimeMedal.Earned)data.UpdateItemDataEntry(TimeMedal.Id,true);
            foreach(var p in GameController.activePlayers){
                if(p==null || p.inventory==null)continue;
                if(!TimeMedal.Has(p) && !p.inventory.IsFull)p.inventory.AddItem(TimeMedal.Id,true,true);
                carry[p.playerID]=new ElderLoadout(p);
            }
            if(data!=null)GameDataManager.Save(false);
        }
        private void Update(){
            if(Time.unscaledTime<next || LoadingScreen.loading || GameController.activePlayers==null)return;
            next=Time.unscaledTime+.25f;
            string scene=SceneManager.GetActiveScene().name;
            foreach(var p in GameController.activePlayers){
                if(p==null || p.inventory==null || p.health==null || p.IsDead || p.assignedSkills==null || p.assignedSkills.Length<4)continue;
                if(scene=="PlayerRoom" && carry.TryGetValue(p.playerID,out var loadout) && !returned.Contains(p.playerID) && p.assignedSkills[0]!=null){
                    loadout.Apply(p,false,false);returned.Add(p.playerID);
                    ChaosFlamePlugin.Log.LogInfo("Elder victory loadout restored at home.");
                }
                SpiritCourt.Sync(p);
                if(TimeMedal.Has(p) && p.GetComponent<MedalEscort>()==null)p.gameObject.AddComponent<MedalEscort>();
            }
        }
    }

    [HarmonyPatch(typeof(GameData),"SavePlayerData")]
    internal static class PreservePreRewindLoadout
    {
        private static bool Prefix()=>!ElderRun.RolledBack && !ElderRun.Practicing && !ElderRun.Withheld;
    }
}
