using Godot;
using System.Collections.Generic;
using SuperheroSurvivors.Combat;
using SuperheroSurvivors.Core;

/// Пробел — «Рывок»: скольжение в направлении движения (1,5–2 клетки)
/// с ударом по пути. Удар вешает Stunned — рывок становится входом в
/// комбо «оглушённый → казнь»: проскользнул сквозь группу, оглушил,
/// добил способностью. Направление — текущий ввод движения; если
/// герой стоит — к ближайшему врагу (кнопка не «тупит» на месте).
/// Нет направления вообще — каст отменяется, кулдаун не тратится.
///
/// Движение идёт через Player.ExternalVelocity: пока рывок активен,
/// способность задаёт скорость герою каждый физический тик, обычный
/// ввод движения игнорируется. Урон по врагу — один раз за рывок.
public partial class Dash : Ability
{
    private const float HitRadius = 1.4f;      // радиус удара вдоль пути, м
    private const float TrailWidth = 0.3f;
    private const float TrailLifeSec = 0.25f;
    private const float TrailTickSec = 0.04f;  // как часто кладём точку следа
    private static readonly Color TrailColor = new(0.5f, 0.85f, 1f);

    private int _ticksLeft;
    private Vector3 _direction;
    private Vector3 _lastTrailPoint;
    private float _trailTickLeft;
    private readonly HashSet<Enemy> _hitThisDash = new();
    private readonly List<Vector3> _trail = new();

    public override void _PhysicsProcess(double delta)
    {
        base._PhysicsProcess(delta); // ввод + кулдаун из Ability
        if (Owner == null) return;

        if (_ticksLeft <= 0)
        {
            if (Owner.ExternalVelocity != Vector3.Zero) Owner.ExternalVelocity = Vector3.Zero;
            return;
        }

        _ticksLeft--;
        Owner.ExternalVelocity = _direction * DashSpeed();

        // Удар по пути: враг в радиусе HitRadius, не битый этим рывком.
        float hitSq = HitRadius * HitRadius;
        foreach (var enemy in GameManager.Instance.Enemies)
        {
            if (!GodotObject.IsInstanceValid(enemy) || _hitThisDash.Contains(enemy)) continue;
            if (enemy.GlobalPosition.DistanceSquaredTo(Owner.GlobalPosition) > hitSq) continue;
            _hitThisDash.Add(enemy);
            DealDamage(enemy, Config.Damage);
        }

        // След рывка — читаемость механики, не красота.
        _trailTickLeft -= (float)delta;
        if (_trailTickLeft <= 0f)
        {
            _trailTickLeft = TrailTickSec;
            if ((_lastTrailPoint - Owner.GlobalPosition).LengthSquared() > 0.04f)
            {
                _lastTrailPoint = Owner.GlobalPosition;
                _trail.Add(_lastTrailPoint + Vector3.Up * 0.5f);
            }
        }

        if (_ticksLeft == 0)
        {
            Owner.ExternalVelocity = Vector3.Zero;
            if (_trail.Count >= 2)
                FxRibbon.Stroke(GetParent(), _trail, TrailWidth, TrailColor, TrailLifeSec);
            _trail.Clear();
        }
    }

    protected override bool OnCast()
    {
        _direction = ResolveDirection();
        if (_direction == Vector3.Zero) return false;

        int ticks = Mathf.Max(1, ComboMath.WindowTicks(Config.DurationSec));
        _ticksLeft = ticks;
        _hitThisDash.Clear();
        _trail.Clear();
        _trail.Add(Owner.GlobalPosition + Vector3.Up * 0.5f);
        _lastTrailPoint = Owner.GlobalPosition;
        _trailTickLeft = 0f;
        return true;
    }

    private float DashSpeed()
        => Config.Distance / Mathf.Max(Config.DurationSec, 0.05f);

    private Vector3 ResolveDirection()
    {
        Vector2 inputDir = Input.GetVector("left", "right", "up", "down");
        Vector3 direction = new(inputDir.X, 0, inputDir.Y);
        if (direction.LengthSquared() < 0.01f)
        {
            var nearest = GameManager.Instance.NearestEnemy(Owner.GlobalPosition);
            if (nearest != null && GodotObject.IsInstanceValid(nearest))
            {
                direction = nearest.GlobalPosition - Owner.GlobalPosition;
                direction.Y = 0;
            }
        }
        return direction.LengthSquared() < 0.01f ? Vector3.Zero : direction.Normalized();
    }
}
