using HarmonyLib;
using Kingmaker.Items;
using Kingmaker.Items.Slots;
using Kingmaker.UnitLogic.Class.Kineticist.ActivatableAbility;
using Shared;
using System.Collections.Generic;
using System.Reflection.Emit;

namespace DarkCodex
{
    [PatchInfo(Severity.Harmony | Severity.DefaultOff, "Patch: Gather Power With Weapons", "Kineticists can gather power while holding weapons. Shields still follow the normal rules.", true)]
    [HarmonyPatch]
    public class Patch_GatherPowerWithWeapons
    {
        // vanilla: restriction on the gather power mode toggles (automatic gathering)
        [HarmonyPatch(typeof(RestrictionCanGatherPower), nameof(RestrictionCanGatherPower.IsAvailable))]
        [HarmonyTranspiler]
        public static IEnumerable<CodeInstruction> Transpiler1(IEnumerable<CodeInstruction> instructions, ILGenerator generator, MethodBase original)
        {
            var data = new TranspilerTool(instructions, generator, original);
            data.ReplaceAllCalls(typeof(ItemSlot), nameof(ItemSlot.MaybeItem), IgnoreWeapons);
            return data;
        }

        // DarkCodex: restriction on the manual gather power ability (and Mobile Gathering, Blade Rush)
        [HarmonyPatch(typeof(RestrictionCanGatherPowerAbility), nameof(RestrictionCanGatherPowerAbility.IsCasterRestrictionPassed))]
        [HarmonyTranspiler]
        public static IEnumerable<CodeInstruction> Transpiler2(IEnumerable<CodeInstruction> instructions, ILGenerator generator, MethodBase original) => Transpiler1(instructions, generator, original);

        /// <summary>Hand slots holding a weapon are treated as empty. Shields are returned as is, so their rules still apply.</summary>
        public static ItemEntity? IgnoreWeapons(ItemSlot __instance)
        {
            var item = __instance.MaybeItem;
            return item is ItemEntityWeapon ? null : item;
        }
    }
}
