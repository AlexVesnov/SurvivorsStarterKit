using Godot;
using System.Collections.Generic;
using SuperheroSurvivors.Combat;
using SuperheroSurvivors.Core;

/// Пробел — «Рывок»: скольжение К КУРСОРУ МЫШИ (решение владельца после
/// плейтеста: герой всегда спиной к орде, разворачиваться под комбо
/// неудобно). Вне комбо — это чисто перемещение: неуязвимость на время
/// скольжения (проходит сквозь врагов без урона), без вреда по пути.
///
/// Пробел — только перемещение: ударов по пути и активного удара спины нет.
/// Парные способности используют отдельно ЛКМ/ПКМ/Q/E.
///
/// Движение — через Player.ExternalVelocity: пока рывок активен,
/// способность задаёт скорость герою каждый физический тик, ввод
/// движения и входящий урон игнорируются. Урон по врагу — раз за рывок.
public partial class Dash : Ability
{
    private const float TrailWidth = 0.3f;
    private const float TrailLifeSec = 0.25f;
    private const float TrailTickSec = 0.04f;  // как часто кладём точку следа
    private static readonly Color TrailColor = new(0.5f, 0.85f, 1f);

    private int _ticksLeft;
    private Vector3 _direction;
    private Vector3 _lastTrailPoint;
    private float _trailTickLeft;
    private readonly List<Vector3> _trail = new();

    public override void _PhysicsProcess(double delta)
    {
        base._PhysicsProcess(delta); // ввод + кулдаун из Ability
        if (Owner == null) return;

        if (_ticksLeft <= 0)
        {
            if (Owner.ExternalVelocity != Vector3.Zero) Owner.ExternalVelocity = Vector3.Zero;
            if (Owner.Invulnerable) Owner.Invulnerable = false;
            return;
        }

        _ticksLeft--;
        Owner.ExternalVelocity = _direction * DashSpeed();
        Owner.Invulnerable = true; // неуязвимость — весь смысл рывка вне комбо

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
            Owner.Invulnerable = false;
            if (_trail.Count >= 2)
                FxRibbon.Stroke(GetParent(), _trail, TrailWidth, TrailColor, TrailLifeSec);
            _trail.Clear();
        }
    }

    protected override bool OnCast()
    {
        _direction = DirectionToCursor();
        if (_direction == Vector3.Zero) return false;

        int ticks = Mathf.Max(1, ComboMath.WindowTicks(Config.DurationSec));
        _ticksLeft = ticks;
        _trail.Clear();
        _trail.Add(Owner.GlobalPosition + Vector3.Up * 0.5f);
        _lastTrailPoint = Owner.GlobalPosition;
        _trailTickLeft = 0f;
        return true;
    }

    private float DashSpeed()
        => Config.Distance / Mathf.Max(Config.DurationSec, 0.05f);

    /// Направление из позиции героя к точке под курсором мыши: луч из
    /// камеры через курсор пересекаем с горизонтальной плоскостью героя.
    private Vector3 DirectionToCursor()
    {
        var camera = Owner.GetNodeOrNull<Camera3D>("Camera3D");
        if (camera == null) return Vector3.Zero;

        Vector2 mouse = GetViewport().GetMousePosition();
        Vector3 origin = camera.ProjectRayOrigin(mouse);
        Vector3 normal = camera.ProjectRayNormal(mouse);

        float planeY = Owner.GlobalPosition.Y;
        if (Mathf.Abs(normal.Y) < 1e-5f) return Vector3.Zero; // луч параллелен земле
        float t = (planeY - origin.Y) / normal.Y;
        if (t <= 0f) return Vector3.Zero; // земля позади камеры

        Vector3 direction = (origin + normal * t) - Owner.GlobalPosition;
        direction.Y = 0;
        return direction.LengthSquared() < 0.04f ? Vector3.Zero : direction.Normalized();
    }
}
