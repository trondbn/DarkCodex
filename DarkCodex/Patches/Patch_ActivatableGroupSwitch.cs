using HarmonyLib;
using Kingmaker.UnitLogic.ActivatableAbilities;
using Kingmaker.UnitLogic.Parts;
using Shared;
using System.Linq;

namespace DarkCodex
{
    /// <summary>
    /// Activatables in a group (bardic performances, monk style strikes, judgments, ...) that don't have DeactivateImmediately keep running until their next round tick after they are turned off.
    /// Turning on another member of the group turns the old one off, but the old one still counts towards the group limit while it runs,
    /// so the new one can't start until the next round. In turn-based mode switching bard songs or style strikes only takes effect the round after.
    /// When a member of a group is about to start and the group is full, stop the members that are already turned off, so the new one starts at once.
    /// Turning a toggle off without starting another in the same group still lets it run until its next round tick, as in vanilla.
    /// </summary>
    /// <remarks>Stop() still handles the old buff: Lingering Performance keeps the old song's buff for its extra rounds.</remarks>
    [PatchInfo(Severity.Harmony | Severity.Fix, "Patch: Activatable Group Switch", "switching to another toggle of the same group (bard songs, monk style strikes and similar) takes effect at once instead of on the next round", false)]
    [HarmonyPatch]
    public static class Patch_ActivatableGroupSwitch
    {
        [HarmonyPatch(typeof(ActivatableAbility), nameof(ActivatableAbility.TryStart))]
        [HarmonyPrefix]
        public static void StopReplaced(ActivatableAbility __instance)
        {
            var group = __instance.Blueprint.Group;
            if (group == ActivatableAbilityGroup.None || !WouldStart(__instance))
                return;

            var owner = __instance.Owner;
            var members = owner.ActivatableAbilities.RawFacts.Where(a => a.Blueprint.Group == group && (a.IsStarted || a.IsOn)).ToList();
            int groupSize = owner.Get<UnitPartActivatableAbility>()?.GetGroupSize(group) ?? 1;
            if (members.Sum(a => a.Blueprint.WeightInGroup) <= groupSize)
                return;

            foreach (var old in members)
            {
                if (old == __instance || old.IsOn || !old.IsStarted)
                    continue;

                Main.PrintDebug($"{__instance.Blueprint.name} on {owner.CharacterName}: stopping replaced {old.Blueprint.name}");
                old.Stop();
            }
        }

        /// <summary>The checks TryStart makes before the group limit; if any fails, it won't start anyway and nothing must be stopped.</summary>
        private static bool WouldStart(ActivatableAbility ability)
        {
            if (!ability.IsOn || ability.IsStarted || ability.IsWaitingForTarget || !ability.IsAvailable)
                return false;

            var unit = ability.Owner.Unit;
            if (ability.Blueprint.ActivateOnCombatStarts && !unit.IsInCombat)
                return false;

            var command = ability.GetComponent<ActivatableAbilityUnitCommand>();
            if (command != null && unit.CombatState.HasCooldownForCommand(command.Type))
                return false;

            return true;
        }
    }
}
