using Godot;
using SuperheroSurvivors.Core;

namespace SuperheroSurvivors.Enemies;

/// Боевой тяжёлый дрон: обычный одновременный залп RangedEnemy, а после
/// перехода ниже 60% HP — чередование огнемёта и электрошока. В XLSX частота
/// тиков огнемёта не задана: 0,25 с — отдельный настраиваемый runtime-параметр.
/// За полный двухсекундный огнемёт суммарно наносится один базовый урон дрона.
public partial class DroneEnemy : RangedEnemy
{
    [Export] public float SpecialsHpFraction { get; set; } = 0.6f;
    [Export] public float FlameRadiusMeters { get; set; } = 6f;
    [Export] public float FlameAngleDegrees { get; set; } = 120f;
    [Export] public float FlameDurationSec { get; set; } = 2f;
    [Export] public float FlameCooldownSec { get; set; } = 6f;
    [Export] public float FlameTickIntervalSec { get; set; } = 0.25f;
    [Export] public float ShockRadiusMeters { get; set; } = 3f;
    [Export] public float ShockIntervalSec { get; set; } = 2f;
    [Export] public float ShockWindupSec { get; set; } = 0.25f;

    private bool _specialsUnlocked;
    private double _nextFlameAt = double.MaxValue;
    private double _nextShockAt = double.MaxValue;
    private double _flameUntil;
    private double _nextFlameTickAt;
    private Vector3 _flameDirection;
    private Vector3 _flameOrigin;
    private EnemyTelegraph _flameTelegraph;

    private bool _shockPending;
    private double _shockHitAt;
    private EnemyTelegraph _shockTelegraph;

    public override void _Ready()
    {
        base._Ready();
        _nextFlameAt = _gameManager.GameTime + FlameCooldownSec;
        _nextShockAt = _gameManager.GameTime + ShockIntervalSec;
    }

    public override void _PhysicsProcess(double delta)
    {
        base._PhysicsProcess(delta);
        if (IsDead || _gameManager.Player == null) return;
        double now = _gameManager.GameTime;
        if (!_specialsUnlocked)
        {
            if (MaxLifepoints <= 0f || Lifepoints > MaxLifepoints * SpecialsHpFraction) return;
            _specialsUnlocked = true;
        }

        TickFlame(now);
        TickShock(now);
    }

    private void TickFlame(double now)
    {
        bool active = now < _flameUntil;
        if (!active && now >= _nextFlameAt)
        {
            CancelShock();
            Vector3 toPlayer = _gameManager.Player.GlobalPosition - GlobalPosition;
            toPlayer.Y = 0f;
            _flameDirection = toPlayer.LengthSquared() > 0.0001f
                ? toPlayer.Normalized()
                : -GlobalTransform.Basis.Z;
            _flameUntil = now + Mathf.Max(0.1f, FlameDurationSec);
            _nextFlameAt = now + Mathf.Max(FlameDurationSec, FlameCooldownSec);
            _nextFlameTickAt = now;
            _flameOrigin = GlobalPosition;
            _flameTelegraph = EnemyTelegraph.Sector(GetTree().CurrentScene ?? (Node)GetTree().Root,
                _flameOrigin, _flameDirection,
                FlameRadiusMeters, FlameAngleDegrees, FlameDurationSec,
                new Color(1f, 0.32f, 0.06f, 0.24f));
            active = true;
        }

        if (!active)
        {
            if (_flameTelegraph != null) ClearFlame();
            if (_flameUntil > 0.0)
            {
                _flameUntil = 0.0;
                _nextShockAt = now + ShockIntervalSec;
            }
            return;
        }

        if (now < _nextFlameTickAt) return;
        float tickInterval = Mathf.Max(0.05f, FlameTickIntervalSec);
        _nextFlameTickAt = now + tickInterval; // лаг не вызывает серию тиков подряд
        Vector3 to = _gameManager.Player.GlobalPosition - _flameOrigin;
        to.Y = 0f;
        float distance = to.Length();
        float dot = distance > 0.01f ? to.Normalized().Dot(_flameDirection) : 1f;
        if (!EnemyAbilityMath.InsideSector(distance, dot, FlameRadiusMeters, FlameAngleDegrees)) return;
        float tickFraction = tickInterval / Mathf.Max(0.1f, FlameDurationSec);
        float damage = ResolveOutgoingDamage(Damages) * tickFraction;
        _gameManager.Player.TakeDamages(DamageInfo.Auto("enemy_drone_flame", damage, DamageType.Fire), this);
    }

    private void TickShock(double now)
    {
        if (now < _flameUntil) return; // электрошок строго между огнемётами
        if (_shockPending)
        {
            if (now < _shockHitAt) return;
            ClearShockTelegraph();
            _shockPending = false;
            _nextShockAt = now + ShockIntervalSec;
            float radiusSq = ShockRadiusMeters * ShockRadiusMeters;
            Vector3 to = _gameManager.Player.GlobalPosition - GlobalPosition;
            to.Y = 0f;
            if (to.LengthSquared() > radiusSq) return;
            float damage = ResolveOutgoingDamage(Damages);
            _gameManager.Player.TakeDamages(DamageInfo.Auto("enemy_drone_shock", damage, DamageType.Tech), this);
            return;
        }

        if (now < _nextShockAt) return;
        _shockPending = true;
        float windup = Mathf.Max(0.05f, ShockWindupSec);
        _shockHitAt = now + windup;
        _shockTelegraph = EnemyTelegraph.Disk(this, GlobalPosition, ShockRadiusMeters,
            windup, new Color(0.25f, 0.75f, 1f, 0.3f));
    }

    private void ClearFlame()
    {
        if (GodotObject.IsInstanceValid(_flameTelegraph)) _flameTelegraph.QueueFree();
        _flameTelegraph = null;
    }

    private void ClearShockTelegraph()
    {
        if (GodotObject.IsInstanceValid(_shockTelegraph)) _shockTelegraph.QueueFree();
        _shockTelegraph = null;
    }

    private void CancelShock()
    {
        _shockPending = false;
        ClearShockTelegraph();
    }

    protected override void CancelPendingActions()
    {
        base.CancelPendingActions();
        _nextFlameAt = double.MaxValue;
        _nextShockAt = double.MaxValue;
        _flameUntil = 0.0;
        ClearFlame();
        CancelShock();
    }
}
