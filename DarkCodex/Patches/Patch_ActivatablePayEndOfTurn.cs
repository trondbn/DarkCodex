using HarmonyLib;
using Kingmaker.EntitySystem.Entities;
using Kingmaker.UnitLogic.ActivatableAbilities;
using Kingmaker.UnitLogic.Commands.Base;
using Shared;
using System.Linq;
using TurnBased.Controllers;

namespace DarkCodex
{
    /// <summary>
    /// In turn-based combat, activatables with <see cref="ActivatableRunActionsAround"/> (Cackle/Chant passive) pay their move action at the end of the turn instead of at the start.
    /// Until the turn ends the move action stays free, so the toggle can be turned off and the move action used for something else that round.
    /// At the end of the turn: if the move action is still unused, the effect runs; otherwise the toggle turns off.
    /// Real-time and out of combat are unchanged: the toggle pays and runs every 6 seconds.
    /// </summary>
    [PatchInfo(Severity.Harmony, "Patch: Activatable Pay End Of Turn", "in turn-based mode Cackle/Chant (passive) use the move action at the end of the turn, so they can be turned off and the move action used for something else that round", false)]
    [HarmonyPatch]
    public static class Patch_ActivatablePayEndOfTurn
    {
        /// <summary>The last turn that was settled; ForceToEnd calls ToEnd, and the same turn must not pay twice.</summary>
        private static TurnController? lastTurn;

        private static bool PaysAtEndOfTurn(ActivatableAbility ability)
        {
            return ability.Blueprint.GetComponent<ActivatableRunActionsAround>() != null;
        }

        /// <summary>Skip the round tick (effect and move action) of these activatables during the owner's turn-based turn.</summary>
        [HarmonyPatch(typeof(ActivatableAbility), nameof(ActivatableAbility.OnNewRound))]
        [HarmonyPrefix]
        public static bool SkipStartOfTurn(ActivatableAbility __instance)
        {
            if (!CombatController.IsInTurnBasedCombat() || !__instance.Owner.Unit.IsInCombat)
                return true;
            return !PaysAtEndOfTurn(__instance);
        }

        /// <summary>
        /// The player ends the turn. Runs before the remaining actions are marked as spent.
        /// A delayed turn (no cooldowns) keeps its actions and continues later as a new turn, which settles then; mark this one as done so ToEnd skips it.
        /// </summary>
        [HarmonyPatch(typeof(TurnController), nameof(TurnController.ForceToEnd))]
        [HarmonyPrefix]
        public static void OnForceToEnd(TurnController __instance, bool setCooldowns)
        {
            if (setCooldowns)
                Settle(__instance);
            else
                lastTurn = __instance;
        }

        /// <summary>The turn ends by itself, for example when no actions are left. Also called by ForceToEnd, which already settled.</summary>
        [HarmonyPatch(typeof(TurnController), nameof(TurnController.ToEnd))]
        [HarmonyPrefix]
        public static void OnToEnd(TurnController __instance)
        {
            Settle(__instance);
        }

        private static void Settle(TurnController turn)
        {
            if (turn == lastTurn)
                return;
            lastTurn = turn;

            Settle(turn.Rider);
            Settle(turn.Mount);
        }

        private static void Settle(UnitEntityData unit)
        {
            if (unit == null || !unit.IsInCombat)
                return;

            foreach (var ability in unit.ActivatableAbilities.RawFacts.ToList())
            {
                if (!ability.IsOn || !ability.IsStarted || !PaysAtEndOfTurn(ability))
                    continue;

                if (unit.CombatState.HasCooldownForCommand(UnitCommand.CommandType.Move))
                {
                    Main.PrintDebug($"{ability.Blueprint.name} on {unit.CharacterName}: move action used, turning off");
                    ability.IsOn = false;
                    continue;
                }

                Main.PrintDebug($"{ability.Blueprint.name} on {unit.CharacterName}: paying move action at end of turn");
                ability.CallComponents<ActivatableRunActionsAround>(c => c.OnNewRound());
                unit.SpendAction(UnitCommand.CommandType.Move, isFullRound: false, 0f);
            }
        }
    }
}
