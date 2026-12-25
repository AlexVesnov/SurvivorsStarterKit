using Godot;
using SuperheroSurvivors.Core;
using SuperheroSurvivors.Diagnostics;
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

    /// Production-ростер по матрице: новые семейства орды открываются на
    /// 6-м и 11-м уровнях, именные элиты — на 6-м с 20-й секунды,
    /// мини-боссы — на 8-м с 60-й секунды. Веса нормируются только по
    /// разблокированным типам; generic-элита именные префабы не выбирает.
    private EnemyClass PickClass(double levelTimeSec, bool allowNamed = true)
    {
        int runLevel = RunState.LevelIndex + 1;
        float roll = GD.Randf() * TotalWeight(levelTimeSec, runLevel, allowNamed);
        float acc = 0f;
        foreach (var (cls, weight, gateSec, gateLevel, stagedSec) in HordeRoster)
        {
            if (!allowNamed && (cls.IsElite() || cls.IsMiniBossOrAbove())) continue;
            if (!Unlocked(gateSec, gateLevel, stagedSec, levelTimeSec, runLevel)) continue;
            acc += weight;
            if (roll < acc) return cls;
        }
        return EnemyClass.Minion;
    }

    /// Разблокирован ли тип. Ступенчатый старт применяется только на
    /// уровне гейта, дальше действуют обычные секундные гейты.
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
        (EnemyClass.Ram,         8f, 0.0,  6, 0.0),
        (EnemyClass.Demolition,  8f, 0.0,  6, 0.0),
        (EnemyClass.Sniper,      8f, 0.0,  6, 0.0),
        (EnemyClass.Jetpack,     6f, 0.0,  6, 0.0),
        (EnemyClass.Juggernaut,  8f, 0.0, 11, 0.0),
        (EnemyClass.Warden,      5f, 0.0, 11, 0.0),
        (EnemyClass.Zapper,      8f, 0.0, 11, 0.0),
        (EnemyClass.Enforcer,    5f, 0.0, 11, 0.0),
        // Production-гейты: именные элиты — с 6-го уровня и 20 с,
        // мини-боссы — с 8-го и 60 с. TwinBlaze не имеет самостоятельного
        // слота: выбор TwinStrike создаёт связанную пару целиком.
        (EnemyClass.Executioner, 3f, 0.0,  6, 20.0),
        (EnemyClass.Heavyweight, 3f, 0.0,  6, 20.0),
        (EnemyClass.Crusher,     3f, 0.0,  6, 20.0),
        (EnemyClass.Sergeant,    3f, 0.0,  6, 20.0),
        (EnemyClass.Drone,       3f, 0.0,  6, 20.0),
        (EnemyClass.Bastion,     2f, 0.0,  8, 60.0),
        (EnemyClass.Lord,        2f, 0.0,  8, 60.0),
        (EnemyClass.Siege,       2f, 0.0,  8, 60.0),
        (EnemyClass.TwinStrike,  2f, 0.0,  8, 60.0),
    };

    private static float TotalWeight(double levelTimeSec, int runLevel, bool allowNamed)
    {
        float total = 0f;
        foreach (var (cls, weight, gateSec, gateLevel, stagedSec) in HordeRoster)
            if ((allowNamed || (!cls.IsElite() && !cls.IsMiniBossOrAbove()))
                && Unlocked(gateSec, gateLevel, stagedSec, levelTimeSec, runLevel)) total += weight;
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

    /// Пора ли спавнить очередного generic-мини-босса: production-гейт
    /// матрицы — с 8-го уровня, далее по расписанию ScalingModel.
    public bool ShouldSpawnMiniBoss(double levelTimeSec)
        => RunState.LevelIndex + 1 >= 8 && IsDue(levelTimeSec, _model.MiniBossFirstAtSec, _model.MiniBossIntervalSec, ref _nextMiniBossAt);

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
    /// «Появление ордой» (матрица 20.12): по готовому первому врагу читаем
    /// GroupSizesByDifficulty текущей сложности и спавним остальных в тот же
    /// кластер (кольцо у всех одинаковое — дистанция до героя общая).
    public Enemy SpawnEnemy(double levelTimeSec, int playerLevel, int enrageStage)
    {
        EnemyClass selected = PickClass(levelTimeSec);
        if (selected == EnemyClass.TwinStrike || selected == EnemyClass.TwinBlaze)
            return SpawnTwinPair(levelTimeSec, playerLevel, enrageStage);

        var first = SpawnHorde(selected, levelTimeSec, playerLevel, enrageStage);
        int group = first.GroupSizeFor(_model.DifficultyIndex);
        for (int i = 1; i < group && _enemies.Count < MaxEnemies; i++)
        {
            var extra = SpawnHorde(first.Class, levelTimeSec, playerLevel, enrageStage);
            var offset = new Vector3((float)GD.RandRange(-2f, 2f), 0f, (float)GD.RandRange(-2f, 2f));
            if (offset.LengthSquared() < 0.04f) offset = Vector3.Right * 1.5f;
            extra.Position = first.Position + offset;
        }
        return first;
    }

    /// Близнецы — одна боевая встреча из двух связанных тел. Любой из двух
    /// классов перенаправляется сюда, поэтому одиночный Blaze из ростера или
    /// внешнего вызова больше не появляется. Групповой множитель не применяется.
    private Enemy SpawnTwinPair(double levelTimeSec, int playerLevel, int enrageStage)
    {
        if (_enemies.Count > MaxEnemies - 2)
            return SpawnHorde(EnemyClass.Minion, levelTimeSec, playerLevel, enrageStage);

        var strike = (TwinStrikeEnemy)SpawnHorde(EnemyClass.TwinStrike,
            levelTimeSec, playerLevel, enrageStage);
        var blaze = (TwinBlazeEnemy)SpawnHorde(EnemyClass.TwinBlaze,
            levelTimeSec, playerLevel, enrageStage);
        strike.SetTwinPartner(blaze);
        blaze.SetTwinPartner(strike);
        Vector3 center = strike.Position;
        strike.Position = center + Vector3.Left * 1.5f;
        blaze.Position = center + Vector3.Right * 1.5f;
        return strike;
    }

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
        var enemy = SpawnHorde(PickClass(levelTimeSec, allowNamed: false), levelTimeSec, playerLevel, enrageStage);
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
    /// Модель зависит от блока забега (5 уровней = блок): 1-й — Голиаф,
    /// 2-й — Король преступного мира, 3-й — Доктор Катаклизм. Мини-боссы
    /// и манекен F9 — прежний
    /// скелет-воин (enemy_boss.tscn).
    public Enemy SpawnFinalBoss(int playerLevel)
    {
        var enemy = SpawnBossInternal(playerLevel, EnemyClass.Boss, FinalBossSceneForBlock());
        enemy.DropsChest = true; // сундук с мёртвого супербосса уже ни на что
        return enemy;
    }

    private static readonly Dictionary<int, PackedScene> FinalBossScenes = new()
    {
        { 0, GD.Load<PackedScene>("res://Prefabs/Enemies/boss_goliath.tscn") },
        { 1, GD.Load<PackedScene>("res://Prefabs/Enemies/boss_crime_king.tscn") },
        { 2, GD.Load<PackedScene>("res://Prefabs/Enemies/boss_dr_cataclysm.tscn") },
    };

    private static PackedScene FinalBossSceneForBlock()
    {
        int block = Mathf.Clamp(RunState.LevelIndex / 5, 0, 2);
        return FinalBossScenes[block];
    }

    private Enemy SpawnBossInternal(int playerLevel, EnemyClass cls, PackedScene prefabOverride = null)
    {
        var enemy = (prefabOverride ?? _enemyPrefabs[EnemyClass.Boss]).Instantiate<Enemy>();
        enemy.Name = cls.ToString();
        enemy.Class = cls; // приоритет для комбо (боссы/элиты первыми)
        // HP (матрица 20.12): у супербоссов своя калибровка в префабе
        // (HpPerPlayerLevel >= 0) — «база + коэф × уровень» × сложность;
        // иначе legacy-формула модели (скелет-воин enemy_boss.tscn).
        if (enemy.HpPerPlayerLevel >= 0f)
            enemy.Lifepoints = Mathf.CeilToInt(
                (enemy.Lifepoints + enemy.HpPerPlayerLevel * playerLevel) * _model.DifficultyHpMultiplier);
        else
            enemy.Lifepoints = ScalingMath.BossHp(playerLevel, _model.BossHpPerPlayerLevel, _model.BossHpMultiplier);
        // Урон: префабная прогрессия (матрица 20.12, «+5 × уровень» у
        // супербоссов) в приоритете; иначе модельная k (элита/босс обязаны
        // пробивать танкование, плейтест M3). Фазы домножают поверх.
        if (enemy.DamagePerPlayerLevel >= 0f)
            enemy.Damages = (uint)Mathf.Max(1, Mathf.CeilToInt(
                enemy.Damages + playerLevel * enemy.DamagePerPlayerLevel));
        else
            enemy.Damages = (uint)(enemy.Damages + playerLevel *
                (cls == EnemyClass.MiniBoss ? _model.MiniBossDamagePerPlayerLevel : _model.BossDamagePerPlayerLevel));
        enemy.SetPhases(cls == EnemyClass.MiniBoss ? _model.MiniBossPhases : _model.BossPhases);
        enemy.SetupMaxLifepoints();
        Place(enemy);
        return enemy;
    }

    /// Призыв миньонов фазой босса: детерминированное кольцо 2–4 м вокруг
    /// владельца, кламп границ арены. Одновременно действуют общий лимит
    /// MaxEnemies и не более SummonAliveCap живых призывов на каждого босса.
    public const int SummonAliveCap = 6;
    private const float SummonMinRadius = 2f;
    private const float SummonMaxRadius = 4f;

    public void SummonMinions(Enemy source, Vector3 around, int count,
        double levelTimeSec, int playerLevel, int enrageStage)
    {
        var composition = new EnemyClass[Mathf.Max(0, count)];
        for (int i = 0; i < composition.Length; i++) composition[i] = EnemyClass.Minion;
        Summon(source, around, composition, levelTimeSec, playerLevel, enrageStage);
    }

    /// Призыв заданного состава обычным врагом или фазой босса. Капы ренджей
    /// относятся к естественному спавну орды и здесь не подменяют Gunner миньоном.
    public void Summon(Enemy source, Vector3 around, IReadOnlyList<EnemyClass> composition,
        double levelTimeSec, int playerLevel, int enrageStage)
    {
        if (source == null || !GodotObject.IsInstanceValid(source) || source.IsDead
            || composition == null) return;
        ulong ownerId = source.GetInstanceId();
        int alive = CountAliveSummons(ownerId);
        int allowed = Mathf.Min(composition.Count, SummonAliveCap - alive);
        for (int i = 0; i < allowed && _enemies.Count < MaxEnemies; i++)
        {
            var minion = SpawnHorde(composition[i], levelTimeSec, playerLevel, enrageStage,
                respectRangedCaps: false);
            minion.SummonedByInstanceId = ownerId;
            var offset = ScalingMath.SummonOffset(alive + i,
                System.Math.Max(SummonAliveCap, alive + allowed), SummonMinRadius, SummonMaxRadius);
            var position = ScalingMath.ClampSummonPosition(around.X + offset.X, around.Y,
                around.Z + offset.Z, GameManager.ArenaHalfExtent);
            minion.Position = new Vector3(position.X, position.Y, position.Z);
        }
    }

    private int CountAliveSummons(ulong ownerId)
    {
        int count = 0;
        foreach (var enemy in _enemies)
            if (GodotObject.IsInstanceValid(enemy) && !enemy.IsDead
                && enemy.SummonedByInstanceId == ownerId)
                count++;
        return count;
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

    /// PERF-00: точный тип без production-ростера и группового множителя.
    public Enemy SpawnDiagnostic(EnemyClass enemyClass, double levelTimeSec, int playerLevel, int enrageStage)
        => SpawnHorde(enemyClass, levelTimeSec, playerLevel, enrageStage, respectRangedCaps: false);

    private Enemy SpawnHorde(EnemyClass enemyClass, double levelTimeSec, int playerLevel, int enrageStage,
        bool respectRangedCaps = true)
    {
        // Капы ренджей — свои для каждого типа (решение владельца 28.10).
        if (respectRangedCaps && RangedCaps.TryGetValue(enemyClass, out int cap)
            && CountAliveOfClass(enemyClass) >= cap)
            enemyClass = EnemyClass.Minion;

        var enemy = _enemyPrefabs[enemyClass].Instantiate<Enemy>();
        enemy.Name = enemyClass.ToString();
        enemy.Class = enemyClass; // приоритет для комбо (боссы/элиты первыми)
        // HP (матрица 20.12): HpPerPlayerLevel >= 0 — формула «база +
        // коэф × уровень игрока» × сложность × HP по минутам уровня
        // (включает enrage-бонус ступеней — решение владельца №18:
        // старая кривая по времени остаётся и домножается сверху);
        // −1 — legacy-путь (кривые уровня блока, баланс 16.10).
        float hp;
        if (enemy.HpPerPlayerLevel >= 0f)
        {
            hp = (enemy.Lifepoints + enemy.HpPerPlayerLevel * playerLevel)
                 * _model.DifficultyHpMultiplier
                 * ScalingMath.HordeHpMultiplier(levelTimeSec, _model.HordeHpPerMinute, enrageStage, _model.EnrageHpBonusPerStage);
        }
        else
        {
            // Баланс 16.10: ранняя орда «тоньше» — HordeHpFactorByLevel.
            hp = enemy.Lifepoints
                 * ScalingMath.HordeHpMultiplier(levelTimeSec, _model.HordeHpPerMinute, enrageStage, _model.EnrageHpBonusPerStage)
                 * ScalingMath.LevelAt(_model.HordeHpFactorByLevel, LevelInBlock, 1f)
                 * _model.DifficultyHpMultiplier;
        }
        // Урон (матрица 20.12): DamagePerPlayerLevel >= 0 — «база + коэф ×
        // уровень игрока» × сложность × enrage-бонус ступеней (рост по
        // времени уровня убран — вместо него прогрессия по уровню героя);
        // −1 — legacy-путь (HordeDamagePerMinute).
        if (enemy.DamagePerPlayerLevel >= 0f)
        {
            float enrageDmg = 1f + enrageStage * _model.EnrageDamageBonusPerStage;
            enemy.Damages = enemy.Damages == 0
                ? 0 // Стукач: без урона вообще (AttackRangeOverride 0 — не атакует)
                : (uint)Mathf.Max(1, Mathf.CeilToInt(
                    (enemy.Damages + enemy.DamagePerPlayerLevel * playerLevel)
                    * enrageDmg * _model.DifficultyDamageMultiplier));
        }
        else
        {
            float dmgMul = ScalingMath.HordeDamageMultiplier(levelTimeSec, _model.HordeDamagePerMinute, enrageStage, _model.EnrageDamageBonusPerStage)
                           * _model.DifficultyDamageMultiplier;
            enemy.Damages = (uint)Mathf.Max(1, Mathf.CeilToInt(enemy.Damages * dmgMul));
        }
        // HP (матрица 20.12 + правки 20.12): округление ВНИЗ — порог
        // «сколько попаданий» скачет реже, чем с математическим ceil
        // (при ceil дробный шаг над целым сразу добавлял попадание).
        // Минимум 1, чтобы крошечные значения не давали 0 HP.
        enemy.Lifepoints = Mathf.Max(1, (int)Mathf.Floor(hp));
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
        // Кольцо спавна (матрица 20.12): у каждого типа своё, дистанция —
        // случайное ЦЕЛОЕ из интервала; 0/0 — глобальное 10–18 м.
        float min = enemy.SpawnRadiusMinMeters > 0f ? enemy.SpawnRadiusMinMeters : EnemySpawnMinRange;
        float max = enemy.SpawnRadiusMaxMeters > 0f ? enemy.SpawnRadiusMaxMeters : EnemySpawnMaxRange;
        enemy.Position = _gameManager.GetRandomPosAroundPlayer(Mathf.Round(min), Mathf.Round(max));
        Track(enemy);
    }

    private void Track(Enemy enemy)
    {
        // Зазор перезагрузки сцены: автолоад тикает, пока новой MainScene
        // ещё нет — без защиты GetNode падает с NRE и весь забег вылетает
        // (лог 20.12). Враг в этом кадре просто не спавнится.
        var main = _gameManager.GetNodeOrNull("/root/MainScene");
        if (main == null)
        {
            enemy.QueueFree();
            return;
        }
        enemy.TreeExiting += () =>
        {
            _enemies.Remove(enemy);
            if (PerfCounters.Enabled) PerfCounters.EnemiesFreed++;
        };
        main.AddChild(enemy);
        _enemies.Add(enemy);
        if (PerfCounters.Enabled) PerfCounters.EnemiesSpawned++;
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
                if (PerfCounters.Enabled) PerfCounters.SeparationPairs++;

                Vector3 diff = a.GlobalPosition - b.GlobalPosition;
                float distSq = diff.LengthSquared();
                if (distSq >= radiusSq || distSq < Mathf.Epsilon) continue;
                if (PerfCounters.Enabled) PerfCounters.SeparationCandidates++;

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
