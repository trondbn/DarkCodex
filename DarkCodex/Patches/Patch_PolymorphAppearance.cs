using HarmonyLib;
using Kingmaker.EntitySystem;
using Kingmaker.EntitySystem.Entities;
using Kingmaker.UnitLogic;
using Kingmaker.UnitLogic.Buffs;
using Kingmaker.UnitLogic.Buffs.Blueprints;
using Kingmaker.UnitLogic.Commands;
using Kingmaker.Enums;
using Kingmaker.ResourceLinks;
using Kingmaker.View;
using Kingmaker.View.Equipment;
using Kingmaker.UnitLogic.Commands.Base;
using Shared;
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;

namespace DarkCodex
{
    /// <summary>
    /// Logic for the 'Wild Shape Appearance' toggle (<see cref="PolymorphAppearanceToggle"/>).
    /// While the toggle is on and its owner is out of combat, an active polymorph keeps the owner's own model.
    /// Only the model changes: stats, natural weapons, size and portrait stay those of the polymorph.
    /// </summary>
    /// <remarks>
    /// Vanilla swaps the model in two places: <see cref="Polymorph.TryReplaceView"/> (polymorph starts, unit spawns) and
    /// <see cref="UnitEntityData.CreateView"/> (area load, which builds the polymorph model straight away).
    /// Both are suppressed. Swapping the model interrupts the unit's commands; while this patch swaps it, only commands
    /// that have already started are interrupted, so an attack that is still approaching its target when combat starts goes on.
    /// </remarks>
    [PatchInfo(Severity.Harmony, "Patch: Polymorph Appearance", "logic for 'Wild Shape Appearance': polymorphed characters keep their own model out of combat", false)]
    [HarmonyPatch]
    public static class Patch_PolymorphAppearance
    {
        /// <summary>The toggle's buff. Set by <see cref="General.CreateWildShapeAppearance"/>.</summary>
        public static BlueprintBuff ToggleBuff;

        private static UnitEntityData s_OverrideUnit;
        private static bool s_OverrideValue;

        /// <summary>True if the unit should show its own model instead of its polymorph model.</summary>
        public static bool IsSuppressed(UnitEntityData unit)
        {
            if (unit == null)
                return false;
            if (s_OverrideUnit == unit)
                return s_OverrideValue;
            return ToggleBuff != null && !unit.IsInCombat && unit.Descriptor.HasFact(ToggleBuff);
        }

        /// <summary>
        /// Shows the unit's own model (suppress) or its polymorph model (!suppress), if it is polymorphed and shows the other one.
        /// </summary>
        public static void Refresh(UnitEntityData unit, bool suppress)
        {
            if (unit?.View == null)
                return;

            var polymorph = unit.GetActivePolymorph();
            if (polymorph.Component == null)
                return;

            bool replaced = polymorph.GetData<PolymorphData>().ViewReplacement;
            if (replaced != suppress)
                return;

            Main.PrintDebug($"PolymorphAppearance {unit} suppress={suppress}");
            s_OverrideUnit = unit;
            s_OverrideValue = suppress;
            try
            {
                using (polymorph.RequestEventContext())
                {
                    if (suppress)
                        polymorph.Component.RestoreView();
                    else
                        polymorph.Component.TryReplaceView();
                }
            }
            finally
            {
                s_OverrideUnit = null;
            }
        }

        [HarmonyPatch(typeof(Polymorph), nameof(Polymorph.TryReplaceView))]
        [HarmonyPrefix]
        public static bool KeepOwnModel(Polymorph __instance)
        {
            return !IsSuppressed(__instance.Owner);
        }

        [HarmonyPatch(typeof(UnitEntityData), nameof(UnitEntityData.CreateView))]
        [HarmonyTranspiler]
        public static IEnumerable<CodeInstruction> CreateOwnModel(IEnumerable<CodeInstruction> instructions, ILGenerator generator, MethodBase original)
        {
            var data = new TranspilerTool(instructions, generator, original);
            data.ReplaceAllCalls(typeof(UnitEntityData), nameof(UnitEntityData.GetActivePolymorph), GetActivePolymorph);
            return data;
        }
        public static BlueprintComponentAndRuntime<Polymorph> GetActivePolymorph(UnitEntityData __instance)
        {
            if (IsSuppressed(__instance))
                return default;
            return __instance.GetActivePolymorph();
        }

        /// <summary>
        /// A polymorphed body hides its hands, so hands equipment built for the character's own model during a polymorph
        /// skips its weapon slots. Vanilla never builds the own model during a polymorph; this patch does (out of combat, area load).
        /// Once the polymorph ends the hands are visible again, and every ability that ends then throws on the missing slots,
        /// so the unit's command never finishes. Rebuild the hands equipment when the polymorph ends.
        /// </summary>
        [HarmonyPatch(typeof(Polymorph), nameof(Polymorph.OnDeactivate))]
        [HarmonyPostfix]
        public static void RebuildHandsEquipment(Polymorph __instance)
        {
            var unit = __instance.Owner;
            var view = unit?.View;
            if (view == null || view.CharacterAvatar == null || unit.Body.IsPolymorphed)
                return;
            if (view.HandsEquipment != null && view.HandsEquipment.Sets.Count > 0)
                return;

            Main.PrintDebug($"PolymorphAppearance rebuild hands equipment {unit}");
            view.HandsEquipment?.Dispose();
            view.HandsEquipment = new UnitViewHandsEquipment(view, view.CharacterAvatar);
            if (unit.IsInCombat && !view.HandsEquipment.InCombat)
                view.HandsEquipment.OnCombatStateChanged(true);
            view.HandsEquipment.UpdateAll();
        }

        /// <summary>
        /// The polymorph's size change is meant for its model, which has size scaling turned off.
        /// The character's own model keeps the character's original size instead of growing or shrinking with the form.
        /// Polymorphs without a model of their own still scale the character's model, as in vanilla.
        /// </summary>
        [HarmonyPatch(typeof(UnitEntityView), nameof(UnitEntityView.CalculateSizeScale))]
        [HarmonyPrefix]
        public static void OwnModelOriginalSize(UnitEntityView __instance, ref Size? size)
        {
            var unit = __instance.EntityData;
            if (size != null || unit == null || !unit.Body.IsPolymorphed)
                return;

            var polymorph = unit.GetActivePolymorph().Component;
            if (polymorph == null || (polymorph.GetDollData(unit) == null && !(polymorph.GetPrefab(unit)?.Exists() ?? false)))
                return;

            size = unit.Descriptor.OriginalSize;
        }

        [HarmonyPatch(typeof(UnitCommands), nameof(UnitCommands.InterruptAll), typeof(Func<UnitCommand, bool>))]
        [HarmonyPrefix]
        public static void InterruptOnlyStarted(UnitCommands __instance, ref Func<UnitCommand, bool> pred)
        {
            if (s_OverrideUnit == null || __instance.m_Owner != s_OverrideUnit)
                return;
            var original = pred;
            pred = cmd => cmd.IsStarted && original(cmd);
        }
    }
}
