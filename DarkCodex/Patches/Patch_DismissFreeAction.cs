using HarmonyLib;
using Kingmaker.UnitLogic.Abilities;
using Kingmaker.UnitLogic.Abilities.Components.TargetCheckers;
using Kingmaker.UnitLogic.Commands.Base;
using Shared;

namespace DarkCodex
{
    /// <summary>
    /// Dismiss abilities (Dismiss Area Effect, Kineticist Dismiss Infusion and any mod ability built the same way) are standard actions.
    /// Every dismiss ability targets an area effect through <see cref="AbilityTargetIsAreaEffectFromCaster"/>, so use that component to find them
    /// instead of the blueprint name; the Dismissal spell, for example, doesn't have it.
    /// </summary>
    [PatchInfo(Severity.Harmony, "Patch: Dismiss Free Action", "abilities that dismiss your area effects (Dismiss Area Effect, Dismiss Infusion and similar) are free actions instead of standard actions", true)]
    [HarmonyPatch]
    public class Patch_DismissFreeAction
    {
        [HarmonyPatch(typeof(AbilityData), nameof(AbilityData.RuntimeActionType), MethodType.Getter)]
        [HarmonyPostfix]
        public static void Postfix(AbilityData __instance, ref UnitCommand.CommandType __result)
        {
            if (__result != UnitCommand.CommandType.Free
                && __instance.Blueprint.GetComponent<AbilityTargetIsAreaEffectFromCaster>() != null)
            {
                __result = UnitCommand.CommandType.Free;
            }
        }
    }
}
