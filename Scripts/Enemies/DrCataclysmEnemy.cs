using Godot;
using System.Collections.Generic;
using SuperheroSurvivors.Core;

namespace SuperheroSurvivors.Enemies;

/// Доктор Катаклизм: независимые однократные HP-переходы. На первой фазе
/// пятисекундный заряд завершается разрядом вперёд/назад, на второй — в
/// четырёх направлениях. Финальная фаза заменяет циклы вращающимся лучом.
/// Геометрия и урон луча совпадают; тики наносят долю DPS, не полный удар.
public partial class DrCataclysmEnemy : RangedEnemy
{
    [Export] public float FirstPhaseHpFraction { get; set; } = 0.75f;
    [Export] public float SecondPhaseHpFraction { get; set; } = 0.5f;
    [Export] public float FinalPhaseHpFraction { get; set; } = 0.25f;
    [Export] public float ChargeSec { get; set; } = 5f;
    [Export] public float ChargeIntervalSec { get; set; } = 8f;
    [Export] public float BeamLengthMeters { get; set; } = 18f;
    [Export] public float BeamWidthMeters { get; set; } = 0.8f;
    [Export] public float RotationPeriodSec { get; set; } = 4f;
    [Export] public float RotatingBeamDpsMultiplier { get; set; } = 0.5f;
    [Export] public float BeamTickSec { get; set; } = 0.1f;

    private bool _firstPhase;
    private bool _secondPhase;
    private bool _finalPhase;
    private bool _chargePending;
    private double _chargeHitAt;
    private double _nextChargeAt = double.MaxValue;
    private Vector3 _chargeDirection;
    private readonly List<EnemyTelegraph> _chargeTelegraphs = new();

    private float _rotationRadians;
    private float _beamTickLeft;
    private EnemyTelegraph _rotatingTelegraph;
    private static readonly Color BeamColor = new(0.35f, 0.8f, 1f, 0.32f);

    public override void _PhysicsProcess(double delta)
    {
        base._PhysicsProcess(delta);
        if (IsDead || _gameManager?.Player == null) return;
        double now = _gameManager.GameTime;

        if (!_firstPhase && HealthFraction < FirstPhaseHpFraction)
        {
            _firstPhase = true;
            _nextChargeAt = now;
        }
        if (!_secondPhase && HealthFraction < SecondPhaseHpFraction)
        {
            _secondPhase = true;
            if (_chargePending) RebuildChargeTelegraphs();
        }
        if (!_finalPhase && HealthFraction < FinalPhaseHpFraction)
        {
            _finalPhase = true;
            CancelCharge();
            _rotationRadians = 0f;
            _beamTickLeft = 0f;
        }

        if (_finalPhase)
        {
            TickRotatingBeam(delta);
            return;
        }
        if (!_firstPhase) return;
        if (!_chargePending && now >= _nextChargeAt) BeginCharge(now);
        if (_chargePending && now >= _chargeHitAt) FireCharge(now);
    }

    protected override bool TryOverrideMovementAndAttack(out Vector3 planarVelocity)
    {
        planarVelocity = Vector3.Zero;
        return _chargePending; // заряд останавливает движение и обычную стрельбу
    }

    private void BeginCharge(double now)
    {
        Vector3 to = _gameManager.Player.GlobalPosition - GlobalPosition;
        to.Y = 0f;
        _chargeDirection = to.LengthSquared() > 0.0001f ? to.Normalized() : -GlobalTransform.Basis.Z;
        _chargePending = true;
        _chargeHitAt = now + Mathf.Max(0.1f, ChargeSec);
        RebuildChargeTelegraphs();
    }

    private IEnumerable<Vector3> ChargeDirections()
    {
        yield return _chargeDirection;
        yield return -_chargeDirection;
        if (!_secondPhase) yield break;
        Vector3 side = _chargeDirection.Rotated(Vector3.Up, Mathf.Pi * 0.5f);
        yield return side;
        yield return -side;
    }

    private void RebuildChargeTelegraphs()
    {
        ClearChargeTelegraphs();
        foreach (Vector3 direction in ChargeDirections())
            _chargeTelegraphs.Add(EnemyTelegraph.Line(GetTree().CurrentScene ?? (Node)GetTree().Root,
                GlobalPosition, GlobalPosition + direction * BeamLengthMeters,
                BeamWidthMeters, 0f, BeamColor));
    }

    private void FireCharge(double now)
    {
        var directions = new List<Vector3>(ChargeDirections());
        bool hit = false;
        Vector3 toPlayer = _gameManager.Player.GlobalPosition - GlobalPosition;
        toPlayer.Y = 0f;
        foreach (Vector3 direction in directions)
        {
            float along = toPlayer.Dot(direction);
            float perpendicular = toPlayer.Dot(direction.Rotated(Vector3.Up, Mathf.Pi * 0.5f));
            if (!hit && EnemyAbilityMath.InsideBeam(along, perpendicular, BeamLengthMeters, BeamWidthMeters))
            {
                hit = true;
                _gameManager.Player.TakeDamages(DamageInfo.Auto("enemy_cataclysm_discharge",
                    ResolveOutgoingDamage(Damages), DamageType.Tech), this);
            }
            EnemyTelegraph.Line(GetTree().CurrentScene ?? (Node)GetTree().Root,
                GlobalPosition, GlobalPosition + direction * BeamLengthMeters,
                BeamWidthMeters, 0.35f, new Color(0.75f, 0.95f, 1f, 0.5f));
        }
        CancelCharge();
        _nextChargeAt = now + Mathf.Max(ChargeSec, ChargeIntervalSec);
    }

    private void TickRotatingBeam(double delta)
    {
        _rotationRadians += Mathf.Tau * (float)delta / Mathf.Max(0.1f, RotationPeriodSec);
        Vector3 direction = new(Mathf.Cos(_rotationRadians), 0f, Mathf.Sin(_rotationRadians));
        if (!GodotObject.IsInstanceValid(_rotatingTelegraph))
            _rotatingTelegraph = EnemyTelegraph.Line(GetTree().CurrentScene ?? (Node)GetTree().Root,
                GlobalPosition, GlobalPosition + direction * BeamLengthMeters,
                BeamWidthMeters, 0f, BeamColor);
        else
            _rotatingTelegraph.SetLine(GlobalPosition, GlobalPosition + direction * BeamLengthMeters,
                BeamWidthMeters, BeamColor);

        _beamTickLeft -= (float)delta;
        if (_beamTickLeft > 0f) return;
        float tick = Mathf.Max(0.05f, BeamTickSec);
        _beamTickLeft = tick;
        Vector3 toPlayer = _gameManager.Player.GlobalPosition - GlobalPosition;
        toPlayer.Y = 0f;
        float along = toPlayer.Dot(direction);
        float perpendicular = toPlayer.Dot(direction.Rotated(Vector3.Up, Mathf.Pi * 0.5f));
        if (!EnemyAbilityMath.InsideBeam(along, perpendicular, BeamLengthMeters, BeamWidthMeters)) return;
        float damage = ResolveOutgoingDamage(Damages) * RotatingBeamDpsMultiplier * tick;
        _gameManager.Player.TakeDamages(DamageInfo.Auto("enemy_cataclysm_rotation",
            damage, DamageType.Tech).AsPeriodic(), this);
    }

    private void ClearChargeTelegraphs()
    {
        foreach (var telegraph in _chargeTelegraphs)
            if (GodotObject.IsInstanceValid(telegraph)) telegraph.QueueFree();
        _chargeTelegraphs.Clear();
    }

    private void CancelCharge()
    {
        _chargePending = false;
        _nextChargeAt = double.MaxValue;
        ClearChargeTelegraphs();
    }

    private void ClearRotatingBeam()
    {
        if (GodotObject.IsInstanceValid(_rotatingTelegraph)) _rotatingTelegraph.QueueFree();
        _rotatingTelegraph = null;
    }

    protected override void CancelPendingActions()
    {
        base.CancelPendingActions();
        CancelCharge();
        ClearRotatingBeam();
    }

    public override void _ExitTree()
    {
        ClearChargeTelegraphs();
        ClearRotatingBeam();
    }
}
