using Godot;
using System.Collections.Generic;
using SuperheroSurvivors.Combat;
using SuperheroSurvivors.Core;

/// Пробел — «Рывок»: скольжение К КУРСОРУ МЫШИ (решение владельца после
/// плейтеста: герой всегда спиной к орде, разворачиваться под комбо
/// неудобно). Вне комбо — это чисто перемещение: неуязвимость на время
/// скольжения (проходит сквозь врагов без урона), без вреда по пути.
///
/// Удар при прохождении срабатывает только ПО ВРАГАМ СО СТАТУСОМ — это
/// и есть «в комбо»: поджёг группу (Q) или оглушил (следствие комбо) —
/// рывок сквозь них бьёт и вешает Stunned, открывая «Казнь» следующей
/// способностью. Чистые враги рывок не трогает.
///
/// Спина (M6.2, правило владельца 14.10): Пробел ВСЕГДА рывок;
/// экипированное спинное оружие бьёт своим ударом В КОНЕЧНОЙ ТОЧКЕ
/// рывка — способность используется во время рывка. Кулдаун ОБЩИЙ:
/// попавший удар спины кладёт кулдаун способности, тот же кулдаун
/// получает рывок. Без цели удар не тратит кулдаун.
///
/// Движение — через Player.ExternalVelocity: пока рывок активен,
/// способность задаёт скорость герою каждый физический тик, ввод
/// движения и входящий урон игнорируются. Урон по врагу — раз за рывок.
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
    private bool _backStrikePending; // удар спины ждёт конечную точку рывка
    private readonly HashSet<Enemy> _hitThisDash = new();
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

        // Удар только по врагам со статусом (в комбо). Чистых не трогаем.
        float hitSq = HitRadius * HitRadius;
        foreach (var enemy in GameManager.Instance.Enemies)
        {
            if (!GodotObject.IsInstanceValid(enemy) || _hitThisDash.Contains(enemy)) continue;
            if (enemy.GlobalPosition.DistanceSquaredTo(Owner.GlobalPosition) > hitSq) continue;
            if (!enemy.HasStatus(StatusType.Burning) && !enemy.HasStatus(StatusType.Stunned)) continue;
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
            Owner.Invulnerable = false;
            if (_trail.Count >= 2)
                FxRibbon.Stroke(GetParent(), _trail, TrailWidth, TrailColor, TrailLifeSec);
            _trail.Clear();
            ExecuteBackStrike();
        }
    }

    protected override bool OnCast()
    {
        _direction = DirectionToCursor();
        if (_direction == Vector3.Zero) return false;

        int ticks = Mathf.Max(1, ComboMath.WindowTicks(Config.DurationSec));
        _ticksLeft = ticks;
        _hitThisDash.Clear();
        _trail.Clear();
        _trail.Add(Owner.GlobalPosition + Vector3.Up * 0.5f);
        _lastTrailPoint = Owner.GlobalPosition;
        _trailTickLeft = 0f;
        // Спинное оружие (M6.2): удар исполнится в конечной точке рывка,
        // если к моменту старта способность готова (общий кулдаун).
        _backStrikePending = BackStrikeAbility()?.CooldownLeft <= 0f;
        return true;
    }

    /// Удар спинного оружия в конечной точке рывка (правило владельца:
    /// Пробел = рывок, способность используется во время рывка). Кулдаун
    /// общий: способность тратит свой, рывок подхватывает тот же — повторный
    /// рывок не раньше готовности спины.
    private void ExecuteBackStrike()
    {
        if (!_backStrikePending) return;
        _backStrikePending = false;
        var ability = BackStrikeAbility();
        if (ability == null) return;
        if (ability.CastAsBackDash())
            ForceCooldown(ability.Config.CooldownSec);
    }

    private static ComboStrike BackStrikeAbility()
    {
        var player = GameManager.Instance?.Player;
        if (player == null) return null;
        foreach (var child in player.GetChildren())
        {
            if (child is AutoWeapon weapon && weapon.Config != null
                && weapon.Config.Slot == WeaponSlot.Back)
                return weapon.ActiveAbility;
        }
        return null;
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
