using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace ChaosFlame
{
    public sealed class ChronoBeads:Item
    {
        internal int Pieces=1;
        internal static string SetLabel => TextManager.currentLanguage == ChaosLang.Chinese ? "时碾星环套装" : "Chrono Astral Ring Set";
        public ChronoBeads(){ID=TimeRelics.Bead;notForSale=true;}
        protected override string ExtraInfo => TextManager.currentLanguage == ChaosLang.Chinese
            ? "时碾星环套装 ×" + Pieces + " · 每次攻击额外发射" + Pieces + "颗球"
            : "Chrono Astral Ring Set x" + Pieces + " · Fires +" + Pieces + (Pieces == 1 ? " extra orb" : " extra orbs");
        internal static int Count(Player p)
        {
            Item item;
            return p!=null && p.inventory!=null && p.inventory.itemDict.TryGetValue(TimeRelics.Bead,out item) && item is ChronoBeads beads ? beads.Pieces:0;
        }
    }
    // Native drops carry one ID each. Detach exactly one piece and allow it to rejoin a held stack.
    [HarmonyPatch(typeof(Inventory),nameof(Inventory.DropItem))]
    internal static class DropBeadPiece
    {
        private static readonly FieldInfo selected=AccessTools.Field(typeof(Inventory),"currentItem");
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> code)
        {
            foreach(var op in code)
            {
                if(op.Calls(AccessTools.Method(typeof(Inventory),nameof(Inventory.RemoveItem))))
                {
                    op.opcode=OpCodes.Call;
                    op.operand=AccessTools.Method(typeof(DropBeadPiece),nameof(Detach));
                }
                yield return op;
            }
        }
        static bool Detach(Inventory inventory,string id,bool force,bool notice)
        {
            if(id==TimeRelics.Bead && inventory.GetItem(id) is ChronoBeads beads && beads.Pieces>1)
            {
                selected.SetValue(inventory,beads);
                beads.Pieces--;
                return true;
            }
            return inventory.RemoveItem(id,force,notice);
        }
    }
    [HarmonyPatch(typeof(ItemDrop),"OnTriggerStay2D")]
    internal static class GroundBeadPrompt
    {
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> code)
        {
            foreach(var op in code)
            {
                if(op.Calls(AccessTools.Method(typeof(Inventory),nameof(Inventory.ContainsItem))))
                {
                    op.opcode=OpCodes.Call;
                    op.operand=AccessTools.Method(typeof(GroundBeadPrompt),nameof(Duplicate));
                }
                yield return op;
            }
        }
        static bool Duplicate(Inventory inventory,string id)=>id!=TimeRelics.Bead && inventory.ContainsItem(id);
    }
    [HarmonyPatch(typeof(Inventory),nameof(Inventory.AddItem),new[]{typeof(Item),typeof(bool),typeof(bool)})]
    internal static class CollectBeadPiece
    {
        static bool Prefix(Inventory __instance,Item givenItem,ref bool __result)
        {
            if(!(givenItem is ChronoBeads incoming) || !(__instance.GetItem(TimeRelics.Bead) is ChronoBeads held))return true;
            held.Pieces+=incoming.Pieces;__result=true;return false;
        }
    }
    internal sealed class TimeCardPurchase:MonoBehaviour { internal bool Busy; }
    internal sealed class BeadShelf:MonoBehaviour
    {
        internal bool Sold;
        internal bool Busy;
        private ItemStoreItem item;
        private int shown=-1;
        private bool gem;
        internal void Refresh()
        {
            if(Sold || Busy)return;
            if(item==null)item=GetComponent<ItemStoreItem>();
            if(item==null || item.priceMarker==null)return;
            int price=item.Cost;
            bool useGem=item.ID!=TimeRelics.Bead || Player.goldWallet.balance<price;
            if(shown==price && gem==useGem)return;
            gem=useGem;shown=price;
            item.priceMarker.PlatinumMarker=useGem;
            item.priceMarker.SetText(price.ToString());
        }
        void LateUpdate(){
            if(item!=null && item.ID==TimeRelics.Bead && (Player.goldWallet.balance<shown)!=gem)Refresh();
        }
    }
    internal static class TimeShop
    {
        private static int bought;
        internal static int Price => bought>=27?int.MaxValue:25<<bought;
        internal static void Register(){RunData.runResetEventHandlers+=Reset;RunData.runStartEventHandlers+=Reset;}
        private static void Reset(){bought=0;}
        internal static bool Equipped(Player p,bool crush=false)
        {
            if(!crush)return TimeMedal.Has(p);
            if(p==null || p.assignedSkills==null)return false;
            foreach(var s in p.assignedSkills)if(s!=null && s.skillID==ChaosFlamePlugin.BasicId)return true;
            return false;
        }
        internal static bool Party(bool crush=false)
        {
            if(GameController.activePlayers==null)return false;
            foreach(var p in GameController.activePlayers)if(Equipped(p,crush))return true;
            return false;
        }
        internal static bool Allowed(string id)
        {
            if(id==TimeMedal.Id)return false;
            if(!TimeRewards.IsRelic(id))return !TimeBook.IsTimeSkill(id) || TimeRewards.Available(id);
            if(!TimeRewards.Available(id))return false;
            switch(id){
                case TimeRelics.Debt: case TimeRelics.Bead:return Party(true);
                case TimeRelics.Gear:return Party(true)||Using(TimeIds.Dial);
                case TimeRelics.Pendulum:return Using(TimeIds.Anchor);
                case TimeRelics.Glass:return Using(TimeIds.Sand);
                case TimeRelics.Spring:return Using(TimeIds.Borrow);
                case TimeRelics.Backward:return Using(TimeIds.Replay);
                case TimeRelics.Spool: case TimeRelics.Hilt:return Using(TimeIds.RiftBlade);
                case TimeRelics.Ember: case TimeRelics.Veil:return Using(TimeIds.Genesis);
                case TimeRelics.Lens:return Using(TimeIds.Foresight);
                case TimeRelics.Knot:return Using(TimeIds.BorrowPos);
                default:return true;
            }
        }
        private static bool Using(string id)
        {
            if(GameController.activePlayers!=null)
                foreach(var p in GameController.activePlayers)
                    if(p!=null && p.assignedSkills!=null)
                        foreach(var s in p.assignedSkills)if(s!=null && s.skillID==id)return true;
            return false;
        }
        internal static float BeadChance(bool chrono)=>chrono?.45f:0f;
        private static Component ShopOwner(ItemStoreItem shelf)
        {
            if(shelf.parentNpc!=null)return shelf.parentNpc;
            var room=shelf.GetComponentInParent<Room>();
            if(room!=null)return room;
            return shelf.transform.parent;
        }
        private static bool HasTwoOffers(ItemStoreItem shelf)
        {
            Component owner=ShopOwner(shelf);
            int count=0;
            foreach(var other in ItemStoreItem.currentItems)
            {
                if(other==null || other==shelf || other.ID!=TimeRelics.Bead || !other.isActiveAndEnabled ||
                    other.gameObject.scene!=shelf.gameObject.scene || ShopOwner(other)!=owner)continue;
                var marker=other.GetComponent<BeadShelf>();
                if(marker!=null && !marker.Sold && ++count==2)return true;
            }
            return false;
        }
        // This is the first draw for an ordinary gold shelf, before the native 3% set-piece roll.
        [HarmonyPatch(typeof(ItemStoreItem),nameof(ItemStoreItem.GetCombinedID))]
        private static class BeadOffer
        {
            private static bool Prefix(ItemStoreItem __instance,bool findCursed,ref string __result)
            {
                if(findCursed || __instance.usePlatinumCost || __instance.cursedOnly ||
                    !Allowed(TimeRelics.Bead) || HasTwoOffers(__instance) || UnityEngine.Random.value>=BeadChance(Party(true)))return true;
                __result=TimeRelics.Bead;
                return false;
            }
        }
        // Includes combined-item rolls and stock supplied by other shop hooks.
        private static string EquipmentFilter(string id)
        {
            return !string.IsNullOrEmpty(id) && !Allowed(id) ? string.Empty : id;
        }
        private static string RollItem(float curse,bool hub)
        {
            return FilterDraw(()=>LootManager.GetAvailableItemID(curse,hub));
        }
        private static string RollLocked()=>FilterDraw(LootManager.GetLockedItemID);
        private static string RollSkill(bool locked,bool signature)=>FilterDraw(()=>LootManager.GetSkillID(locked,signature),signature);
        private static readonly FieldInfo[] pools=Array.ConvertAll(new[]{"availableItemIDList","lockedItemIDList","lockedSkillList","availableSkillList","lockedSigList"},n=>AccessTools.Field(typeof(LootManager),n));
        // Reinsert rejected entries in their original pools so changing equipment later in the run works.
        private static string FilterDraw(Func<string> draw,bool allowSignatureOnly=true)
        {
            var skipped=new List<KeyValuePair<List<string>,string>>();
            var before=new List<List<string>>();
            try
            {
                foreach(var f in pools){
                    var current=f?.GetValue(null) as List<string>;
                    before.Add(current==null?new List<string>():new List<string>(current));
                }
                int attempts=1;
                foreach(var list in before)attempts+=list.Count;
                while(attempts-->0)
                {
                    string id=draw();
                    if(string.IsNullOrEmpty(id) || (id!=TimeRelics.Bead && Allowed(id) && (allowSignatureOnly || !SignatureCards.Only(id))))return id;
                    for(int i=0;i<pools.Length;i++)
                    {
                        var pool=pools[i]?.GetValue(null) as List<string>;
                        if(pool==null)continue;
                        if(before[i].Contains(id) && !pool.Contains(id))skipped.Add(new KeyValuePair<List<string>,string>(pool,id));
                    }
                }
                return string.Empty;
            }
            finally{foreach(var pair in skipped)if(!pair.Key.Contains(pair.Value))pair.Key.Add(pair.Value);}
        }
        [HarmonyPatch]
        private static class Stock
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(ItemStoreItem),"Start");
                yield return AccessTools.Method(typeof(SkillStoreItem),"SetSkillIDFromList");
            }
            static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> code)
            {
                foreach(var op in code)
                {
                    if(op.Calls(AccessTools.Method(typeof(ItemStoreItem),nameof(ItemStoreItem.GetCombinedID)))){
                        yield return op;
                        yield return new CodeInstruction(OpCodes.Call,AccessTools.Method(typeof(TimeShop),nameof(EquipmentFilter)));
                        continue;
                    }
                    if(op.operand is MethodInfo m && m.DeclaringType==typeof(LootManager))
                    {
                        string name=m.Name=="GetAvailableItemID"?nameof(RollItem):m.Name=="GetLockedItemID"?nameof(RollLocked):m.Name=="GetSkillID"?nameof(RollSkill):null;
                        if(name!=null)op.operand=AccessTools.Method(typeof(TimeShop),name);
                    }
                    yield return op;
                }
            }
        }
        [HarmonyPatch(typeof(SkillStoreItem),"SetSkillIDFromList")]
        private static class GuaranteedBasicUpgrade
        {
            static bool Prefix(SkillStoreItem __instance,List<SkillStoreItem> ___currentSkills,List<string> ___currentSkillIDs,
                ref bool ___isOwnedEmpowered,ref bool __result)
            {
                if(!__instance.isEmpowered || __instance.usePlatinumCost || __instance.isShufflerItem || __instance.signatureOnly)return true;
                foreach(var card in ___currentSkills)
                    if(card!=null && card.isEmpowered && card.skillID==ChaosFlamePlugin.BasicId &&
                        card.transform.parent==__instance.transform.parent && !card.isShufflerItem)return true;
                foreach(var player in GameController.activePlayers)
                {
                    var basic=player?.GetBasicSkill();
                    if(basic==null || basic.skillID!=ChaosFlamePlugin.BasicId || basic.IsEmpowered)continue;
                    __instance.skillID=basic.skillID;___isOwnedEmpowered=true;
                    if(!___currentSkillIDs.Contains(basic.skillID))___currentSkillIDs.Add(basic.skillID);
                    __result=true;return false;
                }
                return true;
            }
        }
        private static bool GemCard(SkillStoreItem card)=>!card.isShufflerItem && TimeBook.IsTimeSkill(card.skillID);
        private const int TimeCardCost=25;
        // usePlatinumCost is the plaza unlock path. Dungeon relics must still go into the inventory.
        private static bool GemRelic(ItemStoreItem item) =>
            !item.usePlatinumCost && !item.cursedOnly && item.ID!=TimeRelics.Bead && TimeRewards.IsRelic(item.ID);
        private static bool ChargeGems(StoreItem item,Player player)
        {
            int cost=item.Cost;
            if(cost<=0 || Player.platWallet.balance<cost || !Player.platWallet.Withdraw(cost)){
                SoundManager.PlayAudio("MenuError");return false;
            }
            SoundManager.PlayAudio("MenuBuy");
            if(item.priceMarker!=null)item.priceMarker.SetText("x");
            item.AnnounceBuyEvent(player,item);
            return true;
        }
        [HarmonyPatch(typeof(SkillStoreItem),"Initialize")]
        private static class SkillPrice
        {
            static void Prefix(SkillStoreItem __instance)
            {
                if(SignatureCards.Only(__instance.skillID))__instance.signatureOnly=true;
                if(!GemCard(__instance))return;
                __instance.isOnSale=false;
                if(__instance.priceMarker!=null)__instance.priceMarker.PlatinumMarker=true;
            }
        }
        [HarmonyPatch(typeof(StoreItem),nameof(StoreItem.Cost),MethodType.Getter)]
        private static class DisplayedPrice
        {
            static void Postfix(StoreItem __instance,ref int __result)
            {
                if(__instance is SkillStoreItem card && GemCard(card))__result=TimeCardCost;
                else if(__instance is ItemStoreItem relic){
                    if(GemRelic(relic))__result=TimeCardCost;
                    else if(relic.ID==TimeRelics.Bead && relic.GetComponent<BeadShelf>()!=null)__result=Price;
                    if(__result>0 && !relic.cursedOnly && Party())__result=__result/2+__result%2;
                }
            }
        }
        [HarmonyPatch(typeof(ItemStoreItem),nameof(ItemStoreItem.AnnounceSpawnEvent))]
        private static class RelicDisplay
        {
            static void Prefix(ItemStoreItem __instance,string ___itemID)
            {
                if(__instance.cursedOnly || __instance.usePlatinumCost || !TimeRewards.IsRelic(___itemID))return;
                var shelf=__instance.GetComponent<BeadShelf>()??__instance.gameObject.AddComponent<BeadShelf>();
                shelf.Refresh();
            }
        }
        [HarmonyPatch(typeof(SkillStoreItem),nameof(SkillStoreItem.Buy))]
        private static class BuySkill
        {
            static bool Prefix(SkillStoreItem __instance,Player player,ref bool __result,out TimeCardPurchase __state)
            {
                __state=null;
                if(!TimeBook.IsTimeSkill(__instance.skillID))return true;
                bool eligible=player!=null && (TimeRewards.Available(__instance.skillID) ||
                    (__instance.isEmpowered && player.HasSkill(__instance.skillID)));
                if(eligible && !GemCard(__instance))return true;
                var purchase=__instance.GetComponent<TimeCardPurchase>();
                if(!eligible || (purchase!=null && purchase.Busy) || Player.platWallet.balance<TimeCardCost)
                {
                    __result=false;SoundManager.PlayAudio("MenuError");return false;
                }
                __state=purchase??__instance.gameObject.AddComponent<TimeCardPurchase>();
                __state.Busy=true;
                return true;
            }
            static void Postfix(bool __result,TimeCardPurchase __state)
            {
                if(__state!=null && !__result)__state.Busy=false;
            }
            // Keep native pickup, empowerment, sounds and shop events. Only replace the dungeon payment.
            static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> code)
            {
                var original=AccessTools.Method(typeof(StoreItem),nameof(StoreItem.Buy));
                foreach(var op in code)
                {
                    if(op.Calls(original))op.operand=AccessTools.Method(typeof(BuySkill),nameof(Pay));
                    yield return op;
                }
            }
            static bool Pay(SkillStoreItem card,Player player)
            {
                if(!GemCard(card))return NativeCheckout.Pay(card,player);
                return ChargeGems(card,player);
            }
        }
        [HarmonyPatch(typeof(StoreItem),nameof(StoreItem.Buy))]
        private static class NativeCheckout
        {
            [HarmonyReversePatch]
            internal static bool Pay(StoreItem instance,Player givenPlayer){throw new NotImplementedException();}
        }
        // Eligibility belongs to stock generation. Equipment can change while a shelf is live.
        [HarmonyPatch(typeof(ItemStoreItem),nameof(ItemStoreItem.Buy))]
        private static class BuyRelic
        {
            static bool Prefix(ItemStoreItem __instance,Player player,string ___itemID,ref bool __result)
            {
                if(___itemID==TimeMedal.Id){__result=false;return false;}
                if(__instance.usePlatinumCost || __instance.cursedOnly || !TimeRewards.IsRelic(___itemID))return true;
                __result=false;
                var shelf=__instance.GetComponent<BeadShelf>()??__instance.gameObject.AddComponent<BeadShelf>();
                if(shelf.Sold || shelf.Busy)return false;
                bool ring=___itemID==TimeRelics.Bead;
                if(player==null || player.inventory==null || (!ring && player.inventory.ContainsItem(___itemID))){
                    __instance.PlayDenyBuyEffects();return false;
                }
                shelf.Refresh();
                int cost=__instance.Cost;
                Wallet wallet=ring && Player.goldWallet.balance>=cost?(Wallet)Player.goldWallet:Player.platWallet;
                if(cost<=0 || wallet.balance<cost){__instance.PlayDenyBuyEffects();return false;}
                shelf.Busy=true;
                bool paid=false;
                try {
                    var item=Item.CreateItem(___itemID);
                    if(item==null || !(paid=wallet.Withdraw(cost)) || !player.inventory.AddItem(item,true,false)){
                        __instance.PlayDenyBuyEffects();return false;
                    }
                    shelf.Sold=__result=true;
                    if(ring){
                        bought++;
                        foreach(var other in ItemStoreItem.currentItems)
                            if(other!=null && other.ID==TimeRelics.Bead)other.GetComponent<BeadShelf>()?.Refresh();
                    }
                    RunData.reqItemStoreFound=true;
                    UnityEngine.Object.Destroy(__instance.gameObject);
                    SoundManager.PlayAudio("MenuBuy");
                    if(__instance.priceMarker!=null)__instance.priceMarker.SetText("x");
                    __instance.AnnounceBuyEvent(player,__instance);
                } finally {
                    if(paid && !shelf.Sold)wallet.Deposit(cost);
                    shelf.Busy=false;
                }
                return false;
            }
        }
    }
}
