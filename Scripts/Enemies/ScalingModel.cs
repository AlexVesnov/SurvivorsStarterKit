using Godot;

namespace SuperheroSurvivors.Enemies;

/// Матмодель прогрессии M3 — один .tres на игру (день 6: ScalingModel,
/// все кривые — данные, как ComboDefinition). Калибровка только здесь;
/// формулы — чистый ScalingMath (Core), тестируется без Godot.
///
/// Структура рана (решение владельца №1): цепочка уровней по 3–5 минут;
/// пока цепочки нет, levelTimeSec = GameTime всего забега — параметры
/// уровня (LevelDurationSec/EnrageStartSec) переживут переход на цепочку.
[GlobalClass]
public partial class ScalingModel : Resource
{
    // ── Орда ─────────────────────────────────────────────────────────────
    /// +доля базового HP за минуту уровня (линейно, Brotato-стиль).
    [Export] public float HordeHpPerMinute { get; set; } = 1.0f;
    /// +доля базового урона за минуту (медленнее HP — датамайн Brotato).
    [Export] public float HordeDamagePerMinute { get; set; } = 0.25f;
    [Export] public float SpawnIntervalStart { get; set; } = 1.0f;
    [Export] public float SpawnIntervalMin { get; set; } = 0.22f;
    /// Через сколько секунд интервал спавна уполовинится (мягкая кривая).
    [Export] public float SpawnIntervalHalvingSec { get; set; } = 45f;
    /// +N врагов за тик за каждую минуту уровня (float: 0.5 = вторая пачка
    /// со второй минуты). Потолок — SpawnBatchMax.
    [Export] public float SpawnBatchPerMinute { get; set; } = 1f;
    [Export] public int SpawnBatchMax { get; set; } = 4;

    // ── Ростер орды: пороги появления классов ────────────────────────────
    /// Обычная орда (плейтест 12.10): все типы должны быть на поле ЗАДОЛГО
    /// до enrage (180 с) — раньше пороги стояли у самого enrage/после.
    /// Шаг 45 с: миньоны → воины → лучники → маги.
    [Export] public float WarriorFromSec { get; set; } = 45f;
    [Export] public float ArcherFromSec { get; set; } = 90f;
    [Export] public float MageFromSec { get; set; } = 135f;

    // ── Элиты (класс 10–49) ──────────────────────────────────────────────
    /// Первая элита, секунды уровня. Дальше — каждые EliteIntervalSec.
    /// Плейтест 12.10: подвинуто раньше (150→90 / 90→60) — элита должна
    /// появляться до enrage (180 с), а не внутри него.
    [Export] public float EliteFirstAtSec { get; set; } = 90f;
    [Export] public float EliteIntervalSec { get; set; } = 60f;
    /// HP элиты = база × аффикс + уровень игрока × это (VS-автобаланс).
    [Export] public float EliteHpPerPlayerLevel { get; set; } = 12f;
    /// Множитель урона элиты поверх орды: удар элиты должен быть ощутим
    /// (плейтест M3: «элиты не пробивают»). 2 = ~35–45 на 3-й минуте.
    [Export] public float EliteDamageMultiplier { get; set; } = 2f;

    // ── Мини-босс (класс 50–99) ──────────────────────────────────────────
    [Export] public float MiniBossFirstAtSec { get; set; } = 240f;
    [Export] public float MiniBossIntervalSec { get; set; } = 300f;
    /// HP = уровень игрока × k (решение владельца).
    [Export] public float MiniBossHpPerPlayerLevel { get; set; } = 45f;
    /// Урон = база префаба + уровень игрока × k: цель «2–3 удара и смерть»
    /// против базовых 100 HP героя (плейтест M3).
    [Export] public float MiniBossDamagePerPlayerLevel { get; set; } = 4f;
    [Export] public Godot.Collections.Array<BossPhaseData> MiniBossPhases { get; set; } = new();

    // ── Супербосс (класс 100+) ───────────────────────────────────────────
    [Export] public float BossHpPerPlayerLevel { get; set; } = 120f;
    /// Множитель поверх k × уровень (кастомные боссы толще автобаланса).
    [Export] public float BossHpMultiplier { get; set; } = 1f;
    /// Урон = база префаба + уровень игрока × k (бьёт тяжелее мини-босса,
    /// фазовые мутации домножают).
    [Export] public float BossDamagePerPlayerLevel { get; set; } = 5f;
    [Export] public Godot.Collections.Array<BossPhaseData> BossPhases { get; set; } = new();

    // ── Enrage (решение владельца №2: вместо жёсткого таймера) ───────────
    /// Номинальная длина уровня — точка отсчёта enrage (~4-я минута).
    [Export] public float LevelDurationSec { get; set; } = 300f;
    /// Enrage начинается за минуту до конца уровня.
    [Export] public float EnrageLeadSec { get; set; } = 60f;
    /// Длительность одной ступени эскалации.
    [Export] public float EnrageStageSec { get; set; } = 30f;
    /// +доля HP орды за ступень (кривая после порога заметно круче).
    [Export] public float EnrageHpBonusPerStage { get; set; } = 1.0f;
    /// +доля урона орды за ступень.
    [Export] public float EnrageDamageBonusPerStage { get; set; } = 0.2f;
    /// Интервал спавна × это за ступень (<1 = чаще, 0.85 ≈ ×1.18 темпа).
    [Export] public float EnrageIntervalFactor { get; set; } = 0.85f;

    // ── M4: разносчики сундуков в enrage ────────────────────────────────
    /// Первый — через столько секунд после НАЧАЛА enrage (3:45 при enrage
    /// 3:00), далее каждые столько же. Потолка нет (решение владельца 10.10).
    [Export] public float EnrageMiniBossEverySec { get; set; } = 45f;
    /// Кольцо спавна разносчика: дальше орды/элит (путь к нему — риск).
    [Export] public float EnrageMiniBossSpawnMin { get; set; } = 28f;
    [Export] public float EnrageMiniBossSpawnMax { get; set; } = 42f;

    // ── M4.1: разгон скорости в enrage (решение владельца 10.10) ─────────
    /// Доля БАЗОВОЙ скорости героя, под которую подгоняется самый быстрый
    /// враг. Индекс = сколько разносчиков уже заспавнилось (0 и 1 — без
    /// изменений; 2 — 0.9; 3 — 1.1; дальше — повтор последнего элемента).
    /// Якорь — базовая скорость БЕЗ апгрейдов героя: вложения в «Скорость
    /// +8%» остаются контр-пиком против энрейджа, а не разгоняют врагов.
    [Export] public Godot.Collections.Array<float> EnrageSpeedFractions { get; set; } = new() { -1f, -1f, 0.9f, 1.1f };
    /// За сколько секунд после спавна разносчика скорость врагов доползает
    /// до целевой (плавный разгон вместо скачка — честность по ощущениям).
    [Export] public float EnrageSpeedRampSec { get; set; } = 12f;

    // ── M4: золото и сундуки (экономика подбора; магазин — M5) ──────────
    /// Сколько монет падает с убийства (решение владельца: только убийство).
    [Export] public int GoldCoinsHorde { get; set; } = 1;
    [Export] public int GoldCoinsElite { get; set; } = 3;
    [Export] public int GoldCoinsMiniBoss { get; set; } = 8;

    /// Баланс 15.10: при новой плотности орды (батч-рост) доход с убийств
    /// вырос бы в разы — монетка с орды падает по шансу (элита/мини-босс —
    /// по-прежнему всегда). Калибровка — в scaling_model.tres.
    [Export] public float CoinDropChanceHorde { get; set; } = 1f;

    /// Баланс 15.10 (плейтест): сундук с мини-босса — шанс, а не гарантия:
    /// 100% давали кучу сундуков за уровень. Супербосс (Boss) — всегда 100%.
    /// Орда 0.1%, элита 2% (ChestDropChance*), мини-босс — здесь.
    [Export] public float ChestChanceMiniBoss { get; set; } = 0.2f;

    /// Баланс 15.10 (плейтест): потолок одновременно живых рендж-врагов
    /// (лучники/маги). 10–20 стрелков спамили снарядами, грузили систему
    /// и закрывали мили-орде доступ к герою. База +1 за каждый следующий
    /// блок (LevelIndex / 5). Расчёт капа — ScalingMath.RangedAliveCap.
    [Export] public int RangedAliveCapBase { get; set; } = 4;
    [Export] public int RangedAliveCapPerBlock { get; set; } = 1;

    /// Шанс сундука с убийства (мини-боссы — 100% через DropsChest).
    /// Орда — очень низкий, элита — чуть выше (решение владельца 10.10).
    [Export] public float ChestDropChanceHorde { get; set; } = 0.01f;
    [Export] public float ChestDropChanceElite { get; set; } = 0.05f;

    /// Редкость награды сундука: шанс «сильного» и «супер» апгрейда.
    /// Содержимое редких пулов прорабатывается отдельно (решение владельца)
    /// — в M4 уходит в телеметрию, супер-шанс 0 до проработки дизайна.
    [Export] public float ChestStrongChanceHorde { get; set; } = 0.02f;
    [Export] public float ChestStrongChanceElite { get; set; } = 0.10f;
    [Export] public float ChestStrongChanceMiniBoss { get; set; } = 0.25f;
    [Export] public float ChestSuperChance { get; set; } = 0f;

    /// Порог enrage в секундах уровня.
    public double EnrageStartSec => LevelDurationSec - EnrageLeadSec;

    // ── Сложности (релиз: 3 ступени ~1.00/1.15/1.35, решение №8) ─────────
    /// Множители HP/урона для ступеней сложности. Индекс = ступень.
    [Export] public Godot.Collections.Array<float> DifficultyHpMultipliers { get; set; } = new() { 1f, 1.15f, 1.35f };
    [Export] public Godot.Collections.Array<float> DifficultyDamageMultipliers { get; set; } = new() { 1f, 1.15f, 1.35f };
    /// Текущая ступень сложности (0..2). Пока без UI — поле модели.
    [Export] public int DifficultyIndex { get; set; } = 0;

    // ── Аффиксы элит ─────────────────────────────────────────────────────
    [Export] public Godot.Collections.Array<EliteAffix> EliteAffixes { get; set; } = new();

    // ── Резист элиты/боссов к автоатакам (плейтест M6.1, диздок 3.2:
    // «автоатаки слабо бьют элит/боссов») ────────────────────────────────
    /// Доля срезаемого урона от авто-оружий (не способностей): 0.25 = авто
    /// бьёт по элите на 75%. Способности (DamageInfo.IsAbility) не режутся.
    [Export] public float EliteAutoResist { get; set; } = 0.25f;
    [Export] public float MiniBossAutoResist { get; set; } = 0.4f;
    [Export] public float BossAutoResist { get; set; } = 0.5f;

    /// Резист класса к урону авто-оружий; орда и неизвестные классы — 0.
    public float AutoResistFor(EnemyClass cls) => cls switch
    {
        EnemyClass.Elite => EliteAutoResist,
        EnemyClass.MiniBoss => MiniBossAutoResist,
        EnemyClass.Boss => BossAutoResist,
        _ => 0f,
    };

    public float DifficultyHpMultiplier =>
        DifficultyIndex >= 0 && DifficultyIndex < DifficultyHpMultipliers.Count
            ? DifficultyHpMultipliers[DifficultyIndex]
            : 1f;

    public float DifficultyDamageMultiplier =>
        DifficultyIndex >= 0 && DifficultyIndex < DifficultyDamageMultipliers.Count
            ? DifficultyDamageMultipliers[DifficultyIndex]
            : 1f;

    public EliteAffix PickRandomAffix()
        => EliteAffixes.Count > 0 ? EliteAffixes[GD.RandRange(0, EliteAffixes.Count - 1)] : null;
}
