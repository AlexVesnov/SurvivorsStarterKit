using Godot;
using System.Collections.Generic;
using SuperheroSurvivors.Combat;
using SuperheroSurvivors.Enemies;

namespace SuperheroSurvivors.Core;

/// Телеметрия забега (M3, решение дня 6; расширена M4): DPS/урон по
/// классам, TTK, полученный урон, минута смерти + золото, сундуки
/// (выпало/открыто/редкость/что выбрали), задачи этажа и порталы, события
/// цепочки уровней, витрина левел-апа (предложено/выбрано), рекордный удар.
/// Пишется JSON в user://telemetry/ — метод калибровки матмодели по
/// реальным данным (исследование 9.1). Тюнинг после каждого плейтеста.
///
/// Статический аккумулятор, как ComboSystem: подписывается один раз,
/// переживает ReloadCurrentScene. Сброс — Reset() из GameManager на рестарте.
public static class RunTelemetry
{
    private static bool _initialized;

    // Урон, нанесённый ИГРОКОМ, по классам врагов. Казнь (combo_execute)
    // считаем отдельно — иначе 1 000 000 по орде роняет статистику DPS.
    private static readonly Dictionary<string, float> DamageByClass = new();
    private static readonly Dictionary<string, int> KillsByClass = new();
    private static readonly Dictionary<string, float> TtkSumByClass = new();  // сумма секунд жизни
    private static readonly Dictionary<Enemy, double> SpawnedAt = new();       // TTK: спавн → смерть

    private static float _damageDealt;
    private static float _comboDamage;
    private static float _damageTaken;
    private static float _maxHit;
    private static bool _playerDied;
    private static double _startedAt = -1; // -1 = забег не начат, Flush писать нечего

    // ── M4: структура забега и экономика ─────────────────────────────────
    private static int _goldCollected;
    private static readonly Dictionary<string, int> ChestsDropped = new();  // источник → сколько
    private static readonly Dictionary<string, int> ChestsOpened = new();   // редкость → сколько
    private static readonly List<string> ChestPicks = new();                // что выбрали
    private static readonly List<string> Levels = new();                    // цепочка: "0:Имя" ...
    private static readonly List<string> Objectives = new();                // "Точки@182.3" ...
    private static double _portalUsedAtSec = -1;
    private static int _levelUpCount;
    private static bool _victory;

    public static void Initialize()
    {
        if (_initialized) return;
        _initialized = true;
        GameEvents.EnemySpawned += OnEnemySpawned;
        GameEvents.EnemyDamaged += OnEnemyDamaged;
        GameEvents.EnemyDied += OnEnemyDied;
        GameEvents.PlayerDamaged += OnPlayerDamaged;
        GameEvents.PlayerDied += OnPlayerDied;

        // M4: события структуры забега — пишем всё, калибруем по факту.
        GameEvents.LevelStarted += OnLevelStarted;
        GameEvents.ObjectiveCompleted += OnObjectiveCompleted;
        GameEvents.PortalUsed += OnPortalUsed;
        GameEvents.Victory += OnVictory;
        GameEvents.ChestDropped += OnChestDropped;
        GameEvents.LevelUpChoice += OnLevelUpChoice;
    }

    public static void MarkRunStart()
    {
        Reset();
        _startedAt = GameManager.Instance != null ? GameManager.Instance.GameTime : 0;
    }

    /// Золото подобрано — зовёт GoldCoin напрямую (дельта, не тотал).
    public static void GoldCollected(int amount) => _goldCollected += amount;

    /// Сундук открыт — зовёт ChestPickup напрямую (редкость знает только он).
    public static void ChestOpened(string rarity, string pickedTitle)
    {
        ChestsOpened[rarity] = ChestsOpened.TryGetValue(rarity, out int c) ? c + 1 : 1;
        ChestPicks.Add(pickedTitle);
    }

    /// Конец забега: дописать JSON и сбросить. reason — "death", "restart",
    /// "level_complete" (уход через портал), "victory". Возвращает данные —
    /// VictoryScreen показывает их же на экране итогов.
    public static Godot.Collections.Dictionary Flush(string reason)
    {
        if (!_initialized || GameManager.Instance == null || _startedAt < 0)
            return new Godot.Collections.Dictionary();

        var ttkAvg = new Dictionary<string, float>();
        foreach (var pair in TtkSumByClass)
        {
            int kills = KillsByClass.TryGetValue(pair.Key, out int k) ? k : 0;
            if (kills > 0) ttkAvg[pair.Key] = pair.Value / kills;
        }

        var data = new Godot.Collections.Dictionary
        {
            ["reason"] = reason,
            ["playerDied"] = _playerDied,
            ["victory"] = _victory,
            ["durationSec"] = (float)(GameManager.Instance.GameTime - _startedAt),
            ["deathMinute"] = _playerDied ? (int)(GameManager.Instance.GameTime / 60.0) : -1,
            ["playerLevel"] = GameManager.Instance.LevelUp?.Level ?? 1,
            ["enrageStage"] = GameManager.Instance.EnrageStage,
            ["difficultyIndex"] = GameManager.Instance.Scaling?.DifficultyIndex ?? 0,
            ["levelIndex"] = RunState.LevelIndex,
            ["goldCollected"] = _goldCollected,
            ["goldAtEnd"] = RunState.Gold,
            ["damageDealt"] = _damageDealt,
            ["comboDamage"] = _comboDamage,
            ["damageTaken"] = _damageTaken,
            ["maxHit"] = _maxHit,
            ["damageByClass"] = ToVariantDict(DamageByClass),
            ["killsByClass"] = ToVariantIntDict(KillsByClass),
            ["ttkAvgByClassSec"] = ToVariantDict(ttkAvg),
            ["chestsDropped"] = ToVariantIntDict(ChestsDropped),
            ["chestsOpened"] = ToVariantIntDict(ChestsOpened),
            ["chestPicks"] = new Godot.Collections.Array<string>(ChestPicks),
            ["levels"] = new Godot.Collections.Array<string>(Levels),
            ["objectives"] = new Godot.Collections.Array<string>(Objectives),
            ["portalUsedAtSec"] = _portalUsedAtSec,
            ["levelUpCount"] = _levelUpCount,
        };

        WriteJson(data);
        Reset();
        return data;
    }

    private static void WriteJson(Godot.Collections.Dictionary data)
    {
        string dir = "user://telemetry";
        if (!DirAccess.DirExistsAbsolute(dir))
            DirAccess.MakeDirRecursiveAbsolute(dir);
        string stamp = Time.GetDatetimeStringFromSystem().Replace(":", "-");
        string path = $"{dir}/run_{stamp}.json";
        using var file = FileAccess.Open(path, FileAccess.ModeFlags.Write);
        if (file == null)
        {
            GD.PushWarning($"RunTelemetry: не удалось записать {path} (err {(int)FileAccess.GetOpenError()})");
            return;
        }
        file.StoreString(Json.Stringify(data, indent: "  "));
        GD.Print($"RunTelemetry: забег записан в {path}");
    }

    private static void Reset()
    {
        DamageByClass.Clear();
        KillsByClass.Clear();
        TtkSumByClass.Clear();
        SpawnedAt.Clear();
        _damageDealt = 0;
        _comboDamage = 0;
        _damageTaken = 0;
        _maxHit = 0;
        _playerDied = false;
        _startedAt = -1;
        _goldCollected = 0;
        ChestsDropped.Clear();
        ChestsOpened.Clear();
        ChestPicks.Clear();
        Levels.Clear();
        Objectives.Clear();
        _portalUsedAtSec = -1;
        _levelUpCount = 0;
        _victory = false;
    }

    private static void OnEnemySpawned(Enemy enemy)
    {
        if (!GodotObject.IsInstanceValid(enemy)) return;
        double now = GameManager.Instance != null ? GameManager.Instance.GameTime : 0;
        SpawnedAt[enemy] = now;
    }

    private static void OnEnemyDamaged(Enemy enemy, DamageResult result)
    {
        var info = result.Info;
        if (!GodotObject.IsInstanceValid(enemy)) return;
        if (info.SourceId == ComboSystem.ExecuteSourceId)
        {
            _comboDamage += result.ActualHpRemoved;
            return; // казнь — не игровой DPS, считаем отдельно
        }
        if (info.SourceId == "enemy") return; // урон ВРАГА по... не бывает, страховка
        _damageDealt += result.ActualHpRemoved;
        if (result.ActualHpRemoved > _maxHit) _maxHit = result.ActualHpRemoved; // рекордный удар (экран итогов)
        string cls = enemy.Class.ToString();
        DamageByClass[cls] = DamageByClass.TryGetValue(cls, out float v) ? v + result.ActualHpRemoved : result.ActualHpRemoved;
    }

    private static void OnEnemyDied(Enemy enemy, DamageResult result)
    {
        if (!GodotObject.IsInstanceValid(enemy)) return;
        string cls = enemy.Class.ToString();
        KillsByClass[cls] = KillsByClass.TryGetValue(cls, out int k) ? k + 1 : 1;

        if (SpawnedAt.TryGetValue(enemy, out double at))
        {
            double now = GameManager.Instance != null ? GameManager.Instance.GameTime : 0;
            TtkSumByClass[cls] = TtkSumByClass.TryGetValue(cls, out float sum) ? sum + (float)(now - at) : (float)(now - at);
            SpawnedAt.Remove(enemy);
        }
    }

    private static void OnPlayerDamaged(float amount) => _damageTaken += amount;

    private static void OnPlayerDied() => _playerDied = true;

    // ── M4: события структуры забега ────────────────────────────────────

    private static void OnLevelStarted(int levelIndex, string levelName)
        => Levels.Add($"{levelIndex}:{levelName}");

    private static void OnObjectiveCompleted(string objectiveType, double levelTimeSec)
        => Objectives.Add($"{objectiveType}@{levelTimeSec:F1}");

    private static void OnPortalUsed()
        => _portalUsedAtSec = GameManager.Instance != null ? GameManager.Instance.GameTime : -1;

    private static void OnVictory() => _victory = true;

    private static void OnChestDropped(string source)
        => ChestsDropped[source] = ChestsDropped.TryGetValue(source, out int c) ? c + 1 : 1;

    private static void OnLevelUpChoice(string[] offered, string picked) => _levelUpCount++;

    private static Godot.Collections.Dictionary ToVariantDict(Dictionary<string, float> src)
    {
        var dst = new Godot.Collections.Dictionary();
        foreach (var pair in src) dst[pair.Key] = pair.Value;
        return dst;
    }

    private static Godot.Collections.Dictionary ToVariantIntDict(Dictionary<string, int> src)
    {
        var dst = new Godot.Collections.Dictionary();
        foreach (var pair in src) dst[pair.Key] = pair.Value;
        return dst;
    }
}
