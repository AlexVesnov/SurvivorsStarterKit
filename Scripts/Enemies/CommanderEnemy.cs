using Godot;
using System.Collections.Generic;

namespace SuperheroSurvivors.Enemies;

/// Общий командир для Лорда и Короля преступного мира. Первая HP-фаза
/// однократно включает призыв заданного состава и несуммируемую ауру.
/// Вторая фаза (0 = отключена) сохраняет первую и добавляет свои параметры.
public partial class CommanderEnemy : RangedEnemy
{
    [ExportGroup("Первая фаза")]
    [Export] public float FirstPhaseHpFraction { get; set; } = 0.66f;
    [Export] public float FirstSummonDelaySec { get; set; } = 0f;
    [Export] public float SummonIntervalSec { get; set; } = 10f;
    [Export] public int SummonedRiflemen { get; set; } = 1;
    [Export] public int SummonedZappers { get; set; } = 1;
    [Export] public int SummonedWardens { get; set; } = 1;
    [Export] public int SummonedRams { get; set; } = 0;
    [Export] public float AuraRadiusMeters { get; set; } = 5f;
    [Export] public float AuraDamageBonus { get; set; } = 2f;
    [Export] public int AuraArmorBonus { get; set; } = 0;

    [ExportGroup("Вторая фаза")]
    [Export] public float SecondPhaseHpFraction { get; set; } = 0f;
    [Export] public float SecondPhaseAttackIntervalSec { get; set; } = 4f;
    [Export] public float SecondPhaseDamageMultiplier { get; set; } = 1.2f;

    private const float AuraRefreshSec = 0.2f;
    private bool _firstPhase;
    private bool _secondPhase;
    private double _nextSummonAt = double.MaxValue;
    private float _auraRefreshLeft;
    private EnemyClass[] _composition = System.Array.Empty<EnemyClass>();
    private readonly HashSet<Enemy> _affected = new();
    private readonly List<Enemy> _leftAura = new();

    public override void _Ready()
    {
        base._Ready();
        int count = Mathf.Max(0, SummonedRiflemen) + Mathf.Max(0, SummonedZappers)
            + Mathf.Max(0, SummonedWardens) + Mathf.Max(0, SummonedRams);
        _composition = new EnemyClass[count];
        int index = 0;
        AddComposition(EnemyClass.Rifleman, SummonedRiflemen, ref index);
        AddComposition(EnemyClass.Zapper, SummonedZappers, ref index);
        AddComposition(EnemyClass.Warden, SummonedWardens, ref index);
        AddComposition(EnemyClass.Ram, SummonedRams, ref index);
    }

    private void AddComposition(EnemyClass enemyClass, int count, ref int index)
    {
        for (int i = 0; i < Mathf.Max(0, count); i++) _composition[index++] = enemyClass;
    }

    public override void _PhysicsProcess(double delta)
    {
        base._PhysicsProcess(delta);
        if (IsDead || _gameManager?.Player == null) return;

        double now = _gameManager.GameTime;
        if (!_firstPhase && HealthFraction < FirstPhaseHpFraction)
        {
            _firstPhase = true;
            _nextSummonAt = now + Mathf.Max(0f, FirstSummonDelaySec);
        }
        if (!_secondPhase && SecondPhaseHpFraction > 0f && HealthFraction < SecondPhaseHpFraction)
        {
            _secondPhase = true;
            SpecialAttackIntervalSec = SecondPhaseAttackIntervalSec;
            SpecialOutgoingDamageMultiplier = SecondPhaseDamageMultiplier;
        }
        if (!_firstPhase) return;

        if (_composition.Length > 0 && now >= _nextSummonAt)
        {
            _gameManager.EnemyManagerRef.Summon(this, GlobalPosition, _composition,
                now, _gameManager.DebugPlayerLevel, _gameManager.EnrageStage);
            _nextSummonAt = now + Mathf.Max(0.1f, SummonIntervalSec);
        }

        _auraRefreshLeft -= (float)delta;
        if (_auraRefreshLeft <= 0f)
        {
            _auraRefreshLeft = AuraRefreshSec;
            RefreshAura();
        }
    }

    private void RefreshAura()
    {
        ulong ownerId = GetInstanceId();
        float radiusSq = AuraRadiusMeters * AuraRadiusMeters;
        foreach (var enemy in _gameManager.Enemies)
        {
            if (!GodotObject.IsInstanceValid(enemy) || enemy.IsDead || enemy == this) continue;
            if (PlanarDistanceSquared(enemy) > radiusSq) continue;
            enemy.SetDamageAura(ownerId, AuraDamageBonus);
            if (AuraArmorBonus > 0) enemy.SetWardenAura(ownerId, 0f, AuraArmorBonus);
            _affected.Add(enemy);
        }

        foreach (var enemy in _affected)
        {
            if (GodotObject.IsInstanceValid(enemy) && !enemy.IsDead
                && PlanarDistanceSquared(enemy) <= radiusSq) continue;
            _leftAura.Add(enemy);
        }
        foreach (var enemy in _leftAura)
        {
            if (GodotObject.IsInstanceValid(enemy))
            {
                enemy.RemoveDamageAura(ownerId);
                enemy.RemoveWardenAura(ownerId);
            }
            _affected.Remove(enemy);
        }
        _leftAura.Clear();
    }

    private float PlanarDistanceSquared(Enemy enemy)
    {
        Vector3 to = enemy.GlobalPosition - GlobalPosition;
        to.Y = 0f;
        return to.LengthSquared();
    }

    private void ClearAura()
    {
        ulong ownerId = GetInstanceId();
        foreach (var enemy in _affected)
        {
            if (!GodotObject.IsInstanceValid(enemy)) continue;
            enemy.RemoveDamageAura(ownerId);
            enemy.RemoveWardenAura(ownerId);
        }
        _affected.Clear();
        _leftAura.Clear();
    }

    protected override void CancelPendingActions()
    {
        base.CancelPendingActions();
        _nextSummonAt = double.MaxValue;
        ClearAura();
    }

    public override void _ExitTree() => ClearAura();
}
