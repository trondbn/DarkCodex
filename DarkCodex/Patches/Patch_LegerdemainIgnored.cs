using HarmonyLib;
using Kingmaker.Blueprints.Root;
using Kingmaker.RuleSystem.Rules;
using Shared;

namespace DarkCodex
{
    /// <summary>
    /// Ranged Legerdemain (Arcane Trickster, also Telekinetic Finesse) works by summoning an invisible helper unit next to the trap, lock or chest.
    /// That unit is a normal player-side summon, so enemies can see it, start combat because of it and attack it.
    /// Give it the same flags the game's own "ignore combat" cutscene command uses:
    /// <list type="bullet">
    /// <item>IsUntargetable: no attacks, spells or area effects target it</item>
    /// <item>IsIgnoredByCombat: never joins combat and doesn't pull enemies into combat</item>
    /// <item>Passive: enemies skip it when they look for units to remember, so they never notice it</item>
    /// </list>
    /// None of these stop the unit from running its interaction command. The flags aren't saved, but the unit only lives for 1 round.
    /// </summary>
    [PatchInfo(Severity.Harmony | Severity.Fix, "Patch: Ranged Legerdemain Ignored", "enemies ignore the invisible helper that Ranged Legerdemain summons to disarm traps and open locks at range: they can't see it, target it or start combat because of it", false)]
    [HarmonyPatch]
    public class Patch_LegerdemainIgnored
    {
        [HarmonyPatch(typeof(RuleSummonUnit), nameof(RuleSummonUnit.OnTrigger))]
        [HarmonyPostfix]
        public static void Postfix(RuleSummonUnit __instance)
        {
            var unit = __instance.SummonedUnit;
            if (unit == null || unit.Blueprint != BlueprintRoot.Instance.SystemMechanics.LedgermainUnit)
                return;

            unit.State.Features.IsUntargetable.Retain();
            unit.State.Features.IsIgnoredByCombat.Retain();
            unit.Passive.Retain();
            Main.PrintDebug($"Ranged Legerdemain unit {unit.UniqueId} is ignored by enemies");
        }
    }
}
