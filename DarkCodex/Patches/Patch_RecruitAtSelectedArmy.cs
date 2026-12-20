using HarmonyLib;
using Kingmaker;
using Kingmaker.Armies;
using Kingmaker.Blueprints.Root;
using Kingmaker.Globalmap.State;
using Kingmaker.Globalmap.View;
using Kingmaker.UI.MVVM._VM.Crusade.Armies;
using Kingmaker.UI.MVVM._VM.Crusade.ArmyInfo;
using Kingmaker.UI.MVVM._VM.Crusade.Recruit;
using Shared;
using System.Collections.Generic;

namespace DarkCodex
{
    /// <summary>
    /// In vanilla the recruit window only works at the army recruit point (Drezen):
    /// <see cref="RecruitVM.EnsureTargetArmy"/> takes the selected army only if it stands there, otherwise it picks or creates an army at the recruit point.
    /// This patch makes the selected crusader army the recruitment target wherever it is:
    /// <list type="bullet">
    /// <item>recruits join the selected army</item>
    /// <item>the window lists the other crusader armies at the same position (to move squads between them)</item>
    /// <item>"Create Army" splits off a new army at that position (vanilla <see cref="GlobalMapState.CreateArmyForSplit"/> already uses the source army's position)</item>
    /// <item>the recruit buttons on army cards and in the army info window are available away from the recruit point</item>
    /// </list>
    /// With no crusader army selected, the window behaves as in vanilla.
    /// </summary>
    [PatchInfo(Severity.Harmony, "Patch: Recruit At Selected Army", "crusade mode: recruited units join the currently selected army wherever it is, instead of only at the recruit point; new armies spawn at its position", true)]
    [HarmonyPatch]
    public class Patch_RecruitAtSelectedArmy
    {
        private static bool IsCrusader(GlobalMapArmyState army)
        {
            return army != null && army.Data?.Faction == ArmyFaction.Crusaders && !army.NeedsToBeDestroyed();
        }

        [HarmonyPatch(typeof(RecruitVM), nameof(RecruitVM.EnsureTargetArmy))]
        [HarmonyPrefix]
        public static bool EnsureTargetArmy(GlobalMapArmyState state, ref GlobalMapArmyState __result)
        {
            var globalMap = Game.Instance.Player.GetGlobalMap(BlueprintRoot.Instance.ArmyRoot.SummonArmiesMap);
            if (globalMap == null)
                return true;

            var army = IsCrusader(state) ? state : Game.Instance.GlobalMapController.SelectedArmy;
            if (!IsCrusader(army) || !globalMap.Armies.Contains(army))
                return true;
            if (army.Position.Location == globalMap.ArmyRecruitPoint)
                return true; // vanilla handles the recruit point

            Main.PrintDebug($"Recruiting into selected army {army.Data.ArmyName} away from the recruit point");
            __result = army;
            return false;
        }

        [HarmonyPatch(typeof(RecruitVM), nameof(RecruitVM.GetArmiesOnRecruitPoint))]
        [HarmonyPostfix]
        public static void GetArmiesOnRecruitPoint(RecruitVM __instance, ref List<GlobalMapArmyState> __result)
        {
            var target = __instance.m_TargetArmy;
            if (target == null || target.Position.Location == Game.Instance.Player.GlobalMap.LastActivated.ArmyRecruitPoint)
                return;

            __result = new List<GlobalMapArmyState>();
            foreach (var army in GlobalMapView.Instance.State.Armies)
            {
                if (army.View != null && army.Data.Faction == ArmyFaction.Crusaders && army.Position.IsSame(target.Position))
                    __result.Add(army);
            }
        }

        [HarmonyPatch(typeof(GlobalMapCrusadeArmyVM), nameof(GlobalMapCrusadeArmyVM.CanRecruit))]
        [HarmonyPostfix]
        public static void CanRecruit(GlobalMapCrusadeArmyVM __instance, ref bool __result)
        {
            if (!__result && IsCrusader(__instance.Army))
                __result = true;
        }

        [HarmonyPatch(typeof(ArmyInfoVM), nameof(ArmyInfoVM.CanRecruitTargetArmy))]
        [HarmonyPostfix]
        public static void CanRecruitTargetArmy(ArmyInfoVM __instance, GlobalMapArmyState state, ref bool __result)
        {
            if (!__result && __instance.m_MergeArmyVms.Count == 0 && IsCrusader(state))
                __result = true;
        }
    }
}
