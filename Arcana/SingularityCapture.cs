using UnityEngine;

namespace ChaosFlame
{
    // One captor per actor. A second overlapping field cannot shrink it twice or restore it early.
    internal sealed class SingularityCapture : MonoBehaviour
    {
        internal GenesisSupernovaField Host { get; private set; }
        private ClockElderTrial trial;
        private Entity actor;
        private SpriteRenderer body, shadow, echo;
        private bool bodyWasVisible, shadowWasVisible, held;
        private Vector2 entry, core, visualStart;
        private Vector3 imageScale;
        private float age, drainTimer, captivity;
        private bool hurtboxWasEnabled;
        private ClockEscape struggle;
        internal bool Holding => held;

        internal static SingularityCapture Begin(GenesisSupernovaField host,Entity target,Vector2 center,ClockElderTrial trial=null)
        {
            var existing=target.GetComponent<SingularityCapture>();
            if(existing!=null)return existing;
            var capture=target.gameObject.AddComponent<SingularityCapture>();
            capture.trial=trial;capture.Host=host; capture.actor=target; capture.core=center;
            capture.entry=target.transform.position;
            capture.body=target.spriteRenderer; capture.shadow=target.shadowSprite;
            if(target is Player player){
                PlayerCoreFreeze.Hold(player,capture.GetInstanceID());capture.held=true;
                capture.hurtboxWasEnabled=player.hurtBoxCollider!=null && player.hurtBoxCollider.enabled;
                if(capture.hurtboxWasEnabled)player.hurtBoxCollider.enabled=false;
                if(trial!=null)capture.struggle=new ClockEscape(player,trial.transform,center,true);
            } else capture.held=ChaosTimeStop.HoldActorIndividual(target,capture.GetInstanceID(),false);
            if(!capture.held){Destroy(capture);return null;}
            var sr=capture.body;
            if(sr!=null){
                capture.bodyWasVisible=sr.enabled;
                capture.visualStart=sr.transform.position;
                capture.imageScale=sr.transform.lossyScale;
                capture.echo=TimeSkillIds.Art("Event horizon silhouette",capture.visualStart,sr.sprite,sr.color,1f);
                capture.echo.sharedMaterial=sr.sharedMaterial;
                capture.echo.flipX=sr.flipX;capture.echo.flipY=sr.flipY;
                capture.echo.sortingLayerName="Overlay"; capture.echo.sortingOrder=9;
                capture.echo.transform.localScale=capture.imageScale;
                sr.enabled=false;
            }
            if(capture.shadow!=null){capture.shadowWasVisible=capture.shadow.enabled;capture.shadow.enabled=false;}
            if(target.rigidbody2D!=null){target.rigidbody2D.velocity=Vector2.zero;target.rigidbody2D.position=center;}
            target.transform.position=center;
            return capture;
        }
        internal void FollowCenter(Vector2 next)
        {
            if(!held || actor==null || (next-core).sqrMagnitude<.000001f)return;
            core=next;
            if(actor.rigidbody2D!=null)actor.rigidbody2D.position=core;
            actor.transform.position=core;
        }
        private void LateUpdate()
        {
            if(!held)return;
            if(!(trial!=null ? trial.HoldingCore : Host!=null && Host.HoldingCore) || actor==null || actor.health==null || actor.health.CurrentHealthValue<=0 ||
                (BossSafetyHelper.IsBossOrMiniBoss(actor)&&BossSafetyHelper.IsInProtectedPhaseOrState(actor))){
                Release();return;
            }
            // Scripted attacks can still move a rigidbody on the frame a boss is captured.
            if(BossSafetyHelper.IsBossOrMiniBoss(actor)){
                actor.transform.position=core;
                if(actor.rigidbody2D!=null)actor.rigidbody2D.position=core;
            }
            if(body!=null)body.enabled=false;
            if(shadow!=null)shadow.enabled=false;
            if(ChaosTimeStop.Active || Time.deltaTime<=0)return;
            bool escaped=false;
            if(trial!=null && actor is Player){
                captivity+=Time.deltaTime;
                escaped=struggle!=null && struggle.Advance(Time.deltaTime,captivity/3.05f);
            }
            if(!escaped && actor is Player && (trial!=null || !Host.Veiled) && !ArcanaTestPanel.Invincible){
                drainTimer+=Time.deltaTime;
                while(drainTimer>=1f){
                    drainTimer-=1f;
                    if(actor.health.CurrentHealthValue>1){
                        int lost=Mathf.Min(trial!=null?25:1,actor.health.CurrentHealthValue-1);
                        actor.health.CurrentHealthValue-=lost;
                        if(trial!=null)trial.CoreNumber(core,lost);
                    }
                }
            }
            // The elder horizon has no time limit. Never lock the last player inside it.
            if(trial!=null && actor is Player && (escaped || captivity>=3.05f)){
                Vector2 exit=entry-core;
                if(exit.sqrMagnitude<.01f)exit=Vector2.down;
                entry=core+exit.normalized*7.5f;
                var prisoner=(Player)actor;
                trial.Ejected(prisoner);
                Release();
                ChaosBurst.Spawn(entry,8);
                if(!escaped)trial.StartSentence(prisoner);
                return;
            }
            if(echo==null)return;
            if(age>=.24f){echo.enabled=false;return;}
            age+=Time.deltaTime;
            float t=Mathf.SmoothStep(0f,1f,age/.24f);
            echo.transform.position=Vector2.Lerp(visualStart,core,t);
            echo.transform.localScale=imageScale*Mathf.Lerp(1f,.035f,t);
        }
        internal void Release(bool evaporated=false)
        {
            if(!held)return;
            held=false;
            struggle?.Close();struggle=null;
            if(actor is Player p){
                PlayerCoreFreeze.Release(p,GetInstanceID());
                if(hurtboxWasEnabled && p.hurtBoxCollider!=null)p.hurtBoxCollider.enabled=true;
            }
            else ChaosTimeStop.ReleaseArea(actor,GetInstanceID());
            if(body!=null)body.enabled=bodyWasVisible;
            if(shadow!=null)shadow.enabled=shadowWasVisible;
            if(echo!=null)Destroy(echo.gameObject);
            if(actor!=null && actor.health!=null && actor.health.CurrentHealthValue>0 &&
                !(BossSafetyHelper.IsBossOrMiniBoss(actor) && BossSafetyHelper.IsInProtectedPhaseOrState(actor))){
                if(actor.rigidbody2D!=null){actor.rigidbody2D.position=entry;actor.rigidbody2D.velocity=Vector2.zero;}
                actor.transform.position=entry;
                if(evaporated && actor.gameObject.activeInHierarchy){
                    if(actor is Player human && !TimeClone.IsClone(human)){
                        if(!FourDController.IsBusy(human))FourDController.For(human).BeginRecording(FourDSpaceState.Waves(false,false,false));
                    }else TemporalAfterimage.Record(actor);
                }
            }
            Destroy(this);
        }
        private void OnDisable(){Release();}
        private void OnDestroy(){Release();}
    }
}
