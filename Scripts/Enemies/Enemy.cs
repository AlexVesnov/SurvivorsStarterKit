using Godot;
using System.Collections.Generic;
using SuperheroSurvivors.Core;
using SuperheroSurvivors.Diagnostics;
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

    /// InstanceId босса, призвавшего этого миньона; 0 — обычный спавн.
    /// Нужен отдельному лимиту живых призывов на каждого владельца.
    public ulong SummonedByInstanceId { get; set; }

    /// Ауры Стукачей хранятся по InstanceId владельца. Несколько источников
    /// не складываются: применяется наибольший бонус; уход/смерть владельца
    /// удаляет только его запись.
    private readonly Dictionary<ulong, (float SpeedFraction, int Armor)> _wardenAuras = new();
    private int _armorBeforeWarden;
    private float WardenSpeedMultiplier { get; set; } = 1f;

    public void SetWardenAura(ulong ownerId, float speedFraction, int armorBonus)
    {
        _wardenAuras[ownerId] = (Mathf.Max(0f, speedFraction), Mathf.Max(0, armorBonus));
        RecalculateWardenAura();
    }

    public void RemoveWardenAura(ulong ownerId)
    {
        if (_wardenAuras.Remove(ownerId)) RecalculateWardenAura();
    }

    private void RecalculateWardenAura()
    {
        float speed = 0f;
        int armor = 0;
        foreach (var aura in _wardenAuras.Values)
        {
            speed = Mathf.Max(speed, aura.SpeedFraction);
            armor = Mathf.Max(armor, aura.Armor);
        }
        WardenSpeedMultiplier = 1f + speed;
        Armor = _armorBeforeWarden + armor;
    }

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
    public float Lifepoints { get; set; } = 10f;

    /// Прирост HP за уровень игрока (матрица владельца 28.10):
    /// HP = (Lifepoints + HpPerPlayerLevel × уровень) × сложность × enrage.
    /// −1 = legacy-путь (HordeHpPerMinute + кривые уровня блока).
    /// Задаёт орда; элита/мини-боссы/боссы считают HP своими формулами.
    [Export]
    public float HpPerPlayerLevel { get; set; } = -1f;

    /// Прирост УРОНА за уровень игрока (калибровка врагов 20.12, орда):
    /// урон = (Damages + DamagePerPlayerLevel × уровень) × сложность ×
    /// enrage-бонус. Прогрессия предложена балансиром: лёгкое «касание»
    /// +0,3, средний ближний +0,4–0,5, дальнобой +0,5–0,8 за уровень.
    /// 0 = без роста (элиты матрицы — плоский урон); −1 = legacy-путь
    /// (HordeDamagePerMinute по времени уровня).
    [Export]
    public float DamagePerPlayerLevel { get; set; } = -1f;

    /// Дистанционное поведение (матрица 20.12, колонка «Поведение»):
    /// враг держит интервал [HoldMin; HoldMax] — внутри него стоит и
    /// атакует, дальше HoldMax подходит, ближе HoldMin отходит обычным
    /// движением назад (лицом к герою). Оба 0 = преследование вплотную.
    /// HoldMax 0 + HoldMin > 0 = «идёт к герою, но отступает ближе min»
    /// (Осадник: отступает при < 8 м).
    [Export] public float HoldMinMeters { get; set; } = 0f;
    [Export] public float HoldMaxMeters { get; set; } = 0f;

    /// Разгон (Неудержимый, матрица 20.12): +AccelerationPerSec м/с каждую
    /// секунду жизни, потолок MaxSpeedMeters. Сброс при стане и сильном
    /// отбросе. 0 = постоянная MovementSpeed.
    [Export] public float AccelerationPerSec { get; set; } = 0f;
    [Export] public float MaxSpeedMeters { get; set; } = 0f;

    /// Летун (Боевой тяжёлый дрон, Летяга): иммунитет к замедлениям —
    /// статус Slowed не накладывается.
    [Export] public bool ImmuneToSlow { get; set; }

    /// Контактный эффект атаки: замедление ГЕРОЯ на % на секунды (Скачок
    /// −20%/2 с, Дубинка −20%/3 с). Не стакается — берётся максимум.
    [Export] public float ContactSlowPercent { get; set; } = 0f;
    [Export] public float ContactSlowDurationSec { get; set; } = 0f;

    /// Контактный толчок ГЕРОЯ на N метров в направлении взгляда врага
    /// (Таран, Неудержимый — отброс на 2 м).
    [Export] public float ContactPushMeters { get; set; } = 0f;

    /// Короткая блокировка обычного ввода героя (Крушитель — 0,25 с).
    /// Повторные наложения не складывают длительность.
    [Export] public float ContactMicroStunSec { get; set; } = 0f;

    /// Рывок любого врага с RushCooldownSec > 0: после готовности враг
    /// целенаправленно подходит до RushPursuitTimeoutSec, затем начинает замах
    /// даже вне trigger. После RushWindupSec цель фиксируется по текущей позиции
    /// героя и дальше не перенаводится. Траектория продолжается на
    /// RushOvershootMeters за цель или до стены. Урон — Damages ×
    /// RushDamageMultiplier. Общего cap дистанции нет.
    [Export] public float RushCooldownSec { get; set; } = 0f;
    [Export] public float RushWindupSec { get; set; } = 2f;
    [Export] public float RushPursuitTimeoutSec { get; set; } = 2f;
    [Export] public float RushSpeedMultiplier { get; set; } = 3f;
    [Export] public float RushOvershootMeters { get; set; } = EnemyAbilityMath.DefaultRushOvershootMeters;
    [Export] public float RushTriggerMeters { get; set; } = 12f;
    [Export] public float RushDamageMultiplier { get; set; } = 1f;

    /// Кольцо спавна своё (матрица 20.12, «Радиус появления от героя»):
    /// дистанция — случайное ЦЕЛОЕ из интервала. Оба 0 = глобальное
    /// кольцо 10–18 м (EnemyManager).
    [Export] public float SpawnRadiusMinMeters { get; set; } = 0f;
    [Export] public float SpawnRadiusMaxMeters { get; set; } = 0f;

    /// «Появление ордой» (матрица 20.12): сколько врагов этого типа
    /// спавнится за тик на каждой сложности (индекс 0..4). Пусто/1 —
    /// по одному. Шанс орды — отдельная настройка позже (баланс).
    [Export]
    public Godot.Collections.Array<int> GroupSizesByDifficulty { get; set; } = new() { 1, 1, 1, 1, 1 };

    /// Расстояние атаки, м (матрица 20.12): ближний 2 м, Дубинка/Палач 3 м.
    /// −1 = дефолт 1,5 м (контакт), 0 = никогда не атакует (Стукач).
    /// RangedEnemy игнорирует поле: досягаемость = KeepMaxMeters.
    [Export] public float AttackRangeOverrideMeters { get; set; } = -1f;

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
    public float MaxLifepoints { get; private set; } = 10f;
    protected float HealthFraction => MaxLifepoints > 0f ? Lifepoints / MaxLifepoints : 1f;

    /// «Появление ордой» (матрица 20.12): размер группы на сложности
    /// (индекс 0..4). Пусто/некорректный индекс — по одному.
    public int GroupSizeFor(int difficultyIndex)
        => GroupSizesByDifficulty != null && difficultyIndex >= 0 && difficultyIndex < GroupSizesByDifficulty.Count
            ? Mathf.Max(1, GroupSizesByDifficulty[difficultyIndex])
            : 1;

    /// Резист к стану 0..1 (элиты, аффиксы): длительность Stunned × (1 − резист).
    public float StunResist { get; set; } = 0f;

    /// Множитель исходящего урона — общие HP/timer-фазы боссов.
    public float OutgoingDamageMultiplier { get; set; } = 1f;

    /// Уникальные фазы и командирские ауры не перезаписывают общие фазы:
    /// сначала база + сильнейший flat-бонус ауры, затем все множители.
    protected float SpecialOutgoingDamageMultiplier { get; set; } = 1f;
    private readonly Dictionary<ulong, float> _damageAuras = new();
    public float OutgoingDamageBonus { get; private set; }

    public void SetDamageAura(ulong ownerId, float damageBonus)
    {
        _damageAuras[ownerId] = Mathf.Max(0f, damageBonus);
        RecalculateDamageAuras();
    }

    public void RemoveDamageAura(ulong ownerId)
    {
        if (_damageAuras.Remove(ownerId)) RecalculateDamageAuras();
    }

    private void RecalculateDamageAuras()
    {
        float bonus = 0f;
        foreach (float value in _damageAuras.Values) bonus = Mathf.Max(bonus, value);
        OutgoingDamageBonus = bonus;
    }

    /// Единая точка исходящего урона: контакт, рывки, снаряды и спецатаки.
    public float ResolveOutgoingDamage(float baseDamage)
        => EnemyAbilityMath.OutgoingDamage(baseDamage, OutgoingDamageBonus,
            OutgoingDamageMultiplier, SpecialOutgoingDamageMultiplier, WeakenFactor);

    /// Настройки уникальных фаз. Базовый кулдаун берётся из AttackCooldown,
    /// затем применяются явный интервал специальной фазы и множитель темпа.
    protected float SpecialMoveSpeedMultiplier { get; set; } = 1f;
    protected float SpecialAttackRateMultiplier { get; set; } = 1f;
    protected float SpecialAttackIntervalSec { get; set; } = -1f;

    /// Специальная атака может заменить обычное движение и удар на этот тик.
    /// Транспорт MoveAndSlide, отброс и фиксация высоты остаются общими.
    protected virtual bool TryOverrideMovementAndAttack(out Vector3 planarVelocity)
    {
        planarVelocity = Vector3.Zero;
        return false;
    }

    /// Манекен стенда test_arena: стоит и не атакует, принимает урон.
    public bool Mannequin { get; set; }

    /// Сундук гарантированно падает с этого врага (M4): мини-босс уровня,
    /// разносчик enrage, маркированная цель задачи. Орда/элита — шанс,
    /// его кидает GameManager по данным ScalingModel.
    public bool DropsChest { get; set; }

    /// Фазовые мутации (M3) — задаёт спавнер из ScalingModel. HP-пороги
    /// последовательны, timer-only события независимы; каждая запись — однократно.
    public IReadOnlyList<BossPhaseData> Phases => _phases;
    private readonly List<BossPhaseData> _phases = new();

    private double _fightSec;        // сколько секунд враг живёт в бою (для фаз по таймеру)
    private readonly HashSet<int> _triggeredPhases = new();
    private readonly List<int> _duePhases = new();
    private float _hpPhaseDamageMultiplier = 1f;
    private float _timerDamageMultiplier = 1f;
    public void SetupMaxLifepoints() => MaxLifepoints = Lifepoints;

    public void SetPhases(IEnumerable<BossPhaseData> phases)
    {
        _phases.Clear();
        if (phases != null) _phases.AddRange(phases);
        _triggeredPhases.Clear();
        _duePhases.Clear();
        _fightSec = 0;
        _hpPhaseDamageMultiplier = 1f;
        _timerDamageMultiplier = 1f;
        OutgoingDamageMultiplier = 1f;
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

    // Poisoned/Bleeding (14.12, апгрейды Рикошета): те же DoT-правила,
    // что у горения — отдельные окна, чтобы статусы мирно сосуществовали.
    private const float PoisonDpsPerStack = 1.5f;
    private const float BleedDpsPerStack = 1f;
    private float _poisonDps;
    private double _poisonUntil;
    private float _poisonTickLeft;
    private float _bleedDps;
    private double _bleedUntil;
    private float _bleedTickLeft;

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
    /// соприкасались) — ужали до визуального контакта. Матрица 20.12:
    /// переопределение через AttackRangeOverrideMeters (2/3 м, 0 = мирный).
    /// RangedEnemy переопределяет: стрельба по герою в зоне досягаемости снаряда.
    protected virtual float AttackRangeMeters => AttackRangeOverrideMeters >= 0f
        ? AttackRangeOverrideMeters
        : 1.5f;

    protected bool IsPlayerInAttackRange
        => (_gameManager.Player.GlobalPosition - GlobalPosition).Length() <= AttackRangeMeters;

    /// Направление движения к герою (единичный вектор, длиной ≤ 1).
    /// Базовая реализация — преследование вплотную ИЛИ поведение «держит
    /// дистанцию в интервале» (матрица 20.12): внутри [HoldMin; HoldMax]
    /// стоит, дальше HoldMax подходит, ближе HoldMin отходит лицом к герою.
    /// RangedEnemy держит своё кольцо стоп-энд-гоу.
    protected virtual Vector3 GetMoveDirection(Vector3 toPlayer)
    {
        float d = toPlayer.Length();
        Vector3 dir = d > 0.01f ? toPlayer / d : Vector3.Right;
        if (HoldMinMeters <= 0f && HoldMaxMeters <= 0f) return dir; // преследование
        if (d < HoldMinMeters) return -dir;                         // отход до min + 2
        if (HoldMaxMeters > 0f && d > HoldMaxMeters) return dir;    // подход
        return Vector3.Zero;                                        // в интервале — стоим
    }

    // ── Единый рывок: Скачок/Таран/Бастион/Осадник и будущие префабы ─────
    private enum RushState { None, Windup, Dashing }
    private RushState _rushState;
    private double _rushReadyAt; // _Ready: GameTime + 2 с после спавна
    private double _rushStateStartedAt;
    private Vector3 _rushDir;          // направление на точку старта рывка
    private float _rushLen;            // дистанция до цели + настраиваемый запас
    private float _rushTravelled;
    private bool _rushHitDone;         // один удар за рывок
    private EnemyTelegraph _rushTelegraph;
    private uint _rushBaseCollisionMask;

    /// Текущая скорость движения с учётом разгона (Неудержимый):
    /// стартует с MovementSpeed, +AccelerationPerSec м/с², потолок
    /// MaxSpeedMeters; сброс при стане и сильном отбросе.
    private float _currentSpeed;

    /// Один тик рывка: возвращает вектор скорости рывка или null —
    /// рывок неактивен (обычное движение из базы).
    private Vector3? RushTick(double delta, double now, float distanceToPlayer)
    {
        if (RushCooldownSec <= 0f) return null;

        switch (_rushState)
        {
            case RushState.None:
            {
                var intent = EnemyAbilityMath.ResolveRushIntent(now, _rushReadyAt,
                    distanceToPlayer, AttackRangeMeters, RushTriggerMeters,
                    RushPursuitTimeoutSec);
                if (intent == EnemyAbilityMath.RushMovementIntent.Normal)
                    return null; // кулдаун/вплотную: обычное поведение

                Vector3 target = _gameManager.Player.GlobalPosition;
                if (intent == EnemyAbilityMath.RushMovementIntent.Pursue)
                {
                    // Пока рывок готов, кольцо Hold/Keep и stop-and-go не должны
                    // уводить врага от цели или бесконечно откладывать способность.
                    Vector3 to = target - GlobalPosition;
                    to.Y = 0f;
                    float len = to.Length();
                    if (len <= 0.01f) return Vector3.Zero;
                    float pursuitSpeed = _currentSpeed * SpecialMoveSpeedMultiplier
                        * WardenSpeedMultiplier * EnrageSpeedMultiplier(delta) * SlowFactor();
                    return to / len * pursuitSpeed;
                }

                // Timeout тоже приводит сюда: замах начинается с фактической
                // дистанции, поэтому постоянный отход героя не блокирует рывок.
                _rushState = RushState.Windup;
                _rushStateStartedAt = now;
                _rushTelegraph = EnemyTelegraph.Line(GetTree().CurrentScene ?? (Node)GetTree().Root,
                    GlobalPosition, target, 0.65f, 0f, new Color(1f, 0.28f, 0.12f, 0.3f));
                return Vector3.Zero; // зарядка началась — стоим
            }

            case RushState.Windup:
            {
                Vector3 target = _gameManager.Player.GlobalPosition;
                if (GodotObject.IsInstanceValid(_rushTelegraph))
                    _rushTelegraph.SetLine(GlobalPosition, target, 0.65f,
                        new Color(1f, 0.28f, 0.12f, 0.3f));
                if (now - _rushStateStartedAt >= RushWindupSec)
                {
                    // Цель — позиция игрока В МОМЕНТ ФАКТИЧЕСКОГО СТАРТА.
                    // Во время броска ни цель, ни направление больше не меняются.
                    var to = target - GlobalPosition;
                    to.Y = 0f;
                    float len = to.Length();
                    _rushDir = len > 0.01f ? to / len : -GlobalTransform.Basis.Z;
                    _rushLen = EnemyAbilityMath.RushDistance(len, RushOvershootMeters);
                    _rushTravelled = 0f;
                    _rushHitDone = false;
                    _rushState = RushState.Dashing;
                    _rushBaseCollisionMask = CollisionMask;
                    CollisionMask = _rushBaseCollisionMask | 16; // высокий реквизит, слой 5
                    if (GodotObject.IsInstanceValid(_rushTelegraph))
                        _rushTelegraph.SetLine(GlobalPosition,
                            GlobalPosition + _rushDir * _rushLen, 0.65f,
                            new Color(1f, 0.16f, 0.08f, 0.22f));
                }
                return Vector3.Zero;
            }

            case RushState.Dashing:
            {
                float dashSpeed = _currentSpeed * SpecialMoveSpeedMultiplier * RushSpeedMultiplier
                                  * WardenSpeedMultiplier * SlowFactor() * EnrageSpeedMultiplier(delta);
                float remaining = Mathf.Max(0f, _rushLen - _rushTravelled);
                dashSpeed = Mathf.Min(dashSpeed, remaining / Mathf.Max((float)delta, 0.0001f));

                if (!_rushHitDone && distanceToPlayer <= 1.8f)
                {
                    _rushHitDone = true;
                    float damage = ResolveOutgoingDamage(Damages * RushDamageMultiplier);
                    _gameManager.Player.TakeDamages(
                        DamageInfo.Auto("enemy_rush", damage, DamageType.Kinetic), this);
                    ApplyContactEffects();
                }

                if (_rushTravelled >= _rushLen || remaining <= 0.0001f)
                {
                    FinishRush(now);
                    return Vector3.Zero;
                }
                return _rushDir * dashSpeed;
            }
        }
        return null;
    }

    private void FinishRush(double now)
    {
        _rushState = RushState.None;
        _rushReadyAt = now + RushCooldownSec;
        CollisionMask = _rushBaseCollisionMask;
        if (GodotObject.IsInstanceValid(_rushTelegraph)) _rushTelegraph.QueueFree();
        _rushTelegraph = null;
    }

    public override void _Ready()
    {
        _gameManager = GetNode<GameManager>("/root/GameManager");
        // Первый рывок — через две секунды ЖИЗНИ врага, а не через две
        // секунды уровня: поздний спавн не должен мгновенно срабатывать.
        _rushReadyAt = _gameManager.GameTime + 2.0;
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
        _currentSpeed = MovementSpeed;
        _armorBeforeWarden = Armor;
        AddToGroup("enemies");
        // Визуал (18.10): либо контроллер клипов (модели Tripo с ригом),
        // либо процедурный аниматор (безриговые: Рой, дрон, Голиаф), либо
        // ничего (старые KayKit-префабы). Оба опциональны, не падаем.
        _visualAnimator = GetNodeOrNull<EnemyVisualAnimator>("Visual");
        _animController = GetNodeOrNull<EnemyAnimationController>("Visual");
    }

    /// Текущий множитель скорости: до enrage — всегда 1. В enrage все враги
    /// плавно (EnrageSpeedRampSec) разгоняются к доле ТЕКУЩЕЙ скорости героя
    /// из StatBlock: выбранный герой и его speed-бонусы учитываются. Контактный
    /// SlowFactor исключён, иначе контроль героя замедлял бы и саму орду.
    /// Скорость enrage не отменяет стан и контроль самого врага.
    private float _speedMultiplier = 1f;

    private float EnrageSpeedMultiplier(double delta)
    {
        var gm = _gameManager;
        if (gm == null || gm.EnrageStage <= 0) return 1f;

        float heroSpeed = gm.Player != null && GodotObject.IsInstanceValid(gm.Player)
            ? gm.Player.CurrentMoveSpeed : 5f;
        float target = ScalingMath.EnrageSpeedMultiplier(gm.EnrageSpeedFraction, heroSpeed, MovementSpeed);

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
        float damage = ResolveOutgoingDamage(Damages);
        _gameManager.Player.TakeDamages(DamageInfo.Auto("enemy", damage, DamageType.Kinetic), this);
        ApplyContactEffects();
        // Визуал атаки: клип у ригованных, кодовый выпад у безриговых;
        // RangedEnemy базу не зовёт и не выпадает.
        if (_animController != null) _animController.PlayAttack();
        else _visualAnimator?.OnParentAttack();
    }

    /// Контактные эффекты атаки/рывка (матрица 20.12): замедление героя
    /// (Скачок/Дубинка — берётся максимум, не стакается) и отброс героя
    /// (Таран/Неудержимый — толчок по направлению взгляда врага).
    private void ApplyContactEffects()
    {
        var player = _gameManager.Player;
        if (ContactSlowPercent > 0f)
            player.ApplySlow(ContactSlowPercent, ContactSlowDurationSec);
        if (ContactMicroStunSec > 0f)
            player.ApplyMicroStun(ContactMicroStunSec);
        if (ContactPushMeters > 0f)
        {
            var push = -GlobalTransform.Basis.Z; // взгляд врага (LookAt к герою)
            // 0,3 с на долёт 2 м — короткий рывок, не прерывающий управление.
            player.ApplyExternalPush(push * (ContactPushMeters / 0.3f), 0.3f);
        }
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

            // Разгон (Неудержимый): течёт, пока жив и не оглушен.
            if (AccelerationPerSec > 0f)
            {
                float cap = MaxSpeedMeters > 0f ? MaxSpeedMeters : MovementSpeed;
                _currentSpeed = Mathf.Min(cap, _currentSpeed + AccelerationPerSec * (float)delta);
            }

            if (TryOverrideMovementAndAttack(out Vector3 specialVelocity))
            {
                planar = specialVelocity + SeparationPush;
            }
            else
            {
                Vector3? rush = RushTick(delta, _gameManager.GameTime, toPlayer.Length());
                if (rush.HasValue)
                {
                    // Рывок целиком заменяет обычное движение (включая стояние
                    // на зарядке): планарная скорость = скорость броска.
                    planar = rush.Value + SeparationPush;
                }
                else
                {
                    planar = _currentSpeed * SpecialMoveSpeedMultiplier * WardenSpeedMultiplier
                        * EnrageSpeedMultiplier(delta) * SlowFactor() * GetMoveDirection(toPlayer) + SeparationPush;

                    if (_attackCooldown.TimeLeft <= 0 && IsPlayerInAttackRange)
                    {
                        // Явный интервал спецфазы побеждает базу; общий множитель
                        // темпа и вражеское замедление атаки применяются поверх.
                        _attackCooldown.Start(EnemyAbilityMath.AttackInterval(_baseAttackWait,
                            SpecialAttackIntervalSec, SpecialAttackRateMultiplier, AttackSlowFactor));
                        PerformAttack();
                    }
                }
            }
        }
        SeparationPush = Vector3.Zero;

        if (IsQueuedForDeletion()) return;

        // Отброс от оружия: импульс движения с затуханием, не стакается бесконечно.
        if (_knockback.LengthSquared() > 0.0004f)
        {
            planar += _knockback;
            _knockback = _knockback.MoveToward(Vector3.Zero, ScalingMath.KnockbackDecayPerSec * (float)delta);
        }

        // Транспорт движения — как у героя (19.10): CharacterBody3D +
        // Velocity + MoveAndSlide. Телепорт GlobalPosition из AnimatableBody3D
        // у скиннинговых Tripo-моделей давал «полупрозрачный силуэт-дубль»:
        // корень прыгал в физтике, скелет/рендер жили по своим тикам.
        Velocity = new Vector3(planar.X, 0f, planar.Z);
        Vector3 beforeMove = GlobalPosition;
        MoveAndSlide();
        if (_rushState == RushState.Dashing)
        {
            Vector3 actualStep = GlobalPosition - beforeMove;
            actualStep.Y = 0f;
            _rushTravelled += actualStep.Length();

            // Игрок и орда не являются стеной. Пол тоже нельзя считать стеной:
            // GroundCollider пересекается со сферой врага на сотые метра, поэтому
            // прежняя проверка «любой другой collider» обрывала рывок ещё в кадре
            // Windup→Dashing, когда скорость ещё нулевая и движения не было.
            // Завершаем только на встречной поверхности: нормаль стены направлена
            // против _rushDir, а нормаль пола перпендикулярна планарному броску.
            bool hardCollision = false;
            for (int i = 0; i < GetSlideCollisionCount(); i++)
            {
                var collision = GetSlideCollision(i);
                var collider = collision.GetCollider();
                if (collider is Player || collider is Enemy) continue;
                if (!EnemyAbilityMath.IsRushBlockingContact(collision.GetNormal().Dot(_rushDir)))
                    continue; // пол, потолок или касательный контакт
                hardCollision = true;
                break;
            }
            if (hardCollision || _rushTravelled >= _rushLen - 0.001f)
            {
                FinishRush(_gameManager.GameTime);
                Velocity = Vector3.Zero;
            }
        }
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
                TakeDamages(DamageInfo.Auto("burning", _burnDps * BurnTickSec, DamageType.Fire).AsPeriodic());
            }
        }

        // Яд/кровотечение: те же правила, что у горения (тик 0,5 с,
        // реапликей берётся максимум стаков и продлевается время).
        if (_poisonUntil > _gameManager.GameTime)
        {
            _poisonTickLeft -= (float)delta;
            if (_poisonTickLeft <= 0f)
            {
                _poisonTickLeft = BurnTickSec;
                TakeDamages(DamageInfo.Auto("poisoned", _poisonDps * BurnTickSec, DamageType.Tech).AsPeriodic());
            }
        }
        if (_bleedUntil > _gameManager.GameTime)
        {
            _bleedTickLeft -= (float)delta;
            if (_bleedTickLeft <= 0f)
            {
                _bleedTickLeft = BurnTickSec;
                TakeDamages(DamageInfo.Auto("bleeding", _bleedDps * BurnTickSec, DamageType.Kinetic).AsPeriodic());
            }
        }

        if (!stunned && GlobalPosition.DistanceSquaredTo(_gameManager.Player.GlobalPosition) > 0.01f)
            LookAt(_gameManager.Player.GlobalPosition, Vector3.Up, true);

        TickPhases(delta);
    }

    /// Фазы босса/мини-босса (M3): HP-пороги и таймеры независимы.
    /// На входе в фазу: множитель урона, призыв с явным владельцем, телеграф.
    private void TickPhases(double delta)
    {
        if (_phases.Count == 0) return;
        _fightSec += delta;

        float hpFraction = MaxLifepoints > 0 ? (float)Lifepoints / MaxLifepoints : 1f;
        ScalingMath.CollectDueBossPhases(hpFraction, _fightSec, PhaseThresholds(),
            _triggeredPhases, _duePhases);
        foreach (int index in _duePhases)
        {
            var phase = _phases[index];
            if (phase.HpFraction > 0f) _hpPhaseDamageMultiplier = phase.DamageMultiplier;
            else _timerDamageMultiplier *= phase.DamageMultiplier;
            OutgoingDamageMultiplier = ScalingMath.BossOutgoingDamage(
                _hpPhaseDamageMultiplier, _timerDamageMultiplier);
            GameEvents.RaiseEnemyPhaseChanged(this, phase.DisplayName, GlobalPosition, phase.SummonCount);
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
    /// читаемым; тяжёлые классы дополнительно резистят (ScalingModel). Для
    /// одиночного импульса выше 8 кап поднимается до него: заявленные метры
    /// не обрезаются, а защита действует именно против суммирования ударов.
    public const float KnockbackSpeedMax = 8f;

    public void ApplyKnockback(Vector3 impulse)
    {
        if (impulse.LengthSquared() < 0.0001f) return;
        // Сброс разгона (Неудержимый): сильный отброс роняет набранную скорость.
        if (AccelerationPerSec > 0f) _currentSpeed = MovementSpeed;
        float resist = _gameManager?.Scaling != null
            ? _gameManager.Scaling.KnockbackResistFor(Class)
            : 0f;
        Vector3 resisted = impulse.Normalized()
            * ScalingMath.ResistedKnockback(impulse.Length(), resist);
        _knockback += resisted;
        float cap = ScalingMath.KnockbackAccumulationCap(resisted.Length(), KnockbackSpeedMax);
        _knockback = _knockback.LimitLength(cap);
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
                // Сброс разгона (Неудержимый): стан обнуляет набранную скорость.
                _currentSpeed = MovementSpeed;
                break;
            case StatusType.Slowed:
                if (ImmuneToSlow) break; // летуны не замедляются
                float strength = Mathf.Min(SlowCap, SlowPerStack * status.Stacks);
                _slowPercent = ScalingMath.MergeStrongestTimedEffect(_slowPercent, _slowUntil,
                    strength, status.DurationSec, now, out _slowUntil);
                break;
            case StatusType.Poisoned:
                _poisonDps = Mathf.Max(_poisonDps, status.Stacks * PoisonDpsPerStack);
                _poisonUntil = Mathf.Max(_poisonUntil, now + status.DurationSec);
                break;
            case StatusType.Bleeding:
                _bleedDps = Mathf.Max(_bleedDps, status.Stacks * BleedDpsPerStack);
                _bleedUntil = Mathf.Max(_bleedUntil, now + status.DurationSec);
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
        StatusType.Poisoned => _poisonUntil > _gameManager.GameTime,
        StatusType.Bleeding => _bleedUntil > _gameManager.GameTime,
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
            case StatusType.Poisoned:
                _poisonUntil = 0;
                _poisonDps = 0;
                break;
            case StatusType.Bleeding:
                _bleedUntil = 0;
                _bleedDps = 0;
                break;
        }
    }

    protected bool IsStunned() => _stunUntil > _gameManager.GameTime;

    /// Множитель скорости движения от Slowed (1 = не замедлен).
    private float SlowFactor()
        => !ImmuneToSlow && _slowUntil > _gameManager.GameTime ? 1f - _slowPercent : 1f;

    public DamageResult TakeDamages(DamageInfo info)
    {
        // Kill-once: повторное попадание по умирающей ноде возвращает явный
        // ignored/zero result и не создаёт второй лут или событие смерти.
        if (_dead) return DamageResult.IgnoredHit(info);

        var result = EnemyDamageMath.Resolve(info, Lifepoints,
            VulnerablePercent, MarkedPercent, Armor);
        if (result.Ignored) return result;
        if (PerfCounters.Enabled) PerfCounters.Hits++;

        if (!PerfCounters.SuppressDecorativeFx)
            _damageParticles.Restart();
        foreach (var status in info.Statuses)
            ApplyStatus(status);

        // Классовый AutoResist больше не участвует: остаются явная броня,
        // Vulnerable/Marked, контроль-резисты и специальные защиты.
        Lifepoints = Mathf.Max(0f, Lifepoints - result.ActualHpRemoved);
        GameEvents.RaiseEnemyDamaged(this, result);

        if (!result.Killed)
        {
            _animController?.PlayHit();
            return result;
        }

        // Флаг ставим ДО событий: реентерабельный прок из подписчика не сможет
        // повторно убить врага или выдать награду.
        _dead = true;
        CancelPendingActions();
        GameEvents.RaiseEnemyDied(this, result);
        _gameManager.OnEnemyKilled(this);
        StartDeathAndFree();
        return result;
    }

    /// Отмена отложенных действий наследника сразу при смерти. Уже созданные
    /// снаряды не удаляются; новые выстрелы из мёртвой ноды запрещены.
    protected virtual void CancelPendingActions()
    {
        if (GodotObject.IsInstanceValid(_rushTelegraph)) _rushTelegraph.QueueFree();
        _rushTelegraph = null;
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
