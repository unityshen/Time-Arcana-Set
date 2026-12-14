using System.Collections;
using HarmonyLib;
using UnityEngine;

namespace ChaosFlame {
    internal sealed partial class ClockElderTrial {
        private bool returningHome;
        internal static bool GoingHome(LoopNpc npc){
            return duel!=null && duel.returningHome && ReferenceEquals(npc,duel.elder);
        }
        private IEnumerator HomeReversal(Vector2 at){
            if(elder==null || animationDriver==null || nativeGlass==null || GameController.overlayEffects==null)yield break;
            returningHome=true;
            try{
                motion.Hide();
                elder.transform.position=at;
                elder.gameObject.SetActive(true);
                animationDriver.speed=1;
                animationDriver.Rebind();
                var sequence=AccessTools.Method(typeof(LoopNpc),"InitiateLoop")?.Invoke(elder,null) as IEnumerator;
                float elapsed=0;
                while(sequence!=null && elapsed<14f){
                    bool more;
                    try{more=sequence.MoveNext();}
                    catch(System.Exception ex){
                        ChaosFlamePlugin.Log.LogWarning("Elder return animation: "+ex.GetBaseException().Message);
                        break;
                    }
                    if(!more)yield break;
                    elapsed+=Time.deltaTime;
                    yield return sequence.Current;
                }
                ChaosFlamePlugin.Log.LogWarning("Elder return animation incomplete. Returning to the player room.");
            }finally{ returningHome=false; }
        }
    }
    // Run the original sequence through its fade, but leave the normal hallway choice untouched.
    [HarmonyPatch(typeof(LoopNpc),"LoadLoop")]
    internal static class ElderHomeDestination {
        private static bool Prefix(LoopNpc __instance)=>!ClockElderTrial.GoingHome(__instance);
    }
}
