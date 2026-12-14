using System.Collections.Generic;
using HarmonyLib;
using LegendAPI;
using UnityEngine;

namespace ChaosFlame
{
    internal sealed class BloodRobe : MonoBehaviour
    {
        internal const string Id = "PersonalBloodlustRobe";
        private const float ShieldCapMultiplier = 3f;
        // Runs before ordinary health bonuses, preserving growth from the robe and other equipment.
        private sealed class StartingHealth : NumVarStatMod
        {
            internal StartingHealth() : base(Id+".Base",0,int.MinValue,VarStatModType.Multiplicative) {}
            public override void Apply(VarStat<float> stat) { stat.ModifiedValue *= 30f / Mathf.Max(1f,stat.BaseValue); }
        }
        private sealed class DamageGrowthMod : NumVarStatMod
        {
            internal DamageGrowthMod() : base(Id+".Damage",0,12,VarStatModType.LateMultiplicative) {}
            public override void Apply(VarStat<float> stat)
            {
                if (modValue <= 0f) return;
                float before = stat.ModifiedValue;
                float scaled = before * (1f + modValue);
                stat.ModifiedValue = Mathf.Approximately(before, Mathf.Round(before)) ? Mathf.Round(scaled) : scaled;
            }
        }
        private readonly StartingHealth startingHealth = new StartingHealth();
        private readonly NumVarStatMod healthBonus = new NumVarStatMod(Id, 0, 12, VarStatModType.Multiplicative);
        private readonly NumVarStatMod healingBonus = new NumVarStatMod(Id, 0, 12, VarStatModType.Multiplicative);
        private readonly NumVarStatMod odRateBonus = new NumVarStatMod(Id+".ODRate", 0, 12, VarStatModType.Multiplicative);
        private readonly DamageGrowthMod damageBonus = new DamageGrowthMod();
        private readonly BoolVarStatMod overheal = new BoolVarStatMod(Id, true);
        private readonly ShieldCapacity shieldCapacity = new ShieldCapacity();
        private Player owner;
        private int kills;
        private int drainRemainder;
        private float regenFraction, regenClock;
        private readonly NumVarStatMod critBonus=new NumVarStatMod(Id+".Crit",0);
        private string saveKey;
        private bool wearing;

        private int ShieldCeiling => Mathf.FloorToInt(owner.health.healthStat.ModifiedValue * ShieldCapMultiplier);

        // The box and the robe use the same native shield pool. Other shield sources keep their capacity.
        private sealed class ShieldCapacity : NumVarStatMod
        {
            internal ShieldCapacity() : base(Id, 0, 20, VarStatModType.Custom) {}
            public override void Apply(VarStat<float> stat) { stat.ModifiedValue = Mathf.Max(stat.ModifiedValue, modValue); }
        }
        internal const string NameZh = "嗜血法袍";
        internal const string NameEn = "Bloodlust Robe";
        private const string DescZh = "基础生命上限30。穿着时每击杀一个敌人，法袍永久增加0.05%生命上限、0.03%特殊充能率、0.01%伤害、0.05%受到的治疗、0.05个百分点暴击率，以及每秒0.05%最大生命的自然回复。暴击吸取实际伤害的5%。过量治疗等量转为护盾，护盾上限为当前最大生命值的300%。";
        private const string DescEn = "Starts with 30 max health. Each enemy defeated while wearing this outfit permanently adds 0.05% max health, 0.03% signature charge rate, 0.01% damage, 0.05% healing received, 0.05 percentage points of critical chance, and health regeneration equal to 0.05% of max health per second. Critical hits heal you for 5% of damage dealt. Excess healing becomes a shield capped at 300% of max health.";

        internal static void Register()
        {
            Outfits.Register(new OutfitInfo {
                name = NameEn, outfit = new Outfit(Id, 0, new List<OutfitModStat>{ new OutfitModStat(Outfits.CustomModType) }, true),
                customDesc = (extra, mods) => TextManager.currentLanguage == ChaosLang.Chinese ? DescZh : DescEn
            });
        }
        internal static BloodRobe For(Player player)
        {
            var robe = player.GetComponent<BloodRobe>();
            if (robe == null) { robe = player.gameObject.AddComponent<BloodRobe>(); robe.owner = player; }
            robe.SetWearing(player.outfitID == Id);
            return robe;
        }
        private void SetWearing(bool value)
        {
            if (wearing == value || owner.health == null) return;
            wearing = value;
            Health h = owner.health;
            h.allowOverheal.Modify(overheal, value);
            if (value)
            {
                saveKey = Id + ".P" + owner.playerID + ".Kills.";
                kills = 0;
                var flags = GameDataManager.gameData?.npcDataDictionary;
                if (flags != null)
                    for (int bit = 0; bit < 31; bit++)
                        if (flags.TryGetValue(saveKey + bit, out bool on) && on) kills |= 1 << bit;
                h.healthStat.AddMod(startingHealth);
                ApplyGrowth();
                h.healEventHandlers += OnHeal;
            }
            else
            {
                h.healEventHandlers -= OnHeal;
                h.healthStat.RemoveMod(healthBonus);
                h.healthStat.RemoveMod(startingHealth);
                h.healModifierStat.RemoveMod(healingBonus);
                h.shieldStat.RemoveMod(shieldCapacity);
                StatManager.ModifyAllStatData(critBonus,owner.skillCategory,StatData.critChStr,CombatSkill,false);
                StatManager.ModifyAllStatData(odRateBonus,owner.skillCategory,StatData.odProgStr,CombatSkill,false);
                StatManager.ModifyAllStatData(damageBonus,owner.skillCategory,StatData.damageStr,CombatSkill,false);
                regenFraction=regenClock=0f;
                drainRemainder = 0;
            }
        }
        private void ApplyGrowth()
        {
            healthBonus.modValue = kills * .0005f;
            healingBonus.modValue = kills * .0005f;
            odRateBonus.modValue = kills * .0003f;
            damageBonus.modValue = kills * .0001f;
            critBonus.modValue = kills * .0005f;
            StatManager.ModifyAllStatData(critBonus,owner.skillCategory,StatData.critChStr,CombatSkill);
            StatManager.ModifyAllStatData(odRateBonus,owner.skillCategory,StatData.odProgStr,CombatSkill);
            StatManager.ModifyAllStatData(damageBonus,owner.skillCategory,StatData.damageStr,CombatSkill);
            owner.health.healthStat.AddMod(healthBonus);
            owner.health.healModifierStat.AddMod(healingBonus);
            if (owner.health.shieldStat.GetModIndex(Id) >= 0)
            {
                shieldCapacity.modValue = ShieldCeiling;
                owner.health.shieldStat.AddMod(shieldCapacity);
            }
        }
        private static bool CombatSkill(StatData data)=>!data.GetValue<bool>(StatData.isStatStr);
        private void Update()
        {
            if(!wearing || kills==0 || owner==null || owner.IsDead)return;
            regenClock+=Time.deltaTime;
            if(regenClock<1f)return;
            int seconds=Mathf.FloorToInt(regenClock);regenClock-=seconds;
            var h=owner.health;
            if(h.HealthPercentage>=1f && h.CurrentShieldValue>=ShieldCeiling)
            { regenFraction=0;return; }
            regenFraction+=h.healthStat.ModifiedValue*kills*.0005f*seconds;
            int points=Mathf.FloorToInt(regenFraction);
            if(points>0){regenFraction-=points;h.RestoreHealth(points,playSound:false);}
        }
        internal void OnHit(int damage, bool critical, bool killed)
        {
            if (!wearing) return;
            if (killed && kills < int.MaxValue)
            {
                // The native save stores NPC flags as booleans. Only write bits changed by this kill.
                var flags = GameDataManager.gameData?.npcDataDictionary;
                if (flags != null)
                {
                    int old = kills++;
                    for (int bit = 0, changes = old ^ kills; changes != 0; bit++, changes >>= 1)
                        if ((changes & 1) != 0) flags[saveKey + bit] = (kills & (1 << bit)) != 0;
                    ApplyGrowth();
                }
            }
            if (!critical || owner.health.CurrentHealthValue <= 0) return;
            long total = (long)damage + drainRemainder;
            drainRemainder = (int)(total % 20);
            BloodLink.Heal(owner, (int)(total / 20));
        }
        private void OnHeal(int restored, int overflow)
        {
            if (overflow <= 0 || owner.health.CurrentHealthValue <= 0) return;
            var h = owner.health;
            int ceiling = ShieldCeiling;
            int add = Mathf.Min(overflow, ceiling - h.CurrentShieldValue);
            if (add <= 0) return;
            if (shieldCapacity.modValue != ceiling || h.shieldStat.GetModIndex(Id) < 0)
            {
                shieldCapacity.modValue = ceiling;
                h.shieldStat.AddMod(shieldCapacity);
            }
            h.CurrentShieldValue += add;
        }
        private void OnDestroy() { if (owner != null && owner.health != null) SetWearing(false); }
    }
    [HarmonyPatch(typeof(Player),nameof(Player.SetPlayerOutfitColor))]
    internal static class BloodRobePalette
    {
        private static Texture2D original, crimson;
        private static void Prefix(Player __instance)
        {
            var renderer=__instance.spriteRenderer;
            if(renderer==null) return;
            var mat=renderer.material;
            var texture=mat.GetTexture("_Palette") as Texture2D;
            if(texture==null) return;
            if(__instance.outfitID!=BloodRobe.Id)
            {
                if(texture==crimson) mat.SetTexture("_Palette",original);
                return;
            }
            if(texture==crimson) return;
            if(texture!=original || crimson==null)
            {
                original=texture;
                crimson=Object.Instantiate(texture);
                crimson.name="Bloodlust Crimson";
                int blueRow=Mathf.Clamp(Mathf.RoundToInt(11f*texture.height/mat.GetFloat("_PaletteCount")),1,texture.height-1);
                var pixels=texture.GetPixels32();
                // Only recolor cloth entries, identified by their change between the native red and blue robes.
                for(int x=0;x<texture.width;x++)
                {
                    Color32 c=pixels[x], other=pixels[blueRow*texture.width+x];
                    if(c.a==0 || Mathf.Abs(c.r-other.r)+Mathf.Abs(c.g-other.g)+Mathf.Abs(c.b-other.b)<20)continue;
                    float v=Mathf.Max(c.r,c.g,c.b)/255f;
                    pixels[x]=new Color(.84f*v,.018f*v+.09f*v*v*v,.035f*v+.11f*v*v*v,c.a/255f);
                }
                crimson.SetPixels32(pixels);crimson.Apply(false,false);
            }
            mat.SetTexture("_Palette",crimson);
        }
    }
    [HarmonyPatch(typeof(Player),nameof(Player.EquipOutfit))]
    internal static class EquipBloodRobe
    {
        private static void Postfix(Player __instance,bool __result)
        {
            if (!__result || TimeClone.IsClone(__instance)) return;
            if (__instance.outfitID == BloodRobe.Id || __instance.GetComponent<BloodRobe>() != null) BloodRobe.For(__instance);
        }
    }
}
