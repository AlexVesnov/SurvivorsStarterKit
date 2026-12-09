using Godot;
using System.Collections.Generic;
using SuperheroSurvivors.Core;
using SuperheroSurvivors.Enemies;

public partial class Enemy : CharacterBody3D
{
    /// Класс назначает EnemyManager при спавне. Нужен врагу для
    /// приоритета комбо: боссы получают урон комбо в первую очередь.
    [Export]
    public EnemyClass Class { get; set; } = EnemyClass.Minion;

    /// Приоритет цели для комбо. Больше = важнее: комбо с лимитом целей
    /// бьёт сначала по высокоприоритетным (решение владельца: боссы и
    /// элиты — в первую очередь, орда — по остаточному принципу).
    /// Значение = числовой класс: Boss (100) выше любого обычного;
    /// в M3 элиты/мини-боссы займут промежуточные значения.
    public int ComboPriority => (int)Class;

    /// Вне лимита целей комбо, начиная с этого приоритета: мини-боссы/боссы
    /// ВСЕГДА получают урон комбо, лимит MaxTargets считает только орду
    /// (решение владельца, день 5). Диапазоны классов: 0–9 орда, 10–49 элита
    /// (M3, лимит действует), 50+ мини-боссы и выше (лимит не действует).
    public const int ComboLimitExemptPriority = 50;

    /// С этого приоритета казнь меняется со «смерти» на «доля макс. HP»
    /// (элита 20+, мини-боссы, боссы — решение дня 6, M3). Диапазон элиты
    /// расширен до 20–49: в орду добавлено 9 новых типов (28.10).
    public const int ExecuteResistPriority = 20;

    public bool IsComboLimitExempt => ComboPriority >= ComboLimitExemptPriority;

    [Export]
    public int Lifepoints { get; set; } = 10;

    /// Прирост HP за уровень игрока (матрица владельца 28.10):
    /// HP = (Lifepoints + HpPerPlayerLevel × уровень) × сложность × enrage.
    /// −1 = legacy-путь (HordeHpPerMinute + кривые уровня блока).
    /// Задаёт орда; элита/мини-боссы/боссы считают HP своими формулами.
    [Export]
    public float HpPerPlayerLevel { get; set; } = -1f;

    /// Монеты с врага (матрица владельца 28.10): >= 0 — столько монет
    /// падает всегда; −1 — старая схема ScalingModel (шанс CoinDropChanceHorde).
    [Export]
    public int GoldCoins { get; set; } = -1;

    /// Шанс сундука 0..1 (матрица владельца 28.10): >= 0 — свой шанс
    /// вместо ChestDropChanceHorde/Elite модели. −1 = модель.
    [Export]
    public float ChestChance { get; set; } = -1f;

    /// Макс. HP на момент спавна: казнь по элите/боссу снимает долю от
    /// максимума (M3), фазы босса считают пороги от максимума.
    /// Задаёт спавнер после всех множителей модели.
    public int MaxLifepoints { get; private set; } = 10;

    /// Резист к стану 0..1 (элиты, аффиксы): длительность Stunned × (1 − резист).
    public float StunResist { get; set; } = 0f;

    /// Множитель исходящего урона — фазовые мутации боссов перезаписывают.
    public float OutgoingDamageMultiplier { get; set; } = 1f;

    /// Манекен стенда test_arena: стоит и не атакует, принимает урон.
    public bool Mannequin { get; set; }

    /// Сундук гарантированно падает с этого врага (M4): мини-босс уровня,
    /// разносчик enrage, маркированная цель задачи. Орда/элита — шанс,
    /// его кидает GameManager по данным ScalingModel.
    public bool DropsChest { get; set; }

    /// Фазовые мутации (M3) — задаёт спавнер из ScalingModel, порядок = порядок
    /// срабатывания. Пусто = без фаз.
    public IReadOnlyList<BossPhaseData> Phases => _phases;
    private readonly List<BossPhaseData> _phases = new();

    private double _fightSec;        // сколько секунд враг живёт в бою (для фаз по таймеру)
    private int _phaseIndex;         // сколько порогов уже достигнуто
    public void SetupMaxLifepoints() => MaxLifepoints = Lifepoints;

    public void SetPhases(IEnumerable<BossPhaseData> phases)
    {
        _phases.Clear();
        if (phases != null) _phases.AddRange(phases);
        _phaseIndex = 0;
        _fightSec = 0;
        _phaseThresholds = null; // кэш порогов пересоберётся
    }

    [Export]
    public uint Damages { get; set; } = 2;

    /// Броня врага в единицах (M8.3, карточка) — % снижения входящего
    /// урона по таблице обратной прогрессии (DefenseMath, кап 50 %).
    /// У всей текущей орды 0 (решение владельца 16.10: броню врагам
    /// очень аккуратно, ниша — элиты/боссы-аффиксы) — поле заведено
    /// сейчас, чтобы аффиксы/боссы могли его включать без правок кода.
    [Export]
    public int Armor { get; set; } = 0;

    [Export]
    public float MovementSpeed = 4f;

    [Export]
    public int Experience { get; private set; } = 1;

    /// Внешний толчок от разделения орды. Задаёт EnemyManager, обнуляется каждый тик.
    public Vector3 SeparationPush;

    /// Плоскость пола, захваченная на спавне. Враги не летают, а вертикаль
    /// движения у нас нет (Velocity.Y = 0) — подбросить может только коллизия
    /// «сфера-сфера» при толкании орды. Без фиксации враги залезали друг
    /// на друга, а дроп (монеты/сундуки) спавнился в воздухе и не подбирался.
    private float _groundY;

    /// Импульс отталкивания от оружия (Knockback). Затухает в _PhysicsProcess.
    private Vector3 _knockback;

    // Burning (M1, первый статус): дот 1 урон/сек на стак, тик раз в 0,5 с.
    // Stunned (M2): движение и атака заморожены, горение тикает.
    // Marked — дальше по контенту, заявки приезжают через DamageInfo уже сейчас.
    private const float BurningDpsPerStack = 1f;
    private const float BurnTickSec = 0.5f;
    private float _burnDps;
    private double _burnUntil;
    private double _burnAppliedAt;   // когда последний раз подожгли — окно тайминг-бонуса
    private float _burnTickLeft;

    private double _stunUntil;

    /// Умер в этом кадре (плейтест 15.10): QueueFree() в конце кадра, а
    /// добивать «труп» могут ещё несколько снарядов — без флага каждый
    /// повторный вызов спавнил опыт/золото/сундук заново.
    private bool _dead;

    /// Труп в проигрывании смертного клипа/провала: коллизии в ноль,
    /// но нода ещё жива до free — таргетинг оружием такого не берёт
    /// (плейтест 19.10: герой «добивал» умирающую модель все ~3 с клипа).
    public bool IsDead => _dead;

    // Slowed (M6): замедление движения. Сила последнего (сильнейшего)
    // наложения: 10% × стаки, кэп 60%. Движение множится на (1 − сила).
    private const float SlowPerStack = 0.1f;
    private const float SlowCap = 0.6f;
    private double _slowUntil;
    private float _slowPercent;

    /// Визуал висящих статусов (06.12, заход по FX): лениво — только если
    /// статус реально повесили; владелец переключает эмиттеры каждый тик.
    private EnemyStatusFx _statusFx;

    // Vulnerable (M6.2): получает +% урона от всех источников. Эффект
    // короткой связки (2–3 удара) — пока заглушка до уникальных эффектов M6.3.
    private double _vulnUntil;
    private float _vulnPercent;
    public float VulnerablePercent => _vulnUntil > _gameManager.GameTime ? _vulnPercent : 0f;

    // Marked (M6.3, «Меткий выстрел» Дальнобоя): получает +% урона от
    // всех — отдельный статус от Vulnerable, правила той же формы.
    private double _markedUntil;
    private float _markedPercent;
    public float MarkedPercent => _markedUntil > _gameManager.GameTime ? _markedPercent : 0f;

    // Ослабление (M6.3, «Перекрестие» титановых клинков): наносит на −%
    // меньше урона игроку. Множится на OutgoingDamageMultiplier фаз.
    private double _weakenUntil;
    private float _weakenPercent;
    public float WeakenFactor => _weakenUntil > _gameManager.GameTime ? 1f - _weakenPercent : 1f;

    // Замедление атаки (M6.3, «Разрядник» электросабель): период ожидания
    // между атаками растёт на %, пока дебафф висит.
    private double _attackSlowUntil;
    private float _attackSlowPercent;
    public float AttackSlowFactor
        => _attackSlowUntil > _gameManager.GameTime ? 1f + _attackSlowPercent : 1f;
    private float _baseAttackWait; // базовый WaitTime таймера из сцены

    /// Прямое наложение Vulnerable (вне DamageInfo — финишер связки).
    public void ApplyVulnerable(float percent, double durationSec)
    {
        double now = _gameManager.GameTime;
        _vulnPercent = Mathf.Max(_vulnPercent, percent);
        _vulnUntil = Mathf.Max(_vulnUntil, now + durationSec);
    }

    /// Прямое наложение Marked (вне DamageInfo — финишер связки).
    public void ApplyMarked(float percent, double durationSec)
    {
        double now = _gameManager.GameTime;
        _markedPercent = Mathf.Max(_markedPercent, percent);
        _markedUntil = Mathf.Max(_markedUntil, now + durationSec);
    }

    /// Ослабление исходящего урона (финишер связки).
    public void ApplyWeaken(float percent, double durationSec)
    {
        double now = _gameManager.GameTime;
        _weakenPercent = Mathf.Max(_weakenPercent, percent);
        _weakenUntil = Mathf.Max(_weakenUntil, now + durationSec);
    }

    /// Замедление атаки (финишер связки).
    public void ApplyAttackSlow(float percent, double durationSec)
    {
        double now = _gameManager.GameTime;
        _attackSlowPercent = Mathf.Max(_attackSlowPercent, percent);
        _attackSlowUntil = Mathf.Max(_attackSlowUntil, now + durationSec);
    }

    protected GameManager _gameManager;
    private GpuParticles3D _damageParticles;
    protected Timer _attackCooldown;
    private EnemyVisualAnimator _visualAnimator;
    private EnemyAnimationController _animController;

    /// Дальность атаки. Базовая — контактный удар; плейтест 12.10: 2 м
    /// центр-к-центру читались как «урон без касания» (модели ещё не
    /// соприкасались) — ужали до визуального контакта. RangedEnemy
    /// переопределяет: стрельба по герою в зоне досягаемости снаряда.
    protected virtual float AttackRangeMeters => 1.5f;

    protected bool IsPlayerInAttackRange
        => (_gameManager.Player.GlobalPosition - GlobalPosition).Length() <= AttackRangeMeters;

    /// Направление движения к герою (единичный вектор, длиной ≤ 1).
    /// Базовая реализация — прямой преследование; RangedEnemy держит
    /// кольцо 8–12 м (решение владельца: не вплотную, но дойти можно).
    protected virtual Vector3 GetMoveDirection(Vector3 toPlayer) => toPlayer.LimitLength();

    public override void _Ready()
    {
        _gameManager = GetNode<GameManager>("/root/GameManager");
        _damageParticles = GetNode<GpuParticles3D>("DamageParticles");
        _attackCooldown = GetNode<Timer>("AttackCooldown");
        _baseAttackWait = Mathf.Max(0.05f, (float)_attackCooldown.WaitTime);
        // Первая атака после спавна — сразу по входу в зону досягаемости:
        // кулдаун (autostart в префабах) начинает тикать на спавне, и к
        // моменту подхода ренджей к дистанции стрельбы оставались секунды
        // простоя («приседали» в полосе атаки без выстрелов). Стопим таймер:
        // после первой атаки он стартует уже с базовым кулдауном.
        _attackCooldown.Stop();
        _groundY = GlobalPosition.Y;
        AddToGroup("enemies");
        // Визуал (18.10): либо контроллер клипов (модели Tripo с ригом),
        // либо процедурный аниматор (безриговые: Рой, дрон, Голиаф), либо
        // ничего (старые KayKit-префабы). Оба опциональны, не падаем.
        _visualAnimator = GetNodeOrNull<EnemyVisualAnimator>("Visual");
        _animController = GetNodeOrNull<EnemyAnimationController>("Visual");
    }

    /// Текущий множитель скорости: до enrage — всегда 1. В enrage все враги
    /// плавно (EnrageSpeedRampSec) разгоняются к доле БАЗОВОЙ скорости героя
    /// (M4.1, решение владельца 10.10: кайт энрейджа должен заканчиваться).
    /// Дробь от базы, не от текущей — апгрейды «Скорость +8%» остаются
    /// контр-пиком. Скорость не отменяет стан и контроль.
    private float _speedMultiplier = 1f;

    private float EnrageSpeedMultiplier(double delta)
    {
        var gm = _gameManager;
        if (gm == null || gm.EnrageStage <= 0) return 1f;

        float heroBase = gm.Player != null && GodotObject.IsInstanceValid(gm.Player) ? gm.Player.Speed : 5f;
        float target = ScalingMath.EnrageSpeedMultiplier(gm.EnrageSpeedFraction, heroBase, MovementSpeed);

        float rampSec = Mathf.Max(gm.Scaling?.EnrageSpeedRampSec ?? 12f, 0.5f);
        float step = Mathf.Abs(target - 1f) / rampSec * (float)delta;
        _speedMultiplier = Mathf.MoveToward(_speedMultiplier, target, step);
        return _speedMultiplier;
    }

    /// Атака при готовом кулдауне и герое в зоне. Базовая — контактный
    /// удар; RangedEnemy переопределяет: выстрел видимым снарядом.
    /// Фазовые мутации боссов крутят OutgoingDamageMultiplier.
    protected virtual void PerformAttack()
    {
        // Ослабление (M6.3, «Перекрестие»): на −% меньше урона игроку.
        float damage = Damages * OutgoingDamageMultiplier * WeakenFactor;
        _gameManager.Player.TakeDamages(DamageInfo.Auto("enemy", damage, DamageType.Kinetic));
        // Визуал атаки: клип у ригованных, кодовый выпад у безриговых;
        // RangedEnemy базу не зовёт и не выпадает.
        if (_animController != null) _animController.PlayAttack();
        else _visualAnimator?.OnParentAttack();
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_gameManager.Player == null) return;

        // Умирает: труп не двигается, не поворачивается и не тикает фазы —
        // его позицию/scale забирает твин смерти (StartDeathAndFree).
        if (_dead) return;

        UpdateStatusFx();

        // Манекен стенда: принимает урон, не двигается и не атакует.
        // Горение/затухание отброса/фазы тикают как обычно — стенд честный.
        if (Mannequin)
        {
            TickPhases(delta);
            return;
        }

        // Stunned: заморожены движение и атака. Горение и затухание отброса
        // продолжаются — стан не отменяет уже висящие эффекты.
        bool stunned = IsStunned();
        Vector3 planar = Vector3.Zero;
        if (!stunned)
        {
            Vector3 toPlayer = _gameManager.Player.GlobalPosition - GlobalPosition;
            planar = MovementSpeed * EnrageSpeedMultiplier(delta) * SlowFactor() * GetMoveDirection(toPlayer) + SeparationPush;

            if (_attackCooldown.TimeLeft <= 0 && IsPlayerInAttackRange)
            {
                // Замедление атаки (M6.3, «Разрядник»): растягиваем период,
                // пока дебафф висит. Динамически — Start(wait) на каждый цикл.
                _attackCooldown.Start(_baseAttackWait * AttackSlowFactor);
                PerformAttack();
            }
        }
        SeparationPush = Vector3.Zero;

        if (IsQueuedForDeletion()) return;

        // Отброс от оружия: импульс движения с затуханием, не стакается бесконечно.
        if (_knockback.LengthSquared() > 0.0004f)
        {
            planar += _knockback;
            _knockback = _knockback.MoveToward(Vector3.Zero, 10f * (float)delta);
        }

        // Транспорт движения — как у героя (19.10): CharacterBody3D +
        // Velocity + MoveAndSlide. Телепорт GlobalPosition из AnimatableBody3D
        // у скиннинговых Tripo-моделей давал «полупрозрачный силуэт-дубль»:
        // корень прыгал в физтике, скелет/рендер жили по своим тикам.
        Velocity = new Vector3(planar.X, 0f, planar.Z);
        MoveAndSlide();
        // Коллизия «сфера-сфера» при толкании орды подбрасывает врага
        // на голову другого; гравитации нет — без фиксации повисал бы в
        // воздухе (дроп монет/сундуков спавнился бы тоже в воздухе).
        if (!Mathf.IsEqualApprox(GlobalPosition.Y, _groundY, 0.001f))
            GlobalPosition = new Vector3(GlobalPosition.X, _groundY, GlobalPosition.Z);

        // Горение: тикает пока _burnUntil в будущем; реапликей берётся
        // максимум стаков и продлевается время.
        if (_burnUntil > _gameManager.GameTime)
        {
            _burnTickLeft -= (float)delta;
            if (_burnTickLeft <= 0f)
            {
                _burnTickLeft = BurnTickSec;
                TakeDamages(DamageInfo.Auto("burning", _burnDps * BurnTickSec, DamageType.Fire));
            }
        }

        if (!stunned && GlobalPosition.DistanceSquaredTo(_gameManager.Player.GlobalPosition) > 0.01f)
            LookAt(_gameManager.Player.GlobalPosition, Vector3.Up, true);

        TickPhases(delta);
    }

    /// Фазы босса/мини-босса (M3): пороги по доле HP и по таймеру боя,
    /// математика — ScalingMath.CurrentPhase. На входе в фазу: множитель
    /// урона, призыв (через событие, спавнит EnemyManager), телеграф.
    private void TickPhases(double delta)
    {
        if (_phases.Count == 0) return;
        _fightSec += delta;

        float hpFraction = MaxLifepoints > 0 ? (float)Lifepoints / MaxLifepoints : 1f;
        int reached = ScalingMath.CurrentPhase(hpFraction, _fightSec, PhaseThresholds());
        while (_phaseIndex < reached)
        {
            var phase = _phases[_phaseIndex];
            _phaseIndex++;
            OutgoingDamageMultiplier = phase.DamageMultiplier;
            GameEvents.RaiseEnemyPhaseChanged(phase.DisplayName, GlobalPosition, phase.SummonCount);
        }
    }

    /// Пороги фаз в виде кортежей для чистой математики (без Godot-ресурсов).
    private List<(float HpFraction, float AfterSec)> _phaseThresholds;

    private IReadOnlyList<(float HpFraction, float AfterSec)> PhaseThresholds()
    {
        _phaseThresholds ??= new List<(float, float)>(_phases.Count);
        if (_phaseThresholds.Count != _phases.Count)
        {
            _phaseThresholds.Clear();
            foreach (var p in _phases)
                _phaseThresholds.Add((p.HpFraction, p.AfterSec));
        }
        return _phaseThresholds;
    }

    /// Потолок суммарной скорости отброса, м/с (плейтест 16.10: дробь
    /// Мясорубки копила импульс по ~3 м/с за пеллету — десять попаданий
    /// волей уносили врага на десятки метров). Потолок держит «пинок»
    /// читаемым; тяжёлые классы дополнительно резистят (ScalingModel).
    public const float KnockbackSpeedMax = 8f;

    public void ApplyKnockback(Vector3 impulse)
    {
        if (impulse.LengthSquared() < 0.0001f) return;
        float resist = _gameManager?.Scaling != null
            ? _gameManager.Scaling.KnockbackResistFor(Class)
            : 0f;
        _knockback += impulse.Normalized()
            * ScalingMath.ResistedKnockback(impulse.Length(), resist);
        _knockback = _knockback.LimitLength(KnockbackSpeedMax);
    }

    /// Статусы из DamageInfo. Запросы HasStatus/ConsumeStatus — для
    /// комбо-детектора (M2): он читает состояние ДО удара способностью
    /// и решает про множитель/казнь, не залезая в приватные поля врага.
    public void ApplyStatus(StatusApplication status)
    {
        double now = _gameManager.GameTime;
        switch (status.Type)
        {
            case StatusType.Burning:
                _burnDps = Mathf.Max(_burnDps, status.Stacks * BurningDpsPerStack);
                _burnUntil = Mathf.Max(_burnUntil, now + status.DurationSec);
                _burnAppliedAt = now; // реапликей обновляет окно тайминг-бонуса
                break;
            case StatusType.Stunned:
                // Элиты резистят стан (M3): длительность × (1 − резист).
                _stunUntil = Mathf.Max(_stunUntil, now + status.DurationSec * (1f - StunResist));
                break;
            case StatusType.Slowed:
                _slowPercent = Mathf.Max(_slowPercent, Mathf.Min(SlowCap, SlowPerStack * status.Stacks));
                _slowUntil = Mathf.Max(_slowUntil, now + status.DurationSec);
                break;
        }
    }

    /// Обновление визуала висящих статусов (06.12): горение и замедление
    /// показываем частицами (EnemyStatusFx), узел — лениво, по факту статуса.
    private void UpdateStatusFx()
    {
        double now = _gameManager.GameTime;
        bool burning = _burnUntil > now;
        bool slowed = _slowUntil > now;
        if (!burning && !slowed)
        {
            _statusFx?.SetActive(false, false);
            return;
        }
        if (_statusFx == null || !GodotObject.IsInstanceValid(_statusFx))
        {
            _statusFx = new EnemyStatusFx();
            AddChild(_statusFx);
        }
        _statusFx.SetActive(burning, slowed);
    }

    public bool HasStatus(StatusType type) => type switch
    {
        StatusType.Burning => _burnUntil > _gameManager.GameTime,
        StatusType.Stunned => IsStunned(),
        StatusType.Slowed => _slowUntil > _gameManager.GameTime,
        StatusType.Vulnerable => _vulnUntil > _gameManager.GameTime,
        StatusType.Marked => _markedUntil > _gameManager.GameTime,
        _ => false,
    };

    /// Когда статус был применён в последний раз (игровое время).
    /// Для Burning — момент последнего поджога; нужно окну тайминг-бонуса.
    public double StatusAppliedAt(StatusType type) => type switch
    {
        StatusType.Burning => _burnAppliedAt,
        _ => 0,
    };

    /// Расход статуса эффектом комбо (детонация съедает Burning).
    public void ConsumeStatus(StatusType type)
    {
        switch (type)
        {
            case StatusType.Burning:
                _burnUntil = 0;
                _burnDps = 0;
                break;
            case StatusType.Stunned:
                _stunUntil = 0;
                break;
            case StatusType.Slowed:
                _slowUntil = 0;
                _slowPercent = 0f;
                break;
            case StatusType.Vulnerable:
                _vulnUntil = 0;
                _vulnPercent = 0f;
                break;
            case StatusType.Marked:
                _markedUntil = 0;
                _markedPercent = 0f;
                break;
        }
    }

    private bool IsStunned() => _stunUntil > _gameManager.GameTime;

    /// Множитель скорости движения от Slowed (1 = не замедлен).
    private float SlowFactor()
        => _slowUntil > _gameManager.GameTime ? 1f - _slowPercent : 1f;

    public void TakeDamages(DamageInfo info)
    {
        // Защита от повторной смерти в одном кадре (плейтест 15.10):
        // QueueFree() освобождает ноду в конце кадра, а несколько снарядов
        // Мясорубки/цепей попадают раньше — каждый «добивший» вызов
        // спавнил опыт/монетки/сундук повторно.
        if (_dead) return;

        _damageParticles.Restart();

        if (info.Statuses.Count > 0)
        {
            foreach (var status in info.Statuses)
                ApplyStatus(status);
        }

        // Полный путь входящего урона (M8.3, конвейер EnemyMath):
        // +% от Vulnerable/Marked → броня (единицы) → резист к автоатакам
        // (элиты/боссы по ScalingModel; способности IsAbility его игнорируют).
        // События несут уже срезанную сумму — аналитика видит фактический урон.
        float autoResist = !info.IsAbility && _gameManager?.Scaling != null
            ? _gameManager.Scaling.AutoResistFor(Class)
            : 0f;
        float amount = EnemyMath.IncomingDamage(info.Amount,
            VulnerablePercent, MarkedPercent, Armor, autoResist, info.IsAbility);
        var dealt = amount != info.Amount ? info.WithAmount(amount) : info;

        Lifepoints -= (int)amount;
        if (Lifepoints > 0)
        {
            GameEvents.RaiseEnemyDamaged(this, dealt);
            // Реакция на урон: клип Hit у ригованных (не перебивает атаку —
            // решает контроллер), безриговые дергаются процедурным твином
            // отдельных эффектов. Спам дроби фильтруется _oneShotPlaying.
            _animController?.PlayHit();
            return;
        }

        GameEvents.RaiseEnemyDamaged(this, dealt);
        GameEvents.RaiseEnemyDied(this, dealt);
        _gameManager.OnEnemyKilled(this);
        _dead = true;
        StartDeathAndFree();
    }

    /// Смерть (18.10, правка владельца 28.10): ригованные играют клип падения
    /// до конца, затем враг просто ИСЧЕЗАЕТ с арены — без «утопления» в пол
    /// (Brotato-провал вниз больше не используется: выглядело плохо).
    /// Предметы на костях (щит Тарана) отрываются и падают на арену отдельно.
    /// Безриговые исчезают сразу, без клипа. Коллизии в ноль СРАЗУ: снаряды
    /// и сепарация орды труп не замечают. События лута подняты до вызова —
    /// тайминг дропа/опыта не меняется.
    private void StartDeathAndFree()
    {
        CollisionLayer = 0;
        CollisionMask = 0;
        DetachBoneProps();

        float fallSec = 0f;
        if (_animController != null)
        {
            _animController.PlayDeath();
            fallSec = _animController.DeathClipLength;
        }

        var animator = _visualAnimator;
        if (animator == null && _animController == null)
        {
            QueueFree();
            return;
        }
        if (animator != null)
            animator.Dying = true; // скрипт отпускает Position

        var tween = CreateTween();
        if (fallSec > 0.05f)
            tween.TweenInterval(fallSec);
        tween.TweenCallback(Callable.From(QueueFree));
    }

    /// Предметы, прикреплённые к костям (BoneFollower3D: щит Тарана и
    /// будущие), при смерти носителя отрываются и падают на арену.
    private void DetachBoneProps()
    {
        foreach (var node in GetTree().GetNodesInGroup("bone_follower"))
        {
            if (node is Node follower && IsAncestorOf(follower)
                && follower.HasMethod("detach_and_drop"))
                follower.Call("detach_and_drop");
        }
    }
}
