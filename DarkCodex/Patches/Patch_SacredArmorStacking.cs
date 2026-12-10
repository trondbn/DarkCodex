using HarmonyLib;
using Kingmaker.Blueprints;
using Kingmaker.Blueprints.Items.Ecnchantments;
using Kingmaker.Designers;
using Kingmaker.EntitySystem.Entities;
using Kingmaker.Items;
using Kingmaker.UnitLogic.FactLogic;
using Kingmaker.UnitLogic.Mechanics.Actions;
using Kingmaker.UnitLogic.Parts;
using Kingmaker.Utility;
using Shared;
using System;

namespace DarkCodex
{
    /// <summary>
    /// Sacred Armor applies TemporaryArmorEnhancementBonus1-5. Vanilla adds them as a separate AC modifier, so they already stack with the armor's own bonus.
    /// TabletopTweaks-Base turns them into <see cref="ArmorEnhancementBonus"/> and only counts the highest <see cref="ArmorEnhancementBonus"/> on the armor,
    /// so +3 armor with Sacred Armor +2 stays at +3. This adds the Sacred Armor bonus on top of the armor's own bonus, up to a total of +5.
    /// </summary>
    /// <remarks>
    /// Sacred Armor enchantments are recognized by the ability that added them (ItemEnchantment.ParentContext), not by UnitPartEnchantPoolData:
    /// the armor recalculates its AC inside AddEnchantment, before the pool data records the new enchantment.
    /// </remarks>
    [PatchInfo(Severity.Harmony | Severity.Fix, "Patch: Sacred Armor Stacking", "Warpriest Sacred Armor's enhancement bonus stacks with the armor's own enhancement bonus, up to a total of +5 (TabletopTweaks otherwise uses only the higher of the two). Also stops the bonus from briefly dropping off when combat starts.", false)]
    [HarmonyPatch]
    public class Patch_SacredArmorStacking
    {
        private static readonly BlueprintGuid SacredArmorEnchantSwitchAbility = BlueprintGuid.Parse("66484ebb8d358db4692ef4445fa6ac35");
        private static readonly BlueprintGuid SacredArmorShieldEnchantSwitchAbility = BlueprintGuid.Parse("b0777d9974795a5489ff0efd735a4c2a"); // Shieldbearer

        [HarmonyPatch(typeof(GameHelper), nameof(GameHelper.GetItemEnhancementBonus), [typeof(ItemEntity)])]
        [HarmonyPostfix]
        [HarmonyPriority(Priority.Last)] // after TabletopTweaks' postfix
        public static void Postfix(ItemEntity item, ref int __result)
        {
            var armor = item as ItemEntityArmor ?? (item as ItemEntityShield)?.ArmorComponent;
            if (armor == null)
                return;

            int innate = 0;
            int sacred = 0;
            foreach (var enchantment in armor.Enchantments)
            {
                var component = enchantment.GetComponent<ArmorEnhancementBonus>();
                if (component == null)
                    continue;
                if (IsSacredArmor(enchantment))
                    sacred += component.EnhancementValue;
                else
                    innate = Math.Max(innate, component.EnhancementValue);
            }

            // without TabletopTweaks the Sacred Armor enchantments have no ArmorEnhancementBonus, so sacred is 0 and nothing changes
            if (sacred > 0)
                __result = Math.Max(__result, Math.Min(innate + sacred, 5));
        }

        /// <summary>
        /// The enchantments last exactly 1 round and SacredArmorOnBuff reapplies them every round. When combat starts the rounds re-sync
        /// and the enchantment can expire several seconds before the next reapply, so the bonus flickers off. One extra round of duration
        /// covers the gap. The reapply clears the old enchantment first, so they never overlap.
        /// </summary>
        [HarmonyPatch(typeof(ContextActionArmorEnchantPool), nameof(ContextActionArmorEnchantPool.RunAction))]
        [HarmonyPostfix]
        public static void ExtendDuration1(ContextActionArmorEnchantPool __instance)
        {
            if (__instance.EnchantPool == EnchantPoolType.SacredArmorPool)
                ExtendDuration(__instance.Context.MaybeCaster);
        }

        [HarmonyPatch(typeof(ContextActionShieldArmorEnchantPool), nameof(ContextActionShieldArmorEnchantPool.RunAction))]
        [HarmonyPostfix]
        public static void ExtendDuration2(ContextActionShieldArmorEnchantPool __instance)
        {
            if (__instance.EnchantPool == EnchantPoolType.SacredArmorPool)
                ExtendDuration(__instance.Context.MaybeCaster);
        }

        private static void ExtendDuration(UnitEntityData? caster)
        {
            var poolData = caster?.Get<UnitPartEnchantPoolData>();
            if (poolData == null)
                return;

            foreach (var description in poolData.m_EnchantPoolDataDescriptions)
            {
                if (description.Pool != EnchantPoolType.SacredArmorPool)
                    continue;
                var item = description.ItemRef.Entity;
                if (item == null)
                    continue;
                foreach (var id in description.Enchantments)
                {
                    if (item.Facts.FindById(id) is ItemEnchantment enchantment && enchantment.EndTime > TimeSpan.Zero)
                        enchantment.EndTime += 1.Rounds().Seconds;
                }
            }
        }

        private static bool IsSacredArmor(ItemEnchantment enchantment)
        {
            var guid = enchantment.ParentContext?.SourceAbility?.AssetGuid;
            return guid == SacredArmorEnchantSwitchAbility || guid == SacredArmorShieldEnchantSwitchAbility;
        }
    }
}
