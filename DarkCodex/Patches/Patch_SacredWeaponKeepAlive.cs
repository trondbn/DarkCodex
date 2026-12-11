using HarmonyLib;
using Kingmaker.Blueprints;
using Kingmaker.Designers;
using Kingmaker.EntitySystem.Entities;
using Kingmaker.Items;
using Kingmaker.UnitLogic.ActivatableAbilities;
using Kingmaker.UnitLogic.FactLogic;
using Kingmaker.UnitLogic.Parts;
using Shared;
using System.Linq;

namespace DarkCodex
{
    /// <summary>
    /// Sacred Weapon enchants the weapon once when turned on, for 40 rounds, and never again while it stays on.
    /// The enchantment is lost while the toggle stays on: after 40 rounds, when time passes on a map change, or when the pool is cleared on load or weapon swap.
    /// With Limitless Sacred Warpriest the toggle stays on outside combat, so this happens all the time.
    /// Each round, if Sacred Weapon is on but its enchantment is gone, reapply the toggle's buff, which runs the vanilla enchant action again.
    /// </summary>
    /// <remarks>Shieldbearer's Sacred Weapon on the shield reapplies every round by itself and isn't affected.</remarks>
    [PatchInfo(Severity.Harmony | Severity.Fix, "Patch: Sacred Weapon Keep Alive", "Warpriest Sacred Weapon reapplies its weapon enchantment if it is lost while Sacred Weapon is still on, for example after 40 rounds, a map change, loading a save or swapping weapons.", false)]
    [HarmonyPatch]
    public class Patch_SacredWeaponKeepAlive
    {
        private static readonly BlueprintGuid SacredWeaponOnBuff = BlueprintGuid.Parse("2f23486631cf91941a0e3391016815a1");
        private static readonly BlueprintGuid SacredWeaponOnBuffSecondary = BlueprintGuid.Parse("99af385a80ba489c91fe612311658b56");

        [HarmonyPatch(typeof(ActivatableAbility), nameof(ActivatableAbility.OnNewRound))]
        [HarmonyPostfix]
        public static void Postfix(ActivatableAbility __instance)
        {
            if (!__instance.IsOn || !__instance.IsStarted || __instance.AppliedBuff == null)
                return;

            var buff = __instance.Blueprint.Buff?.AssetGuid;
            bool secondary;
            if (buff == SacredWeaponOnBuff)
                secondary = false;
            else if (buff == SacredWeaponOnBuffSecondary)
                secondary = true;
            else
                return;

            var unit = __instance.Owner.Unit;
            if (HasEnchantment(unit))
                return;

            // nothing to add: weapon is already +5 and no properties are chosen; don't reapply every round for nothing
            var hand = secondary ? unit.Body.SecondaryHand : unit.Body.PrimaryHand;
            var weapon = hand.HasWeapon ? hand.MaybeWeapon : unit.Body.EmptyHandWeapon;
            if (weapon == null)
                return;
            if (GameHelper.GetItemEnhancementBonus(weapon) >= 5
                && !unit.Buffs.SelectFactComponents<AddBondProperty>().Any(p => p.EnchantPool == EnchantPoolType.SacredWeaponPool))
                return;

            Main.PrintDebug($"Sacred Weapon lost its enchantment on {unit.CharacterName}, reapplying");
            __instance.ReapplyBuff();
        }

        /// <summary>True if an equipped item still carries an enchantment from the Sacred Weapon pool.</summary>
        private static bool HasEnchantment(UnitEntityData unit)
        {
            var poolData = unit.Get<UnitPartEnchantPoolData>();
            if (poolData == null)
                return false;

            foreach (var description in poolData.m_EnchantPoolDataDescriptions)
            {
                if (description.Pool != EnchantPoolType.SacredWeaponPool)
                    continue;
                var item = description.ItemRef.Entity;
                if (item == null || item.Wielder?.Unit != unit)
                    continue;
                if (description.Enchantments.Any(id => item.Facts.FindById(id) != null))
                    return true;
            }
            return false;
        }
    }
}
