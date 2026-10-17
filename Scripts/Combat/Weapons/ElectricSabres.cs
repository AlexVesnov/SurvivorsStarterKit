using Godot;
using System.Collections.Generic;
using SuperheroSurvivors.Combat;
using SuperheroSurvivors.Core;

/// Авто-оружие (M6, Электросабли): быстрый удар ближайшего врага +
/// разряд, перескакивающий на соседей (Bounces переходов в SeekRadius,
/// падение урона по глубине цепи — общая механика с цепной молнией).
/// Визуал — лента FxRibbon по точкам цепи, цвет Tint конфига.
public partial class ElectricSabres : AutoWeapon
{
    private const float BoltSec = 0.12f;

    protected override void OnAttackReady()
    {
        var first = FindTarget();
        if (first == null) return;

        var level = Current;
        int jumps = 1 + TotalBounces;
        // Грейд-эффект (4в): +Param1 переход цепи; с оранжевого каждый
        // поражённый оглушается на Param2 с.
        if (HasGradeEffect(WeaponGradeEffect.ChainStun))
            jumps += (int)Config.GradeEffectParam1;
        bool stunOnHit = HasGradeEffect(WeaponGradeEffect.ChainStun) && GradeEffectEnhanced;
        float seekRadius = Mathf.Max(level.SeekRadius * AreaScale(), 0.01f);

        var exclude = new HashSet<Enemy> { first };
        var points = new List<Vector3> { GlobalPosition + new Vector3(0, 0.5f, 0) };
        var current = first;

        for (int i = 0; i < jumps; i++)
        {
            points.Add(current.GlobalPosition + Vector3.Up * 0.5f);
            float damage = level.Damage * TargetingMath.ChainMultiplier(
                level.DamageFalloff, level.FalloffFloor, i);
            DealDamage(current, damage);
            if (stunOnHit)
                current.ApplyStatus(new StatusApplication(
                    StatusType.Stunned, Config.GradeEffectParam2, 1));

            var next = Targeting.NextTarget(current.GlobalPosition, exclude, seekRadius);
            if (next == null) break;
            exclude.Add(next);
            current = next;
        }

        FxRibbon.Stroke(this, points, 0.14f, Config.Tint, BoltSec);
    }
}
