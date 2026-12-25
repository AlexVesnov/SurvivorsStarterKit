using Godot;
using System.Collections.Generic;
using SuperheroSurvivors.Core;

namespace SuperheroSurvivors.Combat;

/// Одно нажатие наносит удар соседней пары и регистрирует только одно звено.
/// Урон = (итоговый урон First + итоговый урон Second) / 2. Каждое оружие
/// наносит половину со своим типом, критом и статусами; CastId общий.
public partial class ComboStrike : Ability
{
    public AutoWeapon First { get; set; }
    public AutoWeapon Second { get; set; }
    public int PairIndex { get; set; }

    protected override bool OnCast() => StrikeNow();

    private bool StrikeNow()
    {
        var gm = GameManager.Instance;
        if (gm == null || gm.ComboTuning == null || First == null || Second == null
            || !GodotObject.IsInstanceValid(First) || !GodotObject.IsInstanceValid(Second)
            || !First.IsAwakened || !Second.IsAwakened) return false;

        float range = Mathf.Min(First.AbilityRange, Second.AbilityRange);
        var target = gm.NearestEnemyForCombo(Owner.GlobalPosition);
        if (target == null
            || target.GlobalPosition.DistanceSquaredTo(Owner.GlobalPosition) > range * range)
            return false;

        HitPair(target);
        var tint = First.Config.Tint.Lerp(Second.Config.Tint, 0.5f);
        Vector3 from = Owner.GlobalPosition + Vector3.Up * 0.7f;
        Vector3 to = target.GlobalPosition + Vector3.Up * 0.7f;
        FxRibbon.Stroke(GetParent(), new List<Vector3> { from, to }, 0.14f, tint, 0.18f);
        FxRibbon.Ring(GetParent(), target.GlobalPosition, Config.Radius, 0.12f, tint, 0.22f);

        float splashSq = Config.Radius * Config.Radius;
        if (splashSq > 0f)
        {
            // Снимок: события смерти могут изменять список менеджера.
            var enemies = new List<Enemy>(gm.Enemies);
            foreach (var enemy in enemies)
            {
                if (!GodotObject.IsInstanceValid(enemy) || enemy == target || enemy.IsDead) continue;
                if (enemy.GlobalPosition.DistanceSquaredTo(target.GlobalPosition) <= splashSq)
                    HitPair(enemy);
            }
        }

        if (gm.Row.TryRegisterHit(PairIndex, Second.Config.Branch, Second.InstanceId,
                FirstSymbol(Second.Config.Symbol), gm.GameTime, out var resolution)
            && resolution != null)
            ComboFinisher.Execute(resolution);
        return true;
    }

    private void HitPair(Enemy enemy)
    {
        var a = First.PrepareDamage(enemy, First.Current.Damage, asAbility: true, CurrentCastId);
        var b = Second.PrepareDamage(enemy, Second.Current.Damage, asAbility: true, CurrentCastId);
        if (a == null || b == null) return;

        float halfAverage = (a.Amount + b.Amount) * 0.25f;
        First.ApplyPreparedDamage(enemy, a.WithAmount(halfAverage), suppressKnockback: true);
        // Единственный отброс пары — от второго оружия, если цель ещё жива.
        Second.ApplyPreparedDamage(enemy, b.WithAmount(halfAverage), suppressKnockback: false);
    }

    private static char FirstSymbol(string symbol)
        => string.IsNullOrEmpty(symbol) ? '?' : symbol[0];
}
