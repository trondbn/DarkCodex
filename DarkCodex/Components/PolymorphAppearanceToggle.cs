using Kingmaker.Blueprints;
using Kingmaker.EntitySystem.Entities;
using Kingmaker.PubSubSystem;
using Kingmaker.UnitLogic.Buffs.Blueprints;
using Kingmaker.UnitLogic.Buffs.Components;

namespace DarkCodex
{
    /// <summary>
    /// Buff component of the 'Wild Shape Appearance' toggle: out of combat, a polymorphed owner shows its own model.
    /// The polymorph model returns when combat starts or the toggle is turned off. See <see cref="Patch_PolymorphAppearance"/>.
    /// </summary>
    [AllowedOn(typeof(BlueprintBuff))]
    public class PolymorphAppearanceToggle : UnitBuffComponentDelegate, IUnitCombatHandler
    {
        public override void OnActivate()
        {
            // on load the view doesn't exist yet; Patch_PolymorphAppearance then picks the model when the view is created
            Patch_PolymorphAppearance.Refresh(Owner, !Owner.IsInCombat);
        }

        public override void OnDeactivate()
        {
            Patch_PolymorphAppearance.Refresh(Owner, false);
        }

        public void HandleUnitJoinCombat(UnitEntityData unit)
        {
            if (unit == Owner)
                Patch_PolymorphAppearance.Refresh(Owner, false);
        }

        public void HandleUnitLeaveCombat(UnitEntityData unit)
        {
            if (unit == Owner)
                Patch_PolymorphAppearance.Refresh(Owner, true);
        }
    }
}
