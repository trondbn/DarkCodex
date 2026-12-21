using System;
using System.Collections.Generic;
using Kingmaker.Controllers;
using Kingmaker.EntitySystem.Entities;
using Owlcat.Runtime.Core.Utils;
using Kingmaker.UnitLogic.Abilities;
using Kingmaker.UnitLogic.Abilities.Components;
using Kingmaker.UnitLogic.Abilities.Components.Base;
using Kingmaker.UnitLogic.Commands;
using Kingmaker.Utility;
using Kingmaker.View;
using UnityEngine;

namespace DarkCodex
{
    /// <summary>
    /// Blade Rush: teleport next to the target and attack it once with the kinetic blade.
    /// </summary>
    /// <remarks>
    /// Replaces <see cref="AbilityCustomFlashStep"/>, which lands in front of the target's facing and then pushes the landing
    /// spot away from nearby units. That spot can end up out of reach, and the attack is interrupted without happening.
    /// It also attacked the enemy closest to the caster rather than the one clicked.<br/>
    /// This picks a free landing spot within reach of the target, trying the side facing the caster first, then attacks
    /// the clicked enemy. When a point on the ground is targeted, it attacks the closest enemy in reach of the landing spot.
    /// </remarks>
    public class AbilityCustomBladeRush : AbilityCustomDimensionDoor
    {
        private const int AngleSteps = 12; // every 30 degrees

        public AbilityCustomBladeRush(AbilityCustomDimensionDoor original)
        {
            this.name = "$AbilityCustomBladeRush";
            this.Radius = original.Radius;
            this.PortalFromPrefab = original.PortalFromPrefab;
            this.PortalToPrefab = original.PortalToPrefab;
            this.PortalBone = original.PortalBone;
            this.CasterDisappearFx = original.CasterDisappearFx;
            this.CasterAppearFx = original.CasterAppearFx;
            this.SideDisappearFx = original.SideDisappearFx;
            this.SideAppearFx = original.SideAppearFx;
            this.m_CasterDisappearProjectile = original.m_CasterDisappearProjectile;
            this.m_CasterAppearProjectile = original.m_CasterAppearProjectile;
            this.m_SideDisappearProjectile = original.m_SideDisappearProjectile;
            this.m_SideAppearProjectile = original.m_SideAppearProjectile;
            this.m_CameraShouldFollow = original.m_CameraShouldFollow;
            this.UseAnimations = original.UseAnimations;
            this.TakeOffAnimation = original.TakeOffAnimation;
            this.TakeoffTime = original.TakeoffTime;
            this.DissapearTime = original.DissapearTime;
            this.LandingAnimation = original.LandingAnimation;
            this.LandingTime = original.LandingTime;
            this.AppearTime = original.AppearTime;
        }

        public override IEnumerator<AbilityDeliveryTarget> Deliver(AbilityExecutionContext context, TargetWrapper target)
        {
            var caster = context.Caster;
            var victim = target.Unit != null && target.Unit.IsEnemy(caster) ? target.Unit : null;

            Vector3 destination;
            if (victim != null)
                destination = GetLandingSpot(caster, victim);
            else
            {
                var points = new[] { target.Point };
                FreePlaceSelector.RelaxPoints(points, new[] { caster.Corpulence }, 1);
                destination = points[0];
            }

            var settings = new DimensionDoorSettings
            {
                PortalFromPrefab = this.PortalFromPrefab.Load(),
                PortalToPrefab = this.PortalToPrefab.Load(),
                PortalBone = this.PortalBone,
                CasterDisappearFx = this.CasterDisappearFx.Load(),
                CasterAppearFx = this.CasterAppearFx.Load(),
                SideDisappearFx = this.SideDisappearFx.Load(),
                SideAppearFx = this.SideAppearFx.Load(),
                CasterDisappearProjectile = this.CasterDisappearProjectile,
                CasterAppearProjectile = this.CasterAppearProjectile,
                SideDisappearProjectile = this.SideDisappearProjectile,
                SideAppearProjectile = this.SideAppearProjectile,
                Targets = GetTargets(caster),
                LookAtTarget = false,
                CameraShouldFollow = this.CameraShouldFollow,
                RelaxPoints = false, // the landing spot is already free
                UseAnimation = this.UseAnimations,
            };
            TimeSpan? customMaxTime = null;
            if (this.UseAnimations)
            {
                settings.TakeOffAnimation = this.TakeOffAnimation;
                settings.TakeoffTime = this.TakeoffTime;
                settings.CasterDisappearDuration = this.DissapearTime;
                settings.LandingAnimation = this.LandingAnimation;
                settings.LandingTime = this.LandingTime;
                settings.CasterAppearDuration = this.AppearTime;
                customMaxTime = new TimeSpan(0, 0, 0, 0, (int)(1000f * (this.TakeoffTime + this.LandingTime)));
            }

            var teleport = Deliver(settings, caster, new TargetWrapper(destination), customMaxTime);
            while (teleport.MoveNext())
                yield return null;

            if (victim == null || !IsValidVictim(caster, victim) || !IsInReach(caster, victim))
                victim = SelectTargetInReach(caster);
            if (victim == null)
                yield break;

            caster.ForceLookAt(victim.Position);
            var attack = new AbilityDeliverAttackWithWeapon().Deliver(context, victim);
            while (attack.MoveNext())
                yield return null;
        }

        /// <summary>
        /// Free spot within reach of <paramref name="victim"/>. Tries the side facing the caster first, then goes around the victim.
        /// Falls back to the spot closest to the victim if none is in reach.
        /// </summary>
        private static Vector3 GetLandingSpot(UnitEntityData caster, UnitEntityData victim)
        {
            float contact = caster.Corpulence + victim.Corpulence;
            float reach = GetReach(caster, victim);

            Vector3 toCaster = caster.Position - victim.Position;
            toCaster.y = 0f;
            if (toCaster.sqrMagnitude < 0.0001f)
                toCaster = Quaternion.Euler(0f, victim.Orientation, 0f) * Vector3.forward;
            toCaster.Normalize();

            // land just outside the victim's body, so the victim itself doesn't push the spot away
            float distance = contact + Math.Min(0.1f, reach * 0.5f);

            Vector3 best = victim.Position + toCaster * distance;
            float bestDistance = float.MaxValue;
            var points = new Vector3[1];
            var radius = new[] { caster.Corpulence };

            for (int i = 0; i < AngleSteps; i++)
            {
                // 0, +30, -30, +60, -60, ... 180
                int step = (i + 1) / 2;
                float angle = (i % 2 == 0 ? -1 : 1) * step * 360f / AngleSteps;

                points[0] = victim.Position + Quaternion.Euler(0f, angle, 0f) * toCaster * distance;
                FreePlaceSelector.RelaxPoints(points, radius, 1);
                if (!ObstacleAnalyzer.IsPointInsideNavMesh(points[0]))
                    continue;

                float d = Mathf.Sqrt(GeometryUtils.SqrMechanicsDistance(points[0], victim.Position));
                if (d <= reach)
                    return points[0];
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = points[0];
                }
            }
            return best;
        }

        /// <summary>Center-to-center distance at which the caster's first weapon reaches the victim.</summary>
        private static float GetReach(UnitEntityData caster, UnitEntityData victim)
        {
            return UnitAttack.GetApproachRadius(caster.GetFirstWeapon(), caster, victim);
        }

        private static bool IsInReach(UnitEntityData caster, UnitEntityData victim)
        {
            return Mathf.Sqrt(GeometryUtils.SqrMechanicsDistance(caster.Position, victim.Position)) <= GetReach(caster, victim);
        }

        private static bool IsValidVictim(UnitEntityData caster, UnitEntityData unit)
        {
            return unit != null && unit.IsInGame && !unit.Descriptor.State.IsDead && unit.IsEnemy(caster);
        }

        private static UnitEntityData SelectTargetInReach(UnitEntityData caster)
        {
            UnitEntityData result = null;
            float best = float.MaxValue;
            foreach (var enemy in caster.Memory.Enemies)
            {
                var unit = enemy.Unit;
                if (!IsValidVictim(caster, unit) || !IsInReach(caster, unit))
                    continue;
                float d = caster.DistanceTo(unit);
                if (d < best)
                {
                    best = d;
                    result = unit;
                }
            }
            return result;
        }
    }
}
