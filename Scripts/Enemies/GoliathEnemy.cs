using Godot;
using SuperheroSurvivors.Core;

namespace SuperheroSurvivors.Enemies;

/// Голиаф: базовая атака заменена телеграфируемым прыжком в точку героя.
/// Урон области = двойной базовый; ниже 66% HP выполняются два прыжка,
/// второй заново захватывает позицию героя после первого удара.
public partial class GoliathEnemy : Enemy
{
    [Export] public float JumpTriggerMeters { get; set; } = 14f;
    [Export] public float JumpRadiusMeters { get; set; } = 3f;
    [Export] public float JumpWindupSec { get; set; } = 1f;
    [Export] public float JumpFlightSec { get; set; } = 0.45f;
    [Export] public float JumpDamageMultiplier { get; set; } = 2f;
    [Export] public float DoubleJumpHpFraction { get; set; } = 0.66f;

    private enum JumpState { None, Windup, Flying }
    private JumpState _jumpState;
    private Vector3 _jumpFrom;
    private Vector3 _jumpTarget;
    private double _jumpPhaseStartedAt;
    private double _jumpPhaseEndsAt;
    private int _jumpsDone;
    private EnemyTelegraph _jumpTelegraph;

    protected override float AttackRangeMeters => JumpTriggerMeters;

    protected override void PerformAttack()
    {
        if (_jumpState != JumpState.None || _gameManager?.Player == null) return;
        _jumpsDone = 0;
        BeginJump(_gameManager.GameTime);
    }

    private void BeginJump(double now)
    {
        _jumpFrom = GlobalPosition;
        _jumpTarget = _gameManager.Player.GlobalPosition;
        _jumpTarget.Y = _jumpFrom.Y;
        _jumpState = JumpState.Windup;
        _jumpPhaseStartedAt = now;
        _jumpPhaseEndsAt = now + Mathf.Max(0.05f, JumpWindupSec);
        ClearJumpTelegraph();
        _jumpTelegraph = EnemyTelegraph.Disk(GetTree().CurrentScene ?? (Node)GetTree().Root,
            _jumpTarget, JumpRadiusMeters, Mathf.Max(0.05f, JumpWindupSec) + Mathf.Max(0.05f, JumpFlightSec),
            new Color(1f, 0.3f, 0.08f, 0.34f));
    }

    protected override bool TryOverrideMovementAndAttack(out Vector3 planarVelocity)
    {
        planarVelocity = Vector3.Zero;
        if (_jumpState == JumpState.None || _gameManager?.Player == null) return false;
        double now = _gameManager.GameTime;

        if (_jumpState == JumpState.Windup)
        {
            if (now < _jumpPhaseEndsAt) return true;
            _jumpState = JumpState.Flying;
            _jumpPhaseStartedAt = now;
            _jumpPhaseEndsAt = now + Mathf.Max(0.05f, JumpFlightSec);
        }

        if (now < _jumpPhaseEndsAt)
        {
            Vector3 travel = _jumpTarget - _jumpFrom;
            travel.Y = 0f;
            planarVelocity = travel / Mathf.Max(0.05f, JumpFlightSec);
            return true;
        }

        Impact();
        _jumpsDone++;
        if (_jumpsDone < EnemyAbilityMath.GoliathJumpCount(HealthFraction, DoubleJumpHpFraction))
            BeginJump(now); // новая цель — фактическая позиция героя сейчас
        else
            _jumpState = JumpState.None;
        return true;
    }

    private void Impact()
    {
        ClearJumpTelegraph();
        var player = _gameManager.Player;
        if (player == null || !GodotObject.IsInstanceValid(player)) return;
        Vector3 to = player.GlobalPosition - GlobalPosition;
        to.Y = 0f;
        if (to.LengthSquared() <= JumpRadiusMeters * JumpRadiusMeters)
            player.TakeDamages(DamageInfo.Auto("enemy_goliath_jump",
                ResolveOutgoingDamage(Damages * JumpDamageMultiplier), DamageType.Kinetic), this);
    }

    private void ClearJumpTelegraph()
    {
        if (GodotObject.IsInstanceValid(_jumpTelegraph)) _jumpTelegraph.QueueFree();
        _jumpTelegraph = null;
    }

    protected override void CancelPendingActions()
    {
        base.CancelPendingActions();
        _jumpState = JumpState.None;
        ClearJumpTelegraph();
    }
}
