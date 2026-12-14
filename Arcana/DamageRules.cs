using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using HarmonyLib;

namespace ChaosFlame
{
    [HarmonyPatch(typeof(Health), nameof(Health.TakeDamage))]
    internal static class DamageRules
    {
        private static void Prefix(Health __instance, ref AttackInfo givenAttackInfo, Entity attackEntity)
        {
            ClockElderTrial.Attempt(__instance,givenAttackInfo);
            if (!ChaosTimeStop.IsFlushingBurst)
                BloodLink.ApplyDamageRules(__instance, ref givenAttackInfo, attackEntity);
        }

        private static int ShieldForDamage(Health target) =>
            FlameWard.HasArmor(target) ? 0 : target.CurrentShieldValue;

        private static bool BlockArmorDamage(Health target, AttackInfo attack, Entity source)
        {
            if (ChaosTimeStop.ApplyBurstDamage(attack)){
                ClockElderTrial.ProtectThreshold(target,attack,source,true);
                return false;
            }
            var clone = TimeClone.For(source);
            if (clone != null && clone.DamageScale > 0f && clone.DamageScale != 1f && attack.damage > 0)
                attack.damage = UnityEngine.Mathf.Max(1, UnityEngine.Mathf.RoundToInt(attack.damage * clone.DamageScale));
#if ELDER_TEST
            if(attack!=null && attack.damage>0 && ClockElderTrial.TestKill(target,source)){
                attack.damage=target.CurrentHealthValue+UnityEngine.Mathf.Max(0,target.CurrentShieldValue);
                return false;
            }
#endif
            ClockElderTrial.ProtectThreshold(target,attack,source,false);
            return FlameWard.OnBlockedDamage(target, attack, source);
        }

        private static bool DeferTimeStopDamage(Health target, AttackInfo rawAttack, AttackInfo calcAttack, Entity source)
        {
            if (rawAttack != null && calcAttack != null)
            {
                if (rawAttack.skillID == GenesisState.SelfDamageSkillId && target.entityScript == source)
                    calcAttack.damage = UnityEngine.Mathf.Min(calcAttack.damage, UnityEngine.Mathf.Max(0, target.CurrentHealthValue - 1));
                if (rawAttack.skillID == TimeIds.FoldGate && BossSafetyHelper.IsBossOrMiniBoss(target.entityScript))
                {
                    int floor = UnityEngine.Mathf.Max(1, UnityEngine.Mathf.CeilToInt(target.healthStat.ModifiedValue * TimeSpaceConfig.FoldGateBossMinHpPercent));
                    calcAttack.damage = UnityEngine.Mathf.Clamp(calcAttack.damage, 0, UnityEngine.Mathf.Max(0, target.CurrentHealthValue - floor));
                }
            }
            return ChaosTimeStop.DeferHit(target, rawAttack, calcAttack, source);
        }

        private static IEnumerable<CodeInstruction> Unrecognized(List<CodeInstruction> code){
            ChaosFlamePlugin.Log.LogWarning("Health.TakeDamage has a different layout. Keeping existing damage logic. Ward and deferred time-stop hits are unavailable.");
            return code;
        }

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, ILGenerator generator)
        {
            var code = instructions.ToList();
            var show = AccessTools.Field(typeof(Health), "showDamageNumbers");
            int anchor = code.FindIndex(ins => ins.opcode == OpCodes.Ldfld && Equals(ins.operand, show)) - 2;
            // Intercept after the native damage calculation, before it displays or applies the hit.
            if (anchor < 0 || code[anchor].opcode != OpCodes.Ldarg_0 || code[anchor + 1].opcode != OpCodes.Ldarg_0)
                return Unrecognized(code);
            // Resolve both anchors before changing labels or shield calls. A different combat
            // mod may already have replaced the health deduction with its own routine.
            var getHealth=AccessTools.PropertyGetter(typeof(Health),nameof(Health.CurrentHealthValue));
            int hpAnchor=code.FindIndex(anchor+2,ins=>
                (ins.opcode==OpCodes.Call || ins.opcode==OpCodes.Callvirt) && Equals(ins.operand,getHealth))-1;
            if(hpAnchor<=anchor || code[hpAnchor].opcode!=OpCodes.Ldarg_0)return Unrecognized(code);
            var deduction=code[hpAnchor];

            // The ward takes the hit ahead of the ordinary shield, so the shield is neither spent nor deducted from retaliation.
            var getShield = AccessTools.PropertyGetter(typeof(Health), nameof(Health.CurrentShieldValue));
            var shieldForDamage = AccessTools.Method(typeof(DamageRules), nameof(ShieldForDamage));
            for (int i = 0; i < anchor; i++)
            {
                if ((code[i].opcode == OpCodes.Call || code[i].opcode == OpCodes.Callvirt) && Equals(code[i].operand, getShield))
                {
                    code[i].opcode = OpCodes.Call;
                    code[i].operand = shieldForDamage;
                }
            }

            var currentAtkField = AccessTools.Field(typeof(Health), "currentAtkInfo");
            var start = new CodeInstruction(OpCodes.Ldarg_0);
            start.labels.AddRange(code[anchor].labels);
            code[anchor].labels.Clear();
            Label resume = generator.DefineLabel();
            code[anchor].labels.Add(resume);
            code.InsertRange(anchor, new[]
            {
                start,
                new CodeInstruction(OpCodes.Ldarg_0),
                new CodeInstruction(OpCodes.Ldfld, currentAtkField),
                new CodeInstruction(OpCodes.Ldarg_2),
                new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(DamageRules), nameof(BlockArmorDamage))),
                new CodeInstruction(OpCodes.Brfalse, resume),
                new CodeInstruction(OpCodes.Ldc_I4_0),
                new CodeInstruction(OpCodes.Ret)
            });

            // Intercept after damage numbers, hit sparks, and guard/shield checks, right before HP is deducted.
            hpAnchor=code.IndexOf(deduction);
            var deferStart = new CodeInstruction(OpCodes.Ldarg_0);
            deferStart.labels.AddRange(code[hpAnchor].labels);
            code[hpAnchor].labels.Clear();
            Label resumeHp = generator.DefineLabel();
            code[hpAnchor].labels.Add(resumeHp);
            code.InsertRange(hpAnchor, new[]
            {
                deferStart,
                new CodeInstruction(OpCodes.Ldarg_1),
                new CodeInstruction(OpCodes.Ldarg_0),
                new CodeInstruction(OpCodes.Ldfld, currentAtkField),
                new CodeInstruction(OpCodes.Ldarg_2),
                new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(DamageRules), nameof(DeferTimeStopDamage))),
                new CodeInstruction(OpCodes.Brfalse, resumeHp),
                new CodeInstruction(OpCodes.Ldc_I4_0),
                new CodeInstruction(OpCodes.Ret)
            });
            return code;
        }
    }
}
