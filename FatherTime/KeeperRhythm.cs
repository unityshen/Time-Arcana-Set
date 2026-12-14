using UnityEngine;

namespace ChaosFlame
{
    // Like Boss.AllowHurtState, armour changes hit reaction and knockback, never HP damage.
    internal sealed class KeeperRhythm
    {
        private readonly BoolVarStatMod mod=new BoolVarStatMod("Elder.Combo",true);
        private bool protectedNow,available,spent;
        private int previous;
        private float left,limit;
        private StunEffect stars;
        internal void Protect(Entity e,bool protect){
            if(e==null || e.health==null)return;
            if(protectedNow==protect && available)return;
            available=true;protectedNow=protect;
            previous=e.health.CurrentHealthValue;
            e.health.ignoreHurtVarStat.Modify(mod,protect);
            e.health.ignoreKnockbackVarStat.Modify(mod,protect);
            e.health.flashRedOnHit=!protect;e.health.faceHurtDirection=!protect;
            spent=false;left=0;
        }
        internal bool Advance(Entity e,float dt,float duration){
            if(e==null || e.health==null)return false;
            int hp=e.health.CurrentHealthValue;
            bool hit=previous>hp && hp>0;
            previous=hp;
            if(protectedNow || !available)return false;
            if(hit && !spent){
                if(left<=0){
                    limit=duration*2;left=duration;
                    stars=PoolManager.GetPoolItem<StunEffect>();
                    if(stars!=null){
                        stars.duration=duration;
                        stars.Play(-1,e.transform,Vector3.up*(e is Player?2.25f:2.65f));
                    }
                }else left=Mathf.Min(limit,left+.145f);
            }
            if(left<=0)return false;
            limit-=dt;left=Mathf.Min(left-dt,limit);
            if(left<=0)spent=true;
            return left>0;
        }
    }

    internal sealed partial class ClockElderTrial
    {
        private KeeperRhythm rhythm;
        private bool portalStep;
        private int steps;
        private static void Portal(Vector2 point,bool enter){
            PoolManager.GetPoolItem<AnimEffect>("ChaosPortal")?.Play(point,enter?"Depart":"Spawn");
            SoundManager.PlayWithDistAndSPR("Teleport",point,.43f);
        }
        private bool TravelStep(float t){
            if(!portalStep){
                shell.Move(Vector2.Lerp(start,landing,Mathf.SmoothStep(0,1,t)));
                return false;
            }
            if(t<.26f)return false;
            if(t<.69f){
                motion.Hide();
                if(heart.hurtBoxCollider!=null)heart.hurtBoxCollider.enabled=false;
                return true;
            }
            if(heart.hurtBoxCollider!=null)heart.hurtBoxCollider.enabled=true;
            shell.Move(landing);
            if(portalStep){Portal(landing,false);portalStep=false;start=landing;}
            return false;
        }
    }
}
