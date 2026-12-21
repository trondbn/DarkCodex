using HarmonyLib;
using Kingmaker.Blueprints;
using Kingmaker.Items;
using Kingmaker.Items.Slots;
using Kingmaker.ResourceLinks;
using Kingmaker.UnitLogic.Class.Kineticist;
using Kingmaker.View.Animation;
using Kingmaker.View.Equipment;
using Shared;
using UnityEngine;

namespace DarkCodex
{
    /// <summary>
    /// Kinetic blades use the two-handed animation set (e.g. SlashingOneHanded becomes SlashingTwoHanded) and the elven curved blade model while the other hand is empty.
    /// Purely visual: the blade's rules (weapon type, damage, Power Attack, ...) are unchanged.
    /// Applies to every weapon with a <see cref="WeaponKineticBlade"/> component, so vanilla, DarkCodex and other mods' blades alike.
    /// </summary>
    [PatchInfo(Severity.Harmony, "Patch: Kinetic Blade Two-Handed", "kinetic blades are animated as wielded in two hands and look like an elven curved blade while the other hand is empty (visual only)", true)]
    [HarmonyPatch]
    public class Patch_KineticBladeTwoHanded
    {
        private const string ElvenCurvedBladeModel = "8380909bfa6ec2647abc801a64ff664d"; // ElvenCurvedBlade (weapon type) model
        private static GameObject _elvenCurvedBladeModel;

        [HarmonyPatch(typeof(ItemEntityWeapon), nameof(ItemEntityWeapon.GetAnimationStyle))]
        [HarmonyPostfix]
        public static void Postfix(ItemEntityWeapon __instance, bool forDollRoom, ref WeaponAnimationStyle __result)
        {
            // Only replace the blueprint's own style, so other switches (shield, double weapon, grip) win.
            if (__result != __instance.Blueprint.VisualParameters.AnimStyle)
                return;

            if (__instance.Blueprint.GetComponent<WeaponKineticBlade>() == null)
                return;

            if (__instance.HoldingSlot is not HandSlot slot || slot.PairSlot.HasItem)
                return;

            // Same guard the game uses before switching a weapon's grip animation.
            var unit = __instance.Wielder?.Unit;
            if (unit?.View == null || (unit.AreHandsBusyWithAnimation && !forDollRoom) || !unit.View.CharacterAvatar)
                return;

            var (switched, style) = __instance.TrySwitchAnimationToTwoHanded();
            if (switched)
                __result = style;
        }

        /// <summary>
        /// Shows the elven curved blade model instead of the blade's own model while the other hand is empty.
        /// The blade's enchantment FX attach to whatever model is shown.
        /// </summary>
        [HarmonyPatch(typeof(UnitViewHandSlotData), nameof(UnitViewHandSlotData.GetFxPrefab))]
        [HarmonyPostfix]
        public static void Postfix_Model(UnitViewHandSlotData __instance, ref GameObject __result)
        {
            if (__result == null || !UseCurvedBlade(__instance))
                return;

            if (_elvenCurvedBladeModel == null)
                _elvenCurvedBladeModel = new PrefabLink { AssetId = ElvenCurvedBladeModel }.Load();
            if (_elvenCurvedBladeModel != null)
                __result = _elvenCurvedBladeModel;
        }

        /// <summary>
        /// The game only rebuilds the model of the hand that changed, so rebuild the blade when its other hand becomes empty or gets an item.
        /// </summary>
        [HarmonyPatch(typeof(UnitViewHandsEquipment), nameof(UnitViewHandsEquipment.HandleEquipmentSlotUpdated))]
        [HarmonyPostfix]
        public static void Postfix_OtherHand(UnitViewHandsEquipment __instance, HandSlot slot, ItemEntity previousItem)
        {
            if (!__instance.Active || (previousItem != null) == slot.HasItem)
                return;

            var blade = __instance.GetSlotData(slot.PairSlot);
            if (blade == null || blade.IsMismatched || !IsKineticBlade(blade.VisibleItem))
                return;

            blade.MatchVisuals();
        }

        private static bool UseCurvedBlade(UnitViewHandSlotData data)
        {
            return IsKineticBlade(data.VisibleItem) && !data.Slot.PairSlot.HasItem;
        }

        private static bool IsKineticBlade(ItemEntity item)
        {
            return item is ItemEntityWeapon weapon && weapon.Blueprint.GetComponent<WeaponKineticBlade>() != null;
        }
    }
}
