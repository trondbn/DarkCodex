using Kingmaker.Blueprints;
using Kingmaker.Blueprints.Facts;
using Kingmaker.PubSubSystem;
using Kingmaker.RuleSystem.Rules.Abilities;
using Kingmaker.UnitLogic;
using Kingmaker.UnitLogic.Abilities.Blueprints;
using Kingmaker.UnitLogic.Abilities.Components;
using Kingmaker.UnitLogic.Buffs.Blueprints;
using Kingmaker.Utility;
using System.Linq;

namespace CodexLib
{
    /// <summary>
    /// Applies <see cref="m_Buff"/> to the owner for 1 round whenever the owner pays for a kinetic blade:
    /// a blade activation ability (marked with <see cref="AbilityKineticBlade"/>) or one of <see cref="m_Abilities"/> (e.g. Blade Rush).<br/>
    /// Used by Kinetic Whip: the whip persists until the start of the next turn, so it can make attacks of opportunity.
    /// </summary>
    [AllowedOn(typeof(BlueprintUnitFact), false)]
    public class KineticWhipManifest : UnitFactComponentDelegate, IInitiatorRulebookHandler<RuleCastSpell>, IRulebookHandler<RuleCastSpell>, ISubscriber, IInitiatorRulebookSubscriber
    {
        public BlueprintBuffReference m_Buff;
        public BlueprintAbilityReference[] m_Abilities = [];

        public void OnEventAboutToTrigger(RuleCastSpell evt)
        {
        }

        public void OnEventDidTrigger(RuleCastSpell evt)
        {
            if (!evt.Success)
                return;

            var blueprint = evt.Spell?.Blueprint;
            if (blueprint == null)
                return;

            if (blueprint.GetComponent<AbilityKineticBlade>() == null && !m_Abilities.Any(a => a.Get() == blueprint))
                return;

            var buff = m_Buff?.Get();
            if (buff != null)
                this.Owner.Descriptor.AddBuff(buff, this.Owner, 1.Rounds().Seconds);
        }
    }
}
