using HarmonyLib;
using Kingmaker.UnitLogic.Commands;
using Kingmaker.View.MapObjects;
using Shared;

namespace DarkCodex
{
    /// <summary>
    /// Picking a lock or disarming a trap plays a long interact animation, and the skill check only happens when the animation acts.
    /// <see cref="Kingmaker.UnitLogic.Commands.Base.UnitCommand.Tick"/> acts on the first tick when a command has no animation,
    /// so skipping the animation makes the check (and its result) instantaneous.
    /// Only lock and trap interactions are affected:
    /// <list type="bullet">
    /// <item>the interaction has a detected, active trap (DisarmTrap animation)</item>
    /// <item>the interaction is locked and needs a Trickery check (ShouldDisableDevice, the lockpick animation)</item>
    /// <item>the interaction is the trap object itself (DisableTrapInteractionPart)</item>
    /// </list>
    /// Opening unlocked doors, chests and levers keeps its animation. The action type is unchanged (still a standard action in turn-based combat).
    /// </summary>
    [PatchInfo(Severity.Harmony, "Patch: Instant Unlock Disarm", "unlocking locks and disarming traps is instantaneous, without the interact animation", true)]
    [HarmonyPatch]
    public class Patch_InstantUnlockDisarm
    {
        [HarmonyPatch(typeof(UnitInteractWithObject), "TriggerAnimation")]
        [HarmonyPrefix]
        public static bool Prefix(UnitInteractWithObject __instance)
        {
            var interaction = __instance.Interaction;
            if (interaction == null)
                return true;

            if (interaction is DisableTrapInteractionPart
                || interaction.HasVisibleTrap()
                || interaction.ShouldDisableDevice())
            {
                Main.PrintDebug($"Skipping interact animation of {__instance.Executor} on {interaction.Owner}");
                return false;
            }
            return true;
        }
    }
}
