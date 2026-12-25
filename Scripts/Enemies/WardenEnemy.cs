using Godot;
using System.Collections.Generic;

namespace SuperheroSurvivors.Enemies;

/// Стукач: мирный командир орды. Аура 10 м даёт +10% скорости и +3 брони.
/// Обновление идёт 5 раз/с вместо полного прохода по орде каждый физический тик.
public partial class WardenEnemy : Enemy
{
    [Export] public float AuraRadiusMeters { get; set; } = 10f;
    [Export] public float AuraSpeedFraction { get; set; } = 0.1f;
    [Export] public int AuraArmorBonus { get; set; } = 3;

    private const float RefreshSec = 0.2f;
    private float _refreshLeft;
    private readonly HashSet<Enemy> _affected = new();
    private readonly List<Enemy> _leftAura = new();

    public override void _PhysicsProcess(double delta)
    {
        base._PhysicsProcess(delta);
        if (IsDead) return;
        _refreshLeft -= (float)delta;
        if (_refreshLeft > 0f) return;
        _refreshLeft = RefreshSec;
        RefreshAura();
    }

    private void RefreshAura()
    {
        ulong ownerId = GetInstanceId();
        float radiusSq = AuraRadiusMeters * AuraRadiusMeters;
        foreach (var enemy in _gameManager.Enemies)
        {
            if (!GodotObject.IsInstanceValid(enemy) || enemy.IsDead || enemy == this) continue;
            Vector3 to = enemy.GlobalPosition - GlobalPosition;
            to.Y = 0f;
            if (to.LengthSquared() > radiusSq) continue;
            enemy.SetWardenAura(ownerId, AuraSpeedFraction, AuraArmorBonus);
            _affected.Add(enemy);
        }

        foreach (var enemy in _affected)
        {
            if (GodotObject.IsInstanceValid(enemy) && !enemy.IsDead)
            {
                Vector3 to = enemy.GlobalPosition - GlobalPosition;
                to.Y = 0f;
                if (to.LengthSquared() <= radiusSq) continue;
            }
            _leftAura.Add(enemy);
        }
        foreach (var enemy in _leftAura)
        {
            if (GodotObject.IsInstanceValid(enemy)) enemy.RemoveWardenAura(ownerId);
            _affected.Remove(enemy);
        }
        _leftAura.Clear();
    }

    private void ClearAura()
    {
        ulong ownerId = GetInstanceId();
        foreach (var enemy in _affected)
            if (GodotObject.IsInstanceValid(enemy)) enemy.RemoveWardenAura(ownerId);
        _affected.Clear();
        _leftAura.Clear();
    }

    protected override void CancelPendingActions()
    {
        base.CancelPendingActions();
        ClearAura();
    }

    public override void _ExitTree() => ClearAura();
}
