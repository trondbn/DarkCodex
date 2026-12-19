using Kingmaker.Blueprints;
using Kingmaker.Designers.Mechanics.Facts;

namespace DarkCodex
{
    /// <summary>
    /// <see cref="ACBonusAgainstWeaponSubcategory"/> that also drops its AC modifier when the fact is removed.
    /// </summary>
    /// <remarks>
    /// The vanilla component adds the modifier before a weapon attack and removes it after. If the fact is removed
    /// during the attack, the removal never runs and the modifier stays on the owner for good. This happens when the
    /// attack re-applies a buff that replaces itself, e.g. Magnetic Infusion delivered through Energize Weapon.
    /// </remarks>
    [AllowedOn(typeof(BlueprintUnitFact))]
    [AllowMultipleComponents]
    public class ACBonusAgainstWeaponSubcategoryCleanup : ACBonusAgainstWeaponSubcategory
    {
        public ACBonusAgainstWeaponSubcategoryCleanup(ACBonusAgainstWeaponSubcategory original)
        {
            this.name = original.name;
            this.ArmorClassBonus = original.ArmorClassBonus;
            this.SubCategory = original.SubCategory;
            this.Descriptor = original.Descriptor;
        }

        public override void OnTurnOff()
        {
            this.Owner.Stats.AC.RemoveModifiersFrom(this.Runtime);
        }
    }

    /// <summary>
    /// <see cref="ACBonusAgainstSpellsWithDescriptor"/> that also drops its AC modifier when the fact is removed.
    /// </summary>
    /// <remarks>Same leak as <see cref="ACBonusAgainstWeaponSubcategoryCleanup"/>, but during an attack roll.</remarks>
    [AllowedOn(typeof(BlueprintUnitFact))]
    [AllowMultipleComponents]
    public class ACBonusAgainstSpellsWithDescriptorCleanup : ACBonusAgainstSpellsWithDescriptor
    {
        public ACBonusAgainstSpellsWithDescriptorCleanup(ACBonusAgainstSpellsWithDescriptor original)
        {
            this.name = original.name;
            this.ArmorClassBonus = original.ArmorClassBonus;
            this.SpellDescriptor = original.SpellDescriptor;
            this.Descriptor = original.Descriptor;
        }

        public override void OnTurnOff()
        {
            this.Owner.Stats.AC.RemoveModifiersFrom(this.Runtime);
        }
    }
}
