using HarmonyLib;
using Kingmaker;
using Kingmaker.UnitLogic.Class.Kineticist;

namespace DarkCodex
{
    /// <summary>Applied by <see cref="Kineticist.PatchGatherPower"/>.</summary>
    [HarmonyPatch(typeof(UnitPartKineticist), nameof(UnitPartKineticist.IsGatherPowerNow), MethodType.Getter)]
    public class Patch_GatherPowerPending
    {
        // Without a cast animation the Gather Power command ends on the frame it acts,
        // but its effect (the gather buff) only applies when its execution process ticks.
        // Until then the queued blast sees the old gather level and would gather again.
        // Treat a pending Gather Power process as still gathering, so the blast waits.
        public static void Postfix(UnitPartKineticist __instance, ref bool __result)
        {
            if (__result)
                return;

            var gather = __instance.GatherPowerAbility?.Blueprint;
            if (gather == null)
                return;

            var unit = __instance.Owner.Unit;
            foreach (var process in Game.Instance.AbilityExecutor.m_Abilities)
            {
                if (!process.IsEnded && process.Context.AbilityBlueprint == gather && process.Context.MaybeCaster == unit)
                {
                    __result = true;
                    return;
                }
            }
        }
    }
}
