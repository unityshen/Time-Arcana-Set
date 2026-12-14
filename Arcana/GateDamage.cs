using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace ChaosFlame
{
    [HarmonyPatch(typeof(Attack),"ExecuteAttack")]
    internal static class GateDamage
    {
        // Apply once to each final hit, after native projectile overrides and before target mitigation.
        internal static bool Deliver(Health health,AttackInfo info,Entity source,bool critical,Attack attack)
        {
            var tag=attack.GetComponentInParent<FoldGateProjectileTag>();
            if(tag!=null && tag.TransferCount>0 && info!=null && info.damage>0){
                info=new AttackInfo(info);
                info.damage=Mathf.Max(1,Mathf.RoundToInt(info.damage*Mathf.Pow(1.15f,tag.TransferCount)));
            }
            return health.TakeDamage(info,source,critical);
        }
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> code)
        {
            var take=AccessTools.Method(typeof(Health),"TakeDamage");
            var deliver=AccessTools.Method(typeof(GateDamage),"Deliver");
            foreach(var ins in code){
                if(ins.Calls(take)){
                    var load=new CodeInstruction(OpCodes.Ldarg_0);
                    load.labels.AddRange(ins.labels);ins.labels.Clear();
                    yield return load;
                    ins.opcode=OpCodes.Call;ins.operand=deliver;
                }
                yield return ins;
            }
        }
    }
}
