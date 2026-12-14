using UnityEngine;
using System.Collections.Generic;

namespace ChaosFlame
{
    internal sealed partial class ClockElderTrial
    {
        private SpriteRenderer miniDial,star,limit;
        private readonly SpriteRenderer[] spokes=new SpriteRenderer[3];
        private static readonly float[] Spin={30,86,184},Span={1.74f,2.56f,3.12f};
        private float clockAge,skyAge;
        private bool black;
        internal bool HoldingCore=>sky!=null && black && active && isActiveAndEnabled;
        private readonly System.Collections.Generic.List<SingularityCapture> captured=new System.Collections.Generic.List<SingularityCapture>();
        private GameObject sky;
        private StellarOrbits orbits;
        private Evaporation radiation;
        private Sprite[] starFrames,edgeFrames;
        private System.Action<int,Vector2,Vector2,float> planetHit;
        private readonly Dictionary<Player,float> ejected=new Dictionary<Player,float>();
        internal void Ejected(Player p){ejected[p]=skyAge;}
        private void LayClock(Vector2 pos){
            EndClock();clockAge=0;
            miniDial=ElderArt.Part(transform,"Time compass",ClockElderArt.Dial,pos,6.64f,14,true);
            for(int i=0;i<3;i++){
                var h=spokes[i]=ElderArt.Part(miniDial.transform,"Needle",ClockElderArt.Hand,pos,Span[i],15+i,true);
                h.transform.localScale=new Vector3(Span[i],4.85f-i*.88f,1)/6.64f;
                h.color=i==1?new Color(.8f,.6f,1):Color.white;
            }
        }
        private void TickClock(float dt){
            if(miniDial==null)return;
            clockAge+=dt;
            for(int i=0;i<3;i++){
                var h=spokes[i];h.transform.rotation=Quaternion.Euler(0,0,90-120*i+Spin[i]*clockAge);
                Vector2 pos=miniDial.transform.position;
                if(clockAge>.32f)StrikeLine(pos,pos+(Vector2)h.transform.right*Span[i],.27f,HandDamage[i]);
            }
            if(clockAge>=4.6f)EndClock();
        }
        private void EndClock(){if(miniDial!=null)Destroy(miniDial.gameObject);miniDial=null;}
        private void OpenSky(bool collapse){
            EndSky();
            black=collapse;skyAge=0;nextFall=.35f;fallIndex=0;
            sky=new GameObject(collapse?"Last horizon":"First light");sky.transform.position=center;
            sky.transform.SetParent(transform,true);
            starFrames=ArcanaPixels.Frames(collapse?"Trial_Horizon":"Trial_Sun",240);
            edgeFrames=ArcanaPixels.Frames(collapse?"Trial_GravityReach":"Trial_SolarReach",24);
            star=ElderArt.Part(sky.transform,"Core",starFrames[0],center,collapse?7.8f:8.6f,21,true);
            limit=ElderArt.Part(sky.transform,"Outer limit",edgeFrames[0],center,28.8f,14,true);
            if(black){
                var motor=new GameObject("Radiation");motor.transform.position=center;motor.transform.SetParent(sky.transform,true);
                radiation=motor.AddComponent<Evaporation>();
            }else{
                orbits=new StellarOrbits(sky.transform,12.8f,null,false,false,false);
                orbits.RotationRate=1.24f*1.15f;
                if(planetHit==null)planetHit=PlanetStrike;
            }
            SoundManager.PlayWithDistAndSPR("ChaosBeamStart",center,.6f);
        }
        private readonly Dictionary<Player,float> solarContact=new Dictionary<Player,float>();
        // Median opaque disc radius in the 96 px atlas. Loop the mature disc before ejection.
        private static readonly float[] solarRadius={7,9,9,10,13,14,14,16,17,19,19,20,21,21,21,21,23,24,24,26,28,28,28,29,29};
        private float corona;
        private void SunContact(Player p,float d){
            if(d>corona || p.health.invulnerable || p.hurtBoxCollider==null || !p.hurtBoxCollider.enabled)return;
            if(solarContact.TryGetValue(p,out float due) && skyAge<due)return;
            solarContact[p]=(skyAge-due>.09f?skyAge:due)+.2f;
            var hit=SkyHit(p,d<=corona*.64f?10:7,ElementType.Fire);
            p.health.TakeDamage(hit,heart,critPreCalculated:true);
            Flash(p.transform.position,0,1.04f,.18f);
        }
        private AttackInfo SkyHit(Player p,int damage,ElementType kind){
            return new AttackInfo{entity=heart,gameObject=heart.gameObject,skillCategory=heart.skillCategory,
                skillID="ClockElderHazard",damage=damage,attackerPosition=center,targetPosition=p.transform.position,
                isDamageOverride=true,elementType=kind,subElementType=kind,canHitStun=false};
        }
        private void PlanetStrike(int id,Vector2 a,Vector2 b,float radius){
            ImpactWorld(id,a,b,radius);
        }
        private bool ImpactWorld(int id,Vector2 a,Vector2 b,float radius){
            bool landed=false;
            foreach(var p in GameController.activePlayers){
                if(p==null || p.IsDead || TimeSkillIds.SegmentDistance(p.transform.position,a,b)>radius)continue;
                if(nextHit.TryGetValue(p,out var at) && Time.time<at)continue;
                if(p.health.invulnerable || PlayerCoreFreeze.IsFrozen(p) || !p.hurtBoxCollider.enabled)continue;
                var kind=(WorldKind)id;
                var hit=SkyHit(p,black?50:30,StellarOrbits.ElementFor(kind));
                hit.attackerPosition=a;
                switch(kind){
                    case WorldKind.Fire: hit.burnChance=1;hit.burnLevel=1;break;
                    case WorldKind.Ice: hit.freezeChance=1;hit.freezeDuration=black?1f:1.5f;break;
                    case WorldKind.Storm: hit.shockChance=1;hit.shockLevel=1;break;
                    case WorldKind.Chaos: hit.chaosChance=1;hit.chaosLevel=1;break;
                }
                nextHit[p]=Time.time+.44f;
                int hp=p.health.CurrentHealthValue,shield=p.health.CurrentShieldValue;
                var prior=SolarAilment.Target;
                try{
                    SolarAilment.Target=black?null:p.dotManager;
                    p.health.TakeDamage(hit,heart,critPreCalculated:true);
                }finally{SolarAilment.Target=prior;}
                if(p.IsDead || (hp==p.health.CurrentHealthValue && shield==p.health.CurrentShieldValue))continue;
                landed=true;
                if(kind==WorldKind.Wind)OrbitalGale.Apply(p,black?2f:3f);
                if(kind==WorldKind.Time)Suspend(p,black?1f:1.5f);
                if(kind==WorldKind.Rock)GravityPullUtility.TryPushDisplacement(p,center,1.8f);
            }
            return landed;
        }
        private void TickSky(float dt){
            if(sky==null)return;
            skyAge+=dt;
            limit.sprite=edgeFrames[(int)(skyAge*13)%24];
            if(black){
                int key=(int)(skyAge*24);
                star.sprite=starFrames[key<206?key:96+(key-206)%110];
                captured.RemoveAll(x=>x==null || !x.Holding);
                TickInfall(dt);
            }else{
                int key=(int)(skyAge*24);
                if(key>=160)key=160+(int)Mathf.PingPong(key-160,25);
                star.sprite=starFrames[key];
                corona=.22f+8.6f/96*Mathf.Lerp(solarRadius[key/8],solarRadius[key/8+1],key%8/8f);
                orbits.Advance(center,skyAge,dt,null,null,false,planetHit);
            }
            foreach(var p in GameController.activePlayers){
                if(p==null || p.IsDead)continue;
                float d=Vector2.Distance(p.transform.position,center);
                if(d>12.8f || p.GetComponent<SingularityCapture>()!=null)continue;
                if(!black){
                    SunContact(p,d);
                    continue;
                }
                if(skyAge<.5f)continue;
                // Let the player regain control outside the core before restoring gravity.
                if(ejected.TryGetValue(p,out float outAt)){
                    if(skyAge-outAt<1f)continue;
                    ejected.Remove(p);
                }
                if(d<=1.45f && !p.health.invulnerable && p.GetComponent<RiftAssault>()==null){
                    var capture=SingularityCapture.Begin(null,p,center,this);
                    if(capture!=null){captured.Add(capture);continue;}
                }
                if(!PlayerCoreFreeze.IsFrozen(p))GravityPullUtility.TryPullStep(p,center,Mathf.Lerp(6,3,d/12.8f),dt);
            }
        }
        private void EndSky(){
            ClearFinales();
            foreach(var capture in captured)if(capture!=null)capture.Release();
            captured.Clear();solarContact.Clear();falling.Clear();ejected.Clear();
            if(sky!=null){
                if(black && phase==3 && !Alive(heart) && isActiveAndEnabled && !LoadingScreen.loading){
                    limit.enabled=false;
                    foreach(var child in sky.GetComponentsInChildren<SpriteRenderer>())if(child!=star)child.enabled=false;
                    StartCoroutine(Collapse(sky,star,starFrames,radiation));
                }else Destroy(sky);
            }
            sky=null;orbits=null;radiation=null;
        }
        // The bar is already empty. Keep the final flash visual during the interlude.
        private System.Collections.IEnumerator Collapse(GameObject root,SpriteRenderer core,Sprite[] frames,Evaporation mist){
            for(float age=0;age<.73f && root!=null;age+=Time.deltaTime){
                float t=age/.73f;
                core.sprite=frames[207+(int)(32*t)];
                mist.Advance(Mathf.Lerp(8.625f,10,t),Time.deltaTime);
                yield return null;
            }
            if(root==null)yield break;
            mist.Finish();
            Destroy(root);
        }
    }

    // Extend only the native effect just accepted by this planet's target. Do not edit shared stats.
    [HarmonyLib.HarmonyPatch(typeof(DoTManager),nameof(DoTManager.AddDot))]
    internal static class SolarAilment {
        internal static DoTManager Target;
        private static void Postfix(DoTManager __instance,DoTEffect __0){
            if(!ReferenceEquals(Target,__instance) || __0==null ||
                !(__0 is BurnDoTEffect || __0 is ShockDotEffect || __0 is ChaosDotEffect))return;
            if(__instance.dotDict.TryGetValue(__0.ID,out var effect) && effect!=null)
                effect.Refresh(Mathf.CeilToInt(effect.hitCount*1.5f),effect.damageInterval*1.5f);
        }
    }
}
