using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace ChaosFlame
{
    public sealed class ChaosSpriteCharm:Item {public ChaosSpriteCharm(){ID=TimeRelics.SpiritChaos;}}
    public sealed class TimeSpriteCharm:Item {public TimeSpriteCharm(){ID=TimeRelics.SpiritTime;}}

    // A real ChargeFamiliar keeps the vanilla orbit, targeting, wind-up and impact.
    internal sealed class SpiritCourt:MonoBehaviour
    {
        internal const string Id="PersonalElementalSovereign";
        private static readonly Dictionary<int,int> tiers=new Dictionary<int,int>();
        private readonly Dictionary<int,ChargeFamiliar> pets=new Dictionary<int,ChargeFamiliar>();
        private Player owner;
        private readonly List<int> pending=new List<int>();
        private static readonly ElementType[] types={ElementType.Lightning,ElementType.Water,ElementType.Fire,
            ElementType.Air,ElementType.Earth,ElementType.Lightning,ElementType.Water};
        internal static void Unregister(){
            RunData.runStartEventHandlers-=tiers.Clear;
            RunData.runResetEventHandlers-=tiers.Clear;
        }
        internal static void Register(){
            RunData.runStartEventHandlers+=tiers.Clear;
            RunData.runResetEventHandlers+=tiers.Clear;
        }
        internal static void Upgrade(Player p){
            if(p==null || p.outfitID!=Id || TimeClone.IsClone(p))return;
            tiers.TryGetValue(p.playerID,out int n);
            tiers[p.playerID]=n+1;Sync(p);
        }
        internal static void Sync(Player p){
            if(p==null || p.inventory==null || TimeClone.IsClone(p))return;
            tiers.TryGetValue(p.playerID,out int n);
            int count=p.outfitID!=Id?0:2*Mathf.Max(p.outfitEnhanced?1:0,n);
            bool chaos=TimeRelics.Has(p,TimeRelics.SpiritChaos), time=TimeRelics.Has(p,TimeRelics.SpiritTime);
            var court=p.GetComponent<SpiritCourt>();
            if(court==null && count==0 && !chaos && !time)return;
            if(court==null)court=p.gameObject.AddComponent<SpiritCourt>();
            court.owner=p;
            if(LoadingScreen.loading || ChaosTimeStop.Active || p.playerSummonsList==null || p.hurtBoxTransform==null)return;
            var discard=court.pending;
            discard.Clear();
            foreach(var pair in court.pets)if(pair.Value==null || (pair.Key==-1?!chaos:pair.Key==-2?!time:pair.Key>=count))discard.Add(pair.Key);
            foreach(int k in discard)court.Remove(k);
            if(chaos)court.Add(-1,0);
            if(time)court.Add(-2,1);
            for(int i=0;i<count;i++)court.Add(i,i%types.Length);
        }
        private void Add(int slot,int type){
            if(pets.ContainsKey(slot) || ChargeFamiliar.Prefab==null)return;
            var f=Globals.ChaosInst<ChargeFamiliar>(ChargeFamiliar.Prefab,null,owner.transform.position,Quaternion.identity);
            pets[slot]=f;
            f.parentEntity=owner; f.parentTransform=owner.hurtBoxTransform;
            owner.playerSummonsList.Add(f.gameObject); f.doNotTargetList=owner.playerSummonsList;
            f.HandleElement(types[type]);
            if(f.movement!=null){
                f.movement.orbitRadius+=slot<0?.45f:Mathf.Min(1.7f,.22f*(slot/7));
                f.movement.orbitAngle+=Mathf.Repeat(slot*2.399963f,Mathf.PI*2);
            }
            if(type<2){
                var tag=f.gameObject.AddComponent<SpiritTouch>();
                tag.chrono=type==1;
                var color=tag.chrono?new Color(.68f,.52f,1):new Color(1,.25f,.83f);
                if(f.spriteRenderer!=null)f.spriteRenderer.color=color;
                if(f.spriteOutlineRenderer!=null){
                    f.spriteOutlineRenderer.color=color;
                    f.spriteOutlineRenderer.material.SetColor("_OutlineColor",color);
                }
                if(tag.chrono)f.attack.entityCollisionEventHandlers+=tag.OnCharge;
                var hit=f.attack.atkInfo;
                if(hit!=null){
                    hit.burnChance=hit.freezeChance=hit.shockChance=0;
                    hit.elementType=ElementType.Chaos;
                    hit.damage=10;hit.isDamageOverride=true;
                    hit.chaosChance=type==0?1:0;hit.chaosLevel=1;
                }
            }
        }
        private void Remove(int k){
            var f=pets[k];pets.Remove(k);
            if(f==null)return;
            if(owner!=null && owner.playerSummonsList!=null)owner.playerSummonsList.Remove(f.gameObject);
            Destroy(f.gameObject);
        }
        void OnDestroy(){foreach(int k in new List<int>(pets.Keys))Remove(k);}
    }

    [HarmonyPatch(typeof(TailorNpc),"HandleConditionalInteraction")]
    internal static class RepeatTailoring
    {
        static void Prefix(Player ___player,bool[] ___playerBuffed){
            if(___player!=null && ___player.outfitID==SpiritCourt.Id && ___playerBuffed!=null &&
                (uint)___player.playerID<(uint)___playerBuffed.Length)___playerBuffed[___player.playerID]=false;
        }
    }
    [HarmonyPatch(typeof(TailorNpc),"UpgradePlayerOutfit")]
    internal static class SpiritUpgrade
    {
        static void Postfix(Player ___player){
            if(___player!=null && ___player.outfitEnhanced)SpiritCourt.Upgrade(___player);
        }
    }
    internal sealed class SpiritTouch:MonoBehaviour {
        internal bool chrono;
        internal void OnCharge(Entity e){
            if(!chrono || !(e is Enemy) || e==null || e.health==null || e.health.invulnerable || e.health.CurrentHealthValue<=0)return;
            (e.GetComponent<SpiritPause>()??e.gameObject.AddComponent<SpiritPause>()).Pin(e);
        }
    }
    internal sealed class SpiritPause:MonoBehaviour
    {
        private Entity target;
        private float left;
        internal void Pin(Entity victim){
            target=victim;
            if(ChaosTimeStop.HoldActorIndividual(target,GetInstanceID(),false))left=1;
        }
        private void Update(){
            if(ChaosTimeStop.Active)return;
            left-=Time.deltaTime;
            if(left<=0 || target==null || target.health==null || target.health.CurrentHealthValue<=0)Destroy(this);
        }
        void OnDestroy(){ChaosTimeStop.ReleaseArea(target,GetInstanceID());}
    }
}
