using Godot;
using SuperheroSurvivors.Core;

namespace SuperheroSurvivors.Enemies;

/// Blaze: огнемёт — секторная атака на 10 м, без ложного снаряда. В общей
/// фазе оставляет в захваченной точке цели void-зону на 10 с; вход в неё
/// поджигает героя на 3 с с DPS 5 + 0,5 × уровень игрока.
public partial class TwinBlazeEnemy : TwinEnemy
{
    [Export] public float FlameRadiusMeters { get; set; } = 10f;
    [Export] public float FlameAngleDegrees { get; set; } = 100f;
    [Export] public float FlameWindupSec { get; set; } = 0.7f;
    [Export] public float VoidRadiusMeters { get; set; } = 3f;
    [Export] public float VoidLifetimeSec { get; set; } = 10f;
    [Export] public float BurnDurationSec { get; set; } = 3f;

    private bool _flamePending;
    private double _flameHitAt;
    private Vector3 _flameOrigin;
    private Vector3 _flameDirection;
    private Vector3 _capturedTarget;
    private EnemyTelegraph _flameTelegraph;

    protected override void PerformAttack()
    {
        if (_flamePending || _gameManager?.Player == null) return;
        Vector3 to = _gameManager.Player.GlobalPosition - GlobalPosition;
        to.Y = 0f;
        _flameOrigin = GlobalPosition;
        _flameDirection = to.LengthSquared() > 0.0001f ? to.Normalized() : -GlobalTransform.Basis.Z;
        _capturedTarget = _gameManager.Player.GlobalPosition;
        float windup = Mathf.Max(0.05f, FlameWindupSec);
        _flameHitAt = _gameManager.GameTime + windup;
        _flamePending = true;
        _flameTelegraph = EnemyTelegraph.Sector(GetTree().CurrentScene ?? (Node)GetTree().Root,
            _flameOrigin, _flameDirection, FlameRadiusMeters, FlameAngleDegrees, windup,
            new Color(1f, 0.25f, 0.04f, 0.3f));
    }

    protected override bool TryOverrideMovementAndAttack(out Vector3 planarVelocity)
    {
        planarVelocity = Vector3.Zero;
        if (!_flamePending) return false;
        if (_gameManager.GameTime < _flameHitAt) return true;

        _flamePending = false;
        ClearFlameTelegraph();
        var player = _gameManager.Player;
        if (player != null && GodotObject.IsInstanceValid(player))
        {
            Vector3 to = player.GlobalPosition - _flameOrigin;
            to.Y = 0f;
            float distance = to.Length();
            float dot = distance > 0.01f ? to.Normalized().Dot(_flameDirection) : 1f;
            if (EnemyAbilityMath.InsideSector(distance, dot, FlameRadiusMeters, FlameAngleDegrees))
                player.TakeDamages(DamageInfo.Auto("enemy_twin_blaze_flame",
                    ResolveOutgoingDamage(Damages), DamageType.Fire), this);
        }
        if (SharedPhaseActive)
            BurningVoidZone.Spawn(GetTree().CurrentScene ?? (Node)GetTree().Root, _capturedTarget,
                VoidRadiusMeters, VoidLifetimeSec,
                5f + 0.5f * _gameManager.DebugPlayerLevel, BurnDurationSec, this);
        return true;
    }

    private void ClearFlameTelegraph()
    {
        if (GodotObject.IsInstanceValid(_flameTelegraph)) _flameTelegraph.QueueFree();
        _flameTelegraph = null;
    }

    protected override void CancelPendingActions()
    {
        base.CancelPendingActions();
        _flamePending = false;
        ClearFlameTelegraph();
    }
}
