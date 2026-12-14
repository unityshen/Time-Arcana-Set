using UnityEngine;

namespace ChaosFlame
{
    internal sealed class RiftLift:MonoBehaviour
    {
        private Entity actor;
        private Transform body;
        private Vector3 basePosition;
        private float age;
        private readonly BoolVarStatMod airborne=new BoolVarStatMod(TimeIds.RiftBlade+".Lift",true);
        internal static void Apply(Entity target){
            var lift=target.GetComponent<RiftLift>();
            if(lift==null){
                lift=target.gameObject.AddComponent<RiftLift>();lift.actor=target;
                var sr=target.spriteRenderer;
                if(sr!=null && sr.transform!=target.transform){lift.body=sr.transform;lift.basePosition=sr.transform.localPosition;}
                if(target.airborneStat!=null)target.airborneStat.AddMod(lift.airborne);
            }
            lift.age=0;
        }
        private void LateUpdate(){
            if(actor==null || actor.health==null || actor.health.CurrentHealthValue<=0){Destroy(this);return;}
            if(ChaosTimeStop.Active)return;
            age+=Time.deltaTime;
            float t=Mathf.Clamp01(age/.32f);
            if(body!=null)body.localPosition=basePosition+Vector3.up*(2.2f*t*(1-t));
            if(t>=1)Destroy(this);
        }
        private void OnDisable(){
            if(body!=null)body.localPosition=basePosition;
            if(actor!=null && actor.airborneStat!=null)actor.airborneStat.RemoveMod(airborne);
            if(gameObject!=null && !gameObject.activeInHierarchy)Destroy(this);
        }
    }
}
