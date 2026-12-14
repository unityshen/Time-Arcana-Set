using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace ChaosFlame
{
    public sealed class TimeMedal:Item
    {
        internal const string Id="TimeElderMedal";
        public TimeMedal(){ID=Id;notForSale=true;}
        internal static bool Earned=>GameDataManager.gameData!=null && GameDataManager.gameData.CheckItemDataEntry(Id);
        internal static bool Has(Player p)=>p!=null && p.inventory!=null && p.inventory.ContainsItem(Id);
        internal static bool Complete(Player p){
            int count=0;
            foreach(var slot in p.assignedSkills){
                if(slot==null)continue;
                if(!TimeBook.IsTimeSkill(slot.skillID))return false;
                count++;
            }
            return count>=4;
        }
        private static Sprite badge;
        internal static Sprite Icon(){
            if(badge!=null)return badge;
            var tex=new Texture2D(24,24,TextureFormat.RGBA32,false){filterMode=FilterMode.Point};
            var pixels=new Color32[576];
            for(int y=0;y<24;y++)for(int x=0;x<24;x++){
                float u=x-11.5f,v=y-10.5f;
                float d=Mathf.Sqrt(u*u+v*v);
                Color32 color=default(Color32);
                if(v>6 && Mathf.Abs(u)<5)color=new Color32(114,63,151,255);
                if(d<10)color=new Color32(44,30,67,255);
                if(d>7 && d<9)color=new Color32(201,154,99,255);
                if(d<7)color=new Color32(91,53,130,255);
                if(Mathf.Abs(v)<=5 && (Mathf.Abs(u)<Mathf.Abs(v)*.72f+.4f || Mathf.Abs(v)>4 && Mathf.Abs(u)<5))
                    color=new Color32(233,207,246,255);
                pixels[y*24+x]=color;
            }
            tex.SetPixels32(pixels);tex.Apply();
            return badge=Sprite.Create(tex,new Rect(0,0,24,24),Vector2.one*.5f,24);
        }
    }

    internal sealed class MedalEscort:MonoBehaviour
    {
        private readonly TimeClone[] pair=new TimeClone[2];
        private NevesAura flame;
        private Player owner;
        private float nextCheck;
        private void Awake(){owner=GetComponent<Player>();}
        private void Update(){
            if(Time.time<nextCheck || LoadingScreen.loading)return;
            nextCheck=Time.time+.4f;
            if(owner==null || owner.IsDead || !TimeMedal.Has(owner)){Destroy(this);return;}
            if(TimeWardrobe.Wearing(owner) && flame==null && owner.spriteRenderer!=null){
                flame=NevesAura.Create(owner,owner.spriteRenderer.transform,ElementType.Chaos);
                flame.SetStatus(true);
                foreach(var r in flame.GetComponentsInChildren<SpriteRenderer>())r.color=new Color(.79f,.51f,1,.82f);
            }else if(!TimeWardrobe.Wearing(owner) && flame!=null)Destroy(flame.gameObject);
            if(!TimeMedal.Complete(owner) || ClockElderTrial.Rewinding){Clear();return;}
            for(int i=0;i<2;i++){
                if(pair[i]!=null)continue;
                var pos=(Vector2)owner.transform.position+new Vector2(i==0?-1:1,.45f);
                if(!ChaosPlazaElders.IsWalkableFloor(pos))pos=owner.transform.position;
                var opts=new TimeCloneOptions{Flank=i==0?-1:1,SkipRelics=true,NoOverdrive=true,Untargetable=true,IsD4C=true,
                    DamageScale=.25f,CustomTint=new Color(.75f,.54f,1,.55f)};
                pair[i]=TimeClone.SpawnConfigured(owner,pos,false,100,opts);
            }
        }
        private void Clear(){
            for(int i=0;i<pair.Length;i++){
                if(pair[i]!=null)pair[i].Despawn();
                pair[i]=null;
            }
        }
        private void OnDisable(){Clear();if(flame!=null)Destroy(flame.gameObject);}
    }

    [HarmonyPatch(typeof(BossRoomEventHandler),nameof(BossRoomEventHandler.BossOutro))]
    internal static class CouncilGift
    {
        private static void Postfix(BossRoomEventHandler __instance,Boss ___boss,Vector3 ___bossSpawnPosition){
            if(__instance is FinalBossRoomEventHandler || ___boss is FinalBoss ||
                __instance.GetComponent<TimeRewardPaid>()!=null || !TimeShop.Party())return;
            __instance.gameObject.AddComponent<TimeRewardPaid>();
            var pool=ChaosFlamePlugin.SkillIds.Where(TimeBook.IsTimeSkill).ToArray();
            if(pool.Length==0)return;
            var where=___boss!=null?___boss.transform.position:___bossSpawnPosition;
            LootManager.DropSkill(where+Vector3.right*1.35f,1,pool[Random.Range(0,pool.Length)]);
        }
    }
}
