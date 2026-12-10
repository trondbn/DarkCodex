using HarmonyLib;
using Kingmaker.Blueprints.Items.Ecnchantments;
using Kingmaker.Designers;
using Kingmaker.Items;
using Kingmaker.UnitLogic.FactLogic;
using Kingmaker.UnitLogic.Parts;
using Shared;
using System;
using System.Collections.Generic;

namespace DarkCodex
{
    /// <summary>
    /// Sacred Armor applies TemporaryArmorEnhancementBonus1-5. Vanilla adds them as a separate AC modifier, so they already stack with the armor's own bonus.
    /// TabletopTweaks-Base turns them into <see cref="ArmorEnhancementBonus"/> and only counts the highest <see cref="ArmorEnhancementBonus"/> on the armor,
    /// so +3 armor with Sacred Armor +2 stays at +3. This adds the Sacred Armor bonus on top of the armor's own bonus, up to a total of +5.
    /// The +5 cap is also enforced when Sacred Armor picks its bonus (ContextActionArmorEnchantPool), so this rarely matters.
    /// </summary>
    [PatchInfo(Severity.Harmony | Severity.Fix, "Patch: Sacred Armor Stacking", "Warpriest Sacred Armor's enhancement bonus stacks with the armor's own enhancement bonus, up to a total of +5. Only has an effect with TabletopTweaks, which otherwise uses only the higher of the two.", false)]
    [HarmonyPatch]
    public class Patch_SacredArmorStacking
    {
        [HarmonyPatch(typeof(GameHelper), nameof(GameHelper.GetItemEnhancementBonus), [typeof(ItemEntity)])]
        [HarmonyPostfix]
        [HarmonyPriority(Priority.Last)] // after TabletopTweaks' postfix
        public static void Postfix(ItemEntity item, ref int __result)
        {
            var armor = item as ItemEntityArmor ?? (item as ItemEntityShield)?.ArmorComponent;
            var poolData = armor?.Wielder?.Unit?.Get<UnitPartEnchantPoolData>();
            if (poolData == null)
                return;

            // the enchantments Sacred Armor put on this armor (or on the shield's armor component, for Shieldbearer)
            HashSet<string>? sacred = null;
            foreach (var description in poolData.m_EnchantPoolDataDescriptions)
            {
                if (description.Pool == EnchantPoolType.SacredArmorPool && description.ItemRef.Entity == armor)
                    (sacred ??= []).UnionWith(description.Enchantments);
            }
            if (sacred == null)
                return;

            int innate = 0;
            int sacredBonus = 0;
            foreach (var enchantment in armor!.Enchantments)
            {
                var component = enchantment.GetComponent<ArmorEnhancementBonus>();
                if (component == null)
                    continue;
                if (sacred.Contains(enchantment.UniqueId))
                    sacredBonus += component.EnhancementValue;
                else
                    innate = Math.Max(innate, component.EnhancementValue);
            }

            // without TabletopTweaks the Sacred Armor enchantments have no ArmorEnhancementBonus, so sacredBonus is 0 and nothing changes
            if (sacredBonus > 0)
                __result = Math.Max(__result, Math.Min(innate + sacredBonus, 5));
        }
    }
}
