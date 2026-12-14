using System;
using System.Collections.Generic;
using UnityEngine;

namespace ChaosFlame
{
    // Scenery receives a physical hit through Health; it is never added to the enemy faction.
    internal static class SceneryHits
    {
        private static readonly int SceneryMask=LayerMask.GetMask("Destructible","Enemy","Default","Obstacle");
        private static Collider2D[] colliders=new Collider2D[48];
        private static readonly Stack<List<Entity>> buffers=new Stack<List<Entity>>();
        internal static bool Valid(Entity e)
        {
            // A destroyed Unity component still passes a CLR type check until the cached scan expires.
            if(e==null || !(e is Destructible prop) || prop.destroyed || !e.gameObject.activeInHierarchy)return false;
            var box=e.hurtBoxCollider;
            var hp=e.health;
            return box!=null && box.isActiveAndEnabled && hp!=null && !hp.invulnerable && hp.CurrentHealthValue>0;
        }
        internal static void Collect(List<Entity> dest,Vector2 center,float radius)
        {
            int count;
            while((count=Physics2D.OverlapCircleNonAlloc(center,radius,colliders,SceneryMask))==colliders.Length)
                Array.Resize(ref colliders,colliders.Length*2);
            for(int i=0;i<count;i++){
                var col=colliders[i];colliders[i]=null;
                if(col==null)continue;
                var prop=col.GetComponentInParent<Destructible>();
                if(Valid(prop) && !dest.Contains(prop))dest.Add(prop);
            }
        }
        internal static Entity AimedProp(Vector2 origin,Vector2 direction,float reach)
        {
            var group=buffers.Count==0?new List<Entity>():buffers.Pop();
            try{
                Collect(group,origin+direction*reach*.5f,reach*.5f+.5f);
                Entity result=null;float nearest=reach;
                foreach(var prop in group){
                    Bounds box=prop.hurtBoxCollider.bounds;box.Expand(new Vector3(.18f,.18f,.5f));
                    var ray=new Ray(new Vector3(origin.x,origin.y,box.center.z),direction);
                    float d;
                    if(box.Contains(ray.origin))d=0;
                    else if(!box.IntersectRay(ray,out d))continue;
                    if(d>=0 && d<=nearest && Globals.CheckLine(origin,origin+direction*d,ChaosCollisions.layerUpperWall)){nearest=d;result=prop;}
                }
                return result;
            }finally{group.Clear();buffers.Push(group);}
        }
        internal static bool Strike(Player caster,Vector2 from,Vector2 to,float width,string skill,int level,int damage,
            HashSet<Entity> struck=null,bool firstOnly=false,AttackInfo template=null,Vector2? sightFrom=null)
        {
            var group=buffers.Count==0?new List<Entity>():buffers.Pop();
            try{
                Vector2 travel=to-from;
                float length=travel.magnitude;
                Collect(group,(from+to)*.5f,length*.5f+width);
                Entity nearest=null;float best=float.MaxValue;bool any=false;
                foreach(var e in group){
                    if(!Valid(e) || (struck!=null && struck.Contains(e)))continue;
                    var bounds=e.hurtBoxCollider.bounds;
                    Vector2 point=bounds.ClosestPoint(from);
                    if(!Globals.CheckLine(sightFrom??from,point,ChaosCollisions.layerUpperWall))continue;
                    float distance=0;
                    if((point-from).sqrMagnitude>width*width){
                        if(length<=.001f)continue;
                        bounds.Expand(new Vector3(width*2,width*2,1));
                        var ray=new Ray(new Vector3(from.x,from.y,bounds.center.z),travel.normalized);
                        if(!bounds.IntersectRay(ray,out distance) || distance>length)continue;
                    }
                    if(firstOnly){if(distance<best){best=distance;nearest=e;}continue;}
                    if(struck!=null)struck.Add(e);
                    Hit(caster,e,from,skill,level,damage,template);any=true;
                }
                if(nearest!=null){Hit(caster,nearest,from,skill,level,damage,template);any=true;}
                return any;
            }finally{group.Clear();buffers.Push(group);}
        }
        internal static void Hit(Player caster,Entity prop,Vector2 from,string id,int level,int damage,AttackInfo template=null)
        {
            if(caster==null || !Valid(prop))return;
            var hit=new AttackInfo(template??AttackInfo.GetInfo(caster,caster.skillCategory,id,level,false));
            hit.entity=caster;hit.gameObject=caster.gameObject;hit.attackerPosition=from;
            hit.targetPosition=prop.hurtBoxCollider.bounds.center;hit.targetObjID=prop.hurtBoxCollider.gameObject.GetInstanceID();
            hit.damage=Mathf.Max(1,damage);hit.isDamageOverride=true;hit.canHitStun=false;hit.odProgMultiplier=0;
            prop.health.TakeDamage(hit,caster,true);
        }
    }
}
