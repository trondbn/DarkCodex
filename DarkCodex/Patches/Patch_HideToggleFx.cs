using Kingmaker.PubSubSystem;
using Kingmaker.UnitLogic.ActivatableAbilities;
using Kingmaker.UnitLogic.Buffs;
using Kingmaker.UnitLogic.Mechanics;
using Kingmaker.View.MapObjects;
using Kingmaker.Visual.Particles;
using Shared;

namespace DarkCodex
{
    /// <summary>
    /// Hides the visual effects of the party's toggles (bard songs, Cackle/Chant (passive) and similar) out of combat.
    /// Mostly matters for toggles that stay on after combat, like limitless performances.
    /// </summary>
    /// <remarks>
    /// An effect belongs to a toggle if its context chain leads to a <see cref="BlueprintActivatableAbility"/>:
    /// activatable → toggle buff (FxOnStart) → area effect (Fx) → buffs the area applies to allies (FxOnStart).
    /// Spawning is suppressed out of combat; <see cref="Refresh"/> spawns or removes the effects when the party's combat state changes.
    /// </remarks>
    [PatchInfo(Severity.Harmony, "Patch: Hide Toggle Effects Out Of Combat", "hides the visual effects of your active toggles (bard songs, Cackle/Chant (passive), rage and similar) outside of combat; they show again when combat starts", false)]
    [HarmonyPatch]
    public static class Patch_HideToggleFx
    {
        /// <summary>Combat state to use while <see cref="Refresh"/> runs; the event may fire before Player.IsInCombat changes.</summary>
        private static bool? s_InCombat;

        private static bool IsInCombat => s_InCombat ?? Game.Instance.Player?.IsInCombat ?? true;

        /// <summary>True if the effect comes from a party member's toggle.</summary>
        public static bool IsToggleEffect(MechanicsContext? context)
        {
            if (context?.MaybeCaster?.IsPlayerFaction != true)
                return false;

            for (int i = 0; context != null && i < 10; i++, context = context.ParentContext)
            {
                if (context.AssociatedBlueprint is BlueprintActivatableAbility)
                    return true;
            }
            return false;
        }

        private static bool HasFx(Buff buff)
        {
            return !string.IsNullOrEmpty(buff.Blueprint.FxOnStart?.AssetId);
        }

        [HarmonyPatch(typeof(AreaEffectView), nameof(AreaEffectView.SpawnFxs))]
        [HarmonyPrefix]
        public static bool HideAreaFx(AreaEffectView __instance)
        {
            return IsInCombat || !IsToggleEffect(__instance.Context);
        }

        [HarmonyPatch(typeof(Buff), nameof(Buff.TrySpawnParticleEffect))]
        [HarmonyPrefix]
        public static bool HideBuffFx(Buff __instance)
        {
            return IsInCombat || !HasFx(__instance) || !IsToggleEffect(__instance.MaybeContext);
        }

        /// <summary>Spawns (inCombat) or removes (!inCombat) the visual effects of all party toggles.</summary>
        public static void Refresh(bool inCombat)
        {
            s_InCombat = inCombat;
            try
            {
                foreach (var effect in Game.Instance.State.AreaEffects)
                {
                    var view = effect.View;
                    if (effect.Destroyed || effect.DestroyMark || view == null || !IsToggleEffect(effect.Context))
                        continue;

                    if (inCombat)
                    {
                        view.SpawnFxs();
                    }
                    else if (view.m_SpawnedFx != null)
                    {
                        FxHelper.Destroy(view.m_SpawnedFx);
                        view.m_SpawnedFx = null;
                    }
                }

                foreach (var unit in Game.Instance.State.Units)
                {
                    if (!unit.IsInGame || !unit.IsPlayerFaction)
                        continue;

                    foreach (var buff in unit.Buffs.RawFacts)
                    {
                        if (!HasFx(buff) || !IsToggleEffect(buff.MaybeContext))
                            continue;

                        if (inCombat)
                            buff.TrySpawnParticleEffect();
                        else
                            buff.ClearParticleEffect();
                    }
                }
            }
            catch (Exception e) { Main.PrintException(e); }
            finally
            {
                s_InCombat = null;
            }
        }

        public class CombatHandler : IPartyCombatHandler, IGlobalSubscriber, ISubscriber
        {
            public void HandlePartyCombatStateChanged(bool inCombat)
            {
                Refresh(inCombat);
            }
        }
    }
}
