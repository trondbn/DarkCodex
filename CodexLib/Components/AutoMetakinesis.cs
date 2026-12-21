using Kingmaker.Blueprints;
using Kingmaker.PubSubSystem;
using Kingmaker.RuleSystem.Rules.Abilities;
using Kingmaker.UnitLogic;
using Kingmaker.UnitLogic.Abilities;
using Kingmaker.UnitLogic.Abilities.Blueprints;
using Kingmaker.UnitLogic.Class.Kineticist;
using Kingmaker.UnitLogic.Commands;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CodexLib
{
    public class AutoMetakinesis : UnitFactComponentDelegate, ISubscriber, IInitiatorRulebookSubscriber, IInitiatorRulebookHandler<RuleCalculateAbilityParams>, IRulebookHandler<RuleCalculateAbilityParams>
    {
        private static readonly BlueprintFeatureReference _master_maximize = Helper.ToRef<BlueprintFeatureReference>("5cda9f923cb35ea4a957b0e899420ec5");

        public void OnEventAboutToTrigger(RuleCalculateAbilityParams evt)
        {
            var ability = (evt.Blueprint as BlueprintAbility)?.GetComponent<AbilityKineticist>();
            if (ability == null) return;

            var burn = ability.CalculateBurnCost(evt.AbilityData);

            // a kinetic blade hit casts the blade's damage ability, but burn is paid by its activation ability;
            // vanilla damage abilities leave out the blade's own infusion cost (and some modded ones the composite blast cost)
            int bladeBlast = 0, bladeInfusion = 0;
            var activation = evt.Initiator.Body.PrimaryHand.MaybeWeapon?.Blueprint.GetComponent<WeaponKineticBlade>() is { } blade && blade.Blast == evt.Blueprint
                ? blade.ActivationAbility?.GetComponent<AbilityKineticist>() : null;
            if (activation != null)
            {
                bladeBlast = Math.Max(0, activation.BlastBurnCost - ability.BlastBurnCost);
                bladeInfusion = Math.Max(0, activation.InfusionBurnCost - ability.InfusionBurnCost);

                // a hit from Blade Rush also paid for the rush infusion
                var rush = KineticistTree.Instance.BladeRush?.Activator?.GetBlueprint() as BlueprintAbility;
                if (rush != null && evt.Initiator.Commands.Raw.Any(a => a is UnitUseAbility use && use.Ability?.Blueprint == rush))
                    bladeInfusion += rush.GetComponent<AbilityKineticist>()?.InfusionBurnCost ?? 0;
            }

            int pool = burn.GatherPower;
            KineticistAbilityBurnCost.DecreaseWithPool(burn.BlastBase + bladeBlast + burn.BlastIncrease - burn.BlastDecrease, ref pool);
            KineticistAbilityBurnCost.DecreaseWithPool(burn.InfusionBase + bladeInfusion + burn.InfusionIncrease - burn.InfusionDecrease, ref pool);
            KineticistAbilityBurnCost.DecreaseWithPool(burn.MetakinesisBase + burn.MetakinesisIncrease - burn.MetakinesisDecrease, ref pool);

            if (evt.Initiator.Progression.GetClassLevel(KineticistTree.Instance.Class) >= 9)
            {
                int costmax = evt.Initiator.Descriptor.HasFact(_master_maximize) ? 1 : 2;
                if (pool >= costmax && !evt.HasMetamagic(Metamagic.Maximize))
                {
                    evt.AddMetamagic(Metamagic.Maximize);
                    pool -= costmax;
                }
            }

            if (pool >= 1)
            {
                evt.AddMetamagic(Metamagic.Empower);
            }
        }

        public void OnEventDidTrigger(RuleCalculateAbilityParams evt)
        {
        }
    }
}
