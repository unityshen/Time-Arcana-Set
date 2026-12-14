using System.Collections.Generic;
using UnityEngine;

namespace ChaosFlame
{
    internal sealed class StellarOrbits
    {
        private sealed class Planet
        {
            internal float radius, period, phase, diameter;
            internal Vector2 previous, velocity;
            internal SpriteRenderer body, moon;
            internal readonly Dictionary<Entity,float> nextHit=new Dictionary<Entity,float>();
        }
        internal static ElementType ElementFor(WorldKind kind)=>kind==WorldKind.Time?TimeBook.Element:Elements[(int)kind];
        private static readonly ElementType[] Elements={
            ElementType.Earth,ElementType.Fire,ElementType.Water,ElementType.Chaos,
            ElementType.Lightning,ElementType.Air
        };
        private static readonly float[] SpinSeconds={3.8f,2.85f,4.3f,3.55f,2.45f,3.2f,5.3f};
        private static readonly float[] Diameters={.69f,.88f,.96f,.99f,.83f,1.11f,1.05f};
        private readonly Planet[] bodies=new Planet[Diameters.Length];
        private readonly Player owner;
        private readonly bool empowered,infall;
        private readonly float reach;
        private readonly float power;

        internal StellarOrbits(Transform parent,float radius,Player caster,bool enhanced,bool ultimate,bool veiled,bool inward=false)
        {
            owner=caster;empowered=enhanced;infall=inward;reach=radius;
            power=(veiled?.5f:1f)*(enhanced?1.25f:1f)*(ultimate?1.35f:1f);
            for(int i=0;i<bodies.Length;i++){
                float orbit=radius*(.36f+.09f*i);
                var planet=new Planet{radius=orbit,period=10f*Mathf.Pow(orbit/(radius*.63f),1.5f),
                    phase=.35f-i*2.39f,diameter=Diameters[i]};
                planet.previous=Position(planet,parent.position,0);
                var kind=(WorldKind)i;
                planet.body=Place(parent,kind,planet.previous,planet.diameter);
                if(inward)planet.body.enabled=false;
                else if(kind==WorldKind.Ice || kind==WorldKind.Wind)
                    planet.moon=Place(parent,WorldKind.Moon,planet.previous,planet.diameter*.26f);
                bodies[i]=planet;
            }
        }

        private static SpriteRenderer Place(Transform parent,WorldKind kind,Vector2 where,float diameter)
        {
            var r=TimeSkillIds.Art(kind+" world",where,PlanetAtlas.Frame(kind,0),Color.white,diameter*48/26);
            r.transform.SetParent(parent,true);
            r.sortingLayerName="Overlay";r.sortingOrder=5;
            return r;
        }

        private static Vector2 Direction(float a)=>new Vector2(Mathf.Cos(a),Mathf.Sin(a));
        internal float RotationRate=1f;
        private static Vector2 Position(Planet p,Vector2 origin,float age)=>origin+Direction(p.phase+age*2*Mathf.PI/p.period)*p.radius;

        internal void Advance(Vector2 center,float age,float dt,List<Entity> targets,List<Entity> scenery,bool launch,System.Action<int,Vector2,Vector2,float> hazard=null)
        {
            for(int i=0;i<bodies.Length;i++){
                Planet p=bodies[i];
                // One staggered fall per element. Reuse the solar hit path without its outward launch.
                Vector2 pos;
                if(infall){
                    float t=(age-.18f-i*.79f)/4.55f;
                    if(t<0 || t>=1 || age>=9.85f){p.body.enabled=false;continue;}
                    float radius=Mathf.Lerp(reach,.45f,t);
                    pos=center+Direction(p.phase-.6f*t-2.9f*t*t*t)*radius;
                    if(!p.body.enabled){p.previous=pos;p.body.enabled=true;}
                    if(age>9.45f)p.body.color=new Color(1,1,1,Mathf.Clamp01((9.85f-age)*2.5f));
                    float scale=Mathf.SmoothStep(.12f,1,Mathf.Clamp01((radius-.5f)/1.8f));
                    p.body.transform.localScale=Vector3.one*(scale*p.diameter*48/26);
                }else{
                    if(!p.body.enabled)continue;
                    if(launch){
                        Vector2 radial=(p.previous-center).normalized;
                        p.velocity=(radial*.7f+new Vector2(-radial.y,radial.x)*.72f)*(10.5f-i*.6f);
                        p.nextHit.Clear();
                    }
                    pos=hazard==null && age>=9f?p.previous+p.velocity*dt:Position(p,center,age*RotationRate);
                    if(hazard==null && age>=9f && !Globals.CheckLine(p.previous,pos,ChaosCollisions.layerUpperWall)){
                        p.body.enabled=false;
                        if(p.moon!=null)p.moon.enabled=false;
                        continue;
                    }
                }
                p.body.transform.position=pos;
                WorldKind kind=(WorldKind)i;
                p.body.sprite=PlanetAtlas.Frame(kind,age/SpinSeconds[i]);
                if(p.moon!=null){
                    float moonAngle=p.phase+age*(i==2?2.85f:2.12f);
                    Vector2 offset=Direction(moonAngle);
                    p.moon.sortingOrder=offset.y<0?6:4;
                    offset.y*=.53f;
                    p.moon.transform.position=pos+offset*(p.diameter*.9f);
                }
                if(!infall && hazard==null && age>9.6f){
                    p.body.color=new Color(1,1,1,Mathf.Clamp01((10-age)*2.5f));
                    if(p.moon!=null)p.moon.color=p.body.color;
                }
                if(hazard!=null){
                    hazard(i,p.previous,pos,p.diameter*.5f+.3f);
                    p.previous=pos;continue;
                }
                foreach(var e in targets){
                    if(!TrialCombat.Target(owner,e) || (infall && e.GetComponent<SingularityCapture>()!=null) || !Contact(p,e,pos,age))continue;
                    ElementType element=kind==WorldKind.Time?TimeBook.Element:Elements[i];
                    var hit=new AttackInfo(AttackInfo.GetInfo(owner,owner.skillCategory,TimeIds.Genesis,empowered?2:1,false)){
                        entity=owner,gameObject=owner.gameObject,attackerPosition=pos,targetPosition=ChaosReturnOrb.Center(e),
                        damage=Mathf.RoundToInt((infall || age>=9?24:15)*power),isDamageOverride=true,elementType=element,
                        subElementType=element,canHitStun=false,knockbackMultiplier=0,
                        burnChance=kind==WorldKind.Fire?1:0,burnLevel=1,freezeChance=kind==WorldKind.Ice?1:0,
                        shockChance=kind==WorldKind.Storm?1:0,shockLevel=1,
                        chaosChance=kind==WorldKind.Chaos?1:0,chaosLevel=1};
                    e.health.TakeDamage(hit,owner,critPreCalculated:true);
                    if(e==null || e.health==null || e.health.CurrentHealthValue<=0)continue;
                    if(kind==WorldKind.Wind)OrbitalGale.Apply(e);
                    if(kind==WorldKind.Time)RiftBladeStunEffect.Apply(e,1f);
                    if(kind==WorldKind.Rock && e.GetComponent<ClockElderActor>()==null)
                        GravityPullUtility.TryPushDisplacement(e,center,1.8f);
                    SoundManager.PlayWithDistAndSPR("ImpactChaos",pos,.32f);
                }
                foreach(var prop in scenery)
                    if(SceneryHits.Valid(prop) && Contact(p,prop,pos,age))
                        SceneryHits.Hit(owner,prop,pos,TimeIds.Genesis,empowered?2:1,Mathf.RoundToInt(10*power));
                p.previous=pos;
            }
        }

        private static bool Contact(Planet p,Entity target,Vector2 pos,float age)
        {
            if(p.nextHit.TryGetValue(target,out float ready) && age<ready)return false;
            Vector2 at=ChaosReturnOrb.Center(target), delta=pos-p.previous;
            float t=Mathf.Clamp01(Vector2.Dot(at-p.previous,delta)/Mathf.Max(.000001f,delta.sqrMagnitude));
            Vector2 nearest=p.previous+t*delta;
            float range=p.diameter*.5f+.39f;
            if((nearest-at).sqrMagnitude>range*range || !Globals.CheckLine(nearest,at,ChaosCollisions.layerUpperWall))return false;
            p.nextHit[target]=age+1.2f;return true;
        }
    }


    internal sealed class OrbitalGale : MonoBehaviour
    {
        private Entity target;
        private float remaining;
        private readonly NumVarStatMod slow=new NumVarStatMod(TimeIds.Genesis+".Gale",-.4f,10,VarStatModType.LateMultiplicative);

        internal static void Apply(Entity actor,float seconds=2f)
        {
            if(actor.movement==null)return;
            var gale=actor.GetComponent<OrbitalGale>();
            if(gale==null){
                gale=actor.gameObject.AddComponent<OrbitalGale>();
                gale.target=actor;
                actor.movement.moveSpeedStat.AddMod(gale.slow);
            }
            gale.remaining=seconds;
        }
        private void Update(){
            if(!ChaosTimeStop.Active)remaining-=Time.deltaTime;
            if(remaining<=0)Destroy(this);
        }
        private void OnDisable(){
            if(target!=null && target.movement!=null)target.movement.moveSpeedStat.RemoveMod(slow);
            if(gameObject.activeInHierarchy==false)Destroy(this);
        }
    }
}
