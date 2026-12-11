using Kingmaker.Blueprints;
using Kingmaker.Blueprints.Items.Weapons;
using Kingmaker.Designers;
using Kingmaker.ElementsSystem;
using Kingmaker.UnitLogic;
using Kingmaker.UnitLogic.ActivatableAbilities;
using Kingmaker.UnitLogic.Mechanics;
using Kingmaker.Utility;
using System.Linq;

namespace DarkCodex
{
    /// <summary>
    /// Activatable component: each round the activatable ticks, run actions on every unit within the radius of the owner,
    /// like a self-centered burst (line of sight checked, allies and enemies, the owner included).
    /// </summary>
    /// <remarks>
    /// The activatable ticks when it starts and then once per round; in turn-based mode on the owner's turn.
    /// It ticks right before <see cref="ActivatableAbilityUnitCommand"/> spends its action, so the effect happens exactly when the action is paid, including on the round the toggle is turned on.
    /// A buff's <see cref="Kingmaker.Controllers.Units.ITickEachRound"/> would only tick one round after the buff is applied.
    /// </remarks>
    [AllowedOn(typeof(BlueprintActivatableAbility))]
    public class ActivatableRunActionsAround : UnitFactComponentDelegate, IActivatableAbilitySpendResourceLogic
    {
        /// <summary>Actions to run on each unit in range.</summary>
        public ActionList Actions;
        /// <summary>Radius around the owner.</summary>
        public Feet Radius;
        /// <summary>Blueprint the actions' context is created from, for example the ability they were copied from.</summary>
        public BlueprintScriptableObject ContextBlueprint;

        public ActivatableRunActionsAround(ActionList actions, Feet radius, BlueprintScriptableObject contextBlueprint)
        {
            this.Actions = actions;
            this.Radius = radius;
            this.ContextBlueprint = contextBlueprint;
        }

        public void OnNewRound()
        {
            var owner = this.Owner;
            if (owner == null || this.Actions == null || !this.Actions.HasActions)
                return;

            var context = new MechanicsContext(owner, owner.Descriptor, this.ContextBlueprint ?? this.Fact.Blueprint);
            foreach (var unit in GameHelper.GetTargetsAround(owner.EyePosition, this.Radius, checkLOS: true).ToList())
            {
                using (context.GetDataScope(unit))
                    this.Actions.Run();
            }
        }

        public void OnAbilityTurnOn() { }
        public void OnStart() { }
        public void OnAttack(BlueprintItemWeapon weapon) { }
        public void OnHit() { }
        public void OnCrit() { }
        public void ManualSpendResource() { }
    }
}
