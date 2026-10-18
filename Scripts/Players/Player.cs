using Godot;
using System;
using SuperheroSurvivors.Core;
using SuperheroSurvivors.Players;
using SuperheroSurvivors.Progression;

public partial class Player : CharacterBody3D
{
    /// Конфиг героя (M8.2): базовые характеристики — данные, не код.
    /// Путь выбранного героя; выбор перед забегом — с UI (позже),
    /// пока один герой — константа. Все новые герои = новый .tres.
    public const string HeroConfigPath = "res://Resources/Progression/hero_one_man_army.tres";

    [Export]
    public float Speed { get; private set; } = 5.0f; // запасной, если конфиг не загрузился

    public StatBlock Stats { get; } = new();

    private float _lifepoints;
    private float _regenAccum; // накопитель интервала восстановления (1 с, дизайн v2.1)

    private GameManager _gameManager;
    private Node3D _visual;
    public float gravity = ProjectSettings.GetSetting("physics/3d/default_gravity").AsSingle();

    /// Процедурная анимация героя (18.10) — запасной путь. Основной:
    /// HeroAnimationController на ноде Visual (ригованная модель Tripo,
    /// клипы run/turn/defeat в FBX). Пока клипов нет (HasAnimations ==
    /// false) живность даём кодом: боб в беге, дыхание на месте, крен.
    private HeroAnimationController _animController;
    private float _animTime;

    // Частота/амплитуда боба (рад/с и метры в локальной шкале модели),
    // крен корпуса в бег (радианы), дыхание стоя. Подобраны так, чтобы
    // живость читалась с игровой камеры (заметно, не карикатурно).
    private const float BobFrequency = 8.0f;
    private const float BobAmplitude = 0.08f;
    private const float IdleFrequency = 2.0f;
    private const float IdleAmplitude = 0.012f;
    private const float LeanAngle = 0.14f;

    public float CurrentHealth => _lifepoints;

    /// Остаток щита (M6, «Эгида»): поглощает урон до обнуления, HP не трогает.
    /// Регенерируется самим оружием по своему кулдауну, между уровнями
    /// не переносится (заряд — внутриуровневый ресурс).
    public float ShieldPoints { get; private set; }

    /// Срок жизни текущего заряда (игровое время; 0 = не истекает).
    /// «Стена» (M6.3) даёт большой щит с ограничением по времени.
    private double _shieldUntil;

    /// Потолок восстановления щита (1б, дизайн v2.1): последний заданный
    /// заряд — ShieldRegen докачивает щит до него, не выше.
    private float _shieldMax;

    /// Щит жив, только если есть заряд и не вышел срок.
    public bool HasActiveShield
        => ShieldPoints > 0f
        && (_shieldUntil <= 0.0 || GameManager.Instance.GameTime < _shieldUntil);

    /// Полная перезарядка щита до величины заряда оружия (не стакается).
    /// durationSec > 0 — заряд сгорает через это время (способность «Стена»).
    public void SetShield(float charge, double durationSec = 0.0)
    {
        _shieldMax = Mathf.Max(0f, charge);
        ShieldPoints = _shieldMax;
        double now = GameManager.Instance?.GameTime ?? 0.0;
        _shieldUntil = durationSec > 0.0 ? now + durationSec : 0.0;
    }

    /// Внешняя скорость, которую способности (рывок) задают герою вручную.
    /// Пока не Vector3.Zero — обычный ввод движения игнорируется.
    /// Задаётся только с физического тика, рендером не трогается.
    public Vector3 ExternalVelocity { get; set; } = Vector3.Zero;

    /// Неуязвимость: рывок проходит сквозь врагов без получения урона.
    public bool Invulnerable { get; set; }

    /// «Железная воля» (шаг 2-5): текущие ОЗ зафиксированы — лечение и
    /// регенерация не работают (урон по-прежнему проходит). Взводится
    /// покупкой предмета, сбрасывается пересборкой сцены (новый забег).
    public bool HealthFrozen { get; set; }

    public override void _Ready()
    {
        _gameManager = GetNode<GameManager>("/root/GameManager");
        _gameManager.Player = this;

        // M8.2: базовые характеристики — из конфига героя (карточка).
        // Одна точка истины для всех героев; модификаторы билда (RunState
        // применяет их следом) кладутся поверх этих баз.
        var config = GD.Load<HeroConfig>(HeroConfigPath);
        Stats.SetBase(StatType.MaxHealth, config?.MaxHealth ?? 100f);
        Stats.SetBase(StatType.Armor, config?.Armor ?? 0f);
        Stats.SetBase(StatType.HealthRegen, config?.HealthRegen ?? 0f);
        Stats.SetBase(StatType.ShieldRegen, config?.ShieldRegen ?? 0f);
        Stats.SetBase(StatType.Dodge, config?.Dodge ?? 0f);
        Stats.SetBase(StatType.Lifesteal, config?.Lifesteal ?? 0f);
        Stats.SetBase(StatType.MoveSpeed, config?.MoveSpeed ?? Speed);
        Stats.SetBase(StatType.SpeedPercent, config?.SpeedPercent ?? 0f);
        Stats.SetBase(StatType.ExperiencePercent, config?.ExperiencePercent ?? 0f);
        Stats.SetBase(StatType.PickupRadius, config?.PickupRadius ?? 2.5f);
        Stats.SetBase(StatType.DurationPercent, config?.DurationPercent ?? 0f);
        Stats.SetBase(StatType.Damage, config?.Damage ?? 0f);
        Stats.SetBase(StatType.MeleeDamage, config?.MeleeDamage ?? 0f);
        Stats.SetBase(StatType.RangedDamage, config?.RangedDamage ?? 0f);
        Stats.SetBase(StatType.ElementalDamage, config?.ElementalDamage ?? 0f);
        Stats.SetBase(StatType.CommandDamage, config?.CommandDamage ?? 0f);
        Stats.SetBase(StatType.AttackSpeed, config?.AttackSpeed ?? 1f);
        Stats.SetBase(StatType.CritChance, config?.CritChance ?? 0f);
        Stats.SetBase(StatType.CritMultiplier, config?.CritMultiplier ?? 2f);
        Stats.SetBase(StatType.RangeBonus, config?.RangeBonus ?? 0f);
        Stats.SetBase(StatType.ExplosionDamage, config?.ExplosionDamage ?? 0f);
        Stats.SetBase(StatType.ExplosionRadius, config?.ExplosionRadius ?? 0f);
        Stats.SetBase(StatType.KnockbackBonus, config?.KnockbackBonus ?? 0f);
        Stats.SetBase(StatType.BounceBonus, config?.BounceBonus ?? 0f);
        Stats.SetBase(StatType.PierceBonus, config?.PierceBonus ?? 0f);
        Stats.SetBase(StatType.AreaScale, config?.AreaScale ?? 1f);
        Stats.SetBase(StatType.SelfImprovement, config?.SelfImprovement ?? 0f);
        _lifepoints = Stats.Final(StatType.MaxHealth);
        _gameManager.UpdateLifeBar();

        _visual = GetNode<Node3D>("Visual");
        _animController = GetNodeOrNull<HeroAnimationController>("Visual");
    }

    public override void _PhysicsProcess(double delta)
    {
        Vector3 velocity = Velocity;

        if (!IsOnFloor())
            velocity.Y -= gravity * (float)delta;

        Vector2 inputDir = Input.GetVector("left", "right", "up", "down");
        Vector3 direction = (Transform.Basis * new Vector3(inputDir.X, 0, inputDir.Y)).Normalized();
        // M8.2: абсолютная база × (1 + % скорости) — обе величины статы.
        float speed = Stats.Final(StatType.MoveSpeed)
                      * (1f + Stats.Final(StatType.SpeedPercent));

        // Дизайн v2.1 (решение владельца 17.10): тик восстановления 1 с
        // (было 5 с) — проще считать, значения шкал «в секунду» честные.
        _regenAccum += (float)delta;
        if (_regenAccum >= 1f)
        {
            _regenAccum = 0f;
            float regen = Stats.Final(StatType.HealthRegen);
            // «Железная воля»: замороженные ОЗ реген не качает.
            if (regen > 0f && !HealthFrozen) Heal(regen);

            // Шаг 2-5: динамические предметы («Накопитель момента» и др.)
            // пересчитываются на том же 1-с тике, что и реген.
            ItemDynamics.Refresh(this);

            // 1б: восстановление щита — до потолка последнего заряда,
            // только пока заряд не сгорел по времени.
            float shieldRegen = Stats.Final(StatType.ShieldRegen);
            bool shieldAlive = _shieldMax > 0f
                && (_shieldUntil <= 0.0 || GameManager.Instance.GameTime < _shieldUntil);
            if (shieldRegen > 0f && shieldAlive && ShieldPoints < _shieldMax)
                ShieldPoints = Mathf.Min(_shieldMax, ShieldPoints + shieldRegen);
        }

        if (ExternalVelocity != Vector3.Zero)
        {
            // Рывок: способность управляет движением, ввод игнорируется.
            velocity.X = ExternalVelocity.X;
            velocity.Z = ExternalVelocity.Z;
        }
        else if (direction != Vector3.Zero)
        {
            velocity.X = direction.X * speed;
            velocity.Z = direction.Z * speed;
        }
        else
        {
            velocity.X = Mathf.MoveToward(Velocity.X, 0, speed);
            velocity.Z = Mathf.MoveToward(Velocity.Z, 0, speed);
        }

        Velocity = velocity;
        MoveAndSlide();

        velocity.Y = 0;
        float speedFactor = velocity.LimitLength(1).Length();
        _animTime += (float)delta;

        if (_animController != null && _animController.HasAnimations)
        {
            // Клипы есть: покачка/крен не нужны (есть в анимациях),
            // ориентацию по направлению бега всё равно задаём кодом.
            if (!Mathf.IsZeroApprox(velocity.Length()))
                _visual.LookAt(Position + 10 * velocity, Vector3.Up, true);
            return;
        }

        // Боб в беге + дыхание на месте. Пивот модели — в ступнях (y=0),
        // поэтому ноду можно двигать целиком, не отрывая от земли.
        float bob = Mathf.Abs(Mathf.Sin(_animTime * BobFrequency)) * BobAmplitude * speedFactor;
        float idle = Mathf.Sin(_animTime * IdleFrequency) * IdleAmplitude * (1f - speedFactor);
        _visual.Position = new Vector3(0f, bob + idle, 0f);
        if (Mathf.IsZeroApprox(velocity.Length())) return;

        _visual.LookAt(Position + 10 * velocity, Vector3.Up, true);
        // Крен корпуса по направлению бега (LookAt полностью задаёт
        // ориентацию каждый тик, поэтому крен не накапливается).
        _visual.RotateObjectLocal(Vector3.Right, LeanAngle * speedFactor);
    }

    public void TakeDamages(DamageInfo info)
    {
        if (Invulnerable) return; // рывок: супергерой проходит сквозь орду

        // M8.2: уклонение (кап 80 %) → броня (% по таблице, кап 50 %)
        // → щит → HP. Порядок зафиксирован с владельцем 16.10.
        if (GD.Randf() < DefenseMath.EffectiveDodge(Stats.Final(StatType.Dodge)))
        {
            GameEvents.RaisePlayerDodged(); // 2-7: проки на уклонении
            return;
        }

        float reduction = DefenseMath.ArmorReduction((int)Stats.Final(StatType.Armor));
        float damage = DefenseMath.Mitigate(info.Amount, reduction);

        // Щит «Эгиды» ест урон первым (сгоревший по времени заряд не считается).
        if (HasActiveShield)
        {
            float absorbed = Math.Min(ShieldPoints, damage);
            ShieldPoints -= absorbed;
            damage -= absorbed;
        }

        _lifepoints = Math.Clamp(_lifepoints - damage, 0, Stats.Final(StatType.MaxHealth));
        GameEvents.RaisePlayerDamaged(damage);

        if (_lifepoints <= 0)
            Die();
    }

    /// M8.2: кража жизни героя — % от ФАКТИЧЕСКИ нанесённого урона
    /// (перебор не лечит). Зовётся из точек нанесения личного урона
    /// (авто-оружие, способности); урон призванных сюда не приходит —
    /// юниты героя не лечат (решение владельца 16.10).
    public void ApplyLifesteal(float dealtDamage)
    {
        float pct = Stats.Final(StatType.Lifesteal);
        if (pct > 0f && dealtDamage > 0f)
            Heal(dealtDamage * pct);
    }

    public void Heal(float amount)
    {
        // «Железная воля»: зафиксированные ОЗ лечение не поднимает.
        if (HealthFrozen) return;
        _lifepoints = Math.Clamp(_lifepoints + amount, 0, Stats.Final(StatType.MaxHealth));
        GameEvents.RaisePlayerHealed(amount);
    }

    /// «Хищный инстинкт» (шаг 2-5): урон себе по тику, ИГНОРИРУЕТ
    /// неуязвимость, щит и уклонение. Не убивает: пол не ниже 1 ОЗ
    /// (допущение, фиксируется на плейтесте владельца).
    public void SelfDamageNoInvuln(float amount)
    {
        _lifepoints = Math.Clamp(_lifepoints - amount, 1f, Stats.Final(StatType.MaxHealth));
        _gameManager?.UpdateLifeBar();
    }

    /// Прямая установка HP (M4): RunState переносит здоровье между уровнями
    /// цепочки — свежий герой новой сцены получает ровно столько, сколько
    /// было при выходе через портал.
    public void SetHealth(float value)
    {
        _lifepoints = Math.Clamp(value, 1f, Stats.Final(StatType.MaxHealth));
        GameEvents.RaisePlayerHealed(0f);
    }

    private async void Die()
    {
        _animController?.PlayDeath(); // defeat играет поверх паузы дерева
        GetTree().Paused = true;
        GD.Print("Герой пал. Перезапуск забега...");
        GameEvents.RaisePlayerDied(); // телеметрия: минута смерти (M3)
        RunState.Reset(); // M4: смерть = новый забег с 1-го уровня цепочки
        await ToSignal(GetTree().CreateTimer(2.0), SceneTreeTimer.SignalName.Timeout);
        GetTree().Paused = false;
        GetTree().ReloadCurrentScene();
    }
}
