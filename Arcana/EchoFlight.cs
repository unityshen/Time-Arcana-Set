using HarmonyLib;
using UnityEngine;

namespace ChaosFlame {
    // Keep the prefab speed intact. Only scale the velocity that was written for this tick.
    [HarmonyPatch(typeof(Projectile),"FixedUpdate")]
    internal static class EchoFlight {
        private static bool Prefix(Projectile __instance,out EchoRange __state){
            __state=null;
            var shot=__instance;
            var owner=TimeClone.For(shot.parentEntity);
            if(owner==null && shot.attackBox!=null)
                TimeClone.TryCategory(shot.attackBox.atkInfo?.skillCategory,out owner);
            if(shot.rigidbody2D==null)return true;
            var leash=shot.GetComponent<EchoRange>();
            if(owner!=null && owner.ElderMirror){
                if(leash==null)leash=shot.gameObject.AddComponent<EchoRange>();
                // Pooled projectiles do not run Start on their second flight.
                if(!leash.IsEcho && shot.parentEntity!=null)
                    (shot.GetComponent<EchoShotEdge>()??shot.gameObject.AddComponent<EchoShotEdge>()).Bind(shot);
            }else if(leash==null || !leash.IsEcho || shot.parentEntity!=null)return true;
            __state=leash;
            if(!leash.Expired(shot,owner))return true;
            shot.gameObject.SetActive(false);
            BorrowedProjectileCleanup.Retire(shot);
            return false;
        }
        private static void Postfix(Projectile __instance,EchoRange __state){
            var shot=__instance;
            if(__state==null || shot==null || !shot.isActiveAndEnabled || shot.rigidbody2D==null)return;
            var leash=__state;
            if(leash.IsEcho && (shot.updateVelocity || !leash.Scaled)){
                shot.rigidbody2D.velocity*=.5f;
                leash.Scaled=true;
            }
        }
    }
    internal sealed class EchoRange:MonoBehaviour {
        private Vector2 last;
        private float distance,elapsed;
        private TimeClone source;
        internal bool Scaled,IsEcho;
        private bool limited;
        internal bool Expired(Projectile shot,TimeClone owner){
            var here=shot.rigidbody2D.position;
            if(!IsEcho || (owner!=null && source!=owner)){
                IsEcho=true;source=owner;last=here;Scaled=false;elapsed=distance=0;
                limited=shot is ChaosBall || shot.GetComponent<ChronoCrushHoming>()!=null ||
                        shot.GetType().Name.IndexOf("Homing",System.StringComparison.OrdinalIgnoreCase)>=0;
            }
            distance+=Vector2.Distance(here,last);last=here;elapsed+=Time.fixedDeltaTime;
            return limited && (distance>=6f || elapsed>=1.65f);
        }
        private void OnDisable(){IsEcho=false;source=null;}
    }
}
