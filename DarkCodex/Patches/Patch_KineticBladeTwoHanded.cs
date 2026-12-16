using HarmonyLib;
using Kingmaker.Blueprints;
using Kingmaker.Items;
using Kingmaker.Items.Slots;
using Kingmaker.UnitLogic.Class.Kineticist;
using Kingmaker.View.Animation;
using Shared;

namespace DarkCodex
{
    /// <summary>
    /// Kinetic blades use the two-handed animation set (e.g. SlashingOneHanded becomes SlashingTwoHanded) while the other hand is empty.
    /// Purely visual: the blade's rules (weapon type, damage, Power Attack, ...) are unchanged.
    /// Applies to every weapon with a <see cref="WeaponKineticBlade"/> component, so vanilla, DarkCodex and other mods' blades alike.
    /// </summary>
    [PatchInfo(Severity.Harmony, "Patch: Kinetic Blade Two-Handed", "kinetic blades are animated as wielded in two hands while the other hand is empty (visual only)", true)]
    [HarmonyPatch]
    public class Patch_KineticBladeTwoHanded
    {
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
    }
}
