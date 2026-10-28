using Godot;
using SuperheroSurvivors.Core;
using SuperheroSurvivors.Enemies;
using SuperheroSurvivors.Levels;
using System.Collections.Generic;

/// Спавн и поведение орды. Кривые — ScalingModel (данные, M3), математика —
/// ScalingMath. Разделение врагов: централизованный проход парами каждый
/// 2-й физический тик (O(n²) при потолке ~200 врагов — ~20 тыс. проверок,
/// дёшево в C#).
internal class EnemyManager
{
    /// Кольцо спавна: не ближе 5 клеток (20 м) и не дальше 8,5 клеток (34 м) от героя.
    /// Спавн ближе к герою (плейтест 17.10: первые 30 с приходилось бегать
    /// к врагам при дистанции 20–34; ужатие пейсинга 18.10 подвинуло кольцо
    /// ещё ближе — 10–18). Враги в зоне досягаемости стартовых авто-оружий,
    /// но не вплотную.
    public const float EnemySpawnMinRange = 10f;
    public const float EnemySpawnMaxRange = 18f;
    public const int MaxEnemies = 200;
    private const float SeparationRadius = 1.4f;
    private const float SeparationForce = 2.5f;

    private const string ScalingModelPath = "res://Resources/Enemies/scaling_model.tres";

    private readonly GameManager _gameManager;
    private readonly Dictionary<EnemyClass, PackedScene> _enemyPrefabs;
    private readonly List<Enemy> _enemies = new();
    private readonly ScalingModel _model;
    public IReadOnlyList<Enemy> Enemies => _enemies;

    /// Матмодель прогрессии — читают GameManager (enrage) и телеметрия.
    public ScalingModel Model => _model;

    /// Ростер орды — гейт по матрице владельца 28.10 (блок (а), орда 14):
    /// Головорез — всегда; Громила — с 20 с уровня; Пистолетчик — с 1 с;
    /// Автоматчик — с 30 с; Скачок — со 2-го уровня; Кремень — с 3-го.
    /// ТЕСТОВЫЙ ПРОГОН 28.10 (решение владельца): типы матрицы «с 6-го»
    /// (Таран/Подрывник/Снайпер/Летяга) и «с 11-го» (Неудержимый/Стукач/
    /// Дубинка/Авторитет) стартуют на 3-М УРОВНЕ 1-го блока, по одному
    /// каждые 5 с (Таран 0 с … Авторитет 35 с). Элиты и мини-боссы матрицы
    /// (канон: гейты 6/8 уровней) стартуют на 5-М УРОВНЕ, по одному каждые
    /// 5 с (Палач 0 с … Пламень 45 с). См. «документы/spawn_gates_test.md»:
    /// после тестов восстанавливаем канон.
    /// Веса нормируются по РАЗБЛОКИРОВАННЫМ типам.
    private EnemyClass PickClass(double levelTimeSec)
    {
        int runLevel = RunState.LevelIndex + 1;
        float roll = GD.Randf() * TotalWeight(levelTimeSec, runLevel);
        float acc = 0f;
        foreach (var (cls, weight, gateSec, gateLevel, stagedSec) in HordeRoster)
        {
            if (!Unlocked(gateSec, gateLevel, stagedSec, levelTimeSec, runLevel)) continue;
            acc += weight;
            if (roll < acc) return cls;
        }
        return EnemyClass.Minion;
    }

    /// Разблокирован ли тип. Ступенчатый старт применяется только на
    /// уровне гейта (3-й — тестовый), дальше действуют секундные гейты
    /// как обычно (Громила 20 с, автоматчик 30 с — на каждом уровне).
    private static bool Unlocked(double gateSec, int gateLevel, double stagedSec,
        double levelTimeSec, int runLevel)
    {
        if (runLevel < gateLevel) return false;
        double needSec = System.Math.Max(gateSec, runLevel == gateLevel ? stagedSec : 0.0);
        return levelTimeSec >= needSec;
    }

    /// (класс, вес, гейт секунды уровня, гейт уровня забега, ступенчатый
    /// старт на уровне гейта, сек — 0 = без ступени).
    private static readonly (EnemyClass, float, double, int, double)[] HordeRoster =
    {
        (EnemyClass.Minion,     40f, 0.0,  1, 0.0),
        (EnemyClass.Warrior,    15f, 20.0, 1, 20.0),
        (EnemyClass.Gunner,     10f, 0.0,  1, 0.0),
        (EnemyClass.Rifleman,   10f, 30.0, 1, 30.0),
        (EnemyClass.Leaper,     12f, 0.0,  2, 0.0),
        (EnemyClass.Bulwark,     8f, 0.0,  3, 0.0),
        (EnemyClass.Ram,         8f, 0.0,  3, 0.0),
        (EnemyClass.Demolition,  8f, 0.0,  3, 5.0),
        (EnemyClass.Sniper,      8f, 0.0,  3, 10.0),
        (EnemyClass.Jetpack,     6f, 0.0,  3, 15.0),
        (EnemyClass.Juggernaut,  8f, 0.0,  3, 20.0),
        (EnemyClass.Warden,      5f, 0.0,  3, 25.0),
        (EnemyClass.Zapper,      8f, 0.0,  3, 30.0),
        (EnemyClass.Enforcer,    5f, 0.0,  3, 35.0),
        // Элиты и мини-боссы — ТЕСТ на 5-м уровне 1-го блока (решение
        // владельца 28.10), ступени по 5 с: Палач 0 с … Пламень 45 с.
        // Канон: элиты — гейт 6-го уровня (первая на 20 с, далее каждые
        // 10 с), мини-боссы — гейт 8-го (60 с/60 с), см. документы/
        // spawn_gates_test.md. Веса низкие: редкая приправа к орде.
        (EnemyClass.Executioner, 3f, 0.0,  5, 0.0),
        (EnemyClass.Heavyweight, 3f, 0.0,  5, 5.0),
        (EnemyClass.Crusher,     3f, 0.0,  5, 10.0),
        (EnemyClass.Sergeant,    3f, 0.0,  5, 15.0),
        (EnemyClass.Drone,       3f, 0.0,  5, 20.0),
        (EnemyClass.Bastion,     2f, 0.0,  5, 25.0),
        (EnemyClass.Lord,        2f, 0.0,  5, 30.0),
        (EnemyClass.Siege,       2f, 0.0,  5, 35.0),
        (EnemyClass.TwinStrike,  2f, 0.0,  5, 40.0),
        (EnemyClass.TwinBlaze,   2f, 0.0,  5, 45.0),
    };

    private static float TotalWeight(double levelTimeSec, int runLevel)
    {
        float total = 0f;
        foreach (var (_, weight, gateSec, gateLevel, stagedSec) in HordeRoster)
            if (Unlocked(gateSec, gateLevel, stagedSec, levelTimeSec, runLevel)) total += weight;
        return total;
    }

    /// Капы живых ренджей СВОИ для каждого типа (решение владельца 28.10):
    /// пистолетчик 3, автоматчик 2, снайпер 2. Лишние «дешевеют» до
    /// головореза — как раньше лишний лучник.
    private static readonly System.Collections.Generic.Dictionary<EnemyClass, int> RangedCaps = new()
    {
        { EnemyClass.Gunner, 3 },
        { EnemyClass.Rifleman, 2 },
        { EnemyClass.Sniper, 2 },
    };

    private int _separationTick;

    public EnemyManager(GameManager gameManager)
    {
        _gameManager = gameManager;
        _model = GD.Load<ScalingModel>(ScalingModelPath);
        if (_model == null)
            GD.PushWarning($"ScalingModel не найден по {ScalingModelPath} — спавн работает на значениях по умолчанию.");
        _model ??= new ScalingModel();

        _enemyPrefabs = new()
        {
            { EnemyClass.Minion, GD.Load<PackedScene>("res://Prefabs/Enemies/enemy_minion.tscn") },
            { EnemyClass.Warrior, GD.Load<PackedScene>("res://Prefabs/Enemies/enemy_warrior.tscn") },
            { EnemyClass.Gunner, GD.Load<PackedScene>("res://Prefabs/Enemies/enemy_gunner.tscn") },
            { EnemyClass.Rifleman, GD.Load<PackedScene>("res://Prefabs/Enemies/enemy_rifleman.tscn") },
            { EnemyClass.Leaper, GD.Load<PackedScene>("res://Prefabs/Enemies/enemy_leaper.tscn") },
            { EnemyClass.Bulwark, GD.Load<PackedScene>("res://Prefabs/Enemies/enemy_bulwark.tscn") },
            { EnemyClass.Ram, GD.Load<PackedScene>("res://Prefabs/Enemies/enemy_ram.tscn") },
            { EnemyClass.Demolition, GD.Load<PackedScene>("res://Prefabs/Enemies/enemy_demolition.tscn") },
            { EnemyClass.Sniper, GD.Load<PackedScene>("res://Prefabs/Enemies/enemy_sniper.tscn") },
            { EnemyClass.Juggernaut, GD.Load<PackedScene>("res://Prefabs/Enemies/enemy_juggernaut.tscn") },
            { EnemyClass.Warden, GD.Load<PackedScene>("res://Prefabs/Enemies/enemy_warden.tscn") },
            { EnemyClass.Zapper, GD.Load<PackedScene>("res://Prefabs/Enemies/enemy_zapper.tscn") },
            { EnemyClass.Enforcer, GD.Load<PackedScene>("res://Prefabs/Enemies/enemy_enforcer.tscn") },
            { EnemyClass.Jetpack, GD.Load<PackedScene>("res://Prefabs/Enemies/enemy_jetpack.tscn") },
            // Именные элиты/мини-боссы матрицы 28.10 (модели+статы — контент
            // 28.10; спавн-гейты и механики — балансовый пласт владельца).
            { EnemyClass.Executioner, GD.Load<PackedScene>("res://Prefabs/Enemies/elite_executioner.tscn") },
            { EnemyClass.Heavyweight, GD.Load<PackedScene>("res://Prefabs/Enemies/elite_heavy.tscn") },
            { EnemyClass.Crusher, GD.Load<PackedScene>("res://Prefabs/Enemies/elite_crusher.tscn") },
            { EnemyClass.Sergeant, GD.Load<PackedScene>("res://Prefabs/Enemies/elite_sergeant.tscn") },
            { EnemyClass.Drone, GD.Load<PackedScene>("res://Prefabs/Enemies/elite_drone.tscn") },
            { EnemyClass.Bastion, GD.Load<PackedScene>("res://Prefabs/Enemies/mini_bastion.tscn") },
            { EnemyClass.Lord, GD.Load<PackedScene>("res://Prefabs/Enemies/mini_boss_lord.tscn") },
            { EnemyClass.Siege, GD.Load<PackedScene>("res://Prefabs/Enemies/mini_siege.tscn") },
            { EnemyClass.TwinStrike, GD.Load<PackedScene>("res://Prefabs/Enemies/mini_twin_strike.tscn") },
            { EnemyClass.TwinBlaze, GD.Load<PackedScene>("res://Prefabs/Enemies/mini_twin_blaze.tscn") },
            { EnemyClass.Boss, GD.Load<PackedScene>("res://Prefabs/Enemies/enemy_boss.tscn") },
        };
    }

    /// Уровень внутри блока (блок = 5 уровней, M6.5) — индекс кривых
    /// «по уровням» баланса 16.10.
    private static int LevelInBlock => RunState.LevelIndex % 5;

    /// Интервал спавна — ScalingMath: гипербола к минимуму, enrage учащает.
    /// Баланс 16.10: на ранних уровнях блока темп ниже (SpawnRateByLevel —
    /// делитель интервала: 0.5 = вдвое реже).
    public float SpawnInterval(double levelTimeSec, int enrageStage)
    {
        float interval = ScalingMath.SpawnInterval(levelTimeSec, _model.SpawnIntervalStart, _model.SpawnIntervalMin,
            _model.SpawnIntervalHalvingSec, enrageStage, _model.EnrageIntervalFactor);
        float rate = ScalingMath.LevelAt(_model.SpawnRateByLevel, LevelInBlock, 1f);
        return rate > 0.01f ? interval / rate : interval;
    }

    /// Сколько врагов за один тик спавна. Баланс 16.10: потолок пачки
    /// по уровню в блоке (SpawnBatchMaxByLevel). Ранняя орда — ОДИН враг
    /// за тик (формула SpawnBatchPerMinute), плотность крутится интервалом
    /// (SpawnRateByLevel): плейтесты 18.10 — пачки 2–3 в первые 30 с давали
    /// 10–20 живых врагов к 30-й секунде, а на 1-м уровне у героя только
    /// одно оружие. Рост пачки: SpawnBatchPerMinute 0.6/мин — вторая
    /// половина 70-с уровня идёт пачками по 2.
    public int SpawnBatch(double levelTimeSec)
    {
        int max = ScalingMath.LevelAt(_model.SpawnBatchMaxByLevel, LevelInBlock, _model.SpawnBatchMax);
        return ScalingMath.SpawnBatch(levelTimeSec, _model.SpawnBatchPerMinute, System.Math.Min(max, _model.SpawnBatchMax));
    }

    /// Пора ли спавнить очередную элиту (M3): первая — по модели, дальше с интервалом.
    /// Плейтест 17.10 (владелец): элиты — только со 2-го блока, с 6-го уровня.
    /// Элита (M3). Баланс 18.10: первая — на EliteFirstAtSec (20 с), далее
    /// каждые EliteIntervalSec (10 с), аффиксы утончены под частый спавн.
    /// Гейт «с 6-го уровня забега» плейтест 18.10 вернул: на 1-м уровне
    /// у героя одно оружие — элита в первые минуты это перебор.
    public bool ShouldSpawnElite(double levelTimeSec)
        => RunState.LevelIndex + 1 >= 6 && IsDue(levelTimeSec, _model.EliteFirstAtSec, _model.EliteIntervalSec, ref _nextEliteAt);

    /// Пора ли спавнить очередного мини-босса (M3). Гейт «с 6-го уровня»
    /// — как у элиты (плейтест 18.10): ранний забег с одним оружием не
    /// тянет две мини-боссовые встречи за уровень.
    public bool ShouldSpawnMiniBoss(double levelTimeSec)
        => RunState.LevelIndex + 1 >= 6 && IsDue(levelTimeSec, _model.MiniBossFirstAtSec, _model.MiniBossIntervalSec, ref _nextMiniBossAt);

    private double _nextEliteAt = -1;
    private double _nextMiniBossAt = -1;
    private double _nextEnrageMiniBossAt = -1;

    /// Сколько разносчиков enrage заспавнилось на текущем уровне —
    /// индекс разгона скорости (EnrageSpeedFractions модели, M4.1).
    public int EnrageMiniBossSpawned { get; private set; }

    /// Сброс расписаний — при старте КАЖДОГО уровня цепочки (M4). Без этого
    /// после ReloadCurrentScene спавнер ждал бы старое абсолютное время
    /// (латентный дефект M3: расписание жило между забегами).
    public void ResetSchedule()
    {
        _nextEliteAt = -1;
        _nextMiniBossAt = -1;
        _nextEnrageMiniBossAt = -1;
        EnrageMiniBossSpawned = 0;
        _fillTo = 0;
    }

    private static bool IsDue(double levelTimeSec, double firstAt, double interval, ref double nextAt)
    {
        if (levelTimeSec < firstAt) return false;
        if (nextAt < 0) { nextAt = firstAt; return true; } // первая — сразу по порогу
        if (levelTimeSec < nextAt) return false;
        nextAt += interval;
        return true;
    }

    /// Обычный спавн по времени: класс из ростера, HP/урон — ScalingMath
    /// (линейный рост + enrage + сложность). Скорость не скейлится НИКОГДА.
    public Enemy SpawnEnemy(double levelTimeSec, int playerLevel, int enrageStage)
        => SpawnHorde(PickClass(levelTimeSec), levelTimeSec, playerLevel, enrageStage);

    public Enemy SpawnBoss(int playerLevel) => SpawnBossInternal(playerLevel, EnemyClass.Boss);

    /// Debug-манекен босса (F9): НЕ масштабируется игровым временем —
    /// чтобы проверять приоритет комбо в любой момент забега. Ставится вплотную
    /// к герою (в кольце минимального радиуса), чтобы не бегать за ним по полю.
    public Enemy SpawnDebugBossMannequin()
    {
        var enemy = _enemyPrefabs[EnemyClass.Boss].Instantiate<Enemy>();
        enemy.Name = "BossMannequin";
        enemy.Class = EnemyClass.Boss; // приоритет для комбо (боссы/элиты первыми)
        enemy.Lifepoints *= 4;
        enemy.SetupMaxLifepoints();
        enemy.SetPhases(_model.BossPhases);
        enemy.Position = _gameManager.GetRandomPosAroundPlayer(EnemySpawnMinRange, EnemySpawnMinRange);
        Track(enemy);
        return enemy;
    }

    /// Элита (M3): усиленная версия обычного врага со случайным аффиксом.
    /// HP = база × аффикс + уровень игрока × модель (VS-автобаланс).
    public Enemy SpawnElite(double levelTimeSec, int playerLevel, int enrageStage)
    {
        var affix = _model.PickRandomAffix();
        var enemy = SpawnHorde(PickClass(levelTimeSec), levelTimeSec, playerLevel, enrageStage);
        enemy.Class = EnemyClass.Elite;
        enemy.Name = $"Elite_{enemy.Name}";
        if (affix != null)
        {
            enemy.Lifepoints = ScalingMath.EliteHp(enemy.Lifepoints * affix.HpMultiplier, playerLevel, _model.EliteHpPerPlayerLevel);
            enemy.Damages = (uint)(enemy.Damages * affix.DamageMultiplier * _model.EliteDamageMultiplier);
            enemy.StunResist = affix.StunResist;
            enemy.Scale = new Vector3(affix.Scale, affix.Scale, affix.Scale);
            TintVisual(enemy, affix.Tint);
        }
        enemy.SetupMaxLifepoints();
        return enemy;
    }

    /// Мини-босс (M3): префаб босса меньшего масштаба, HP = k × уровень игрока,
    /// фазы — из модели (порог HP/таймер). Полоска HP уже на префабе (день 5).
    /// В M4 мини-босс уровня несёт гарантированный сундук (решение владельца).
    public Enemy SpawnMiniBoss(int playerLevel)
    {
        var enemy = SpawnBossInternal(playerLevel, EnemyClass.MiniBoss);
        const float miniScale = 2f; // префаб босса рисуется с масштабом 3
        enemy.Scale = new Vector3(miniScale, miniScale, miniScale);
        enemy.DropsChest = true;
        return enemy;
    }

    // ── M4: гемблинг enrage ─────────────────────────────────────────────

    /// Пора ли спавнить разносчика сундуков: строго внутри enrage-стадии,
    /// первый — EnrageMiniBossEverySec после её начала (3:45 при enrage 3:00),
    /// далее каждые EnrageMiniBossEverySec, БЕЗ потолка (решение владельца:
    /// 4-й почти недостижим по ramp-у, тюнинг — по телеметрии).
    public bool ShouldSpawnEnrageMiniBoss(double levelTimeSec)
    {
        // Баланс 16.10: старт enrage зависит от УРОВНЯ СЛОЖНОСТИ (1–2 — без
        // эскалации). Снаружи гейтится на EnrageStage > 0, но и здесь
        // считаем честно, чтобы расписание не зависело от порядка вызовов.
        double start = _model.EnrageStartSecFor(_model.DifficultyIndex);
        if (start >= double.MaxValue) return false;
        return IsDue(levelTimeSec, start + _model.EnrageMiniBossEverySec,
            _model.EnrageMiniBossEverySec, ref _nextEnrageMiniBossAt);
    }

    /// Разносчик: тот же мини-босс (HP/урон — VS-автобаланс), но спавнится
    /// дальше от героя, чем орда/элиты (путь к нему = выбор риска), сундук 100%.
    public Enemy SpawnEnrageMiniBoss(int playerLevel)
    {
        var enemy = SpawnMiniBoss(playerLevel);
        enemy.Name = "EnrageMiniBoss";
        enemy.Position = _gameManager.GetRandomPosAroundPlayer(
            _model.EnrageMiniBossSpawnMin, _model.EnrageMiniBossSpawnMax);
        EnrageMiniBossSpawned++; // якорь разгона скорости (M4.1)
        return enemy;
    }

    // ── M4: задача этажа и финал ────────────────────────────────────────

    /// Имя ноды маркированной цели задачи «уничтожить цель» — LevelFlow
    /// ловит смерть врага с этим именем.
    public const string ObjectiveTargetName = "ObjectiveTarget";

    /// Маркированная цель («босс уровня» гейта): сильная элита с HP-баром
    /// и гарантированным сундуком. Класс MiniBoss — приоритет комбо и
    /// казнь-доля-HP как у мини-босса.
    public Enemy SpawnObjectiveTarget(KillTargetData data, int playerLevel)
    {
        var enemy = SpawnBossInternal(playerLevel, EnemyClass.MiniBoss);
        enemy.Name = ObjectiveTargetName;
        enemy.Lifepoints = ScalingMath.MiniBossHp(playerLevel, data.HpPerPlayerLevel);
        // Урон цели целиком из данных задачи — база префаба не участвует
        // (плейтест M6.1: 30 базы префаба + k давали ваншот на 2-м уровне).
        enemy.Damages = (uint)(data.BaseDamage + playerLevel * data.DamagePerPlayerLevel);
        enemy.SetupMaxLifepoints();
        enemy.Scale = new Vector3(data.Scale, data.Scale, data.Scale);
        enemy.DropsChest = true;
        TintVisual(enemy, data.Tint);
        return enemy;
    }

    /// Финальный супербосс последнего уровня — его смерть = победа в забеге.
    public Enemy SpawnFinalBoss(int playerLevel)
    {
        var enemy = SpawnBossInternal(playerLevel, EnemyClass.Boss);
        enemy.DropsChest = true; // сундук с мёртвого супербосса уже ни на что
        return enemy;
    }

    private Enemy SpawnBossInternal(int playerLevel, EnemyClass cls)
    {
        var enemy = _enemyPrefabs[EnemyClass.Boss].Instantiate<Enemy>();
        enemy.Name = cls.ToString();
        enemy.Class = cls; // приоритет для комбо (боссы/элиты первыми)
        enemy.Lifepoints = ScalingMath.BossHp(playerLevel, _model.BossHpPerPlayerLevel, _model.BossHpMultiplier);
        // Урон от уровня игрока: элита/босс обязаны пробивать танкование
        // (плейтест M3). Фазовые мутации домножают OutgoingDamageMultiplier.
        enemy.Damages = (uint)(enemy.Damages + playerLevel *
            (cls == EnemyClass.MiniBoss ? _model.MiniBossDamagePerPlayerLevel : _model.BossDamagePerPlayerLevel));
        enemy.SetPhases(cls == EnemyClass.MiniBoss ? _model.MiniBossPhases : _model.BossPhases);
        enemy.SetupMaxLifepoints();
        Place(enemy);
        return enemy;
    }

    /// Призыв миньонов фазой босса (M3): телеграфированная стая рядом с боссом.
    /// Уважает общий потолок MaxEnemies.
    public void SummonMinions(Vector3 around, int count, double levelTimeSec, int playerLevel, int enrageStage)
    {
        for (int i = 0; i < count && _enemies.Count < MaxEnemies; i++)
            SpawnHorde(EnemyClass.Minion, levelTimeSec, playerLevel, enrageStage);
    }

    /// Debug (F10): начать доливку орды миньонами до targetCount — стресс-тест
    /// плотности и лимита целей комбо. Спавн растянут по физическим тикам:
    /// 100 тяжёлых скелетов за один кадр подвешивали игру (замечание плейтеста).
    /// Уважает общий потолок MaxEnemies. HP замораживаем на момент нажатия.
    public void BeginFillHorde(double levelTimeSec, int playerLevel, int enrageStage, int targetCount)
    {
        _fillTo = Mathf.Min(targetCount, MaxEnemies);
        _fillLevelTime = levelTimeSec;
        _fillPlayerLevel = playerLevel;
        _fillEnrageStage = enrageStage;
    }

    private int _fillTo;           // цель доливки, 0 = не доливаем
    private double _fillLevelTime; // игровое время для HP множителя
    private int _fillPlayerLevel;
    private int _fillEnrageStage;
    private const int FillPerTick = 6;

    /// Вызывать каждый физический тик: доливает до FillPerTick врагов.
    public void TickFill()
    {
        if (_fillTo == 0) return;
        for (int i = 0; i < FillPerTick && _enemies.Count < _fillTo; i++)
            SpawnHorde(EnemyClass.Minion, _fillLevelTime, _fillPlayerLevel, _fillEnrageStage);
        if (_enemies.Count >= _fillTo) _fillTo = 0;
    }

    private Enemy SpawnHorde(EnemyClass enemyClass, double levelTimeSec, int playerLevel, int enrageStage)
    {
        // Капы ренджей — свои для каждого типа (решение владельца 28.10).
        if (RangedCaps.TryGetValue(enemyClass, out int cap) && CountAliveOfClass(enemyClass) >= cap)
            enemyClass = EnemyClass.Minion;

        var enemy = _enemyPrefabs[enemyClass].Instantiate<Enemy>();
        enemy.Name = enemyClass.ToString();
        enemy.Class = enemyClass; // приоритет для комбо (боссы/элиты первыми)
        // HP (матрица 28.10): HpPerPlayerLevel >= 0 — формула «база +
        // коэф × уровень игрока» × сложность × enrage-бонус; −1 — legacy-путь
        // (HordeHpPerMinute + кривые уровня блока, баланс 16.10).
        float hp;
        if (enemy.HpPerPlayerLevel >= 0f)
        {
            float enrageHp = 1f + enrageStage * _model.EnrageHpBonusPerStage;
            hp = (enemy.Lifepoints + enemy.HpPerPlayerLevel * playerLevel)
                 * _model.DifficultyHpMultiplier * enrageHp;
        }
        else
        {
            // Баланс 16.10: ранняя орда «тоньше» — HordeHpFactorByLevel.
            hp = enemy.Lifepoints
                 * ScalingMath.HordeHpMultiplier(levelTimeSec, _model.HordeHpPerMinute, enrageStage, _model.EnrageHpBonusPerStage)
                 * ScalingMath.LevelAt(_model.HordeHpFactorByLevel, LevelInBlock, 1f)
                 * _model.DifficultyHpMultiplier;
        }
        float dmgMul = ScalingMath.HordeDamageMultiplier(levelTimeSec, _model.HordeDamagePerMinute, enrageStage, _model.EnrageDamageBonusPerStage)
                       * _model.DifficultyDamageMultiplier;
        enemy.Lifepoints = Mathf.CeilToInt(hp);
        enemy.Damages = (uint)Mathf.Max(1, Mathf.CeilToInt(enemy.Damages * dmgMul));
        enemy.SetupMaxLifepoints();
        Place(enemy);
        return enemy;
    }

    /// Красим меши врага — читаемость элиты в орде (читаемость ≠ красота).
    private static void TintVisual(Node node, Color tint)
    {
        if (node is MeshInstance3D mesh)
        {
            var material = mesh.GetActiveMaterial(0) as StandardMaterial3D;
            if (material != null)
            {
                var copy = (StandardMaterial3D)material.Duplicate();
                copy.AlbedoColor = tint;
                mesh.SetSurfaceOverrideMaterial(0, copy);
            }
        }
        foreach (var child in node.GetChildren())
            TintVisual(child, tint);
    }

    private void Place(Enemy enemy)
    {
        enemy.Position = _gameManager.GetRandomPosAroundPlayer(EnemySpawnMinRange, EnemySpawnMaxRange);
        Track(enemy);
    }

    private void Track(Enemy enemy)
    {
        enemy.TreeExiting += () => _enemies.Remove(enemy);
        _gameManager.GetNode("/root/MainScene").AddChild(enemy);
        _enemies.Add(enemy);
        GameEvents.RaiseEnemySpawned(enemy); // телеметрия TTK (M3)
    }

    /// Манекены вне спавнера (стенд) — регистрируем, чтобы авто-оружие
    /// и комбо их видели; призывы/планировщик не трогаем.
    internal void TrackExternal(Enemy enemy) => Track(enemy);

    /// Живые враги одного класса — для капов ренджей (решение владельца
    /// 28.10: капы свои у пистолетчика/автоматчика/снайпера).
    private int CountAliveOfClass(EnemyClass cls)
    {
        int n = 0;
        foreach (var e in _enemies)
            if (GodotObject.IsInstanceValid(e) && e.Class == cls)
                n++;
        return n;
    }

    public void TickSeparation()
    {
        if (++_separationTick % 2 != 0) return; // 30 Гц вместо 60

        float radiusSq = SeparationRadius * SeparationRadius;
        for (int i = 0; i < _enemies.Count; i++)
        {
            var a = _enemies[i];
            if (!GodotObject.IsInstanceValid(a)) continue;
            for (int j = i + 1; j < _enemies.Count; j++)
            {
                var b = _enemies[j];
                if (!GodotObject.IsInstanceValid(b)) continue;

                Vector3 diff = a.GlobalPosition - b.GlobalPosition;
                float distSq = diff.LengthSquared();
                if (distSq >= radiusSq || distSq < Mathf.Epsilon) continue;

                Vector3 push = diff.Normalized() * SeparationForce * (1f - distSq / radiusSq);
                a.SeparationPush += push;
                b.SeparationPush -= push;
            }
        }
    }

    /// Ближайший враг — линейный проход O(n), без сортировки (ошибка кита исправлена).
    public Enemy Nearest(Vector3 from)
    {
        Enemy best = null;
        float bestSq = float.MaxValue;
        foreach (var enemy in _enemies)
        {
            if (!GodotObject.IsInstanceValid(enemy)) continue;
            if (enemy.IsDead) continue; // труп в анимации смерти — не цель
            float distSq = (enemy.GlobalPosition - from).LengthSquared();
            if (distSq >= bestSq) continue;
            bestSq = distSq;
            best = enemy;
        }
        return best;
    }

    /// Приоритетный таргет для прожимаемых способностей комбо (плейтест
    /// 17.10, владелец): супербосс > мини-босс > элита > орда; внутри
    /// класса — ближайший. Частично решает «босс тонет в орде»: комбо
    /// бьёт в старшую цель в радиуже, а не в ближайшего миньона.
    public Enemy NearestForCombo(Vector3 from)
    {
        Enemy bestBoss = null, bestMini = null, bestElite = null, bestAny = null;
        float bossSq = float.MaxValue, miniSq = float.MaxValue,
              eliteSq = float.MaxValue, anySq = float.MaxValue;
        foreach (var enemy in _enemies)
        {
            if (!GodotObject.IsInstanceValid(enemy)) continue;
            if (enemy.IsDead) continue; // труп в анимации смерти — не цель
            float distSq = (enemy.GlobalPosition - from).LengthSquared();
            // Именные элиты/мини-боссы (21+/51+) — по диапазону класса,
            // иначе они проваливались в «орду» (контент 28.10).
            if (enemy.Class.IsBoss())
            {
                if (distSq < bossSq) { bossSq = distSq; bestBoss = enemy; }
            }
            else if (enemy.Class.IsMiniBossOrAbove())
            {
                if (distSq < miniSq) { miniSq = distSq; bestMini = enemy; }
            }
            else if (enemy.Class.IsElite())
            {
                if (distSq < eliteSq) { eliteSq = distSq; bestElite = enemy; }
            }
            else
            {
                if (distSq < anySq) { anySq = distSq; bestAny = enemy; }
            }
        }
        return bestBoss ?? bestMini ?? bestElite ?? bestAny;
    }

}
