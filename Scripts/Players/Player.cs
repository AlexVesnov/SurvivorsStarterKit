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

    /// Текущая скорость из характеристик героя: база и все постоянные/временные
    /// stat-бонусы. Контактное SlowFactor сюда не входит, чтобы контроль героя
    /// не замедлял одновременно и enrage-орду через обратную связь.
    public float CurrentMoveSpeed => Stats.Final(StatType.MoveSpeed)
        * (1f + Stats.Final(StatType.SpeedPercent));

    private float _lifepoints;
    private float _regenAccum; // накопитель интервала восстановления (1 с, дизайн v2.1)

    // Вражеское горение героя (Blaze): дробный DoT раз в 0,5 с. Повторный
    // вход в зону обновляет срок и сохраняет наибольший DPS, не суммируя его.
    private const float BurnTickSec = 0.5f;
    private float _burnDps;
    private double _burnUntil;
    private float _burnTickLeft;
    private Enemy _burnAttacker;

    public void ApplyBurning(float dps, float durationSec, Enemy attacker = null)
    {
        double now = GameManager.Instance?.GameTime ?? 0.0;
        _burnDps = Mathf.Max(_burnDps, Mathf.Max(0f, dps));
        _burnUntil = Mathf.Max(_burnUntil, now + Mathf.Max(0f, durationSec));
        _burnAttacker = attacker;
    }

    private GameManager _gameManager;
    private Node3D _visual;
    public float gravity = ProjectSettings.GetSetting("physics/3d/default_gravity").AsSingle();

    /// Процедурная анимация героя (18.10) — запасной путь. Основной:
    /// контроллер на ноде Visual (HeroAnimationController у OMA,
    /// RicochetAnimationController у Рикошета — держим через интерфейс).
    /// Пока клипов нет (HasAnimations == false) живность даём кодом:
    /// боб в беге, дыхание на месте, крен.
    private IHeroAnimController _animController;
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

    /// Отложенный сброс ExternalVelocity: ApplyExternalPush ставит скорость
    /// и сюда остаток секунд — толчок (Таран/Неудержимый) сам гаснет,
    /// не трогая рывки способностей (те управляют полем сами).
    private float _externalPushLeft;

    /// Короткий принудительный толчок героя (контактный отброс врагов).
    public void ApplyExternalPush(Vector3 velocity, float durationSec)
    {
        ExternalVelocity = velocity;
        _externalPushLeft = durationSec;
    }

    // ── Замедление от врагов (матрица 20.12: Скачок/Дубинка) ─────────────
    // Не стакается: повторное наложение берёт максимум силы и времени.
    private double _slowUntil;
    private float _slowPercent;
    public bool IsSlowed => _slowUntil > (GameManager.Instance?.GameTime ?? 0.0);
    public float SlowTimeLeft => IsSlowed ? (float)(_slowUntil - GameManager.Instance.GameTime) : 0f;

    public void ApplySlow(float percent, double durationSec)
    {
        double now = GameManager.Instance?.GameTime ?? 0.0;
        _slowPercent = ScalingMath.MergeStrongestTimedEffect(_slowPercent, _slowUntil,
            percent, durationSec, now, out _slowUntil);
    }

    /// Множитель скорости движения от замедления (1 = не замедлен).
    public float SlowFactor => IsSlowed ? 1f - _slowPercent : 1f;

    /// Микростан Крушителя: блокирует только обычный ввод движения. Статы и
    /// CurrentMoveSpeed не меняются, поэтому enrage-орда не получает feedback.
    private double _microStunUntil;
    public bool IsMicroStunned => _microStunUntil > (GameManager.Instance?.GameTime ?? 0.0);
    public void ApplyMicroStun(float durationSec)
    {
        double now = GameManager.Instance?.GameTime ?? 0.0;
        _microStunUntil = EnemyAbilityMath.TimedEffectUntil(now, _microStunUntil, durationSec);
    }

    /// Неуязвимость: рывок проходит сквозь врагов без получения урона.
    public bool Invulnerable { get; set; }

    /// «Железная воля» (шаг 2-5): текущие ОЗ зафиксированы — лечение и
    /// регенерация не работают (урон по-прежнему проходит). Взводится
    /// покупкой предмета, сбрасывается пересборкой сцены (новый забег).
    public bool HealthFrozen { get; set; }

    public override void _ExitTree()
    {
        // Перезагрузка сцены между уровнями: пока нет новой MainScene,
        // автолоад держит МЁРТВУЮ ссылку (не null!) — читатели падают на
        // GlobalPosition/IsInsideTree и тянут вылет (лог 20.12). Нулём
        // ссылку при смерти ноды, новый Player перезапишет её в _Ready.
        if (_gameManager != null && ReferenceEquals(_gameManager.Player, this))
            _gameManager.Player = null;
    }

    public override void _Ready()
    {
        _gameManager = GetNode<GameManager>("/root/GameManager");
        _gameManager.Player = this;
        // Конфиг и модель выбираем по RunState.HeroIndex (1 — Тарантул,
        // 3 — Рикошет). Несовпавший индекс — конфиг OMA.
        string heroPath = RunState.HeroIndex switch
        {
            1 => "res://Resources/Progression/hero_tarantul.tres",
            3 => "res://Resources/Progression/hero_ricochet.tres",
            _ => HeroConfigPath,
        };
        var config = GD.Load<HeroConfig>(heroPath);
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
        Stats.SetBase(StatType.CritMultiplier, config?.CritMultiplier ?? 1.5f);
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
        if (RunState.HeroIndex == 1)
            SwapVisualToTarantul();
        else if (RunState.HeroIndex == 2)
            SwapVisualToElementalist();
        else if (RunState.HeroIndex == 3)
            SwapVisualToRicochet();
        // У OMA контроллер — сама нода Visual; у Рикошета — её ребёнок,
        // и SwapVisualToRicochet уже записал _animController. Каст ниже
        // для пути OMA, для Рикошета он (корректно) дал бы null.
        _animController ??= _visual as IHeroAnimController;
    }

    /// Замена визуала OMA на модель Рикошета (14.12): старая нода Visual
    /// из player.tscn (oma_hero.glb) уходит, вместо неё инстанс
    /// ricochet_Idle.fbx с контроллером RicochetAnimationController.
    /// Вся остальная логика (WeaponVisuals, HUD) работает с нодой
    /// «Visual» по имени — именем сохраняем.
    /// Публичен: смоук-тест Tools/diag_ricochet_smoke.gd дёргает напрямую
    /// (GDScript не видит C#-статику RunState.HeroIndex).
    public void SwapVisualToRicochet()
    {
        var old = _visual;
        var scene = GD.Load<PackedScene>("res://Objects/Models/Heroes/Ricochet/ricochet_Idle.fbx");
        if (scene == null)
        {
            GD.PushError("Player: не загрузилась модель Рикошета — остаётся OMA");
            return;
        }
        var visual = scene.Instantiate<Node3D>();
        visual.Name = "Visual";
        visual.Transform = old.Transform;
        RemoveChild(old);
        old.QueueFree();
        AddChild(visual);
        var controller = new RicochetAnimationController { Name = "RicAnim" };
        visual.AddChild(controller);
        _visual = visual;
        // Контроллер — ребёнок Visual, не сам Visual: каст ноды к
        // интерфейсу даёт null. Держим ссылку напрямую — иначе смерть/
        // рывок/хиты не доходят до анимаций.
        _animController = controller;
    }

    /// Замена визуала на модель Тарантула (15.12): как у Рикошета —
    /// инстанс Tarantul_Idle.fbx с TarantulAnimationController ребёнком.
    /// Публичен по аналогии со смоук-тестом Рикошета.
    public void SwapVisualToTarantul()
    {
        var old = _visual;
        var scene = GD.Load<PackedScene>("res://Objects/Models/Heroes/Tarantul/Tarantul_Idle.fbx");
        if (scene == null)
        {
            GD.PushError("Player: не загрузилась модель Тарантула — остаётся OMA");
            return;
        }
        var visual = scene.Instantiate<Node3D>();
        visual.Name = "Visual";
        visual.Transform = old.Transform;
        RemoveChild(old);
        old.QueueFree();
        AddChild(visual);
        var controller = new TarantulAnimationController { Name = "TarAnim" };
        visual.AddChild(controller);
        _visual = visual;
        _animController = controller;
    }

    /// Замена визуала на модель Элементалиста (15.12): как у Тарантула —
    /// инстанс «Elementalis_Standing Idle.fbx» (пробел в имени файла!) с
    /// ElementalistAnimationController ребёнком.
    public void SwapVisualToElementalist()
    {
        var old = _visual;
        var scene = GD.Load<PackedScene>("res://Objects/Models/Heroes/The Elementalist/Elementalis_Standing Idle.fbx");
        if (scene == null)
        {
            GD.PushError("Player: не загрузилась модель Элементалиста — остаётся OMA");
            return;
        }
        var visual = scene.Instantiate<Node3D>();
        visual.Name = "Visual";
        visual.Transform = old.Transform;
        RemoveChild(old);
        old.QueueFree();
        AddChild(visual);
        var controller = new ElementalistAnimationController { Name = "ElemAnim" };
        visual.AddChild(controller);
        _visual = visual;
        _animController = controller;
    }

    public override void _PhysicsProcess(double delta)
    {
        double now = GameManager.Instance?.GameTime ?? 0.0;
        if (now < _burnUntil && _burnDps > 0f)
        {
            _burnTickLeft -= (float)delta;
            if (_burnTickLeft <= 0f)
            {
                _burnTickLeft = BurnTickSec;
                TakeDamages(DamageInfo.Auto("enemy_burning", _burnDps * BurnTickSec,
                    DamageType.Fire).AsPeriodic(), _burnAttacker);
            }
        }
        else if (_burnUntil > 0.0)
        {
            _burnUntil = 0.0;
            _burnDps = 0f;
            _burnAttacker = null;
        }

        Vector3 velocity = Velocity;

        if (!IsOnFloor())
            velocity.Y -= gravity * (float)delta;

        Vector2 inputDir = IsMicroStunned ? Vector2.Zero : Input.GetVector("left", "right", "up", "down");
        Vector3 direction = (Transform.Basis * new Vector3(inputDir.X, 0, inputDir.Y)).Normalized();
        // M8.2: абсолютная база × (1 + % скорости) — обе величины статы.
        // Замедление от врагов (матрица 20.12) домножается сверху —
        // дебафф режет итог, не трогая статы (чистый множитель).
        float speed = CurrentMoveSpeed * SlowFactor;

        // Толчок от врага (Таран/Неудержимый): гасим по таймеру, чтобы
        // вернуть управление даже если враг не попал повторно.
        if (_externalPushLeft > 0f)
        {
            _externalPushLeft -= (float)delta;
            if (_externalPushLeft <= 0f) ExternalVelocity = Vector3.Zero;
        }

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
            // Клипы есть: покачка/крен не нужны (есть в анимациях).
            // Ориентацию визуала задаёт HeroAnimationController (к цели
            // с гистерезисом) — здесь ничего не трогаем.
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

    /// M8.2: уклонение (кап 80 %) → броня (% по таблице, кап 50 %)
    /// → щит → HP. Порядок зафиксирован с владельцем 16.10.
    /// attacker — кто бил (для проков «чутья» Тарантула: контрудар,
    /// запутывание); null — выжигание/урон без источника-врага.
    public void TakeDamages(DamageInfo info, Enemy attacker = null)
    {
        if (Invulnerable) return; // рывок: супергерой проходит сквозь орду

        if (GD.Randf() < DefenseMath.EffectiveDodge(Stats.Final(StatType.Dodge)))
        {
            GameEvents.RaisePlayerDodged(attacker); // 2-7: проки на уклонении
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

    private bool _dying;

    private async void Die()
    {
        if (_dying) return;
        _dying = true;
        _animController?.PlayDeath(); // defeat играет поверх паузы дерева
        GetTree().Paused = true;
        GD.Print("Герой пал. Перезапуск забега...");
        GameEvents.RaisePlayerDied(); // телеметрия: минута смерти (M3)
        RunState.Reset(); // M4: смерть = новый забег с 1-го уровня цепочки
        await ToSignal(GetTree().CreateTimer(2.0), SceneTreeTimer.SignalName.Timeout);
        GetTree().Paused = false;
        _gameManager?.ReloadScene();
    }
}
