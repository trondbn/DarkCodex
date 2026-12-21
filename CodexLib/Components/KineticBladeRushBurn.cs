using Kingmaker.Blueprints;
using Kingmaker.Blueprints.Facts;
using Kingmaker.PubSubSystem;
using Kingmaker.UnitLogic;
using Kingmaker.UnitLogic.Abilities.Blueprints;
using Kingmaker.UnitLogic.Class.Kineticist;

namespace CodexLib
{
    /// <summary>
    /// Adds the equipped kinetic blade's activation cost (blast, blade infusion and substance infusions) to an ability
    /// that attacks with the blade without activating it, like Blade Rush.<br/>
    /// Infusion cost reductions are left to the ability's own calculation, so they apply once.
    /// </summary>
    [AllowedOn(typeof(BlueprintUnitFact), false)]
    public class KineticBladeRushBurn : UnitFactComponentDelegate, IGlobalSubscriber, ISubscriber, IKineticistCalculateAbilityCostHandler
    {
        public BlueprintAbilityReference m_Ability;

        public void HandleKineticistCalculateAbilityCost(UnitDescriptor caster, BlueprintAbility abilityBlueprint, ref KineticistAbilityBurnCost cost)
        {
            if (caster != this.Owner || abilityBlueprint != m_Ability?.Get())
                return;

            // blade already paid for and not yet used
            var kineticist = caster.Get<UnitPartKineticist>();
            if (kineticist == null || kineticist.IsBladeActivated)
                return;

            var activation = caster.Body?.PrimaryHand?.MaybeWeapon?.Blueprint?.GetComponent<WeaponKineticBlade>()?.ActivationAbility;
            var burn = activation?.GetComponent<AbilityKineticist>();
            if (burn == null)
                return;

            var blade = burn.CalculateBurnCost(caster, activation);
            int blast = blade.BlastBase + blade.BlastIncrease - blade.BlastDecrease;
            if (blast > 0)
                cost.Increase(blast, KineticistBurnType.Blast);
            cost.Increase(blade.InfusionBase + blade.InfusionIncrease, KineticistBurnType.Infusion);
        }
    }
}
