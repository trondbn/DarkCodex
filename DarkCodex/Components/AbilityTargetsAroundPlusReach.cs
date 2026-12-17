using Shared;
using Kingmaker.Designers;
using Kingmaker.EntitySystem.Entities;
using Kingmaker.UI.Selection;
using Kingmaker.UnitLogic.Abilities;
using Kingmaker.UnitLogic.Abilities.Components;
using Kingmaker.UnitLogic.Abilities.Components.Base;
using Kingmaker.UnitLogic.Mechanics;
using Kingmaker.Utility;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DarkCodex
{
    /// <summary>
    /// Like <see cref="AbilityTargetsAround"/>, but the radius grows by the caster's extra reach (<see cref="Kingmaker.EntitySystem.Stats.CharacterStats.ReachRange"/>, the Reach stat above 5 feet).
    /// For example, Kinetic Whip's +5 Reach turns Blade Whirlwind's 10 feet into 15 feet.
    /// </summary>
    /// <remarks>
    /// Derives from <see cref="AbilityTargetsAround"/> because some game code checks for that class.
    /// Re-implements <see cref="IAbilityAoERadiusProvider"/> so the target highlight uses the caster's radius.
    /// <see cref="IAbilityAoERadiusProvider.AoERadius"/> has no caster and stays the base radius; <see cref="Patch_AbilityTargetsAroundPlusReach"/> fixes the range circle.
    /// </remarks>
    public class AbilityTargetsAroundPlusReach : AbilityTargetsAround, IAbilityAoERadiusProvider
    {
        public AbilityTargetsAroundPlusReach(AbilityTargetsAround original)
        {
            this.m_Radius = original.m_Radius;
            this.m_TargetType = original.m_TargetType;
            this.m_IncludeDead = original.m_IncludeDead;
            this.m_Condition = original.m_Condition;
            this.m_SpreadSpeed = original.m_SpreadSpeed;
        }

        public Feet GetRadius(UnitEntityData caster)
        {
            if (caster == null)
                return this.m_Radius;
            return this.m_Radius + caster.Stats.ReachRange;
        }

        public override IEnumerable<TargetWrapper> Select(AbilityExecutionContext context, TargetWrapper anchor)
        {
            var caster = context.MaybeCaster;
            if (caster == null)
            {
                Main.PrintDebug("Caster is missing");
                return Enumerable.Empty<TargetWrapper>();
            }

            // same as vanilla AbilityTargetsAround.Select, except for the radius
            var source = GameHelper.GetTargetsAround(anchor.IsUnit ? anchor.Unit.EyePosition : anchor.Point, GetRadius(caster), checkLOS: true, this.m_IncludeDead);
            switch (this.Targets)
            {
                case TargetType.Enemy:
                    source = source.Where(caster.IsEnemy);
                    break;
                case TargetType.Ally:
                    source = source.Where(caster.IsAlly);
                    break;
                case TargetType.Any:
                    if (context.HasMetamagic(Metamagic.Selective) && !this.m_Condition.HasIsAllyCondition())
                        source = source.Where(caster.IsEnemy);
                    break;
                default:
                    throw new ArgumentOutOfRangeException();
            }
            if (!context.AbilityBlueprint.CanTargetFriends)
                source = source.Where(t => t.IsPlayerFaction || context.Caster.CanAttack(t));
            if (this.m_Condition.HasConditions)
            {
                source = source.Where(u =>
                {
                    using (context.GetDataScope(u))
                        return this.m_Condition.Check();
                }).ToList();
            }
            return source.Select(u => new TargetWrapper(u));
        }

        public new bool WouldTargetUnit(AbilityData ability, Vector3 targetPos, UnitEntityData unit)
        {
            return unit.IsUnitInRange(targetPos, GetRadius(ability?.Caster?.Unit).Meters);
        }

        /// <summary>The radius for this ability's caster, or null if the ability doesn't use this component.</summary>
        public static Feet? GetRadius(AbilityData ability)
        {
            if (ability?.GetDeliverBlueprint().GetAoERadiusProvider(false) is not AbilityTargetsAroundPlusReach around)
                return null;
            return around.GetRadius(ability.Caster?.Unit);
        }
    }

    /// <summary>
    /// Scales the range circle around the caster to <see cref="AbilityTargetsAroundPlusReach"/>'s radius; the game only knows the base radius.
    /// </summary>
    [HarmonyPatch]
    public static class Patch_AbilityTargetsAroundPlusReach
    {
        [HarmonyPatch(typeof(CharacterUIDecal), nameof(CharacterUIDecal.HandleAbilityTargetHover))]
        [HarmonyPostfix]
        public static void Postfix_Hover(AbilityData ability, bool hover, CharacterUIDecal __instance)
        {
            if (ability == null || ability.Caster != __instance.Unit || __instance.m_SpellSelectionRangeActive || ability.TargetAnchor != AbilityTargetAnchor.Owner)
                return;
            if (AbilityTargetsAroundPlusReach.GetRadius(ability) is not Feet radius)
                return;

            __instance.m_SpellSelectionRange.SetSpellRangeScale(radius.Meters * 2f, __instance.Unit.View.Transform.localScale.x, __instance.m_Transform.localScale.x, hover);
        }

        [HarmonyPatch(typeof(CharacterUIDecal), nameof(CharacterUIDecal.HandleCurrentAbilityShow))]
        [HarmonyPostfix]
        public static void Postfix_Show(AbilityData ability, CharacterUIDecal __instance)
        {
            if (!__instance.m_CurrentSpellRangeActive)
                return;
            if (AbilityTargetsAroundPlusReach.GetRadius(ability) is not Feet radius)
                return;

            __instance.m_CurrentSpellRange.SetSpellRangeScale(radius.Meters * 2f, __instance.Unit.View.Transform.localScale.x, __instance.m_Transform.localScale.x, true);
        }
    }
}
