using Kingmaker.Blueprints;
using Kingmaker.EntitySystem.Entities;
using Kingmaker.UnitLogic.Abilities.Blueprints;
using Kingmaker.UnitLogic.Abilities.Components.Base;
using Kingmaker.View.Animation;
using Kingmaker.Visual.Animation.Kingmaker;
using Kingmaker.Visual.Animation.Kingmaker.Actions;

namespace DarkCodex
{
    /// <summary>
    /// Ability component: plays a main hand weapon swing instead of a spell casting animation.
    /// </summary>
    /// <remarks>
    /// Set <see cref="BlueprintAbility.NeedEquipWeapons"/> on the ability so the weapon is drawn.
    /// <see cref="Patch_MainHandAttackAnimationStyle"/> replaces the held weapon's style with <see cref="Style"/> and <see cref="Variant"/>.
    /// </remarks>
    [AllowedOn(typeof(BlueprintAbility))]
    public class AbilityMainHandAttackAnimation : BlueprintComponent, IAbilityCustomAnimation
    {
        /// <summary>Weapon animation set the swing comes from.</summary>
        public WeaponAnimationStyle Style = WeaponAnimationStyle.SlashingTwoHanded;
        /// <summary>Zero-based swing within the set; clamped to the set's swing count.</summary>
        public int Variant = 1;

        public UnitAnimationAction GetAbilityAction(UnitEntityData caster)
        {
            return caster?.View?.AnimationManager?.GetAction(UnitAnimationType.MainHandAttack);
        }
    }

    /// <summary>
    /// Applies <see cref="AbilityMainHandAttackAnimation.Style"/> and <see cref="AbilityMainHandAttackAnimation.Variant"/> to the swing.
    /// </summary>
    [HarmonyPatch]
    public static class Patch_MainHandAttackAnimationStyle
    {
        [HarmonyPatch(typeof(UnitAnimationActionHandAttack), nameof(UnitAnimationActionHandAttack.OnStart))]
        [HarmonyPrefix]
        public static void Prefix(UnitAnimationActionHandle handle)
        {
            var comp = handle.Spell?.GetComponent<AbilityMainHandAttackAnimation>();
            if (comp == null)
                return;

            handle.AttackWeaponStyle = comp.Style;
            int count = handle.VariantsCount;
            if (count > 0)
                handle.Variant = System.Math.Min(comp.Variant, count - 1);
        }
    }
}
