using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace ChaosFlame
{
    internal static class TimeCloneHooks
    {
        // Keep the native dash strike, but a recorded phantom must not spawn another party of clones.
        [HarmonyPatch(typeof(Player.ChaosCloneDash),"CreateClone")]
        internal static class ReplayRecursion {
            private static bool Prefix(Player.ChaosCloneDash __instance)=>TimeClone.For(__instance.parent)?.IsFourD!=true;
        }
        // A replay has no LowerHUD, player marker or inventory menu. Only toggle its
        // own art during a native rift dash. Real players still use Player.Hide/Show.
        [HarmonyPatch]
        internal static class PhantomVisibility {
            private static IEnumerable<MethodBase> TargetMethods(){
                yield return AccessTools.Method(typeof(Player),"Hide");
                yield return AccessTools.Method(typeof(Player),"Show");
            }
            private static bool Prefix(Player __instance,MethodBase __originalMethod){
                if(!TimeClone.IsClone(__instance))return true;
                bool show=__originalMethod.Name=="Show";
                if(__instance.spriteRenderer!=null)__instance.spriteRenderer.enabled=show;
                if(__instance.shadowSprite!=null)__instance.shadowSprite.enabled=show;
                return false;
            }
        }

        [HarmonyPatch(typeof(Player), nameof(Player.Start))]
        internal static class Start
        {
            private static bool Prefix(Player __instance) => !TimeClone.IsClone(__instance);
        }

        [HarmonyPatch(typeof(Player), "OnDestroy")]
        internal static class Destroy
        {
            private static bool Prefix(Player __instance)
            {
                var clone = TimeClone.For(__instance);
                if (ReferenceEquals(clone, null)) return true;
                clone.Cleanup();
                return false;
            }
        }

        [HarmonyPatch(typeof(StatManager), nameof(StatManager.GetStatData))]
        internal static class SkillData
        {
            private static bool Prefix(string statID, string category, string skillID, ref StatData __result)
            {
                TimeClone clone;
                if (statID != "Skills" || !TimeClone.TryCategory(category, out clone)) return true;
                __result = clone.CopySkillStats(skillID);
                return false;
            }
        }

        [HarmonyPatch(typeof(Player), nameof(Player.GetSkill))]
        internal static class GetSkill
        {
            private static bool Prefix(Player __instance, string ID, ref Player.SkillState __result)
            {
                var clone = TimeClone.For(__instance);
                if (clone == null || __instance.skillsDict.ContainsKey(ID)) return true;
                __result = clone.Learn(clone.Source.GetSkill(ID));
                return false;
            }
        }

        [HarmonyPatch]
        internal static class InputVectors
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(ChaosInputDevice), "GetMoveVector");
                yield return AccessTools.Method(typeof(ChaosInputDevice), "GetAimVector");
            }
            private static bool Prefix(ChaosInputDevice __instance, MethodBase __originalMethod, ref Vector2 __result)
            {
                var clone = TimeClone.For(__instance.player);
                if (clone == null) return true;
                __result = __originalMethod.Name == "GetMoveVector" ? clone.Walk : clone.Aim;
                return false;
            }
        }

        [HarmonyPatch]
        internal static class InputRange
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.PropertyGetter(typeof(ChaosInputDevice), "GetMouseDist");
                yield return AccessTools.PropertyGetter(typeof(ChaosInputDevice), "GetSqMouseDist");
            }
            private static bool Prefix(ChaosInputDevice __instance, MethodBase __originalMethod, ref float __result)
            {
                var clone = TimeClone.For(__instance.player);
                if (clone == null) return true;
                __result = clone.AimDistance;
                if (__originalMethod.Name == "get_GetSqMouseDist") __result *= __result;
                return false;
            }
        }

        [HarmonyPatch]
        internal static class Buttons
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(ChaosInputDevice), "GetButtonUp");
                yield return AccessTools.Method(typeof(ChaosInputDevice), "GetButton");
            }
            private static bool Prefix(ChaosInputDevice __instance, MethodBase __originalMethod, string buttonName, ref bool __result)
            {
                var clone = TimeClone.For(__instance.player);
                if (clone == null) return true;
                __result = __originalMethod.Name == "GetButtonUp" ? clone.ReleasedButton(buttonName) : clone.CastingButton(buttonName);
                return false;
            }
        }

        [HarmonyPatch(typeof(AttackInfo), nameof(AttackInfo.GetInfoFromData))]
        internal static class Attacker
        {
            private static void Prefix(ref Entity givenEnt, StatData givenData)
            {
                TimeClone clone;
                if (givenData != null && TimeClone.TryCategory(givenData.category, out clone)) givenEnt = clone.Actor;
            }
        }

        internal static List<GameObject> EnemiesOf(Player player)
        {
            var clone = TimeClone.For(player);
            return clone != null && clone.Hostile ? GameController.allies : GameController.enemies;
        }

        internal static bool Opponents(Entity first, Entity other)
        {
            if (first == null || other == null || first == other) return false;
            return EnemySide(first) != EnemySide(other);
        }

        private static bool EnemySide(Entity actor)
        {
            var clone = TimeClone.For(actor);
            if (clone != null) return clone.Hostile;
            if (GameController.allies.Contains(actor.gameObject)) return false;
            return actor is Enemy || GameController.enemies.Contains(actor.gameObject);
        }

        [HarmonyPatch(typeof(Health), nameof(Health.TakeDamage))]
        internal static class FriendlyFire
        {
            // Both mirrors share a brief hit interval. Overlapping native splash and shards
            // must not deal a whole volley on the same contact frame.
            private static readonly Dictionary<int,float> windows=new Dictionary<int,float>();

            [HarmonyPriority(Priority.First)]
            private static bool Prefix(Health __instance, ref AttackInfo givenAttackInfo, ref Entity attackEntity)
            {
                if (givenAttackInfo == null) return true;
                var attacker = attackEntity ?? givenAttackInfo.entity;
                TimeClone source;
                if (TimeClone.TryCategory(givenAttackInfo.skillCategory, out source))
                {
                    attacker = source.Actor;
                    attackEntity = attacker;
                    givenAttackInfo = new AttackInfo(givenAttackInfo);
                    givenAttackInfo.entity = attacker;
                }
                else
                {
                    source = TimeClone.For(attacker);
                    if (source != null) givenAttackInfo = new AttackInfo(givenAttackInfo);
                }

                var target = __instance.entityScript;
                var targetClone = TimeClone.For(target);
                if (targetClone != null && targetClone.Untargetable)
                    return false;

                if (source != null)
                {
                    if(source.ElderMirror && targetClone==null && target is Player human && givenAttackInfo.damage>0){
                        if(windows.TryGetValue(human.playerID,out var next) && Time.time<next)return false;
                        windows[human.playerID]=Time.time+.22f;
                        givenAttackInfo.damage=Mathf.Min(19,givenAttackInfo.damage);
                    }
                    if (source.NoOverdrive || ArcanaExecutionGuard.IsOverdriveSuppressed)
                    {
                        givenAttackInfo.odSingleIncrease = false;
                        givenAttackInfo.odProgMultiplier = 0f;
                    }
                }

                if (source == null && targetClone == null) return true;
                // Environmental damage, damage over time and intentional self-costs retain
                // their normal behavior. Allegiance only gates combat between distinct actors.
                return attacker == null || target == null || attacker == target || attacker is Destructible
                    || target is Destructible || Opponents(attacker, target);
            }
        }

        [HarmonyPatch(typeof(ChaosReturnOrb), "IsEnemy")]
        internal static class OrbTarget
        {
            private static bool Prefix(Player owner, Entity candidate, ref bool __result)
            {
                if (!TimeClone.IsClone(owner) && !TimeClone.IsClone(candidate)) return true;
                __result = candidate != null && candidate.gameObject.activeInHierarchy && candidate.health != null
                    && candidate.health.CurrentHealthValue > 0 && Opponents(owner, candidate);
                return false;
            }
        }

        [HarmonyPatch(typeof(ChronoCrushHoming), "Eligible")]
        internal static class CrushTarget
        {
            private static bool Prefix(Player ___owner, Entity entity, ref bool __result)
            {
                var clone = TimeClone.For(___owner);
                if (clone == null || !clone.Hostile) return true;
                __result = entity != null && entity.health != null && !entity.health.invulnerable
                    && entity.health.CurrentHealthValue > 0 && entity.hurtBoxCollider != null
                    && entity.hurtBoxCollider.isActiveAndEnabled && Opponents(___owner, entity);
                return false;
            }
        }

        // Direct scans used by the mod must use the caster's opposing side. Native
        // auto-aim calls use the same rule while that caster's FSM is executing.
        [HarmonyPatch]
        internal static class TargetLists
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(ChronoCrushHoming), "FindTarget");
                yield return AccessTools.Method(typeof(BloodRitual), "Siphon");
                yield return AccessTools.Method(typeof(BloodLaser), "Fire");
                yield return AccessTools.Method(typeof(ChaosReturnOrb), "FindEnemy");

                yield return AccessTools.Method(typeof(ZeroStepAnchor), "Update");
                yield return AccessTools.Method(typeof(Player.SummonIceWaveState), "ExecuteSkill");
                yield return AccessTools.Method(typeof(Player.TeleStrikeState), "GetTargetPosition");
                yield return AccessTools.Method(typeof(Player.UseAquaDragon), "CreateAquaDragon");
                yield return AccessTools.Method(typeof(Player.UseDragonGrade), "CreateSurge");
                yield return AccessTools.Method(typeof(Player.UseElectricAura), "OnSkillUse");
                yield return AccessTools.Method(typeof(Player.UseGraspingEarth), "GetTargets");
                yield return AccessTools.Method(typeof(Player.UseWaterBounce), "ExecuteSkill");
                yield return AccessTools.Method(typeof(Player.VinePullDash), "OnEnter");
            }
            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, MethodBase __originalMethod)
            {
                var list = AccessTools.Field(typeof(GameController), "enemies");
                var lookup = AccessTools.Method(typeof(TimeCloneHooks), nameof(EnemiesOf));
                foreach (var op in instructions)
                {
                    if (!op.LoadsField(list)) { yield return op; continue; }
                    var player = new CodeInstruction(OpCodes.Ldarg_0);
                    player.labels.AddRange(op.labels);
                    yield return player;
                    if (!__originalMethod.IsStatic)
                    {
                        string field = typeof(Player.SkillState).IsAssignableFrom(__originalMethod.DeclaringType) ? "parent" : "owner";
                        yield return new CodeInstruction(OpCodes.Ldfld, AccessTools.Field(__originalMethod.DeclaringType, field));
                    }
                    yield return new CodeInstruction(OpCodes.Call, lookup);
                }
            }
        }

        [HarmonyPatch(typeof(Entity), nameof(Entity.GetClosestTarget))]
        internal static class AutoAim
        {
            private static void Prefix(ref List<GameObject> targetList)
            {
                if (TimeClone.Executing != null && TimeClone.Executing.Hostile && targetList == GameController.enemies)
                    targetList = GameController.allies;
            }
        }

        [HarmonyPatch(typeof(BasicMinion), nameof(BasicMinion.SetAffiliation))]
        internal static class SummonSide
        {
            private static void Prefix(BasicMinion __instance)
            {
                TimeClone clone;
                if (TimeClone.TryCategory(__instance.skillCategory, out clone)) __instance.isEnemy = clone.Hostile;
            }
        }

        [HarmonyPatch(typeof(Seeker), nameof(Seeker.SetAffiliation))]
        internal static class SeekerSide
        {
            private static void Prefix(Seeker __instance, Transform ___parentTrans)
            {
                var clone = ___parentTrans != null ? TimeClone.For(___parentTrans.GetComponentInParent<Player>()) : null;
                if (clone != null) __instance.isEnemy = clone.Hostile;
            }
        }

        [HarmonyPatch(typeof(Turret), "InitAlignment")]
        internal static class TurretSide
        {
            private static void Prefix(Turret __instance, out string __state)
            {
                var clone = TimeClone.For(__instance.parentPlayer);
                __state = null;
                if (clone == null || !clone.Hostile) return;
                __state = __instance.skillID;
                __instance.isEnemy = true;
            }
            private static void Postfix(Turret __instance, string __state)
            {
                if (__state == null) return;
                __instance.skillCategory = __instance.parentPlayer.skillCategory;
                __instance.skillID = __state;
            }
        }

        [HarmonyPatch(typeof(Projectile), "Start")]
        internal static class ProjectileSide
        {
            private static void Postfix(Projectile __instance)
            {
                var clone = TimeClone.For(__instance.parentEntity);
                if(clone!=null && clone.ElderMirror)
                    (__instance.GetComponent<EchoShotEdge>() ?? __instance.gameObject.AddComponent<EchoShotEdge>()).Bind(__instance);
                if (clone != null && clone.Hostile && __instance.targetGroup == GameController.enemies)
                    __instance.targetGroup = GameController.allies;
            }
        }

        [HarmonyPatch(typeof(Player), nameof(Player.ToggleEnemyFloorCollisions))]
        internal static class FloorCollision
        {
            private static bool Prefix(Player __instance, bool status)
            {
                var clone = TimeClone.For(__instance);
                if (clone == null || !clone.Hostile) return true;
                __instance.floorContact.layer = LayerMask.NameToLayer(status ? "EnemyFloorContact" : "IgnoreAllyEnemyFloorContact");
                return false;
            }
        }

        [HarmonyPatch]
        internal static class PlayerFrame
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(Player), nameof(Player.Update));
                yield return AccessTools.Method(typeof(Player), nameof(Player.FixedUpdate));
                yield return AccessTools.Method(typeof(Entity), nameof(Entity.LateUpdate));
            }
            private static bool Prefix(Entity __instance, out TimeClone __state)
            {
                __state = TimeClone.Executing;
                var clone = TimeClone.For(__instance);
                if (clone == null) return !ChaosTimeStop.HeldActor(__instance);
                if (clone.HoldTimeStop() || ChaosTimeStop.HeldActor(clone.Actor)) return false;
                TimeClone.Executing = clone;
                return true;
            }
            private static void Finalizer(TimeClone __state) { TimeClone.Executing = __state; }
        }

        [HarmonyPatch(typeof(GameData), nameof(GameData.GetPlayerData))]
        internal static class PlayerDataSnapshot
        {
            private static bool Prefix(int playerID, ref PlayerData __result)
            {
                TimeClone clone;
                if (!TimeClone.TryId(playerID, out clone)) return true;
                __result = clone.Actor.playerData;
                return false;
            }
        }

        [HarmonyPatch]
        internal static class KeepPrivateInventory
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(GameDataManager), "Save");
                yield return AccessTools.Method(typeof(GameDataManager), "SaveGameVars");
                yield return AccessTools.Method(typeof(GameDataManager), "SaveSettings");
            }
            private static bool Prefix() => TimeClone.GivingItems == null && TimeClone.Executing == null;
        }

        // Some one-time acquisition effects drop their loan or gift on the floor.
        // Snapshotting an already-acquired relic must never produce a second reward.
        [HarmonyPatch]
        internal static class DuplicateAcquisition
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                foreach (var method in typeof(LootManager).GetMethods(BindingFlags.Static | BindingFlags.Public))
                    if (method.Name.StartsWith("Drop", StringComparison.Ordinal) && method.ReturnType == typeof(void)) yield return method;
            }
            private static bool Prefix() => TimeClone.GivingItems == null;
        }

        [HarmonyPatch(typeof(Inventory), nameof(Inventory.AddItem), typeof(Item), typeof(bool), typeof(bool))]
        internal static class AddRelic
        {
            private static bool Prefix(Inventory __instance, Entity ___parentEntity, ref int ___count, Item givenItem, ref bool __result)
            {
                var clone = TimeClone.For(___parentEntity);
                if (clone == null) return true;
                if (clone.SkipRelics) { __result = false; return false; }
                if (givenItem == null || __instance.itemDict.ContainsKey(givenItem.ID)) return false;
                givenItem.parentEntity = clone.Actor;
                givenItem.parentPlayer = clone.Actor;
                givenItem.SetParentSkillCategory();
                __instance.itemDict.Add(givenItem.ID, givenItem);
                ___count = __instance.itemDict.Count;
                givenItem.Activate();
                __result = true;
                return false;
            }
        }

        [HarmonyPatch]
        internal static class HumanHUD
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(CameraHurtEffect), "FlashRed");
                yield return AccessTools.Method(typeof(ItemStatusBar), "UpdateItem");
                yield return AccessTools.Method(typeof(ItemStatusBar), "RemoveItem");
            }
            private static bool Prefix(int playerID) { TimeClone clone; return !TimeClone.TryId(playerID, out clone); }
        }

        // Shop, transfer and run effects may inspect the shared wallet or party from a
        // relic's combat callback. Read the echo's snapshot whenever that relic owns it.
        [HarmonyPatch]
        internal static class RelicParty
        {
            private static readonly Dictionary<FieldInfo, MethodInfo> replacements = new Dictionary<FieldInfo, MethodInfo>
            {
                {AccessTools.Field(typeof(Player),"goldWallet"),AccessTools.Method(typeof(RelicParty),"Gold")},
                {AccessTools.Field(typeof(Player),"platWallet"),AccessTools.Method(typeof(RelicParty),"Gems")},
                {AccessTools.Field(typeof(Player),"goldDebtWallet"),AccessTools.Method(typeof(RelicParty),"Debt")},
                {AccessTools.Field(typeof(GameController),"activePlayers"),AccessTools.Method(typeof(RelicParty),"Party")}
            };

            private static TimeClone Owner(Item item) => TimeClone.For(item.parentEntity);
            private static GoldWallet Gold(Item item) => Owner(item)?.Gold ?? Player.goldWallet;
            private static GoldWallet Debt(Item item) => Owner(item)?.Debt ?? Player.goldDebtWallet;
            private static PlatWallet Gems(Item item) => Owner(item)?.Gems ?? Player.platWallet;
            private static Player[] Party(Item item) => Owner(item)?.Party ?? GameController.activePlayers;

            private static IEnumerable<MethodBase> TargetMethods()
            {
                var tokens = new HashSet<int>();
                foreach (var field in replacements.Keys) tokens.Add(field.MetadataToken);
                foreach (var type in typeof(Item).Assembly.GetTypes())
                {
                    if (!typeof(Item).IsAssignableFrom(type)) continue;
                    foreach (var method in type.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                    {
                        if (method.IsAbstract || method.ContainsGenericParameters) continue;
                        var body = method.GetMethodBody();
                        var il = body?.GetILAsByteArray();
                        if (il == null) continue;
                        for (int i = 0; i < il.Length - 4; i++)
                        {
                            if (il[i] != (byte)OpCodes.Ldsfld.Value || !tokens.Contains(BitConverter.ToInt32(il, i + 1))) continue;
                            yield return method;
                            break;
                        }
                    }
                }
            }
            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                foreach (var op in instructions)
                {
                    var field = op.operand as FieldInfo;
                    MethodInfo call;
                    if (op.opcode != OpCodes.Ldsfld || field == null || !replacements.TryGetValue(field, out call))
                    { yield return op; continue; }
                    op.opcode = OpCodes.Ldarg_0; op.operand = null;
                    yield return op;
                    yield return new CodeInstruction(OpCodes.Call, call);
                }
            }
        }

        [HarmonyPatch(typeof(Player), nameof(Player.SetPlayerOutfitColor))]
        internal static class Portrait
        {
            private static bool Prefix(Player __instance) => !TimeClone.IsClone(__instance);
        }

        [HarmonyPatch(typeof(BloodGrowth), "Increase")]
        internal static class GrowthSave
        {
            private static bool Prefix(Player ___owner)
            {
                if (!TimeClone.IsClone(___owner)) return true;
                var hp = ___owner.health.healthStat;
                hp.SetInitialBaseValue(Mathf.CeilToInt(hp.BaseValue * 1.02f));
                return false;
            }
        }
    }
}
