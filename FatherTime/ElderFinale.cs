using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace ChaosFlame {
    internal sealed partial class ClockElderTrial {
        private string eraserCategory;
        private readonly List<ChaosEraser> finales=new List<ChaosEraser>();
        private void Finale(Vector2 at,Vector2 dir){
            var shot=(ChaosEraser)Projectile.CreateProjectile(heart,ChaosEraser.Prefab,at,null,null);
            shot.attackBox.SetAttackInfo(eraserCategory,"FinalBossSuperEraser",1,true);
            shot.moveVector=dir;shot.useAltStart=true;shot.useDmgOverride=true;
            shot.gameObject.AddComponent<ElderChargeCleanup>();
            finales.RemoveAll(x=>x==null || !x.isActiveAndEnabled);
            finales.Add(shot);
        }
        private void ClearFinales(){
            foreach(var shot in finales){
                if(shot==null || !shot.isActiveAndEnabled || shot.parentEntity!=heart)continue;
                shot.gameObject.SetActive(false);
                BorrowedProjectileCleanup.Retire(shot);
            }
            finales.Clear();
        }
    }
    // The charge is a separate pooled object. Retiring the projectile bypasses its normal hit cleanup.
    internal sealed class ElderChargeCleanup:MonoBehaviour {
        private static readonly System.Reflection.FieldInfo Charge=AccessTools.Field(typeof(ChaosEraser),"chargeEffect");
        private void OnDisable(){
            var shot=GetComponent<ChaosEraser>();
            if(shot==null || Charge==null)return;
            var effect=Charge.GetValue(shot) as ParticleEffect;
            if(effect==null || effect.followTransform!=transform || effect.effectEmitter==null)return;
            effect.Stop();effect.effectEmitter.Clear();
        }
    }
    [HarmonyPatch(typeof(ChaosEraser),"CreateContinuation")]
    internal static class ElderContinuation {
        private static bool Prefix(ChaosEraser __instance)=>__instance.GetComponent<ElderChargeCleanup>()==null;
    }
}
