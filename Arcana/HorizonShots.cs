using System.Collections.Generic;
using UnityEngine;

namespace ChaosFlame
{
    internal sealed class HorizonShots:MonoBehaviour
    {
        private sealed class Captive
        {
            internal BorrowedShot shot;
            internal float angle,radius;
            internal Vector3 scale;
        }
        private static readonly List<HorizonShots> Fields=new List<HorizonShots>();
        private readonly List<Captive> captured=new List<Captive>();
        private Collider2D[] nearby=new Collider2D[64];
        private Player owner;
        private float scan;
        private bool accepting;
        private const float Range=4.6f;
        internal void Init(Player player){owner=player;Fields.Add(this);}
        internal static bool Intercept(Attack attack){
            if(Fields.Count==0 || attack==null)return false;
            var projectile=attack.GetComponentInParent<Projectile>();
            foreach(var field in Fields)if(field.Catch(projectile))return true;
            return false;
        }
        internal static bool CatchReturn(ChaosReturnOrb orb,int damage,Vector2 direction){
            foreach(var field in Fields){
                if(!field.accepting || field.owner==null || !field.Within(orb.transform.position))continue;
                var shot=orb.gameObject.AddComponent<BorrowedShot>();
                shot.FromReturn(field.owner,damage,direction);
                field.Store(shot);
                return true;
            }
            return false;
        }
        private bool Within(Vector2 point){
            return (point-(Vector2)transform.position).sqrMagnitude<=Range*Range &&
                   Globals.CheckLine(transform.position,point,ChaosCollisions.layerUpperWall);
        }
        private void Store(BorrowedShot shot){
            Vector2 offset=shot.transform.position-transform.position;
            captured.Add(new Captive{shot=shot,radius=offset.magnitude,angle=Mathf.Atan2(offset.y,offset.x),scale=shot.transform.localScale});
        }
        private bool Catch(Projectile p){
            if(!accepting || owner==null || p==null || !p.isActiveAndEnabled || p.attackBox==null ||
                FoldGateProjectileTag.IsProtectedFromBorrow(p))return false;
            var names=p.attackBox.atkInfo?.targetNames;
            if(names==null || !(names.Contains(Globals.allyHBStr)||names.Contains(Globals.enemyHBStr)))return false;
            if(!Within(p.transform.position))return false;
            FoldGateProjectileTag.MarkClaimedByBorrow(p);
            Store(BorrowedShot.Take(p,owner));
            return true;
        }
        internal void Advance(float age,float dt){
            accepting=age>=.5f && age<9.9f;
            if(accepting && (scan-=dt)<=0){
                scan=.05f;
                int n;
                while((n=Physics2D.OverlapCircleNonAlloc(transform.position,Range,nearby))==nearby.Length)
                    System.Array.Resize(ref nearby,nearby.Length*2);
                for(int i=0;i<n;i++){
                    var col=nearby[i];nearby[i]=null;
                    if(col!=null)Catch(col.GetComponentInParent<Projectile>());
                }
            }
            foreach(var c in captured){
                if(c.shot==null)continue;
                c.radius=Mathf.MoveTowards(c.radius,.84f,dt*5);
                c.angle+=dt*Mathf.Clamp((c.radius-.84f)*2,0,4);
                float collapse=Mathf.Clamp01((10-age)/1.4f);
                c.shot.transform.position=transform.position+new Vector3(Mathf.Cos(c.angle),Mathf.Sin(c.angle))*c.radius*collapse;
                c.shot.transform.localScale=c.scale*Mathf.Clamp(c.radius*.32f,.2f,1)*collapse;
            }
        }
        internal void Scatter(){
            accepting=false;
            for(int i=0;i<captured.Count;i++){
                var c=captured[i];if(c.shot==null)continue;
                float a=i*2*Mathf.PI/captured.Count;
                c.shot.transform.localScale=c.scale;
                c.shot.Scatter(new Vector2(Mathf.Cos(a),Mathf.Sin(a)));
            }
            captured.Clear();
        }
        private void OnDestroy(){
            Fields.Remove(this);
            foreach(var c in captured)if(c.shot!=null)Destroy(c.shot.gameObject);
        }
    }
}
