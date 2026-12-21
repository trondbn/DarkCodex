using System;
using Kingmaker.Blueprints;
using Kingmaker.Blueprints.Facts;
using Kingmaker.PubSubSystem;
using Kingmaker.UnitLogic;
using Kingmaker.UnitLogic.Abilities.Blueprints;
using Kingmaker.UnitLogic.Class.Kineticist;

namespace CodexLib
{
    /// <summary>
    /// For a form infusion that attacks with the kinetic blade without activating it (Blade Rush, Blade Whirlwind):
    /// adds the equipped blade's activation cost to <see cref="m_Ability"/>.<br/>
    /// That is the composite blast cost and the burn modifiers that only apply to the blade (substance infusions, Kinetic Whip);
    /// modifiers that already apply to <see cref="m_Ability"/> itself are not counted twice.
    /// With <see cref="IncludeBladeInfusion"/> the blade's own infusion point is added as well.
    /// </summary>
    [AllowedOn(typeof(BlueprintUnitFact), false)]
    public class KineticBladeFormBurn : UnitFactComponentDelegate, IGlobalSubscriber, ISubscriber, IKineticistCalculateAbilityCostHandler
    {
        public BlueprintAbilityReference m_Ability;

        /// <summary>Add the blade's own infusion cost (Blade Rush manifests the blade; Blade Whirlwind's cost already includes it).</summary>
        public bool IncludeBladeInfusion = true;

        /// <summary>Add nothing while the blade is already paid for and not yet used.</summary>
        public bool SkipIfBladeActivated = true;

        [ThreadStatic] private static bool calculating;

        public void HandleKineticistCalculateAbilityCost(UnitDescriptor caster, BlueprintAbility abilityBlueprint, ref KineticistAbilityBurnCost cost)
        {
            if (calculating || caster != this.Owner || abilityBlueprint != m_Ability?.Get())
                return;

            var kineticist = caster.Get<UnitPartKineticist>();
            if (kineticist == null || SkipIfBladeActivated && kineticist.IsBladeActivated)
                return;

            var activation = caster.Body?.PrimaryHand?.MaybeWeapon?.Blueprint?.GetComponent<WeaponKineticBlade>()?.ActivationAbility;
            var bladeBurn = activation?.GetComponent<AbilityKineticist>();
            var selfBurn = abilityBlueprint.GetComponent<AbilityKineticist>();
            if (bladeBurn == null || selfBurn == null)
                return;

            KineticistAbilityBurnCost blade, self;
            calculating = true;
            try
            {
                blade = bladeBurn.CalculateBurnCost(caster, activation);
                self = selfBurn.CalculateBurnCost(caster, abilityBlueprint);
            }
            finally
            {
                calculating = false;
            }

            // modifiers that apply to every ability show up in both; only add what the blade has beyond the ability itself
            int blast = (blade.BlastBase + blade.BlastIncrease - blade.BlastDecrease) - (self.BlastBase + self.BlastIncrease - self.BlastDecrease);
            if (blast > 0)
                cost.Increase(blast, KineticistBurnType.Blast);

            int infusion = blade.InfusionIncrease - self.InfusionIncrease;
            if (IncludeBladeInfusion)
                infusion += blade.InfusionBase;
            if (infusion > 0)
                cost.Increase(infusion, KineticistBurnType.Infusion);
        }
    }
}
