using HarmonyLib;
using Kingmaker.Blueprints;
using Kingmaker.Blueprints.Classes;
using Kingmaker.Blueprints.Facts;
using Kingmaker.Blueprints.Root;
using Kingmaker.Blueprints.Root.Strings;
using Kingmaker.EntitySystem.Stats;
using Kingmaker.Enums.Damage;
using Kingmaker.Inspect;
using Kingmaker.RuleSystem.Rules.Damage;
using Kingmaker.Settings;
using Kingmaker.UI.Common;
using Kingmaker.UI.MVVM._PCView.InfoWindow;
using Kingmaker.UI.MVVM._PCView.Tooltip;
using Kingmaker.UI.MVVM._PCView.Tooltip.Bricks;
using Kingmaker.UI.MVVM._VM.Tooltip.Bricks;
using Kingmaker.UI.MVVM._VM.Tooltip.Templates;
using Kingmaker.UnitLogic;
using Kingmaker.UnitLogic.Abilities.Blueprints;
using Kingmaker.UnitLogic.Buffs;
using Kingmaker.UnitLogic.FactLogic;
using Kingmaker.UI.MVVM._VM.ServiceWindows.CharacterInfo.Sections.Abilities;
using Kingmaker.Utility.UnitDescription;
using Owlcat.Runtime.UI.Tooltips;
using Shared;
using TMPro;
using UnityEngine.TextCore;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

namespace DarkCodex
{
    /// <summary>
    /// The popup shown when hovering an enemy with Inspect active (<see cref="TooltipTemplateUnitInspect"/> in <see cref="TooltipTemplateType.Tooltip"/> mode)
    /// is capped at 700 px, so abilities, features, spells and skills are usually cut off and the full info window has to be opened.
    /// This patch rebuilds the hover body with the same bricks and colors but far fewer rows, and lets the popup grow taller and a bit wider.
    /// The full info window (<see cref="TooltipTemplateType.Info"/>) gets the same layout but keeps vanilla's hoverable icon grids for abilities, features, spells and buffs, with smaller icons. Crusade tactical combat tooltips are unchanged.
    /// </summary>
    [PatchInfo(Severity.Harmony, "Patch: Compact Inspect Tooltip", "the enemy inspect popup shown on hover and the Shift+right-click inspect window use a condensed layout; the popup may grow larger, so everything fits without opening the window", true)]
    [HarmonyPatch]
    public class Patch_CompactInspectTooltip
    {
        private const int Width = 600;
        private const float ScreenFraction = 0.9f;
        private const string FontSize = "85%";
        private const int MaxFeats = 15;
        private const string SubIndent = "1em";

        /// <summary>
        /// A postfix, so the compact body replaces whatever built the original one; other mods' prefixes (e.g. InspectEverything, which makes party members inspectable) cannot skip it.
        /// Party members have no inspect info in vanilla, so their buff-only popup stays unchanged unless such a mod provides it.
        /// </summary>
        [HarmonyPatch(typeof(TooltipTemplateUnitInspect), nameof(TooltipTemplateUnitInspect.GetBody))]
        [HarmonyPostfix]
        public static void GetBody(TooltipTemplateUnitInspect __instance, TooltipTemplateType type, ref IEnumerable<ITooltipBrick> __result)
        {
            if (__instance.GetType() != typeof(TooltipTemplateUnitInspect) || __instance.InspectInfo == null)
                return;

            try
            {
                __result = Build(__instance, type);
            }
            catch (System.Exception e)
            {
                Main.PrintException(e);
            }
        }

        #region Smaller icons in the window

        private const float IconScale = 0.7f;
        private const float SpacingScale = 0.4f;
        private static bool hierarchyLogged;

        /// <summary>Shrinks the feature and buff icons in the inspect window. The icon size comes from the prefab, so the icon block of each pooled view is scaled in place and restored on its next bind.</summary>
        [HarmonyPatch(typeof(InfoWindowView), nameof(InfoWindowView.BindViewImplementation))]
        [HarmonyPostfix]
        public static void ShrinkIcons(InfoWindowView __instance)
        {
            if (__instance.ViewModel?.MainTemplate is TooltipTemplateUnitInspect)
                ShrinkIcons(__instance.m_BodyContainer, IconScale, SpacingScale);
        }

        private static void ShrinkIcons(RectTransform body, float iconScale, float spacingScale)
        {
            try
            {
                if (body == null)
                    return;
                foreach (var view in body.GetComponentsInChildren<TooltipBrickFeatureView>(true))
                {
                    if (!hierarchyLogged)
                    {
                        hierarchyLogged = true;
                        var container = view.transform.parent;
                        Main.Print("Compact Inspect Tooltip: feature view layout\n"
                            + (container != null ? $"container {container.name} [{string.Join(", ", container.GetComponents<Component>().Select(c => c?.GetType().Name))}]\n" : "")
                            + DumpHierarchy(view.transform, 1));
                    }
                    IconShrink.Apply(view, iconScale);
                    if (view.transform.parent != null)
                        IconShrink.ApplyContainer(view.transform.parent, iconScale, spacingScale);
                }
            }
            catch (System.Exception e)
            {
                Main.PrintException(e);
            }
        }

        [HarmonyPatch(typeof(TooltipBrickFeatureView), nameof(TooltipBrickFeatureView.BindViewImplementation))]
        [HarmonyPrefix]
        public static void RestoreIcons(TooltipBrickFeatureView __instance)
        {
            var marker = __instance.GetComponent<IconShrink>();
            if (marker != null)
                marker.Restore();
        }

        /// <summary>Restores the icon containers (spacing, grid cells) when a pooled list view is reused.</summary>
        [HarmonyPatch(typeof(TooltipBrickMultipleFeatureView), nameof(TooltipBrickMultipleFeatureView.BindViewImplementation))]
        [HarmonyPrefix]
        public static void RestoreFeatureList(TooltipBrickMultipleFeatureView __instance) => RestoreAll(__instance);

        [HarmonyPatch(typeof(TooltipBrickMultipleBuffView), nameof(TooltipBrickMultipleBuffView.BindViewImplementation))]
        [HarmonyPrefix]
        public static void RestoreBuffList(TooltipBrickMultipleBuffView __instance) => RestoreAll(__instance);

        private static void RestoreAll(MonoBehaviour view)
        {
            foreach (var marker in view.GetComponentsInChildren<IconShrink>(true))
                marker.Restore();
        }

        private static string DumpHierarchy(Transform t, int depth)
        {
            var sb = new StringBuilder();
            var rt = t as RectTransform;
            sb.Append(' ', depth * 2).Append(t.name);
            if (rt != null)
                sb.Append($" size={rt.rect.size} sizeDelta={rt.sizeDelta} anchors={rt.anchorMin}-{rt.anchorMax}");
            sb.Append(" [").Append(string.Join(", ", t.GetComponents<Component>().Where(c => c != null && c is not Transform).Select(c => c.GetType().Name))).Append("]\n");
            foreach (Transform child in t)
                sb.Append(DumpHierarchy(child, depth + 1));
            return sb.ToString();
        }

        /// <summary>Remembers the original geometry of a feature view's icon block, so pooled views can be put back as they were.</summary>
        public class IconShrink : MonoBehaviour
        {
            private readonly List<System.Action> undo = new();

            public static void Apply(TooltipBrickFeatureView view, float scale)
            {
                var marker = view.GetComponent<IconShrink>();
                if (marker == null)
                    marker = view.gameObject.AddComponent<IconShrink>();
                if (marker.undo.Count > 0 || view.m_Icon == null)
                    return;

                // the icon block: the child of the view root that holds the icon (frame, icon and acronym)
                var root = view.transform;
                var block = view.m_Icon.transform;
                while (block.parent != null && block.parent != root)
                    block = block.parent;
                if (block.parent != root)
                    return;

                foreach (var rt in block.GetComponentsInChildren<RectTransform>(true))
                {
                    var size = rt.sizeDelta;
                    var pos = rt.anchoredPosition;
                    var r = rt;
                    marker.undo.Add(() => { r.sizeDelta = size; r.anchoredPosition = pos; });
                    rt.sizeDelta = size * scale;
                    if (rt != block)
                        rt.anchoredPosition = pos * scale;
                }
                foreach (var le in block.GetComponentsInChildren<UnityEngine.UI.LayoutElement>(true))
                    ScaleLayoutElement(marker, le, scale, scale);
                foreach (var text in block.GetComponentsInChildren<TMPro.TextMeshProUGUI>(true))
                {
                    float fontSize = text.fontSize;
                    var tx = text;
                    marker.undo.Add(() => tx.fontSize = fontSize);
                    text.fontSize = fontSize * scale;
                }

                // let the row shrink with its icon
                var rowLayout = root.GetComponent<UnityEngine.UI.LayoutElement>();
                if (rowLayout != null)
                    ScaleLayoutElement(marker, rowLayout, 1f, scale);

                UnityEngine.UI.LayoutRebuilder.MarkLayoutForRebuild((RectTransform)root);
            }

            /// <summary>Tightens the layout that holds the icon rows: less spacing and padding, and grid cells as tall as the smaller icons.</summary>
            public static void ApplyContainer(Transform container, float iconScale, float spacingScale)
            {
                var marker = container.GetComponent<IconShrink>();
                if (marker == null)
                    marker = container.gameObject.AddComponent<IconShrink>();
                if (marker.undo.Count > 0)
                    return;

                foreach (var group in container.GetComponents<UnityEngine.UI.LayoutGroup>())
                {
                    var g = group;
                    var padding = new RectOffset(g.padding.left, g.padding.right, g.padding.top, g.padding.bottom);
                    marker.undo.Add(() => g.padding = padding);
                    g.padding = new RectOffset(padding.left, padding.right, (int)(padding.top * spacingScale), (int)(padding.bottom * spacingScale));

                    if (g is UnityEngine.UI.HorizontalOrVerticalLayoutGroup hv)
                    {
                        float spacing = hv.spacing;
                        marker.undo.Add(() => hv.spacing = spacing);
                        hv.spacing = spacing * spacingScale;
                    }
                    else if (g is UnityEngine.UI.GridLayoutGroup grid)
                    {
                        var spacing = grid.spacing;
                        var cell = grid.cellSize;
                        marker.undo.Add(() => { grid.spacing = spacing; grid.cellSize = cell; });
                        grid.spacing = spacing * spacingScale;
                        grid.cellSize = new Vector2(cell.x, cell.y * iconScale);
                    }
                }
                UnityEngine.UI.LayoutRebuilder.MarkLayoutForRebuild((RectTransform)container);
            }

            private static void ScaleLayoutElement(IconShrink marker, UnityEngine.UI.LayoutElement le, float widthScale, float heightScale)
            {
                float minW = le.minWidth, minH = le.minHeight, prefW = le.preferredWidth, prefH = le.preferredHeight;
                marker.undo.Add(() => { le.minWidth = minW; le.minHeight = minH; le.preferredWidth = prefW; le.preferredHeight = prefH; });
                if (minW > 0) le.minWidth = minW * widthScale;
                if (prefW > 0) le.preferredWidth = prefW * widthScale;
                if (minH > 0) le.minHeight = minH * heightScale;
                if (prefH > 0) le.preferredHeight = prefH * heightScale;
            }

            public void Restore()
            {
                for (int i = undo.Count - 1; i >= 0; i--)
                    undo[i]();
                undo.Clear();
            }
        }

        #endregion

        [HarmonyPatch(typeof(TooltipBaseView), nameof(TooltipBaseView.SetHeight))]
        [HarmonyPostfix]
        public static void SetHeight(TooltipBaseView __instance)
        {
            var vm = __instance.ViewModel;
            if (vm == null || vm.PreferredHeight > 0 || vm.MaxHeight == -1 || vm.MainTemplate is not TooltipTemplateUnitInspect)
                return;

            var canvas = __instance.GetComponentInParent<Canvas>()?.rootCanvas;
            float screen = canvas != null ? ((RectTransform)canvas.transform).rect.height : 1080f;
            float cap = Mathf.Max(vm.MaxHeight != 0 ? vm.MaxHeight : __instance.m_MaxHeight, screen * ScreenFraction);
            float content = ((RectTransform)__instance.transform).rect.height + __instance.CalculateBodyHeight();
            __instance.m_LayoutElement.preferredHeight = Mathf.Min(content, cap);
        }

        [HarmonyPatch(typeof(TooltipBaseView), nameof(TooltipBaseView.SetWidth))]
        [HarmonyPostfix]
        public static void SetWidth(TooltipBaseView __instance)
        {
            var vm = __instance.ViewModel;
            if (vm == null || vm.Width != 0 || vm.MainTemplate is not TooltipTemplateUnitInspect)
                return;
            __instance.m_LayoutElement.preferredWidth = Mathf.Max(__instance.m_Width, Width);
        }

        #region Body

        private static List<ITooltipBrick> Build(TooltipTemplateUnitInspect t, TooltipTemplateType type)
        {
            var info = t.InspectInfo;
            var basePart = info.BasePart;
            var def = info.DefencePart;
            var off = info.OffencePart;
            var list = new List<ITooltipBrick>();
            var cs = UIStrings.Instance.CharacterSheet;
            var tt = UIStrings.Instance.Tooltips;
            bool window = type == TooltipTemplateType.Info;

            // same collect and clean steps as vanilla GetBody
            var abilities = info.AbilitiesPart?.Abilities.ToList() ?? new();
            var activatables = info.AbilitiesPart?.ActivatableAbilities.ToList() ?? new();
            var features = t.ClearFromDublicatedFeatures(info.AbilitiesPart?.Features);
            t.ClearRaceAndFeatureSelections(features);
            t.ClearFromDublicatedFeaturesByAbilities(features, abilities, activatables);
            abilities = t.ClearAbilitiesGotFromFeat(abilities, features);
            activatables = t.ClearActivatableAbilitiesGotFromFeat(activatables, features);
            var universal = UniversalFacts;
            abilities.RemoveAll(a => universal.Contains(a));
            activatables.RemoveAll(a => universal.Contains(a));
            features.RemoveAll(f => f.Feature != null && universal.Contains(f.Feature));
            features = CleanFeatures(features, basePart.Type, abilities.Select(a => a.Name).Concat(activatables.Select(a => a.Name)));

            // identity: alignment, type, race and classes in one centered block
            var scratch = new List<ITooltipBrick>();
            t.AddAlignmentTypeRace(scratch, basePart);
            t.AddClasses(scratch, basePart);
            var identity = string.Join("\n", Texts(scratch).Select(s => s.Trim()).Where(s => s.Length > 0));
            var challenge = Challenge(info, basePart);
            if (challenge.Length > 0)
                identity = identity.Length > 0 ? identity + "\n" + Small(challenge) : Small(challenge);
            if (identity.Length > 0)
                list.Add(new TooltipBrickText(identity, TooltipTextType.Centered));

            // hit points (vanilla brick, handles immersive mode)
            t.AddHP(list, def, basePart);

            // active effects and conditions: the unit's current state, so right under HP
            // the window keeps vanilla's icon list (descriptions on hover); the popup gets one comma-separated line with inline icons
            var lines = new List<string>();
            if (window)
                t.AddActiveBuffs(list, info.ActiveBuffsPart, t.Unit?.Descriptor, type);
            else
                AddBuffs(t, lines);
            AddTextBlock(list, lines);

            // size/speed/initiative and ability scores in one 3-column block
            {
                var c1 = new StringBuilder();
                var c2 = new StringBuilder();
                var c3 = new StringBuilder();
                c1.Append(Stat(cs.SIZE, LocalizedTexts.Instance.Sizes.GetText(basePart.Size)));
                c2.Append(Stat(cs.SPEED, basePart.Speed.ToString()));
                c3.Append(Stat(cs.Initiative, basePart.Initiative.ToString()));
                var stats = basePart.Stats;
                if (stats != null)
                {
                    c1.Append(Stat(UIUtility.GetShortStatText(StatType.Strength), Score(stats.Str, stats.StrDisabled)));
                    c2.Append(Stat(UIUtility.GetShortStatText(StatType.Dexterity), Score(stats.Dex, stats.DexDisabled)));
                    c3.Append(Stat(UIUtility.GetShortStatText(StatType.Constitution), Score(stats.Con, stats.ConDisabled)));
                    c1.Append(Stat(UIUtility.GetShortStatText(StatType.Intelligence), Score(stats.Int, stats.IntDisabled)));
                    c2.Append(Stat(UIUtility.GetShortStatText(StatType.Wisdom), Score(stats.Wis, stats.WisDisabled)));
                    c3.Append(Stat(UIUtility.GetShortStatText(StatType.Charisma), Score(stats.Cha, stats.ChaDisabled)));
                }
                list.Add(new TooltipBrickSeparator(TooltipBrickElementType.Small));
                list.Add(Triple(c1.ToString(), c2.ToString(), c3.ToString()));
            }

            // defense
            Section(list, cs.Defense);
            list.Add(Triple(
                Stat(cs.AC, def.ArmorClass.Base.ToString()) + Stat(cs.FORTITUDE, def.Saves.FortStringValue),
                Stat(cs.FLATFOOTED, def.ArmorClass.FlatFooted.ToString()) + Stat(cs.REFLEX, def.Saves.RefStringValue),
                Stat(cs.TOUCH, def.ArmorClass.Touch.ToString()) + Stat(cs.Will, def.Saves.WillStringValue)));

            lines.Clear();
            AddRegeneration(lines, def);
            AddSpellResistance(lines, def);
            AddDamageReduction(lines, def);
            AddEnergyResistance(lines, def);
            AddLine(lines, tt.Immunities, Immunities(def.Immunities));
            AddLine(lines, tt.Vulnerabilities, Vulnerabilities(def));
            AddTextBlock(list, lines);

            // offence: attacks and BAB/CMB/CMD as text lines
            Section(list, tt.Offence);
            lines.Clear();
            AddAttacks(lines, off);
            lines.Add($"{Label(cs.BABAcronim)} {Bold(UIUtility.AddSign(off.BAB))}   {Label(cs.CMB)} {Bold(UIUtility.AddSign(off.CMB))}   {Label(cs.CMD)} {Bold(off.CMD.ToString())}");
            AddTextBlock(list, lines);

            // features, abilities, spells, skills
            if (window)
            {
                // the window keeps vanilla's icon grids, which show each entry's description on hover
                Section(list, cs.FeaturesAndAbilitites);
                t.AddAbilities(list, abilities.ToArray(), type);
                t.AddActivatableAbilities(list, activatables.ToArray(), type);
                t.AddFeatures(list, features.ToArray(), type);
                if (info.AbilitiesPart?.Spells != null)
                    t.AddSpells(list, info.AbilitiesPart.Spells, type);
                lines.Clear();
                AddLine(lines, tt.Skills, Skills(basePart.Skills));
                AddTextBlock(list, lines);
                t.AddAxiomatic(list); // vanilla always shows the creature type description in the window
                return list;
            }

            lines.Clear();
            AddLine(lines, cs.Abilities, Join(abilities.Where(a => !a.HiddenInInspector).Select(a => a.Name)
                .Concat(activatables.Where(a => !a.HiddenInInspector).Select(a => a.Name))));
            AddLine(lines, cs.Spells, Join(CountSpells(info.AbilitiesPart?.Spells)));
            AddLine(lines, tt.Skills, Skills(basePart.Skills));
            AddLine(lines, cs.Feats, CapList(features.Where(f => !f.HiddenInInspector).Select(f => f.Name).Where(n => !string.IsNullOrWhiteSpace(n)).ToList(), MaxFeats)); // last: longest and least telling
            if (lines.Count > 0)
            {
                Section(list, cs.FeaturesAndAbilitites);
                AddTextBlock(list, lines);
            }

            if (info.IsEmpty)
                t.AddAxiomatic(list);

            return list;
        }

        private static void AddBuffs(TooltipTemplateUnitInspect t, List<string> lines)
        {
            var unit = t.Unit?.Descriptor;
            if (unit == null)
                return;
            var names = new List<string>();
            if (UIUtilityUnit.IsFlatFootedInTBM(unit))
            {
                var flatFooted = BlueprintRoot.Instance.UIRoot.FlatFootedFakeFeature;
                names.Add(InlineIcons.Tag(flatFooted.Icon) + flatFooted.Name);
            }
            var buffs = t.InspectInfo.ActiveBuffsPart?.ActiveBuffs;
            if (buffs != null)
                foreach (var kv in t.AddAndClearBuffs(buffs))
                    names.Add(InlineIcons.Tag(kv.Key.Icon) + (kv.Value > 1 ? $"{kv.Key.Name} X{kv.Value}" : kv.Key.Name));
            AddLine(lines, UIStrings.Instance.CharacterSheet.BuffsAndConditions, Join(names));
        }

        private static void AddRegeneration(List<string> lines, UnitInspectInfoByPart.DefencePartData def)
        {
            var tt = UIStrings.Instance.Tooltips;
            if (def.FastHealing > 0)
                AddLine(lines, tt.FastHealing, Bold(def.FastHealing.ToString()));
            if (def.RegenerationData?.Heal > 0)
                AddLine(lines, tt.Regeneration, Bold(def.RegenerationData.Heal.ToString()));
        }

        private static void AddSpellResistance(List<string> lines, UnitInspectInfoByPart.DefencePartData def)
        {
            var srs = def.SpellResistance;
            if (srs == null || srs.Count == 0)
                return;

            int max = srs.Where(s => !s.HasCondition).Select(s => s.Value).DefaultIfEmpty(0).Max();
            var parts = new List<string>();
            if (max > 0)
                parts.Add(Bold(max.ToString()));
            foreach (var sr in srs.Where(s => s.HasCondition && s.Value > max))
            {
                var cond = new List<string>();
                if (sr.OnlyAgainstAlignment.HasValue)
                    cond.Add(UIUtility.GetAlignmentRequirementText(sr.OnlyAgainstAlignment.Value));
                if (sr.OnlyAgainstSpellDescriptor.HasValue)
                    cond.Add(UIUtilityTexts.GetSpellDescriptor(sr.OnlyAgainstSpellDescriptor.Value));
                parts.Add(Bold(sr.Value.ToString()) + " " + Dim(string.Join(", ", cond)));
            }
            AddLine(lines, UIStrings.Instance.CharacterSheet.SpellResistance, string.Join("; ", parts));
        }

        private static void AddDamageReduction(List<string> lines, UnitInspectInfoByPart.DefencePartData def)
        {
            var drs = def.DamageReduction;
            if (drs == null || drs.Length == 0)
                return;

            // like vanilla: an absolute DR hides weaker absolute DRs
            int maxAbsolute = drs.Where(d => d.IsAbsolute).Select(d => d.Value).DefaultIfEmpty(0).Max();
            var parts = new List<string>();
            foreach (var dr in drs)
            {
                if (dr.IsAbsolute && dr.Value < maxAbsolute)
                    continue;
                var bypass = new StringBuilder();
                UnitDescriptionHelper.AppendDRBypass(bypass, dr);
                parts.Add(bypass.Length > 0 ? $"{Bold(dr.Value.ToString())}/{bypass}" : Bold(dr.Value.ToString()));
            }
            AddLine(lines, UIStrings.Instance.CharacterSheet.DamageReduction, string.Join("; ", parts.Distinct()));
        }

        private static void AddEnergyResistance(List<string> lines, UnitInspectInfoByPart.DefencePartData def)
        {
            if (def.EnergyResistance == null)
                return;
            var best = new Dictionary<DamageEnergyType, int>();
            foreach (var er in def.EnergyResistance)
                if (er.Value > 0 && (!best.TryGetValue(er.Energy, out int v) || v < er.Value))
                    best[er.Energy] = er.Value;
            AddLine(lines, UIStrings.Instance.CharacterSheet.EnergyRsistance,
                Join(best.Select(kv => $"{UIUtilityTexts.GetSingleEnergyTextSymbol(kv.Key)}{UIUtilityTexts.GetTextByKey(kv.Key)} {Bold(kv.Value.ToString())}")));
        }


        /// <summary>One line per attack: <c>Melee: Agile Rapier +1 +16/+11 · 1d6+5 · 5 ft</c>.</summary>
        private static void AddAttacks(List<string> lines, UnitInspectInfoByPart.AttackPartData off)
        {
            if (off.Attacks == null)
                return;
            var cs = UIStrings.Instance.CharacterSheet;
            string feet = BlueprintRoot.Instance.LocalizedTexts.UserInterfacesText.CharacterSheet.ManyFeet;

            foreach (var attack in off.Attacks)
            {
                var bonuses = attack.AttackBonuses.Select((b, i) => b == 0 && i != 0 ? "–" : UIUtility.AddSign(b));
                var damage = new StringBuilder();
                foreach (var dmg in attack.Damage)
                {
                    if (damage.Length > 0)
                        damage.Append(" + ");
                    damage.Append(UIUtilityTexts.GetDamageSymbols(dmg.TypeDescription));
                    damage.Append(UIUtilityItem.GetDamageDiceText(dmg.ModifiedDiceFormula, dmg.Bonus));
                }
                int range = attack.Weapon.AttackRange.Value + off.Reach.Value;

                var line = new StringBuilder();
                line.Append(Label(attack.Weapon.IsMelee ? cs.MELEE : cs.RANGE)).Append(": ");
                line.Append(attack.Weapon.Name).Append(' ').Append(Bold(string.Join("/", bonuses)));
                if (damage.Length > 0)
                    line.Append(" · ").Append(damage);
                line.Append(" · ").Append(Dim($"{range} {feet}"));
                lines.Add(line.ToString());
            }
        }

        /// <summary>CR and XP. (The inspect knowledge DC is left out: the popup always reveals everything, so it says nothing useful.)</summary>
        private static string Challenge(UnitInspectInfoByPart info, UnitInspectInfoByPart.BasePartData basePart)
        {
            var parts = new List<string>();
            var blueprint = info.UnitInfo?.Blueprint;
            if (blueprint != null)
                parts.Add($"{Label("CR")} {Bold(blueprint.CR.ToString())}");
            if (basePart.Experience > 0)
                parts.Add($"{Label("XP")} {Bold(basePart.Experience.ToString())}");
            return string.Join("   ", parts);
        }

        /// <summary>
        /// Drops features that say little about an enemy or repeat other lines:
        /// <list type="bullet">
        /// <item>weapon and armor proficiencies</item>
        /// <item>the creature type and the traits it grants (shown in the header)</item>
        /// <item>features made only of immunities (shown in the immunities line)</item>
        /// <item>names already listed as abilities, and repeated names</item>
        /// </list>
        /// </summary>
        private static List<FeatureUIData> CleanFeatures(List<FeatureUIData> features, BlueprintFeature? creatureType, IEnumerable<string> abilityNames)
        {
            var typeTraits = new HashSet<BlueprintScriptableObject>();
            CollectGrantedFacts(creatureType, typeTraits);
            var abilities = new HashSet<string>(abilityNames.Where(n => !string.IsNullOrEmpty(n)));

            return features
                .Where(f => f.Feature == null
                    || !IsProficiency(f.Feature, 0)
                    && !typeTraits.Contains(f.Feature)
                    && !IsImmunityOnly(f.Feature))
                .Where(f => !abilities.Contains(f.Name))
                .GroupBy(f => f.Name)
                .Select(g => g.First())
                .ToList();
        }

        private static void CollectGrantedFacts(BlueprintUnitFact? fact, HashSet<BlueprintScriptableObject> result)
        {
            if (fact == null || !result.Add(fact))
                return;
            foreach (var addFacts in fact.GetComponents<AddFacts>())
                foreach (var granted in addFacts.Facts)
                    CollectGrantedFacts(granted, result);
        }

        /// <summary>
        /// Basic actions every unit has (Charge, Coup de Grace, Fight Defensively, two-weapon fighting, skill actions, and what mods add to them,
        /// e.g. TabletopTweaks' "Use Weapon One Handed" toggle on Fight Defensively). Built once from the basic-action features and everything they grant.
        /// </summary>
        private static HashSet<BlueprintScriptableObject> UniversalFacts
        {
            get
            {
                if (universalFacts != null)
                    return universalFacts;
                var set = new HashSet<BlueprintScriptableObject>();
                foreach (var guid in new[] {
                    "3fbd5466fcc609d40bb2dfc3e502f4c4", // CoupDeGraceFeature
                    "ca22afeb94442b64fb8536e7a9f7dc11", // FightDefensivelyFeature
                    "6948b379c0562714d9f6d58ccbfa8faa", // TwoWeaponFightingBasicMechanics
                    "e4c33ff99d638744686112e2a5f49856", // SkillAbilities
                })
                    CollectGrantedFacts(ResourcesLibrary.TryGetBlueprint<BlueprintUnitFact>(guid), set);
                var charge = BlueprintRoot.Instance.SystemMechanics.ChargeAbility;
                if (charge != null)
                    set.Add(charge);
                return universalFacts = set;
            }
        }
        private static HashSet<BlueprintScriptableObject>? universalFacts;

        /// <summary>Grants proficiencies, directly or only through granted features (e.g. "Weapon and Armor Proficiency" of warpriests).</summary>
        private static bool IsProficiency(BlueprintUnitFact? fact, int depth)
        {
            if (fact == null || depth > 4)
                return false;
            if (fact.GetComponent<AddProficiencies>() != null)
                return true;
            var components = fact.ComponentsArray;
            if (components == null || components.Length == 0 || !components.All(c => c is AddFacts))
                return false;
            var granted = components.OfType<AddFacts>().SelectMany(a => a.Facts).ToList();
            return granted.Count > 0 && granted.All(g => IsProficiency(g, depth + 1));
        }

        private static bool IsImmunityOnly(BlueprintScriptableObject blueprint)
        {
            var components = blueprint.ComponentsArray;
            return components != null && components.Length > 0 && components.All(c => c != null && c.GetType().Name.Contains("Immun"));
        }

        /// <summary>Feats are the longest and least telling list; the popup shows the first few, the window has them all.</summary>
        private static string? CapList(List<string> items, int max)
        {
            if (items.Count <= max)
                return Join(items);
            var shown = items.Take(max).ToList();
            return Join(shown) + Separator(shown) + Dim($"+{items.Count - max}");
        }


        /// <summary>
        /// Same content as vanilla AddImmunities, built from the data rather than vanilla's text so each entry stays whole
        /// (spell names can contain commas) and repeated entries are dropped.
        /// </summary>
        private static string? Immunities(UnitDescription.ImmunitiesData? im)
        {
            if (im == null)
                return null;
            var tt = UIStrings.Instance.Tooltips;
            var cs = UIStrings.Instance.CharacterSheet;

            var general = new List<string>();
            var descriptor = im.SpellDescriptorImmunity.Value;
            for (int i = 0; i < 64; i++)
            {
                var flag = (Kingmaker.Blueprints.Classes.Spells.SpellDescriptor)(1L << i);
                if ((descriptor & flag) != 0)
                    general.Add(UIUtilityTexts.GetSpellDescriptor(flag));
            }
            if (im.CriticalHitsImmunity) general.Add(tt.CriticalHits);
            if (im.NonMagicWeaponImmunity) general.Add(tt.NonMagicWeaponImmunity);
            if (im.AbilityScoreDamageImmunity) general.Add(tt.AbilityScoreDamage);
            if (im.AbilityScoreDrainImmunity) general.Add(tt.Drain);
            if (im.PrecisionDamageImmunity) general.Add(tt.PrecisionDamage);
            if (im.SpellImmunityToSingleTargetSpells) general.Add(tt.SpellImmunityToSingleTargetSpells);
            if (im.TotalSwarmImmunity) general.Add(tt.TotalSwarmImmunity);
            if (im.PartialSwarmImmunity) general.Add(tt.PartialSwarmImmunity);
            if (im.ImmuneToAllManeuvers) general.Add(tt.ImmuneToAllManeuvers);
            if (im.SpellImmunity) general.Add(tt.SpellImmunity);

            var sub = new List<(string, IEnumerable<string>)>();
            if (!im.ImmuneToAllManeuvers)
                sub.Add((tt.Energy, im.EnergyImmunity.Select(e => UIUtilityTexts.GetTextByKey(e))));
            sub.Add((cs.CombatManeuver, im.ImmuneToManeuvers.Select(m => UIUtilityTexts.GetManeuverText(m))));
            sub.Add((UIUtilityTexts.FirstCharToUpper(tt.SpellImmunity), im.ImmuneToSpells.Where(s => s != null).Select(s => s.Name)));
            sub.Add((cs.BuffsAndConditions, im.ImmuneToBuffs.Where(b => b != null).Select(b => b.Name)
                .Concat(im.ConditionImmunity.Select(c => UIUtilityTexts.GetConditionText(c)))));
            return LabeledLines(general, sub);
        }

        /// <summary>Same content as vanilla AddVulnerabilities.</summary>
        private static string? Vulnerabilities(UnitInspectInfoByPart.DefencePartData def)
        {
            var im = def.Immunities;
            if (im == null)
                return null;
            var sub = new List<(string, IEnumerable<string>)>();
            if (im.SpellImmunity)
                sub.Add((UIStrings.Instance.CharacterSheet.Spells, im.SpellImmunityExceptions.Where(s => s != null).Select(s => s.Name)));
            if (def.Vulnerabilities?.EnergyVulnerability != null)
                sub.Add((UIStrings.Instance.Tooltips.Energy, def.Vulnerabilities.EnergyVulnerability.Select(e => UIUtilityTexts.GetTextByKey(e))));
            return LabeledLines(new List<string>(), sub);
        }

        /// <summary>
        /// Unlabeled entries first, then one line per sub-label. Sub-labels sit under the line's own label:
        /// italic in text color, and indented on their own lines (wrapped lines stay indented).
        /// </summary>
        private static string? LabeledLines(List<string> general, List<(string label, IEnumerable<string> entries)> sub)
        {
            var lines = new List<string>();
            var first = Join(general.Distinct());
            if (first.Length > 0)
                lines.Add(first);
            foreach (var (label, entries) in sub)
            {
                // vanilla lists a spell once per source (e.g. "Magic Missile, Magic Missile")
                var text = Join(entries.Distinct());
                if (text.Length > 0)
                    lines.Add($"<i>{label}</i>: {text}");
            }
            for (int i = 1; i < lines.Count; i++)
                lines[i] = $"<indent={SubIndent}>{lines[i]}</indent>";
            return lines.Count > 0 ? string.Join("\n", lines) : null;
        }


        private static IEnumerable<string> CountSpells(BlueprintAbility[]? spells)
        {
            if (spells == null)
                yield break;
            foreach (var group in spells.Where(s => s != null && !s.HiddenInInspector).GroupBy(s => s))
                yield return group.Count() > 1 ? $"{group.Key.Name} X{group.Count()}" : group.Key.Name;
        }

        private static string? Skills(UnitDescription.SkillsData? skills)
        {
            if (skills == null)
                return null;
            var list = new List<string>();
            void add(int value, StatType stat)
            {
                if (value > 0)
                    list.Add($"{UIUtility.GetStatText(stat)} {Bold(value.ToString())}");
            }
            add(skills.Acrobatics, StatType.SkillMobility);
            add(skills.Physique, StatType.SkillAthletics);
            add(skills.Diplomacy, StatType.SkillPersuasion);
            add(skills.KnowledgeArcana, StatType.SkillKnowledgeArcana);
            add(skills.KnowledgeWorld, StatType.SkillKnowledgeWorld);
            add(skills.LoreNature, StatType.SkillLoreNature);
            add(skills.LoreReligion, StatType.SkillLoreReligion);
            add(skills.Perception, StatType.SkillPerception);
            add(skills.Stealth, StatType.SkillStealth);
            add(skills.Thievery, StatType.SkillThievery);
            add(skills.UseMagicDevice, StatType.SkillUseMagicDevice);
            return Join(list);
        }

        #endregion

        /// <summary>
        /// Puts icons inline in TextMeshPro text. TMP only draws sprites from a sprite asset, so one is built at runtime per icon texture (atlas) and registered with
        /// <see cref="MaterialReferenceManager"/> under the hash TMP computes for the tag's name. With no point size set, TMP scales the sprite to the font's ascent, i.e. text height.
        /// </summary>
        private static class InlineIcons
        {
            private static readonly Dictionary<Texture, TMP_SpriteAsset> assets = new();
            private static readonly Dictionary<Sprite, string> tags = new();

            public static string Tag(Sprite? icon)
            {
                if (icon == null)
                    return "";
                if (tags.TryGetValue(icon, out var tag))
                    return tag;
                try
                {
                    tag = Create(icon);
                }
                catch (System.Exception e)
                {
                    Main.PrintException(e);
                    tag = "";
                }
                tags[icon] = tag;
                return tag;
            }

            private static string Create(Sprite icon)
            {
                var texture = icon.texture;
                if (texture == null)
                    return "";
                if (!assets.TryGetValue(texture, out var asset))
                {
                    var baseMaterial = TMP_Settings.defaultSpriteAsset != null ? TMP_Settings.defaultSpriteAsset.material : null;
                    var material = baseMaterial != null ? new Material(baseMaterial) : new Material(Shader.Find("TextMeshPro/Sprite"));
                    material.SetTexture(ShaderUtilities.ID_MainTex, texture);
                    material.hideFlags = HideFlags.HideAndDontSave;

                    string name = "dcicon" + assets.Count;
                    asset = ScriptableObject.CreateInstance<TMP_SpriteAsset>();
                    asset.name = name;
                    asset.hideFlags = HideFlags.HideAndDontSave;
                    asset.spriteSheet = texture;
                    asset.material = material;
                    asset.hashCode = TagHash(name);
                    AccessTools.Field(typeof(TMP_SpriteAsset), "m_Version").SetValue(asset, "1.1.0");
                    MaterialReferenceManager.AddSpriteAsset(asset.hashCode, asset);
                    assets[texture] = asset;
                }

                var rect = icon.textureRect;
                uint index = (uint)asset.spriteGlyphTable.Count;
                var metrics = new GlyphMetrics(rect.width, rect.height, 0f, rect.height * 0.85f, rect.width * 1.15f);
                var glyph = new TMP_SpriteGlyph(index, metrics, new GlyphRect(rect), 1f, 0, icon);
                asset.spriteGlyphTable.Add(glyph);
                asset.spriteCharacterTable.Add(new TMP_SpriteCharacter(0xFFFE, asset, glyph) { name = icon.name });
                asset.UpdateLookupTables();
                return $"<sprite=\"{asset.name}\" index={index}>";
            }

            /// <summary>Same hash TMP_Text computes for a tag's attribute value.</summary>
            private static int TagHash(string value)
            {
                int hash = 0;
                foreach (char c in value)
                    hash = ((hash << 5) + hash) ^ c;
                return hash;
            }
        }

        #region Formatting

        private static string Saber => ColorUtility.ToHtmlStringRGB(BlueprintRoot.Instance.UIRoot.PaperSaberColor);

        /// <summary>Same format as vanilla TooltipTemplateUnitInspect.GetStatText: saber-colored smallcaps label, bold value, newline.</summary>
        private static string Stat(string label, string value)
        {
            return $"<smallcaps><color=#{Saber}>{label}</color></smallcaps> <b>{value}</b>\n";
        }

        private static string Score(int value, bool disabled) => disabled ? "—" : value.ToString();

        private static string Bold(string text) => $"<b>{text}</b>";

        /// <summary>Saber-colored smallcaps label, as vanilla uses for stat names.</summary>
        private static string Label(string text) => $"<smallcaps><color=#{Saber}>{text}</color></smallcaps>";

        /// <summary>Section title, one size smaller than vanilla's H3, with a small gap above.</summary>
        private static void Section(List<ITooltipBrick> list, string title)
        {
            list.Add(new TooltipBrickSeparator(TooltipBrickElementType.Small));
            list.Add(new TooltipBrickTitle(title, TooltipTitleType.H4, saberFormat: true));
        }

        /// <summary>Slightly smaller text for the dense blocks, so more fits in the popup.</summary>
        private static string Small(string text) => $"<size={FontSize}>{text}</size>";

        private static TooltipBrickTripleText Triple(string left, string middle, string right)
        {
            return new TooltipBrickTripleText(Small(left), Small(middle), Small(right));
        }

        private static string Dim(string text)
        {
            return $"<size=80%><color=#{ColorUtility.ToHtmlStringRGB(BlueprintRoot.Instance.UIRoot.TooltipColors.Default)}>{text}</color></size>";
        }

        /// <summary>
        /// Comma-separated, or semicolon-separated when an entry has a comma of its own
        /// (e.g. "Cure Light Wounds, Mass"), so entries stay distinguishable.
        /// </summary>
        private static string Join(IEnumerable<string> items)
        {
            var list = items.Where(s => !string.IsNullOrWhiteSpace(s)).ToList();
            return string.Join(Separator(list), list);
        }

        private static string Separator(IEnumerable<string> items)
        {
            return items.Any(s => StripTags(s).Contains(',')) ? "; " : ", ";
        }

        private static readonly System.Text.RegularExpressions.Regex Tags = new("<[^>]*>");
        private static string StripTags(string text) => Tags.Replace(text, "");

        private static void AddLine(List<string> lines, string label, string? value)
        {
            if (!string.IsNullOrWhiteSpace(value))
                lines.Add($"{Label(label)}: {value}");
        }

        private static void AddTextBlock(List<ITooltipBrick> list, List<string> lines)
        {
            if (lines.Count == 0)
                return;
            list.Add(new TooltipBrickSeparator(TooltipBrickElementType.Small));
            list.Add(new TooltipBrickText(Small(string.Join("\n", lines))));
        }

        private static IEnumerable<string> Texts(IEnumerable<ITooltipBrick> bricks)
        {
            return bricks.OfType<TooltipBrickText>().Select(b => b.m_Text).Where(s => !string.IsNullOrEmpty(s));
        }

        #endregion
    }
}
