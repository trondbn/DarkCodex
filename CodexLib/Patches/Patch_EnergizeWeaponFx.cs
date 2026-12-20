using HarmonyLib;
using Kingmaker.Enums.Damage;
using Kingmaker.ResourceLinks;
using Kingmaker.RuleSystem.Rules.Damage;
using Kingmaker.Items;
using Kingmaker.UI.ServiceWindow;
using Kingmaker.View.Equipment;
using Kingmaker.Visual.Particles;
using Kingmaker.Visual.Particles.FxSpawnSystem;
using System.Runtime.CompilerServices;

namespace CodexLib.Patches
{
    /// <summary>
    /// Shows the selected element's weapon enchantment FX (Flaming, Frost, ...) on weapons charged by Energize Weapon, while it is on.
    /// The FX is spawned alongside the weapon's enchantment FX, so it follows the same rules (hidden when sheathed, in the doll room, ...).
    /// </summary>
    [HarmonyPatch]
    public static class Patch_EnergizeWeaponFx
    {
        private class SlotFx
        {
            public bool IsVisible;
            public readonly List<IFxHandle> Handles = new();
            public string? Key;
            public WeaponParticlesSnapMap? SnapMap;
        }

        private static readonly ConditionalWeakTable<UnitViewHandSlotData, SlotFx> Spawned = new();

        [HarmonyPatch(typeof(UnitViewHandSlotData), nameof(UnitViewHandSlotData.UpdateWeaponEnchantmentFx))]
        [HarmonyPostfix]
        public static void UpdateFx(UnitViewHandSlotData __instance, bool isVisible)
        {
            try
            {
                // vanilla leaves the main view's FX alone while the unit is shown in the doll room
                if (!__instance.m_Equipment.IsDollRoom && Game.Instance.UI.Common?.DollRoom?.Unit == __instance.Owner)
                    return;

                var fx = Spawned.GetOrCreateValue(__instance);
                fx.IsVisible = isVisible;
                Update(__instance, fx);
            }
            catch (Exception e) { Helper.PrintException(e); }
        }

        [HarmonyPatch(typeof(UnitViewHandSlotData), nameof(UnitViewHandSlotData.DestroyModel))]
        [HarmonyPostfix]
        public static void OnDestroyModel(UnitViewHandSlotData __instance) => DestroyFx(__instance);

        [HarmonyPatch(typeof(UnitViewHandSlotData), nameof(UnitViewHandSlotData.DestroyFx))]
        [HarmonyPostfix]
        public static void OnDestroyFx(UnitViewHandSlotData __instance) => DestroyFx(__instance);

        private static void DestroyFx(UnitViewHandSlotData slotData)
        {
            if (Spawned.TryGetValue(slotData, out var fx))
                Destroy(fx);
        }

        [HarmonyPatch(typeof(ActivatableAbility), nameof(ActivatableAbility.SetIsOn))]
        [HarmonyPostfix]
        public static void OnSetIsOn(ActivatableAbility __instance) => OnToggle(__instance);

        [HarmonyPatch(typeof(ActivatableAbility), nameof(ActivatableAbility.Stop))]
        [HarmonyPostfix]
        public static void OnStop(ActivatableAbility __instance) => OnToggle(__instance);

        private static void OnToggle(ActivatableAbility __instance)
        {
            try
            {
                if (__instance.Blueprint.GetComponent<KineticEnergizeFist>() != null)
                    Refresh(__instance.Owner?.Unit);
            }
            catch (Exception e) { Helper.PrintException(e); }
        }

        /// <summary>
        /// Updates the FX on all weapons of this unit, e.g. after the selected element changed.
        /// </summary>
        public static void Refresh(UnitEntityData? unit)
        {
            if (unit == null)
                return;

            Refresh(unit.View?.HandsEquipment);

            var dollRoom = Game.Instance.UI.Common?.DollRoom;
            if (dollRoom != null && dollRoom.Unit == unit)
                Refresh(dollRoom.m_AvatarHands);
        }

        private static void Refresh(UnitViewHandsEquipment? equipment)
        {
            if (equipment == null)
                return;

            foreach (var set in equipment.Sets.Values)
            {
                foreach (var slotData in new[] { set.MainHand, set.OffHand })
                {
                    if (slotData != null && Spawned.TryGetValue(slotData, out var fx))
                        Update(slotData, fx);
                }
            }
        }

        private static void Update(UnitViewHandSlotData slotData, SlotFx fx)
        {
            string[]? prefabs = null;
            WeaponParticlesSnapMap? snapMap = null;
            if (fx.IsVisible && slotData.IsInHand && slotData.VisualModel != null && slotData.VisibleItem is ItemEntityWeapon weapon)
            {
                prefabs = GetPrefabs(slotData.Owner, weapon);
                snapMap = slotData.VisualModel.GetComponent<WeaponParticlesSnapMap>();
            }

            string? key = prefabs == null ? null : string.Join(",", prefabs);
            if (key == fx.Key && snapMap == fx.SnapMap && (fx.Handles.Count > 0 || key == null))
                return;

            Destroy(fx);
            if (prefabs == null || snapMap == null)
                return;

            fx.Key = key;
            fx.SnapMap = snapMap;
            foreach (var assetId in prefabs)
            {
                var prefab = new PrefabLink { AssetId = assetId }.Load();
                if (prefab == null)
                    continue;
                var handle = FxHelper.SpawnFxOnWeapon(prefab, slotData.Owner.View, snapMap);
                if (handle == null)
                    continue;
                // the doll room camera only renders its own layer; vanilla moves enchantment FX there in DollRoom.UpdateAvatarRenderers
                if (slotData.m_Equipment.IsDollRoom)
                    handle.RunAfterSpawn(DollRoom.UnscaleFxTimes);
                fx.Handles.Add(handle);
            }
        }

        private static void Destroy(SlotFx fx)
        {
            foreach (var handle in fx.Handles)
            {
                if (handle != null)
                    FxHelper.Destroy(handle);
            }
            fx.Handles.Clear();
            fx.Key = null;
            fx.SnapMap = null;
        }

        /// <summary>
        /// Weapon FX for the element selected in an active Energize Weapon that applies to this weapon, or null.
        /// </summary>
        private static string[]? GetPrefabs(UnitEntityData? unit, ItemEntityWeapon weapon)
        {
            if (unit == null)
                return null;

            foreach (var act in unit.ActivatableAbilities.RawFacts)
            {
                if (!act.IsOn)
                    continue;

                string[]? prefabs = null;
                act.CallComponents<KineticEnergizeFist>(c =>
                {
                    if (prefabs == null && c.AppliesTo(weapon.Blueprint) && c.Data.Selected is KineticistTree.Element element)
                        prefabs = GetElementFx(element);
                });
                if (prefabs != null)
                    return prefabs;
            }
            return null;
        }

        // particle FX of the vanilla weapon enchantments
        private const string FxFlaming = "91e5a56dd421a2941984a36a2af164b6";
        private const string FxFrost = "e9930f40a35b67c418e78a98c601c93b";
        private const string FxShock = "1d1465ffa2699644ba8dfac48cb33195";
        private const string FxCorrosive = "bfafef74d59950242915a8e294e6fac0";
        private const string FxThundering = "d31b9df8d99674742a161eb3faa07f3f";
        private const string FxUnholy = "e098bc50ec458af4cb7c2d828db0ce18";
        private const string FxRadiant = "d739a9e236ba6164ab854b356bfb6ed5";
        private const string FxGhostTouch = "d7b9bfb16264e4d4aad2abef2c80f835";

        /// <summary>
        /// The FX of the matching vanilla weapon enchantment for each energy type of the element (Flaming for fire, Frost for cold, ...).
        /// Elements without energy damage (physical, force) use the Ghost Touch FX.
        /// </summary>
        private static string[] GetElementFx(KineticistTree.Element element)
        {
            var list = new List<string>();
            foreach (var type in element.DamageType)
            {
                if (type?.Type != DamageType.Energy)
                    continue;

                string? fx = type.Energy switch
                {
                    DamageEnergyType.Fire => FxFlaming,
                    DamageEnergyType.Cold => FxFrost,
                    DamageEnergyType.Electricity => FxShock,
                    DamageEnergyType.Acid => FxCorrosive,
                    DamageEnergyType.Sonic => FxThundering,
                    DamageEnergyType.NegativeEnergy => FxUnholy,
                    DamageEnergyType.PositiveEnergy => FxRadiant,
                    DamageEnergyType.Holy => FxRadiant,
                    DamageEnergyType.Unholy => FxUnholy,
                    _ => null,
                };
                if (fx != null && !list.Contains(fx))
                    list.Add(fx);
            }

            if (list.Count == 0)
                list.Add(FxGhostTouch);
            return list.ToArray();
        }
    }
}
