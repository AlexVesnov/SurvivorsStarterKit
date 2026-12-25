using Godot;
using SuperheroSurvivors.Core;

namespace SuperheroSurvivors.Enemies;

/// Strike: в общей фазе каждые 5 с останавливается на 2 с, телеграфирует
/// захват в пределах 12 м, притягивает героя к себе и затем наносит удар.
public partial class TwinStrikeEnemy : TwinEnemy
{
    [Export] public float GrabIntervalSec { get; set; } = 5f;
    [Export] public float GrabWindupSec { get; set; } = 2f;
    [Export] public float GrabRangeMeters { get; set; } = 12f;
    [Export] public float GrabPullSec { get; set; } = 0.25f;
    [Export] public float GrabStopDistanceMeters { get; set; } = 1.4f;

    private enum GrabState { None, Windup, Pulling }
    private GrabState _grabState;
    private double _nextGrabAt;
    private double _grabPhaseEndsAt;
    private EnemyTelegraph _grabTelegraph;

    protected override bool TryOverrideMovementAndAttack(out Vector3 planarVelocity)
    {
        planarVelocity = Vector3.Zero;
        if (!SharedPhaseActive || _gameManager?.Player == null) return false;
        double now = _gameManager.GameTime;

        if (_grabState == GrabState.None)
        {
            if (now < _nextGrabAt || !IsPlayerInRange(GrabRangeMeters)) return false;
            _grabState = GrabState.Windup;
            _grabPhaseEndsAt = now + Mathf.Max(0.05f, GrabWindupSec);
            _grabTelegraph = EnemyTelegraph.Line(GetTree().CurrentScene ?? (Node)GetTree().Root,
                GlobalPosition, _gameManager.Player.GlobalPosition, 0.8f, 0f,
                new Color(0.85f, 0.2f, 1f, 0.32f));
            return true;
        }

        if (_grabState == GrabState.Windup)
        {
            if (GodotObject.IsInstanceValid(_grabTelegraph))
                _grabTelegraph.SetLine(GlobalPosition, _gameManager.Player.GlobalPosition,
                    0.8f, new Color(0.85f, 0.2f, 1f, 0.32f));
            if (now < _grabPhaseEndsAt) return true;

            ClearGrabTelegraph();
            Vector3 toStrike = GlobalPosition - _gameManager.Player.GlobalPosition;
            toStrike.Y = 0f;
            float distance = toStrike.Length();
            if (distance <= GrabRangeMeters && distance > GrabStopDistanceMeters)
            {
                float pull = Mathf.Max(0.05f, GrabPullSec);
                _gameManager.Player.ApplyExternalPush(
                    toStrike / distance * ((distance - GrabStopDistanceMeters) / pull), pull);
            }
            _grabState = GrabState.Pulling;
            _grabPhaseEndsAt = now + Mathf.Max(0.05f, GrabPullSec);
            return true;
        }

        if (now < _grabPhaseEndsAt) return true;
        // Притяжение может остановиться о препятствие или герой может выйти
        // из контакта: не наносим дистанционный удар только по факту захвата.
        if (IsPlayerInRange(AttackRangeMeters)) PerformAttack();
        _grabState = GrabState.None;
        _nextGrabAt = now + Mathf.Max(0.1f, GrabIntervalSec);
        return true;
    }

    private bool IsPlayerInRange(float range)
    {
        Vector3 to = _gameManager.Player.GlobalPosition - GlobalPosition;
        to.Y = 0f;
        return to.LengthSquared() <= range * range;
    }

    private void ClearGrabTelegraph()
    {
        if (GodotObject.IsInstanceValid(_grabTelegraph)) _grabTelegraph.QueueFree();
        _grabTelegraph = null;
    }

    protected override void CancelPendingActions()
    {
        base.CancelPendingActions();
        _grabState = GrabState.None;
        ClearGrabTelegraph();
    }
}
