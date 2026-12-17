using Kingmaker.Blueprints;
using Kingmaker.EntitySystem.Entities;
using Kingmaker.UnitLogic.Abilities.Blueprints;
using Kingmaker.UnitLogic.Abilities.Components.Base;
using Kingmaker.Visual.Animation.Kingmaker;

namespace DarkCodex
{
    /// <summary>
    /// Ability component: plays the caster's own main hand weapon swing instead of a spell casting animation.
    /// </summary>
    /// <remarks>
    /// UnitUseAbility sets the animation handle's AttackWeaponStyle from the primary hand, so the swing matches the held weapon.
    /// Set <see cref="BlueprintAbility.NeedEquipWeapons"/> on the ability so the weapon is drawn; otherwise the fist style is used out of combat.
    /// </remarks>
    [AllowedOn(typeof(BlueprintAbility))]
    public class AbilityMainHandAttackAnimation : BlueprintComponent, IAbilityCustomAnimation
    {
        public UnitAnimationAction GetAbilityAction(UnitEntityData caster)
        {
            return caster?.View?.AnimationManager?.GetAction(UnitAnimationType.MainHandAttack);
        }
    }
}
