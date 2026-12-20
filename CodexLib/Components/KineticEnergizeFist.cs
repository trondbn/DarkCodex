using Kingmaker.RuleSystem.Rules.Damage;
using Kingmaker.Blueprints.Items.Weapons;
using Kingmaker.UI.UnitSettings;
using Kingmaker.UnitLogic.Buffs;
using Kingmaker.UnitLogic.Class.Kineticist;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CodexLib
{
    [AllowedOn(typeof(BlueprintActivatableAbility))]
    public class KineticEnergizeFist : UnitFactComponentDelegate<VariantSelectionData>, IActionBarConvert, IInitiatorRulebookHandler<RuleCalculateWeaponStats>, IInitiatorRulebookHandler<RuleAttackWithWeaponResolve>
    {
        public bool IsFist;

        public KineticEnergizeFist(bool isFist)
        {
            this.IsFist = isFist;
        }

        public List<MechanicActionBarSlot> GetConverts()
        {
            var data = this.Data;

            var owner = this.Owner;
            var list = new List<MechanicActionBarSlot>();
            foreach (var element in KineticistTree.Instance.GetAll(true, true, archetype: true))
            {
                if (owner.HasFact(element.BlastFeature))
                    list.Add(new MechanicActionBarSlotVariantSelection(owner, element, data)
                    {
                        ResourceFunc = () => CalculateBurnCost(owner, element).Total
                    });
            }

            return list;
        }

        /// <summary>
        /// Burn of one use with the given element: 1 for the infusion, 2 more for composite blasts, plus every
        /// burn modifier that applies to that element's blast (substance infusions, boosts, burn reductions, ...).
        /// </summary>
        public static KineticistAbilityBurnCost CalculateBurnCost(UnitEntityData caster, KineticistTree.Element element)
        {
            return CalculateBurnCost(caster, element, out _);
        }

        private static KineticistAbilityBurnCost CalculateBurnCost(UnitEntityData caster, KineticistTree.Element element, out BlueprintAbility ability)
        {
            // the default blast stands in for the infused blast, so modifiers that apply to the blast (or its base) count
            ability = element.BaseAbility.Get()?.AbilityVariants?.m_Variants.FirstOrDefault()?.Get();
            var cost = new KineticistAbilityBurnCost(blast: element.IsComposite ? 2 : 0, infusion: 1, metakinesis: 0, wildTalent: 0);
            var blueprint = ability;
            if (blueprint != null)
                EventBus.RaiseEvent<IKineticistCalculateAbilityCostHandler>(h => h.HandleKineticistCalculateAbilityCost(caster, blueprint, ref cost), true);
            return cost;
        }

        /// <summary>
        /// Burn shown on the action bar for the selected element, or -1 if no element is selected.
        /// </summary>
        public int GetActionBarBurnCost()
        {
            if (this.Data.Selected is not KineticistTree.Element element)
                return -1;
            return CalculateBurnCost(this.Owner, element).Total;
        }

        /// <summary>
        /// Whether this infusion charges attacks with this weapon: natural and unarmed attacks for Kinetic Fist, other weapons for Energize Weapon.
        /// Touch/ray attacks and kinetic blades (no fighter group) are never charged.
        /// </summary>
        public bool AppliesTo(BlueprintItemWeapon wbp)
        {
            if ((wbp.IsNatural || wbp.IsUnarmed) ^ this.IsFist)
                return false;
            return wbp.FighterGroup != 0;
        }

        public Sprite GetIcon()
        {
            return this.Data.Selected?.Icon;
        }

        public void OnEventAboutToTrigger(RuleCalculateWeaponStats evt)
        {
            if (this.Fact is not ActivatableAbility act || !act.IsOn)
                return;

            if (this.Data.Selected is not KineticistTree.Element element)
                return;

            if (!AppliesTo(evt.Weapon.Blueprint))
                return;

            // add damage to weapon stats (does not include metakinesis)
            var rank = evt.Initiator.Descriptor.Progression.Features.GetRank(KineticistTree.Instance.KineticBlast);
            if (IsFist)
            {
                if (element.IsComposite && !element.IsMixType)
                    rank *= 2;
                rank = Math.Max(1, rank / 3);
            }
            else
            {
                rank += 2;
                rank /= 3;
                rank = Math.Max(1, rank);
                if (element.IsComposite && !element.IsMixType)
                    rank *= 2;
            }

            var dice = new DiceFormula(rank, DiceType.D6);
            foreach (var descript in element.DamageType)
            {
                var damage = new DamageDescription
                {
                    TypeDescription = descript,
                    Dice = dice,
                    SourceFact = act
                };
                evt.DamageDescription.Add(damage);
            }
        }

        public void OnEventAboutToTrigger(RuleAttackWithWeaponResolve evt)
        {
            if (this.Fact is not ActivatableAbility act || !act.IsOn)
                return;

            var kineticist = evt.Initiator.Get<UnitPartKineticist>();
            if (kineticist == null)
                return;

            if (evt.AttackWithWeapon.IsFirstAttack)
                kineticist.RemoveBladeActivatedBuff();

            if (this.Data.Selected is not KineticistTree.Element element)
                return;

            if (!AppliesTo(evt.AttackWithWeapon.Weapon.Blueprint))
                return;

            // get default blast for burn calculation
            var cost = CalculateBurnCost(evt.Initiator, element, out var ability);
            var abilityData = new AbilityData(ability, evt.Initiator);

            // handle burn
            if (!kineticist.IsBladeActivated)
            {
                int total = cost.Total;

                // if burn cannot be paid, remove damage and return
                if (kineticist.LeftBurnThisRound < total)
                {
                    var chunks = evt.Damage.m_DamageBundle.m_Chunks;
                    for (int i = chunks.Count - 1; i >= 1; i--)
                    {
                        if (chunks[i].SourceFact == act)
                            chunks.RemoveAt(i);
                    }
                    return;
                }

                total = kineticist.AcceptBurn(total, abilityData);
                EventBus.RaiseEvent<IKineticistAcceptBurnHandler>(evt.Initiator, h => h.HandleKineticistAcceptBurn(kineticist, total, abilityData));

                kineticist.AddBladeActivatedBuff();
            }

            // check metakinesis
            bool empower = abilityData.HasMetamagic(Metamagic.Empower);
            bool maximize = abilityData.HasMetamagic(Metamagic.Maximize);
            if (empower || maximize)
            {
                var chunks = evt.Damage.m_DamageBundle.m_Chunks;
                for (int i = 1; i < chunks.Count; i++)
                {
                    if (chunks[i].SourceFact != act)
                        continue;

                    if (empower)
                        chunks[i].EmpowerBonus.Set(1.5f, act);
                    if (maximize)
                        chunks[i].CalculationType.Set(DamageCalculationType.Maximized, act);
                }
            }

            // invoke fake damage for substance infusions
            var reason = new RuleReason(evt);
            reason.SetRuleAbility(abilityData);
            var rule = new RuleDealDamage(evt.Initiator, evt.Target, new DirectDamage(DiceFormula.Zero, 0))
            {
                IsFake = true,
                DisableBattleLogSelf = true,
                Reason = reason,
            };

            Rulebook.Trigger(rule);
        }

        public void OnEventDidTrigger(RuleCalculateWeaponStats evt)
        {
        }

        public void OnEventDidTrigger(RuleAttackWithWeaponResolve evt)
        {
        }
    }
}
