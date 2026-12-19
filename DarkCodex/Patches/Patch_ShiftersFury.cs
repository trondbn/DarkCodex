using HarmonyLib;
using Kingmaker.EntitySystem.Entities;
using Kingmaker.Items.Slots;
using Kingmaker.UI.MVVM._VM.ActionBar;
using Kingmaker.UI.UnitSettings;
using Kingmaker.UnitLogic.ActivatableAbilities;
using Kingmaker.UnitLogic.Commands;
using Kingmaker.UnitLogic.Parts;
using Shared;
using System.Collections.Generic;
using System.Linq;

namespace DarkCodex
{
    /// <summary>
    /// Shifter's Fury (DLC) lets the shifter pick one natural weapon that attacks at full base attack bonus with iterative attacks.
    /// <list type="bullet">
    /// <item>Vanilla still makes full attacks in the usual order (hands, then limbs), so the selected weapon often strikes last.
    /// The first attack of the selected weapon is moved to the front of the full attack.</item>
    /// <item>A single attack (standard action, attack after moving) uses the primary hand or the first limb, not the selected weapon. It uses the selected weapon instead.</item>
    /// <item>The Shifter's Fury toggle can't be turned on by itself; its weapons are listed as conversions. Clicking it or pressing its hotkey did nothing:
    /// only the small arrow opened the list. Clicking or pressing the hotkey opens the list too.</item>
    /// </list>
    /// </summary>
    /// <remarks>A charge with a charge weapon (from UnitPartChargeWeapon) keeps that weapon first. Monsters whose animation set defines attack sequences may still reorder attacks for animation.</remarks>
    [PatchInfo(Severity.Harmony | Severity.Fix, "Patch: Shifter's Fury", "the weapon selected with Shifter's Fury makes the first attack of a full attack and the attack of a standard action; clicking Shifter's Fury on the action bar or pressing its hotkey opens the weapon list", false)]
    [HarmonyPatch]
    public static class Patch_ShiftersFury
    {
        [HarmonyPatch(typeof(UnitAttack), nameof(UnitAttack.CreateFullAttack))]
        [HarmonyPostfix]
        public static void FullAttackFirst(UnitAttack __instance, List<AttackHandInfo> __result)
        {
            if (__result == null || __result.Count < 2 || HasChargeWeapon(__instance))
                return;

            var slot = GetFurySlot(__instance.Executor);
            if (slot == null)
                return;

            int index = __result.FindIndex(a => a.Hand == slot);
            if (index <= 0)
                return;

            var attack = __result[index];
            __result.RemoveAt(index);
            __result.Insert(0, attack);
        }

        [HarmonyPatch(typeof(UnitAttack), nameof(UnitAttack.CreateSingleAttack))]
        [HarmonyPostfix]
        public static void SingleAttackFury(UnitAttack __instance, ref List<AttackHandInfo> __result)
        {
            if (HasChargeWeapon(__instance))
                return;

            var slot = GetFurySlot(__instance.Executor);
            if (slot == null || (__result != null && __result.Count == 1 && __result[0].Hand == slot))
                return;

            __result = [new AttackHandInfo(slot, 0)];
        }

        [HarmonyPatch(typeof(ActionBarSlotVM), nameof(ActionBarSlotVM.OnMainClick))]
        [HarmonyPrefix]
        public static bool ClickOpensList(ActionBarSlotVM __instance)
        {
            if (__instance.MechanicActionBarSlot is not MechanicActionBarSlotActivableAbility slot
                || slot.ActivatableAbility?.Blueprint.GetComponent<ShiftersFury>() == null
                || slot.GetConvertedAbilityData().Count == 0)
                return true;

            __instance.OnShowConvertRequest();
            return false;
        }

        /// <summary>The game puts the charge weapon first on a charge; leave that alone.</summary>
        private static bool HasChargeWeapon(UnitAttack attack)
        {
            return attack.IsCharge && attack.Executor.Get<UnitPartChargeWeapon>()?.WeaponSlot?.HasWeapon == true;
        }

        /// <summary>The slot that holds the weapon selected with Shifter's Fury, or null if none is selected.</summary>
        private static WeaponSlot? GetFurySlot(UnitEntityData unit)
        {
            var part = unit?.Get<ShiftersFuryPart>();
            if (part == null || !part.HasAppliedFacts)
                return null;

            var data = part.AppliedBuffsData().FirstOrDefault(d => d?.Weapon != null);
            if (data == null)
                return null;

            var body = unit.Body;
            WeaponSlot? slot = data.Hand switch
            {
                ShiftersFury.HandType.PrimaryHand => body.PrimaryHand,
                ShiftersFury.HandType.SecondaryHand => body.SecondaryHand,
                _ => body.AdditionalLimbs.FirstOrDefault(l => l.MaybeWeapon == data.Weapon),
            };

            if (slot == null || !slot.HasWeapon || slot.MaybeWeapon != data.Weapon)
                return null;
            return slot;
        }
    }
}
