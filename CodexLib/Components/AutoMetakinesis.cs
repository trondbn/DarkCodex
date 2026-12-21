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

            int blast = burn.BlastBase + burn.BlastIncrease - burn.BlastDecrease;
            int infusion = burn.InfusionBase + burn.InfusionIncrease - burn.InfusionDecrease;

            // a kinetic blade hit casts the blade's damage ability, but burn is paid by the blade's activation ability,
            // or by the form infusion making the attack (Blade Rush, Blade Whirlwind); use the cost of what paid,
            // since the damage ability leaves out the blade's own infusion (vanilla), Kinetic Whip and some substance infusions
            if (evt.Initiator.Body.PrimaryHand.MaybeWeapon?.Blueprint.GetComponent<WeaponKineticBlade>() is { } blade && blade.Blast == evt.Blueprint)
            {
                var payer = GetRunningForm(evt) ?? blade.ActivationAbility;
                var payerBurn = payer?.GetComponent<AbilityKineticist>();
                if (payerBurn != null)
                {
                    var paid = payerBurn.CalculateBurnCost(evt.AbilityData.Caster, payer);
                    blast = Math.Max(blast, paid.BlastBase + paid.BlastIncrease - paid.BlastDecrease);
                    infusion = Math.Max(infusion, paid.InfusionBase + paid.InfusionIncrease - paid.InfusionDecrease);
                }
            }

            int pool = burn.GatherPower;
            KineticistAbilityBurnCost.DecreaseWithPool(blast, ref pool);
            KineticistAbilityBurnCost.DecreaseWithPool(infusion, ref pool);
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

        /// <summary>Blade Rush or Blade Whirlwind, if the unit is using one right now.</summary>
        private static BlueprintAbility GetRunningForm(RuleCalculateAbilityParams evt)
        {
            var tree = KineticistTree.Instance;
            var rush = tree.BladeRush?.Activator?.GetBlueprint() as BlueprintAbility;
            var whirlwind = tree.BladeWhirlwind?.Activator?.GetBlueprint() as BlueprintAbility;

            foreach (var command in evt.Initiator.Commands.Raw)
            {
                var running = (command as UnitUseAbility)?.Ability?.Blueprint;
                if (running != null && (running == rush || running == whirlwind))
                    return running;
            }
            return null;
        }
    }
}
