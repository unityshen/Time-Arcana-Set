using System.Collections.Generic;
using UnityEngine;

namespace ChaosFlame
{
    internal static class TimeIds
    {
        internal const string Anchor="PersonalTimeZeroStep", Borrow="PersonalTimeBorrow", Sand="PersonalTimeSand",
            Replay="PersonalTimeReplay", Dial="PersonalTimeCompass",
            Foresight="PersonalTimeForesightDash", D4C="PersonalTimeD4C",
            RiftBlade="PersonalSpaceRiftBladeBasic", BorrowPos="PersonalSpaceBorrowPosDash",
            MirrorDomain="PersonalSpaceMirrorDomain", Genesis="PersonalSpaceGenesis",
            FoldGate="PersonalSpaceFoldGate", FourD="PersonalSpaceFourD";
    }

    public sealed class TimeDialState : ChaosStandardState
    {
        internal TimeSkillGrowth Growth => TimeSkillGrowth.For(parent);
        public TimeDialState(FSM fsm,Player p):base(TimeIds.Dial,fsm,p){isMeleeSkill=true;}
        // LegendAPI builds five rows at most. Hands are parts of a spell, not skill levels.
        internal AttackInfo HandHit(int hand){
            bool enhanced=IsEmpowered;
            var hit=AttackInfo.GetInfo(parent,parent.skillCategory,TimeIds.Dial,enhanced?2:1,false);
            if(hand!=0){
                int power=hand==1?(enhanced?11:8):(enhanced?6:4);
                hit.damage=skillData.ApplyVarStatMod<int>(StatData.damageStr,power);
            }
            return hit;
        }
        protected override void Cast()
        {
            float radius=IsEmpowered?3.35f:2.8f;
            Vector2 pos=(Vector2)parent.transform.position+inputVector.normalized*1.5f;
            if(!Globals.CheckLine(parent.transform.position,pos,ChaosCollisions.layerAllWallAndObst))pos=parent.transform.position;
            TimeDial.Create(parent,pos,IsEmpowered?6:5,radius,this);
        }
    }

    internal sealed class TimeDial:MonoBehaviour
    {
        private const float BaseNormalRadius = 2.8f;
        private static readonly float[] Rates={30f,86f,184f}, Spans={0.53f,0.79f,0.96f};
        private static readonly Color[] Colors={new Color32(255,186,94,255),new Color32(186,144,255,255),new Color32(247,223,248,255)};
        private readonly Transform[] hands=new Transform[3];
        private readonly float[] angles={90f,-30f,-150f};
        private readonly Dictionary<Entity,float>[] immunity={new Dictionary<Entity,float>(),new Dictionary<Entity,float>(),new Dictionary<Entity,float>()};
        
        private readonly List<Entity> targets=new List<Entity>();
        private Transform face; private float initialRadius; private float radius,elapsed,duration;
        private Player caster; private TimeDialState skill;
        internal static GameObject Create(Player p,Vector2 center,float seconds,float radius,TimeDialState state)
        {
            var go=new GameObject("时间罗盘");go.transform.position=center;
            var dial=go.AddComponent<TimeDial>();dial.radius=radius;dial.duration=seconds;dial.caster=p;dial.skill=state;
            dial.initialRadius=radius;var face=dial.face=dial.Part("face",Color.white,0);face.localScale=Vector3.one*(2*radius);
            if(ElderContrast.Hostile(p))ElderContrast.Ring(face,2.1f*radius);
            for(int i=0;i<3;i++)
            {
                dial.hands[i]=dial.Part("hand",Colors[i],i+1);
                dial.hands[i].localScale=new Vector3(radius*Spans[i],Mathf.Clamp(radius*0.23f,0.6f,1.5f)*(1-i*0.19f),1);
                dial.hands[i].localRotation=Quaternion.Euler(0f,0f,dial.angles[i]);
            }
            return go;
        }
        private Transform Part(string sprite,Color color,int order)
        {
            var part=new GameObject(sprite);part.transform.SetParent(transform,false);
            var sr=part.AddComponent<SpriteRenderer>();sr.sprite=TimeArt.Sprite(sprite);
            sr.sortingLayerName="FloorDoodad2";sr.sortingOrder=20+order;sr.color=color;return part.transform;
        }
        private void FixedUpdate()
        {
            if(caster==null || caster.health==null || caster.health.CurrentHealthValue<=0){Destroy(gameObject);return;}
            if(ChaosTimeStop.Active)return;
            float size=initialRadius*(1f+.01f*skill.Growth.ArcanaKills)*(TimeRelics.Has(caster,TimeRelics.Gear)?1.35f:1f);
            var camera=Camera.main;
            if(camera!=null && camera.orthographic)
            {
                Vector2 delta=(Vector2)transform.position-(Vector2)camera.transform.position;
                float y=camera.orthographicSize;
                size=Mathf.Min(size,new Vector2(Mathf.Abs(delta.x)+y*camera.aspect,Mathf.Abs(delta.y)+y).magnitude);
            }
            if(!Mathf.Approximately(size,radius))
            {
                radius=size;face.localScale=Vector3.one*(2f*size);
                for(int i=0;i<3;i++)hands[i].localScale=new Vector3(size*Spans[i],Mathf.Clamp(size*.23f,.6f,1.5f)*(1-i*.19f),1);
            }
            elapsed+=Time.fixedDeltaTime;
            if(elapsed>=duration){Destroy(gameObject);return;}
            targets.Clear();
            if(GameController.enemies!=null)
                foreach(var go in TimeCloneHooks.EnemiesOf(caster)) if(go!=null){var e=Entity.GetEntityFromObject(go);if(e!=null&&!targets.Contains(e))targets.Add(e);}

            SceneryHits.Collect(targets,transform.position,radius);
            // Larger compasses turn more slowly and hit harder.
            float absScale=Mathf.Max(1f,radius/BaseNormalRadius);
            float growthScale=Mathf.Max(1f,radius/initialRadius);
            float speedFactor=Mathf.Clamp(1f/Mathf.Pow(absScale,0.75f),0.22f,1f);
            float damageFactor=1f+(growthScale-1f)*1.5f;
            float hitCooldown=Mathf.Clamp(0.8f/Mathf.Sqrt(speedFactor),0.8f,1.45f);

            for(int i=0;i<3;i++)
            {
                float rate=Rates[i]*speedFactor;
                angles[i]-=rate*Time.fixedDeltaTime;
                hands[i].localRotation=Quaternion.Euler(0,0,angles[i]);
                if(elapsed<0.15f)continue;
                Vector2 dir=hands[i].right, center=transform.position;
                foreach(var e in targets)
                {
                    if(e==null||e.health==null||e.health.CurrentHealthValue<=0||e.health.invulnerable||e.hurtBoxCollider==null||!e.hurtBoxCollider.isActiveAndEnabled)continue;
                    if(immunity[i].TryGetValue(e,out float until)&&elapsed<until)continue;
                    Vector2 at=e.hurtBoxCollider.bounds.center,delta=at-center;
                    Vector2 nearest=center+dir*Mathf.Clamp(Vector2.Dot(delta,dir),0,radius*Spans[i]);
                    float width=Mathf.Clamp(e.hurtBoxCollider.bounds.extents.x,0.20f,0.65f)+0.12f;
                    if((nearest-at).sqrMagnitude>width*width)continue;
                    if(!Globals.CheckLine(center,at,e is Destructible?ChaosCollisions.layerUpperWall:ChaosCollisions.layerUpperWallAndObst))continue;
                    immunity[i][e]=elapsed+hitCooldown;
                    AttackInfo hit=skill.HandHit(i);
                    hit.damage=Mathf.Max(1,Mathf.RoundToInt(hit.damage*damageFactor));
                    hit.attackerPosition=center;hit.targetPosition=at;
                    if(e is Destructible)SceneryHits.Hit(caster,e,center,TimeIds.Dial,hit.skillLevel,hit.damage,hit);
                    else e.health.TakeDamage(hit,caster);

                }
            }
        }
    }
}

