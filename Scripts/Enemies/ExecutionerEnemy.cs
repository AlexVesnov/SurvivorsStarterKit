using Godot;
using SuperheroSurvivors.Core;

namespace SuperheroSurvivors.Enemies;

/// Палач: обычный контактный удар плюс последовательность из трёх дуг.
/// Каждая дуга наводится и телеграфируется отдельно; проверка сектора идёт
/// в момент именно её удара, поэтому выход из предыдущей дуги не отменяет следующие.
public partial class ExecutionerEnemy : Enemy
{
    [Export] public int ArcCount { get; set; } = 3;
    [Export] public float ArcRadiusMeters { get; set; } = 4f;
    [Export] public float ArcAngleDegrees { get; set; } = 90f;
    [Export] public float ArcIntervalSec { get; set; } = 0.75f;
    [Export] public float ArcWindupSec { get; set; } = 0.2f;

    private int _arcsRemaining;
    private double _nextArcStartAt;
    private double _arcHitAt;
    private bool _arcPending;
    private Vector3 _arcDirection;
    private Vector3 _arcOrigin;
    private EnemyTelegraph _arcTelegraph;

    protected override void PerformAttack()
    {
        base.PerformAttack();
        // Новый кулдаун не обрезает уже идущую трёхударную последовательность.
        if (_arcPending || _arcsRemaining > 0) return;
        _arcsRemaining = Mathf.Max(0, ArcCount);
        _nextArcStartAt = _gameManager.GameTime;
    }

    public override void _PhysicsProcess(double delta)
    {
        base._PhysicsProcess(delta);
        if (IsDead || _gameManager.Player == null) return;
        double now = _gameManager.GameTime;

        if (!_arcPending && _arcsRemaining > 0 && now >= _nextArcStartAt)
        {
            Vector3 toPlayer = _gameManager.Player.GlobalPosition - GlobalPosition;
            toPlayer.Y = 0f;
            _arcDirection = toPlayer.LengthSquared() > 0.0001f
                ? toPlayer.Normalized()
                : -GlobalTransform.Basis.Z;
            float windup = Mathf.Max(0.05f, ArcWindupSec);
            _arcHitAt = now + windup;
            _arcPending = true;
            _arcOrigin = GlobalPosition;
            _arcTelegraph = EnemyTelegraph.Sector(GetTree().CurrentScene ?? (Node)GetTree().Root,
                _arcOrigin, _arcDirection,
                ArcRadiusMeters, ArcAngleDegrees, windup, new Color(1f, 0.22f, 0.1f, 0.3f));
        }

        if (!_arcPending || now < _arcHitAt) return;
        StrikeArc();
        _arcsRemaining--;
        _arcPending = false;
        _nextArcStartAt = now + Mathf.Max(0.05f, ArcIntervalSec - ArcWindupSec);
    }

    private void StrikeArc()
    {
        ClearArcTelegraph();
        var player = _gameManager.Player;
        if (player == null || !GodotObject.IsInstanceValid(player)) return;
        Vector3 toPlayer = player.GlobalPosition - _arcOrigin;
        toPlayer.Y = 0f;
        float distance = toPlayer.Length();
        float dot = distance > 0.01f ? toPlayer.Normalized().Dot(_arcDirection) : 1f;
        if (!EnemyAbilityMath.InsideSector(distance, dot, ArcRadiusMeters, ArcAngleDegrees)) return;
        float damage = ResolveOutgoingDamage(Damages);
        player.TakeDamages(DamageInfo.Auto("enemy_executioner_arc", damage, DamageType.Kinetic), this);
    }

    private void ClearArcTelegraph()
    {
        if (GodotObject.IsInstanceValid(_arcTelegraph)) _arcTelegraph.QueueFree();
        _arcTelegraph = null;
    }

    protected override void CancelPendingActions()
    {
        base.CancelPendingActions();
        _arcsRemaining = 0;
        _arcPending = false;
        ClearArcTelegraph();
    }
}
