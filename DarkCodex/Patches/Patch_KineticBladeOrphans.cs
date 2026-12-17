using HarmonyLib;
using Kingmaker.ElementsSystem;
using Kingmaker.Items;
using Kingmaker.Items.Slots;
using Kingmaker.UnitLogic;
using Kingmaker.UnitLogic.Class.Kineticist;
using Shared;
using System.Collections.Generic;
using System.Linq;

namespace DarkCodex
{
    /// <summary>
    /// Kinetic blade items are ordinary stackable weapons. <see cref="ItemSlot.InsertItem"/> adds a new blade to the inventory first, which merges it into an identical blade
    /// lying loose in the inventory and inserts that one instead. <see cref="AddKineticistBlade"/> keeps the merged (disposed) item, so it neither locks the slot
    /// nor removes the blade on deactivation: the blade stays in the hand, unlocked. Removing the blade (RemoveItem with autoMerge) can likewise merge it into a loose one,
    /// so once one blade leaks into the inventory, the leaked blades pile up.
    /// Before a blade is created and after one is removed, delete orphaned kinetic blades:
    /// <list type="bullet">
    /// <item>kinetic blades lying in the inventory (vanilla never leaves a blade there)</item>
    /// <item>kinetic blades in the unit's hand slots that are not locked (an active blade's slot is always locked)</item>
    /// </list>
    /// This also cleans up saves that already have orphaned blades.
    /// </summary>
    [PatchInfo(Severity.Harmony | Severity.Fix, "Patch: Kinetic Blade Orphans", "fixes kinetic blades that stay in the hand after the blade is turned off, and removes leftover blades from the inventory", false)]
    [HarmonyPatch]
    public static class Patch_KineticBladeOrphans
    {
        [HarmonyPatch(typeof(AddKineticistBlade), nameof(AddKineticistBlade.OnActivate))]
        [HarmonyPrefix]
        public static void BeforeActivate(AddKineticistBlade __instance)
        {
            RemoveOrphans(__instance.Owner);
        }

        [HarmonyPatch(typeof(AddKineticistBlade), nameof(AddKineticistBlade.OnDeactivate))]
        [HarmonyPostfix]
        public static void AfterDeactivate(AddKineticistBlade __instance)
        {
            RemoveOrphans(__instance.Owner);
        }

        private static void RemoveOrphans(UnitDescriptor owner)
        {
            if (owner?.Body == null)
                return;

            var orphans = new List<ItemEntity>();

            foreach (var set in owner.Body.HandsEquipmentSets)
            {
                foreach (var slot in new HandSlot[] { set.PrimaryHand, set.SecondaryHand })
                {
                    if (slot?.MaybeItem is ItemEntityWeapon weapon && IsBlade(weapon) && !slot.Lock)
                        orphans.Add(weapon);
                }
            }

            var inventory = owner.Inventory;
            if (inventory != null)
                orphans.AddRange(inventory.Items.Where(w => w.HoldingSlot == null && w is ItemEntityWeapon weapon && IsBlade(weapon)));

            foreach (var item in orphans)
            {
                Main.PrintDebug($"Removing orphaned kinetic blade {item.Blueprint.name} x{item.Count} of {owner.CharacterName}");
                using (ContextData<ItemsCollection.SuppressEvents>.Request())
                {
                    item.HoldingSlot?.RemoveItem(autoMerge: false);
                    item.Collection?.Remove(item);
                }
            }
        }

        private static bool IsBlade(ItemEntityWeapon weapon)
        {
            return weapon.Blueprint.GetComponent<WeaponKineticBlade>() != null;
        }
    }
}
