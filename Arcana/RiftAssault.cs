using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ChaosFlame
{
    internal sealed class RiftAssault:MonoBehaviour
    {
        private Player owner;
        private Scene scene;
        private List<Entity> targets;
        private Vector2 origin,previous,aim;
        private int next,hits;
        private bool enhanced,active,body,shadow,hurtbox;
        private float wait;
        internal static void Begin(Player p,Vector2 dir,bool empowered,List<Entity> list)
        {
            if(list.Count==0 || p==null || p.GetComponent<RiftAssault>()!=null || p.GetComponent<SingularityCapture>()!=null)return;
            var a=p.gameObject.AddComponent<RiftAssault>();
            a.owner=p;a.scene=SceneManager.GetActiveScene();a.targets=list;a.enhanced=empowered;a.aim=dir;
            a.origin=a.previous=p.rigidbody2D.position;a.active=true;
            a.body=p.spriteRenderer.enabled;a.shadow=p.shadowSprite!=null && p.shadowSprite.enabled;
            a.hurtbox=p.hurtBoxObj!=null && p.hurtBoxObj.activeSelf;
            p.spriteRenderer.enabled=false;if(p.shadowSprite!=null)p.shadowSprite.enabled=false;
            if(a.hurtbox)p.hurtBoxObj.SetActive(false);
            PlayerCoreFreeze.Hold(p,a.GetInstanceID());
            SoundManager.PlayWithDistAndSPR("Teleport",a.origin,.55f);
        }
        private void Update()
        {
            if(!active)return;
            if(owner==null||owner.IsDead||scene!=SceneManager.GetActiveScene()){Finish(false);return;}
            owner.spriteRenderer.enabled=false;
            if(ChaosTimeStop.Active)return;
            wait-=Time.deltaTime;if(wait>0)return;
            while(next<targets.Count){
                var e=targets[next++];
                if(!TrialCombat.Target(owner,e) || e.health==null || e.health.invulnerable || e.health.CurrentHealthValue<=0)continue;
                Vector2 point=ChaosReturnOrb.Center(e);
                Vector2 dir=point-previous;if(dir.sqrMagnitude<.01f)dir=aim;
                Vector2 foot=e.transform.position;
                if(ChaosPlazaElders.IsWalkableFloor(foot)){
                    owner.rigidbody2D.position=foot;owner.transform.position=foot;
                }
                RiftBladeState.SpawnSlashArc(point,Quaternion.Euler(0,0,next%2==0?-37:43)*dir.normalized,TimeRelics.Has(owner,TimeRelics.Hilt)?8.6f:4.3f,Color.white);
                TrialCombat.Hit(owner,e,TimeIds.RiftBlade,enhanced?50:40,previous,enhanced);
                if(e.health.CurrentHealthValue>0)RiftBladeStunEffect.Apply(e,3f);
                SoundManager.PlayWithDistAndSPR("ImpactChaos",point,.55f);
                previous=point;hits++;wait=.085f;return;
            }
            Finish(true);
        }
        private void Finish(bool completed)
        {
            if(!active)return;
            active=false;
            if(owner!=null){
                bool same=scene==SceneManager.GetActiveScene() && !owner.IsDead;
                PlayerCoreFreeze.Release(owner,GetInstanceID());
                if(same){owner.rigidbody2D.velocity=Vector2.zero;owner.rigidbody2D.position=origin;owner.transform.position=origin;}
                if(owner.spriteRenderer!=null)owner.spriteRenderer.enabled=body;
                if(owner.shadowSprite!=null)owner.shadowSprite.enabled=shadow;
                if(hurtbox && owner.hurtBoxObj!=null && !owner.IsDead)owner.hurtBoxObj.SetActive(true);
                if(completed && same){
                    PoolManager.GetPoolItem<AnimEffect>("ChaosPortal")?.Play(origin,"Spawn");
                    if(hits>=3 && TimeRelics.Has(owner,TimeRelics.Spool)){
                        SceneryHits.Strike(owner,origin,origin,2.7f,TimeIds.RiftBlade,enhanced?2:1,18);
                        foreach(var e in TrialCombat.Nearby(owner,origin,2.7f))TrialCombat.Hit(owner,e,TimeIds.RiftBlade,18,origin,enhanced);
                        RiftBladeState.SpawnSlashArc(origin,aim,3.8f,Color.white);
                    }
                }
            }
            Destroy(this);
        }
        private void OnDisable(){Finish(false);}
    }
}
