using System.Collections.Generic;
using UnityEngine;

namespace ChaosFlame
{
    internal sealed partial class ClockElderTrial
    {
        // Boss casts never change a player's gate, projectile owner or growth counters.
        private sealed class Bolt {
            internal Vector2 pos,velocity;
            internal SpriteRenderer art;
            internal float life;
            internal bool entering;
        }
        private readonly List<Bolt> volley=new List<Bolt>(12);
        private static Sprite core;
        private SpriteRenderer entrance,exit,ward;
        private Vector2 inPoint,outPoint,entryDir,exitDir;
        private float gatesLeft,wardLeft;
        private readonly Collider2D[] guardScan=new Collider2D[64];
        private static Vector2 Rotate(Vector2 v,float degrees)=>Quaternion.Euler(0,0,degrees)*v;
        private static Sprite Sphere(){
            if(core==null)core=FlameArt.MakeOrb();
            return core;
        }
        private void OpenFold(Vector2 dir){
            CloseFold();
            entryDir=dir;
            inPoint=start+dir*1.35f;
            Vector2 cross=Rotate(dir,sequence%2==0?90:-90);
            outPoint=ClampArena(aim+cross*4.5f);
            if((outPoint-aim).sqrMagnitude<8 || (outPoint-inPoint).sqrMagnitude<5)
                outPoint=ClampArena(aim-cross*4.5f);
            exitDir=(aim-outPoint).normalized;
            if(exitDir.sqrMagnitude<.01f)exitDir=-dir;
            entrance=FoldGatePair.CreateGateVisual(transform,"Inward fold",inPoint,dir,new Color(.62f,.67f,.94f,.91f));
            exit=FoldGatePair.CreateGateVisual(transform,"Outward fold",outPoint,exitDir,new Color(.95f,.56f,.86f,.96f));
            gatesLeft=2.25f;
            SoundManager.PlayWithDistAndSPR("Teleport",outPoint,.49f);
        }
        private void CloseFold(){
            if(entrance!=null)Destroy(entrance.gameObject);
            if(exit!=null)Destroy(exit.gameObject);
            entrance=exit=null;gatesLeft=0;
        }
        private void AddBolt(Vector2 at,Vector2 dir,float speed,bool entering){
            var art=ElderArt.Part(transform,"Chaos bead",Sphere(),at,.63f,23);
            art.color=new Color(1,.77f,.9f);
            volley.Add(new Bolt{art=art,pos=at,velocity=dir*speed,life=2.25f,entering=entering});
        }
        private void Fan(Vector2 at,Vector2 dir,bool folded){
            int count=phase==1?3:5;
            for(int i=0;i<count;i++){
                float angle=(i-(count-1)*.5f)*(folded?15f:21f);
                if(phase==1)Finale(at,Rotate(dir,angle));else AddBolt(at,Rotate(dir,angle),9.3f,false);
            }
            SoundManager.PlayWithDistAndSPR("ChaosBeamStart",at,.41f);
        }
        private void OpenWard(){
            if(ward!=null)Destroy(ward.gameObject);
            ward=ElderArt.Part(transform,"Refracting hour",ClockElderArt.Ring,start,3.45f,25,true);
            wardLeft=1.05f;
            SoundManager.PlayWithDistAndSPR("CrestSpinUp",start,.43f);
        }
        private void TickWard(float dt){
            if(ward==null)return;
            if((wardLeft-=dt)<=0 || !guarded || heart==null){
                Destroy(ward.gameObject);ward=null;return;
            }
            Vector2 pos=heart.transform.position;
            ward.transform.position=pos;
            ward.color=new Color(.66f,.79f,1,Mathf.Min(1,wardLeft*4));
            int n=Physics2D.OverlapCircleNonAlloc(pos,1.7f,guardScan);
            for(int i=0;i<n;i++){
                var col=guardScan[i];guardScan[i]=null;
                if(col==null)continue;
                var shot=col.GetComponentInParent<Projectile>();
                if(shot==null || !shot.isActiveAndEnabled || shot.attackBox==null)continue;
                var caster=shot.parentEntity as Player ?? shot.attackBox.atkInfo?.entity as Player;
                if(caster==null || TimeClone.For(caster)?.Hostile==true)continue;
                Flash(shot.transform.position,3,.81f,.18f);
                shot.gameObject.SetActive(false);BorrowedProjectileCleanup.Retire(shot);
            }
        }
        private void TickBolts(float dt){
            TickWard(dt);
            if(entrance!=null && (gatesLeft-=dt)<=0)CloseFold();
            for(int i=volley.Count-1;i>=0;i--){
                var b=volley[i];var next=b.pos+b.velocity*dt;
                b.life-=dt;
                if(b.entering){
                    if(entrance==null)b.life=0;
                    else if(TimeSkillIds.SegmentDistance(inPoint,b.pos,next)<.16f){
                        Fan(outPoint,exitDir,true);
                        gatesLeft=.28f;b.life=0;
                    }
                }else{
                    foreach(var p in GameController.activePlayers){
                        if(p==null || p.IsDead || !p.hurtBoxCollider || !p.hurtBoxCollider.enabled ||
                           TimeSkillIds.SegmentDistance(p.transform.position,b.pos,next)>.43f)continue;
                        Damage(p,phase==1?11:14);
                        Flash(next,3,.85f,.18f);b.life=0;break;
                    }
                }
                if(b.life<=0 || (next-center).sqrMagnitude>169){
                    Destroy(b.art.gameObject);volley.RemoveAt(i);continue;
                }
                b.pos=next;b.art.transform.position=next;b.art.transform.Rotate(0,0,dt*240);
            }
        }
        private void EndFold(){
            CloseFold();
            if(ward!=null)Destroy(ward.gameObject);
            ward=null;
            foreach(var b in volley)if(b.art!=null)Destroy(b.art.gameObject);
            volley.Clear();
        }
    }
}
