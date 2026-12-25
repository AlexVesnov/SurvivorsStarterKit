using Godot;
using SuperheroSurvivors.Combat;
using SuperheroSurvivors.Core;

namespace SuperheroSurvivors.Enemies;

/// Лучник/маг (плейтест 12.10; стоп-энд-гоу 27.10): стоят на дистанции
/// и стреляют, короткими эпизодами подходят/отходят до целевой дистанции
/// — не подходят вплотную, но и не убегают на другой конец арены.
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
    /// Стоп-энд-гоу (решение владельца 26.10): ренджи НЕ двигаются
    /// непрерывно. В полосе StandMin..StandMax враг стоит на месте и
    /// стреляет; дальше StandMax — короткий подход до TargetDistance;
    /// ближе StandMin — короткий отход до TargetDistance. Смена
    /// направления — всегда через остановку StopBeforeMoveSec, одно
    /// движение играет минимум MinMoveTimeSec (по числам владельца:
    /// подход до 10 м, полоса покоя 8–14 м, атака до 14 м).
    [Export] public float KeepMinMeters { get; set; } = 8f;
    [Export] public float KeepMaxMeters { get; set; } = 14f;
    [Export] public float TargetDistanceMeters { get; set; } = 10f;

    /// Минимальная длительность одного эпизода движения, с.
    [Export] public float MinMoveTimeSec { get; set; } = 0.5f;

    /// Остановка перед сменой направления, с.
    [Export] public float StopBeforeMoveSec { get; set; } = 0.5f;

    /// Страховочный кап одного эпизода движения, с (кольцо герой
    /// не пересёк, а враг застрял на полпути — не бежит вечность).
    [Export] public float MaxMoveTimeSec { get; set; } = 3f;

    /// Скорость снаряда, м/с. Ниже скорости героя — снаряд доджится бегом.
    [Export] public float ProjectileSpeedMps { get; set; } = 11f;

    /// Разброс очереди, градусы (матрица 20.12: автоматчик/дрон/Летяга
    /// стреляют веером «в небольшом спрэде»). 0 = все снаряды в точку.
    [Export] public float SpreadDegrees { get; set; } = 0f;

    /// Одновременный равномерный залп. В отличие от BurstCount все снаряды
    /// создаются в один тик; нечётный FanCount имеет центральный снаряд в цель.
    [Export] public int FanCount { get; set; } = 1;
    [Export] public float FanSpreadDegrees { get; set; } = 0f;

    [Export] public PackedScene ProjectilePrefab { get; set; }

    /// Цвет снаряда: лучник — оранжевый, маг — фиолетовый (префабы).
    [Export] public Color ProjectileColor { get; set; } = new(1f, 0.55f, 0.1f);

    /// Стреляем, пока герой в зоне досягаемости. Стоп-энд-гоу: дальше
    /// полосы покоя герой всё равно виден — досягаемость = верх полосы.
    protected override float AttackRangeMeters => KeepMaxMeters;

    private enum MovePhase { Stand, Moving }

    private MovePhase _phase = MovePhase.Stand;
    private Vector3 _moveDir = Vector3.Zero;
    private double _phaseStartedAt;
    private double _lockedUntil;

    protected override Vector3 GetMoveDirection(Vector3 toPlayer)
    {
        float d = toPlayer.Length();
        Vector3 dir = d > 0.01f ? toPlayer / d : Vector3.Right;
        double now = _gameManager?.GameTime ?? 0.0;

        if (_phase == MovePhase.Stand)
        {
            // Передышка после остановки — направление не меняем.
            if (now < _lockedUntil) return Vector3.Zero;

            bool approach = d > KeepMaxMeters;
            bool retreat = d < KeepMinMeters;
            if (!approach && !retreat) return Vector3.Zero;  // в полосе покоя

            _moveDir = approach ? dir : -dir;
            _phase = MovePhase.Moving;
            _phaseStartedAt = now;
            return _moveDir;
        }

        // Moving: едем в выбранном направлении до целевой дистанции.
        double elapsed = now - _phaseStartedAt;
        bool reached = _moveDir.Dot(dir) > 0f
            ? d <= TargetDistanceMeters + 0.4f   // подход: доехали до цели
            : d >= TargetDistanceMeters - 0.4f;  // отход: отошли на цель
        bool minTimeDone = elapsed >= MinMoveTimeSec;
        bool timedOut = elapsed >= MaxMoveTimeSec;

        if ((reached && minTimeDone) || timedOut)
        {
            _phase = MovePhase.Stand;
            _moveDir = Vector3.Zero;
            _lockedUntil = now + StopBeforeMoveSec;
            return Vector3.Zero;
        }
        return _moveDir;
    }

    /// Очередь (26.10, бандит с автоматом): сколько снарядов за атаку
    /// и пауза между ними. BurstCount = 1 — одиночный выстрел (дефолт,
    /// старые префабы без правок).
    [Export] public int BurstCount { get; set; } = 1;
    [Export] public float BurstIntervalSec { get; set; } = 0.25f;

    private int _burstLeft;
    private double _nextBurstAt;

    /// Кулдаун атаки тикает в базе; серию досылаем сами, не дожидаясь
    /// следующего готового кулдауна.
    public override void _PhysicsProcess(double delta)
    {
        base._PhysicsProcess(delta);
        if (IsDead) return;
        if (_burstLeft > 0 && _gameManager != null
            && _gameManager.GameTime >= _nextBurstAt)
        {
            FireOne();
            _burstLeft--;
            _nextBurstAt += BurstIntervalSec;
        }
    }

    protected override void PerformAttack()
    {
        int fanCount = Mathf.Max(1, FanCount);
        for (int i = 0; i < fanCount; i++)
            FireOne(EnemyAbilityMath.FanOffsetDegrees(i, fanCount, FanSpreadDegrees));
        if (BurstCount > 1 && _gameManager != null)
        {
            _burstLeft = BurstCount - 1;
            _nextBurstAt = _gameManager.GameTime + BurstIntervalSec;
        }
    }

    protected override void CancelPendingActions()
    {
        base.CancelPendingActions();
        _burstLeft = 0;
    }

    private void FireOne(float fanOffsetDegrees = 0f)
    {
        if (IsDead) return;
        var player = _gameManager?.Player;
        if (player == null || !GodotObject.IsInstanceValid(player) || ProjectilePrefab == null) return;

        // Пулинг (этап C): снаряд переиспользуется, смерть — возврат
        // в пул (ProjectilePool.Release внутри EnemyProjectile).
        // Фолбэк родителя: в tool-скриптах (-s стенды) CurrentScene == null
        // — без фолбэка весь выстрел ронялся NRE (стенд FX-превью, 09.12).
        var parent = GetTree().CurrentScene ?? (Node)GetTree().Root;
        var projectile = ProjectilePool.Get<EnemyProjectile>(GetTree(), ProjectilePrefab, parent);
        projectile.GlobalPosition = GlobalPosition + new Vector3(0, 0.9f, 0);
        Vector3 aimAt = player.GlobalPosition + new Vector3(0, 0.9f, 0);
        Vector3 dir = (aimAt - projectile.GlobalPosition).Normalized();
        if (Mathf.Abs(fanOffsetDegrees) > 0.0001f)
            dir = dir.Rotated(Vector3.Up, Mathf.DegToRad(fanOffsetDegrees)).Normalized();
        else if (FanCount <= 1 && SpreadDegrees > 0f)
        {
            // Случайный Spread сохранён только для одиночных/очередных выстрелов.
            float angle = Mathf.DegToRad((float)GD.RandRange(-SpreadDegrees, SpreadDegrees) * 0.5f);
            dir = dir.Rotated(Vector3.Up, angle).Normalized();
        }
        // Ослабление (M6.3) действует и на стрелков: снаряд летит слабее.
        projectile.Launch(dir * ProjectileSpeedMps, ResolveOutgoingDamage(Damages), ProjectileColor);
    }
}
