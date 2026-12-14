using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;
using LegendAPI;
using UnityEngine;

namespace ChaosFlame
{
    internal static class TimeRelics
    {
        internal const string SpiritChaos="TimeSpiritChaos", SpiritTime="TimeSpiritChronicle";
        internal const string Gear="TimeChippedGear", Pendulum="TimePendulumBuckle", Spring="TimeReverseSpring",
            Glass="TimeTwinNeck", Debt="TimeDawnDebt", Backward="TimeBackwardHand", Leaky="TimeLeakyGlass", Mend="TimeMendingWatch", Bead="TimeChronoBeads", Needleless="TimeNeedlelessCompass";

        internal const string Hilt="TimeLongHilt",Veil="TimeStarVeil",Lens="TimeParallaxLens";
        internal const string Spool="TimeRiftSpool",Ember="TimeStellarCinder",Knot="TimePassageKnot";

        private struct RelicLocale
        {
            internal string NameZh;
            internal string DescZh;
            internal string NameEn;
            internal string DescEn;
            internal LegendAPI.ItemInfo ApiInfo;
        }

        private static readonly Dictionary<string, RelicLocale> Locales = new Dictionary<string, RelicLocale>();
        private static readonly System.Reflection.FieldInfo ItemInfoTextField = typeof(LegendAPI.ItemInfo).GetField("text");
        private static readonly System.Reflection.FieldInfo TextManagerItemDictField = AccessTools.Field(typeof(TextManager), "itemInfoDict");
        private static ChaosLang syncedLang = (ChaosLang)(-1);

        internal static bool Has(Player p,string id) => p != null && p.inventory != null && p.inventory.ContainsItem(id);

        internal static void Register()
        {
            Add(new ChaosSpriteCharm(),"混沌精灵","召来一只混沌精灵，冲撞命中使敌人失控。","Chaos Sprite","A sprite charges at enemies and inflicts Chaos on hit.","chaosSprite");
            Add(new TimeSpriteCharm(),"时间精灵","召来一只时间精灵，冲撞命中使敌人的时间暂停1秒。","Time Sprite","A sprite charges at enemies, stopping their time for 1s on hit.","timeSprite");
            Add(new TimeMedal(),"时间勋章","议员额外掉落时空奥术。时间奥术冷却缩短25%，普通遗物半价。集齐时空奥术召来双影。","Medal of Time","Council members drop an extra Time or Space spell. Time cooldowns drop by 25%. Regular relics cost half as much. A full set summons two echoes.","time_emblem");
            Add(new ChronoBeads(),
                "时碾星环", "混沌时碾多射一颗球。可叠加，每次购买后价格翻倍。",
                "Chrono Astral Ring", "Chaos Chrono Crush fires an extra orb. Stacks. Each purchase doubles the price.",
                "beads");
            Add(new ChippedGear(),
                "缺齿擒纵轮", "时碾回响会追击幸存者，时间罗盘的钟面扩大。",
                "Chipped Escapement", "Chrono echoes seek survivors. Clockwork Compass grows larger.",
                "gear");
            Add(new PendulumBuckle(),
                "摆锤鞋扣", "归零步回返时沿途挥出钟摆斩。",
                "Pendulum Buckle", "Slash along your return path with Zero Step.",
                "anchor");
            Add(new ReverseSpring(),
                "逆行游丝", "再次施放借来的三秒，提前放出捕获的飞弹。",
                "Reverse Hairspring", "Recast Three Borrowed Seconds to release captured shots early.",
                "spring");
            Add(new TwinNeck(),
                "双颈沙漏", "用基础奥术打碎砂中刻痕的沙漏，引爆时砂。",
                "Twin-Neck Hourglass", "Break Sand Inscription’s hourglass with a basic attack to detonate the sand.",
                "hourglass");
            Add(new DawnDebt(),
                "破晓欠条", "混沌时碾短暂蓄力后即可松手发动时停。",
                "Dawn Promissory Note", "Release Chrono Crush early to stop time after a short charge.",
                "debt");
            Add(new BackwardHand(),
                "倒置的分针", "昨日重演会朝反方向再施放一次。",
                "Inverted Minute Hand", "Yesterday Replayed also casts in the opposite direction.",
                "replay");
            Add(new LeakyGlass(),
                "漏底沙漏", "消耗满格特殊能量，停住时间，取代原有大招。",
                "Leaky Hourglass", "Spend a full signature meter to stop time instead of casting your signature.",
                "glass");
            Add(new MendingWatch(),
                "回春怀表", "受击后恢复一半损失的生命。需要时间重新上弦。",
                "Rejuvenating Pocket Watch", "Recover half the HP lost from a hit. Cooldown 8s.",
                "mend");
            Add(new NeedlelessCompass(),
                "无针罗盘", "濒危时暂时锁住生命，召出两名混沌分身。",
                "Handless Compass", "At low HP, prevent further health loss for 10s and summon two Chaos doubles.",
                "needleless");
            Add(new LongHilt(),"裂隙长柄","裂空刃的攻击范围翻倍，蓄力变慢。","Rift Longhilt","Double Rift Blade’s reach at the cost of slower charging.","long_hilt");
            Add(new StarVeil(),"遮星帷幕","创世纪范围翻倍、伤害减半，不再伤及玩家。","Stellar Veil","Double Genesis’s reach and halve its damage. Players are unharmed.","star_veil");
            Add(new ParallaxLens(),"回望棱镜","预知过去的残影被飞弹击中时，定住发射者。","Parallax Prism","Foresight echoes freeze the source of incoming shots.","parallax");
            Add(new RiftSpool(),"归刃线轴","裂空刃突袭命中至少三人时，归位后追加一记环斩。","Rift Spool","Ambush at least three foes with Rift Blade to slash around you on return.","rift_spool");
            Add(new StellarCinder(),"余烬星核","超新星一次爆发击中至少三名敌人时，恢复生命。","Stellar Cinder","Heal when a single supernova blast hits three foes.","stellar_cinder");
            Add(new PassageKnot(),"渡隙绳结","与友方借位时治疗双方。短时间内无法再次触发。","Passage Knot","Swapping with an ally heals you both. Has a short cooldown.","passage_knot");
            SyncAllRelicTexts(force: true);
        }

        private static void Add(Item item, string nameZh, string descZh, string nameEn, string descEn, string icon)
        {
            bool zh = TextManager.currentLanguage == ChaosLang.Chinese;
            string initName = zh ? nameZh : nameEn;
            string initDesc = zh ? descZh : descEn;
            var info = new LegendAPI.ItemInfo
            {
                item = item,
                name = initName,
                icon = item.ID==TimeMedal.Id ? TimeMedal.Icon() : TimeArt.Sprite(icon),
                tier = 2,
                unlockCondition = () => item.ID==TimeMedal.Id ? TimeMedal.Earned : TimeRewards.Available(item.ID)
            };
            ItemInfoTextField.SetValue(info, BuildNativeItemText(item.ID, initName, initDesc));
            Locales[item.ID] = new RelicLocale
            {
                NameZh = nameZh,
                DescZh = descZh,
                NameEn = nameEn,
                DescEn = descEn,
                ApiInfo = info
            };
            Items.Register(info);
        }

        private static object BuildNativeItemText(string id, string displayName, string description)
        {
            object localized = Activator.CreateInstance(ItemInfoTextField.FieldType);
            AccessTools.Field(ItemInfoTextField.FieldType, "itemID")?.SetValue(localized, id);
            AccessTools.Field(ItemInfoTextField.FieldType, "displayName")?.SetValue(localized, displayName);
            AccessTools.Field(ItemInfoTextField.FieldType, "description")?.SetValue(localized, description);
            return localized;
        }

        internal static void SyncAllRelicTexts(bool force = false)
        {
            if (Locales.Count == 0 || ItemInfoTextField == null)
                return;
            ChaosLang lang = TextManager.currentLanguage;
            var nativeDict = TextManagerItemDictField?.GetValue(null) as System.Collections.IDictionary;
            if (!force && syncedLang == lang && (nativeDict == null || nativeDict.Contains(Gear)))
                return;

            TimeWardrobe.SyncNames();
            bool zh = lang == ChaosLang.Chinese;
            foreach (var kv in Locales)
            {
                string id = kv.Key;
                string name = zh ? kv.Value.NameZh : kv.Value.NameEn;
                string desc = zh ? kv.Value.DescZh : kv.Value.DescEn;
                object localized = BuildNativeItemText(id, name, desc);

                LegendAPI.ItemInfo apiInfo = kv.Value.ApiInfo;
                if (apiInfo != null)
                {
                    apiInfo.name = name;
                    ItemInfoTextField.SetValue(apiInfo, localized);
                }
                if (nativeDict != null)
                {
                    nativeDict[id] = localized;
                }
            }
            syncedLang = lang;
        }
    }

    [HarmonyPatch(typeof(TextManager), nameof(TextManager.GetItemName))]
    internal static class LocalizeTimeRelicNamePatch
    {
        private static void Prefix() => TimeRelics.SyncAllRelicTexts();
    }

    [HarmonyPatch(typeof(TextManager), nameof(TextManager.GetItemDescription))]
    internal static class LocalizeTimeRelicDescPatch
    {
        private static void Prefix() => TimeRelics.SyncAllRelicTexts();
    }

    [HarmonyPatch(typeof(TextManager), "LoadItemJSON")]
    internal static class ReloadTimeRelicJsonPatch
    {
        private static void Postfix() => TimeRelics.SyncAllRelicTexts(force: true);
    }
    public sealed class RiftSpool:Item {public RiftSpool(){ID=TimeRelics.Spool;}}
    public sealed class StellarCinder:Item {public StellarCinder(){ID=TimeRelics.Ember;}}
    public sealed class LongHilt:Item {public LongHilt(){ID=TimeRelics.Hilt;}}
    public sealed class StarVeil:Item {public StarVeil(){ID=TimeRelics.Veil;}}
    public sealed class ParallaxLens:Item {public ParallaxLens(){ID=TimeRelics.Lens;}}
    public sealed class PassageKnot:Item {public PassageKnot(){ID=TimeRelics.Knot;}}
    public sealed class MendingWatch:Item {public MendingWatch(){ID=TimeRelics.Mend;}}
    public sealed class ChippedGear:Item {public ChippedGear(){ID=TimeRelics.Gear;}}
    public sealed class PendulumBuckle:Item {public PendulumBuckle(){ID=TimeRelics.Pendulum;}}
    public sealed class ReverseSpring:Item {public ReverseSpring(){ID=TimeRelics.Spring;}}
    public sealed class TwinNeck:Item {public TwinNeck(){ID=TimeRelics.Glass;}}
    public sealed class DawnDebt:Item {public DawnDebt(){ID=TimeRelics.Debt;}}
    public sealed class BackwardHand:Item {public BackwardHand(){ID=TimeRelics.Backward;}}
    public sealed class LeakyGlass:Item {public LeakyGlass(){ID=TimeRelics.Leaky;}}
    public sealed class NeedlelessCompass:Item {public NeedlelessCompass(){ID=TimeRelics.Needleless;}}

    internal sealed class TimeRelicEffect:MonoBehaviour
    {
        private Player owner;
        private float lockUntil, drainStart, drainAmount, drainSeconds, mendReady;
        internal void MendHit(int lost){if(lost<=0 || owner==null || owner.health==null || Time.time<mendReady)return; mendReady=Time.time+8f; owner.health.RestoreHealth(Mathf.CeilToInt(lost*.5f));}
        private int floor;
        private bool armed=true,draining,waitRelease,summonAllies;
        private readonly List<TimeClone> allies=new List<TimeClone>();
        internal static TimeRelicEffect For(Player p)
        {
            var x=p.GetComponent<TimeRelicEffect>() ?? p.gameObject.AddComponent<TimeRelicEffect>();
            x.owner=p;
            return x;
        }
        internal void Protect(ref int value)
        {
            int before=owner.health.CurrentHealthValue;
            if (value>=before || before<=0) return;
            int threshold=Mathf.Max(1, Mathf.FloorToInt(owner.health.healthStat.ModifiedValue*0.2f));
            if (armed && value<=threshold && Time.time>=lockUntil)
            {
                armed=false; floor=Math.Min(before,threshold); lockUntil=Time.time+10f;
                summonAllies=true;
            }
            if(Time.time<lockUntil) value=Math.Max(value,floor);
        }
        internal void StartDrain()
        {
            if(TimeClone.IsClone(owner))return;
            drainStart=Time.time; drainAmount=owner.OverdriveProgress; draining=true;waitRelease=true;
            drainSeconds=TimeWardrobe.Wearing(owner)?5f:4f;
            ChaosTimeStop.BeginFor(owner,drainSeconds);
        }
        internal bool BlockOverdrive => draining || waitRelease;
        internal bool BlocksSlot(Player p,int slot) => BlockOverdrive && p.GetSignatureSkill()!=null && p.GetSignatureSkill().skillSlot==slot;
        private void EndDrain()
        {
            draining=false;
            if(owner!=null) owner.ForceOverdriveExpire();
        }
        private void Update()
        {
            if(owner==null || owner.health==null) return;
            if(summonAllies)
            {
                summonAllies=false;
                for(int i=0;i<2;i++)
                {
                    var ally=TimeClone.SpawnConfigured(owner,(Vector2)owner.transform.position+Vector2.right*(i==0?-1:1),false,
                        Mathf.Max(1, Mathf.RoundToInt(owner.health.healthStat.ModifiedValue)),new TimeCloneOptions{HideBar=true});
                    if(ally!=null) allies.Add(ally);
                }
            }
            if(draining)
            {
                float left=1f-(Time.time-drainStart)/drainSeconds;
                if(left<=0f || !ChaosTimeStop.Active || owner.health.CurrentHealthValue<=0) EndDrain();
                else owner.OverdriveProgress=Math.Min(owner.OverdriveProgress,Mathf.Lerp(0f,drainAmount,left));
            }
            var sig=owner.GetSignatureSkill();
            if(waitRelease && (sig==null || !owner.inputDevice.GetButton("Skill"+sig.skillSlot))) waitRelease=false;
            if(Time.time>=lockUntil || !TimeRelics.Has(owner,TimeRelics.Needleless))
            {
                ClearAllies();
                if(owner.health.HealthPercentage>0.20f) armed=true;
            }
        }
        private void ClearAllies(){foreach(var ally in allies) if(ally!=null) ally.Despawn();allies.Clear();}
        private void OnDisable(){summonAllies=false;ClearAllies();if(draining)EndDrain();waitRelease=false;}
    }
    [HarmonyPatch(typeof(Health),nameof(Health.CurrentHealthValue),MethodType.Setter)]
    internal static class NeedlelessFloor
    {
        private static void Prefix(Health __instance,ref int value)
        {
            var p=__instance.entityScript as Player;
            if(p!=null && value<__instance.CurrentHealthValue && !TimeClone.IsClone(p) && TimeRelics.Has(p,TimeRelics.Needleless))
                TimeRelicEffect.For(p).Protect(ref value);
        }
    }
    [HarmonyPatch(typeof(Player),nameof(Player.HandleOverdrive))]
    internal static class LeakySignature
    {
        private static bool Prefix(Player __instance)
        {var f=__instance.GetComponent<TimeRelicEffect>();return f==null || !f.BlockOverdrive;}
        private static bool ReplaceCast(Player p)
        {
            if(!TimeRelics.Has(p,TimeRelics.Leaky) || TimeClone.IsClone(p)) return false;
            if (!ChaosTimeStop.Active) TimeRelicEffect.For(p).StartDrain();
            return true;
        }
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions,ILGenerator gen)
        {
            var code=new List<CodeInstruction>(instructions);
            var field=AccessTools.Field(typeof(Player),"overdriveResetsCD");
            int at=code.FindIndex(c=>c.opcode==OpCodes.Ldfld && Equals(c.operand,field))-1;
            if(at<0 || code[at].opcode!=OpCodes.Ldarg_0) throw new InvalidOperationException("Cannot find signature activation.");
            var load=new CodeInstruction(OpCodes.Ldarg_0);
            load.labels.AddRange(code[at].labels);code[at].labels.Clear();
            var normal=gen.DefineLabel();code[at].labels.Add(normal);
            code.InsertRange(at,new[]{load,new CodeInstruction(OpCodes.Call,AccessTools.Method(typeof(LeakySignature),"ReplaceCast")),
                new CodeInstruction(OpCodes.Brfalse,normal),new CodeInstruction(OpCodes.Ret)});
            return code;
        }
    }
    [HarmonyPatch(typeof(Player),nameof(Player.TransitionToSkill))]
    internal static class LeakySlot
    {
        private static bool Prefix(Player __instance,int __0)
        {var f=__instance.GetComponent<TimeRelicEffect>();return f==null || !f.BlocksSlot(__instance,__0);}
    }
}

