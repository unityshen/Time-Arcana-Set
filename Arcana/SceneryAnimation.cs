using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace ChaosFlame
{
    // Some props (notably the final room torches) have an Animator but no Destroyed clip.
    // Keep Break and Reset intact, including drops, room callbacks and the destruction flag.
    [HarmonyPatch]
    internal static class SceneryAnimation
    {
        private static IEnumerable<MethodBase> TargetMethods(){
            yield return AccessTools.DeclaredMethod(typeof(Destructible),"Break");
            yield return AccessTools.DeclaredMethod(typeof(Destructible),"Reset");
        }
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> code){
            var play=AccessTools.Method(typeof(Animator),"Play",new[]{typeof(string)});
            var checkedPlay=AccessTools.Method(typeof(SceneryAnimation),nameof(PlayIfPresent));
            foreach(var op in code){
                if(op.Calls(play)){op.opcode=OpCodes.Call;op.operand=checkedPlay;}
                yield return op;
            }
        }
        private static void PlayIfPresent(Animator animator,string name){
            if(animator==null || animator.runtimeAnimatorController==null || !animator.isActiveAndEnabled)return;
            int id=Animator.StringToHash(name);
            for(int layer=0;layer<animator.layerCount;layer++){
                if(!animator.HasState(layer,id))continue;
                animator.Play(id,layer,float.NegativeInfinity);
                return;
            }
        }
    }
}
