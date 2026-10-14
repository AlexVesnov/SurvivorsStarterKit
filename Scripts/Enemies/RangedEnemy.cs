using Godot;
using SuperheroSurvivors.Core;

namespace SuperheroSurvivors.Enemies;

/// Лучник/маг (плейтест 12.10, решение владельца): держат кольцо 8–12 м
/// от героя — не подходят вплотную, но и не убегают на другой конец арены.
/// Атака — ЯВНО ВИДИМЫЙ снаряд (яркий шар с хвостом), скорость ниже бега
/// героя (9 м/с) — выстрел уклоняем честно. Контактного урона нет:
/// сблизиться с ними можно безопасно, они сами отходят.
///
/// Почему отдельный класс, а не флаг в Enemy: движение (кольцо вместо
/// преследования) и атака (снаряд вместо контакта) меняются целиком,
/// виртуальные хуки GetMoveDirection/PerformAttack из базы ложатся без
/// ветвлений. Спавнер (EnemyManager) инстанцирует префаб как Enemy —
/// наследник совместим.
public partial class RangedEnemy : Enemy
{
    /// Ближе этой дистанции — отходим от героя.
    [Export] public float KeepMinMeters { get; set; } = 8f;

    /// Дальше этой — подходим. Между KeepMin и KeepMax — держим дистанцию.
    [Export] public float KeepMaxMeters { get; set; } = 12f;

    /// Скорость снаряда, м/с. Ниже скорости героя — снаряд доджится бегом.
    [Export] public float ProjectileSpeedMps { get; set; } = 11f;

    [Export] public PackedScene ProjectilePrefab { get; set; }

    /// Цвет снаряда: лучник — оранжевый, маг — фиолетовый (префабы).
    [Export] public Color ProjectileColor { get; set; } = new(1f, 0.55f, 0.1f);

    /// Стреляем, пока герой в зоне досягаемости: верх кольца + запас
    /// полёта снаряда (~3 с × ~11 м/с). Внутри кольца и чуть за ним —
    /// в пределах досягаемости.
    protected override float AttackRangeMeters => KeepMaxMeters + 6f;

    private float _strafeSign = 1f;
    private double _strafeFlipAt;

    protected override Vector3 GetMoveDirection(Vector3 toPlayer)
    {
        float d = toPlayer.Length();
        Vector3 dir = d > 0.01f ? toPlayer / d : Vector3.Right;

        if (d > KeepMaxMeters) return dir;   // слишком далеко — подходим
        if (d < KeepMinMeters) return -dir;  // слишком близко — отходим

        // В кольце: медленный дрейф по дуге — враг «живой», а не статуя.
        if (_gameManager != null && _gameManager.GameTime > _strafeFlipAt)
        {
            _strafeSign = -_strafeSign;
            _strafeFlipAt = _gameManager.GameTime + 2.0;
        }
        Vector3 tangent = dir.Cross(Vector3.Up);
        return tangent.LengthSquared() > 0.001f ? tangent.Normalized() * _strafeSign * 0.5f : Vector3.Zero;
    }

    protected override void PerformAttack()
    {
        var player = _gameManager?.Player;
        if (player == null || !GodotObject.IsInstanceValid(player) || ProjectilePrefab == null) return;

        var projectile = ProjectilePrefab.Instantiate<EnemyProjectile>();
        GetTree().CurrentScene.AddChild(projectile);
        projectile.GlobalPosition = GlobalPosition + new Vector3(0, 0.9f, 0);
        Vector3 aimAt = player.GlobalPosition + new Vector3(0, 0.9f, 0);
        Vector3 dir = (aimAt - projectile.GlobalPosition).Normalized();
        // Ослабление (M6.3) действует и на стрелков: снаряд летит слабее.
        projectile.Launch(dir * ProjectileSpeedMps, Damages * OutgoingDamageMultiplier * WeakenFactor, ProjectileColor);
    }
}
