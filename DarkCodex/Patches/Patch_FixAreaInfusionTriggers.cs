using HarmonyLib;
using Kingmaker.EntitySystem.Entities;
using Shared;

namespace DarkCodex
{
    /// <summary>
    /// An area effect copies its caster's kinetic infusion damage triggers (substance infusions like Synaptic), so that
    /// damage from kinetic areas such as wall infusions applies them. The filter only works for areas created by an
    /// ability; areas without a source ability (item and toggle auras such as the Holy Symbol of Iomedae) copy every
    /// trigger, including infusions turned on later. Those copies fire on all of the caster's blasts in the aura's
    /// context, which has no ability params, so the infusion's save uses the default DC 11; they also consume the hit,
    /// so the real infusion trigger is skipped. Only copy triggers into areas created by an ability.
    /// </summary>
    [PatchInfo(Severity.Harmony, "Patch: Fix Area Infusion Triggers", "fixes substance infusion saves using DC 11 while an item aura like the Holy Symbol of Iomedae is active", false)]
    [HarmonyPatch(typeof(AreaEffectEntityData), nameof(AreaEffectEntityData.StoreDamageTrigger))]
    public class Patch_FixAreaInfusionTriggers
    {
        public static bool Prefix(AreaEffectEntityData __instance)
        {
            return __instance.Context?.SourceAbility != null;
        }
    }
}
