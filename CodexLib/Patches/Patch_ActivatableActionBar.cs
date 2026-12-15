using HarmonyLib;
using Kingmaker.UI.UnitSettings;

namespace CodexLib.Patches
{
    /// <summary>
    /// Adds logic for automatic-only activatable. Set WeightInGroup to restrict use of Activatable.
    /// </summary>
    //[PatchInfo(Severity.Harmony, "Patch: Activatable ActionBar", "adds logic for automatic-only activatable", false)]
    [HarmonyPatch]
    public static class Patch_ActivatableActionBar
    {
        [HarmonyPatch(typeof(MechanicActionBarSlotActivableAbility), nameof(MechanicActionBarSlotActivableAbility.OnClick))]
        [HarmonyPrefix]
        public static bool Prefix(MechanicActionBarSlotActivableAbility __instance)
        {
            if (!__instance.ActivatableAbility.IsOn && __instance.ActivatableAbility.Blueprint.WeightInGroup == Const.NoManualOn)
            {
                return false;
            }
            if (__instance.ActivatableAbility.IsOn && __instance.ActivatableAbility.Blueprint.WeightInGroup == Const.NoManualOff)
            {
                return false;
            }
            if (__instance.ActivatableAbility.Blueprint.WeightInGroup == Const.NoManualAny)
            {
                return false;
            }
            return true;
        }

        /// <summary>
        /// Shows the burn cost of Energize Weapon / Kinetic Fist for the selected element, like kinetic blades do.
        /// </summary>
        [HarmonyPatch(typeof(MechanicActionBarSlotActivableAbility), nameof(MechanicActionBarSlotActivableAbility.GetResource))]
        [HarmonyPostfix]
        public static void ShowEnergizeBurn(MechanicActionBarSlotActivableAbility __instance, ref int __result)
        {
            try
            {
                var act = __instance.ActivatableAbility;
                if (act?.Blueprint.GetComponent<KineticEnergizeFist>() == null)
                    return;

                int burn = -1;
                act.CallComponents<KineticEnergizeFist>(c => burn = c.GetActionBarBurnCost());
                __result = burn;
            } catch (Exception e) { Helper.PrintDebug(e.ToString()); }
        }

        /// <summary>
        /// A burn cost of 0 must not grey the slot out (the base logic treats 0 as "no resource left").
        /// </summary>
        [HarmonyPatch(typeof(MechanicActionBarSlotActivableAbility), nameof(MechanicActionBarSlotActivableAbility.IsDisabled))]
        [HarmonyPostfix]
        public static void EnergizeNotDisabledByBurn(MechanicActionBarSlotActivableAbility __instance, int resourceCount, ref bool __result)
        {
            if (!__result || resourceCount != 0)
                return;

            var act = __instance.ActivatableAbility;
            if (act?.Blueprint.GetComponent<KineticEnergizeFist>() != null)
                __result = !act.Owner.State.IsConscious;
        }
    }
}
