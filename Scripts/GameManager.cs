using Godot;
using System.Collections.Generic;
using SuperheroSurvivors.Combat;
using SuperheroSurvivors.Core;
using SuperheroSurvivors.Enemies;
using SuperheroSurvivors.UI;

public partial class GameManager : Node
{
    public static GameManager Instance { get; private set; }

    public Player Player { get; set; }
    public double GameTime { get; private set; } = 0;
    public bool IsLevelUpActive { get; set; }

    private EnemyManager _enemyManager;
    private LevelUpSystem _levelUp;
    private PackedScene _xpGemScene;

    private const string HudRootPath = "/root/MainScene/HUD";
    private const string ComboCatalogPath = "res://Resources/Combos/combo_catalog.tres";

    private double _spawnTimer;
    private Label _gameTimeLabel;
    private ProgressBar _playerXpBar;
    private ProgressBar _playerLifeBar;
    private bool _runEndedByDeath; // телеметрия: reason предыдущего забега

    public LevelUpSystem LevelUp => _levelUp;

    /// Текущая ступень enrage (0 = до порога). Считается раз в тик,
    /// кривая ускоряется — спавнер получает готовое число.
    public int EnrageStage { get; private set; }

    private int PlayerLevel => _levelUp?.Level ?? 1;

    public override void _Ready()
    {
        Instance = this;
        ProcessMode = ProcessModeEnum.Always;

        _enemyManager = new EnemyManager(this);
        _xpGemScene = GD.Load<PackedScene>("res://Prefabs/Progression/xp_gem.tscn");

        var catalog = GD.Load<ComboCatalog>(ComboCatalogPath);
        ComboSystem.Initialize(catalog != null ? catalog.Definitions : null);

        GameEvents.XpChanged += OnXpChanged;
        GameEvents.LevelChanged += OnLevelChanged;
        GameEvents.PlayerDamaged += OnPlayerHpChanged;
        GameEvents.PlayerHealed += OnPlayerHpChanged;
        // Призыв миньонов фазой босса (M3) — спавнит менеджер, уважая потолок.
        GameEvents.EnemyPhaseChanged += OnEnemyPhaseChanged;
        // Телеметрия: смерть героя — конец забега, reason для JSON (M3).
        GameEvents.PlayerDied += OnPlayerDied;

        RunTelemetry.Initialize();

        ResolveHud();
    }

    /// Автолоад переживает ReloadCurrentScene: узлы HUD из прошлого забега
    /// к этому моменту уничтожены, а _Ready снова не вызывается.
    /// Перепривязываемся к свежим узлам и сбрасываем состояние забега.
    private bool ResolveHud()
    {
        var hud = GetNodeOrNull(HudRootPath);
        if (hud == null) return false;

        _gameTimeLabel = hud.GetNodeOrNull<Label>("GameTime");
        _playerXpBar = hud.GetNodeOrNull<ProgressBar>("PlayerXPBar");
        _playerLifeBar = hud.GetNodeOrNull<ProgressBar>("PlayerLifeBar");

        var upgradeView = hud.GetNodeOrNull<UpgradeView>("UpgradeContainer");
        _levelUp = new LevelUpSystem(this, upgradeView);

        // Телеметрия забега (M3): дописываем предыдущий забег ДО сброса времени.
        if (GameTime > 0)
            RunTelemetry.Flush(_runEndedByDeath ? "death" : "restart");
        _runEndedByDeath = false;
        RunTelemetry.MarkRunStart();

        // Телеграф эскалации/фаз (M3) — из кода, узла в сцене нет (урок дня 5).
        hud.AddChild(new EnrageAnnouncer());

        GameTime = 0;
        _spawnTimer = 0;
        // Не null: к моменту следующего физического тика новый Player уже создан,
        // иначе SpawnEnemy упадёт с NullReferenceException и забег «замерзнет».
        Player = GetNodeOrNull<Player>("/root/MainScene/Player");
        return true;
    }

    public override void _PhysicsProcess(double delta)
    {
        if (GetTree().Paused) return;

        // После перезапуска сцены старые Label/ProgressBar уже освобождены —
        // без этой проверки каждый тик летит ObjectDisposedException.
        if (!GodotObject.IsInstanceValid(_gameTimeLabel) && !ResolveHud()) return;

        // Enrage (M3): ускорение кривой после порога. Ступень считаем здесь —
        // спавнер, телеграф и телеметрия читают одно число.
        int stage = ScalingMath.EnrageStage(GameTime, _enemyManager.Model.EnrageStartSec, _enemyManager.Model.EnrageStageSec);
        if (stage != EnrageStage)
        {
            EnrageStage = stage;
            if (stage > 0) GameEvents.RaiseEnrageStageChanged(stage);
        }

        // Debug: кнопка спавна босса из Input Map проекта
        if (Input.IsActionJustPressed("SpawnBoss"))
            _enemyManager.SpawnBoss(PlayerLevel);

        // Debug: F9 — манекен босса (проверка приоритета комбо), F10 — доливка орды до 100.
        // F8 не используем: в редакторе Godot она останавливает запущенную сцену.
        if (Input.IsActionJustPressed("DebugSpawnBoss"))
            _enemyManager.SpawnDebugBossMannequin();
        if (Input.IsActionJustPressed("DebugFillHorde"))
            _enemyManager.BeginFillHorde(GameTime, PlayerLevel, EnrageStage, 100);
        _enemyManager.TickFill();

        GameTime += delta;
        _gameTimeLabel.Text = $"{Mathf.FloorToInt(GameTime / 60):00}:{Mathf.FloorToInt(GameTime % 60):00}";

        _enemyManager.TickSeparation();

        // Элиты и мини-боссы по расписанию модели (M3).
        if (_enemyManager.Enemies.Count < EnemyManager.MaxEnemies)
        {
            if (_enemyManager.ShouldSpawnElite(GameTime))
                _enemyManager.SpawnElite(GameTime, PlayerLevel, EnrageStage);
            if (_enemyManager.ShouldSpawnMiniBoss(GameTime))
                _enemyManager.SpawnMiniBoss(PlayerLevel);
        }

        _spawnTimer -= delta;
        if (Player == null || _spawnTimer > 0 || _enemyManager.Enemies.Count >= EnemyManager.MaxEnemies) return;

        _spawnTimer = _enemyManager.SpawnInterval(GameTime, EnrageStage);
        int batch = _enemyManager.SpawnBatch(GameTime);
        for (int i = 0; i < batch; i++)
            _enemyManager.SpawnEnemy(GameTime, PlayerLevel, EnrageStage);
    }

    /// Призыв фазы босса: миньоны вокруг босса, текущие кривые уровня.
    private void OnEnemyPhaseChanged(string phaseName, Vector3 position, int summonCount)
    {
        if (summonCount > 0)
            _enemyManager.SummonMinions(position, summonCount, GameTime, PlayerLevel, EnrageStage);
    }

    private void OnPlayerDied() => _runEndedByDeath = true;

    internal void OnEnemyKilled(Enemy enemy)
    {
        var main = GetNodeOrNull("/root/MainScene");
        if (main == null) return;

        var gem = _xpGemScene.Instantiate<XpGem>();
        gem.Value = enemy.Experience;
        main.AddChild(gem);
        gem.GlobalPosition = enemy.GlobalPosition;
    }

    public Enemy NearestEnemy(Vector3 from) => _enemyManager.Nearest(from);

    /// Регистрация внешнего врага (манекен стенда test_arena) — попадает
    /// в списки таргетинга авто-оружия и комбо.
    public void AdoptEnemy(Enemy enemy) => _enemyManager.TrackExternal(enemy);

    /// Матмодель прогрессии (M3) — для enrage-ступеней и телеметрии.
    public ScalingModel Scaling => _enemyManager.Model;

    /// Все живые враги — для таргетинга цепи/отскока (линейные проходы).
    public IReadOnlyList<Enemy> Enemies => _enemyManager.Enemies;

    public Vector3 GetRandomPosAroundPlayer(float range) => GetRandomPosAroundPlayer(range, range);

    /// Случайная точка в кольце [minRange, maxRange] вокруг игрока.
    /// Минимальный радиус гарантирован: враги не появляются вплотную к герою.
    public Vector3 GetRandomPosAroundPlayer(float minRange, float maxRange)
    {
        var direction = new Vector3(
            (float)GD.RandRange(-1f, 1f),
            0,
            (float)GD.RandRange(-1f, 1f)
        );
        if (direction.LengthSquared() < 0.0001f)
            direction = Vector3.Right;

        float distance = (float)GD.RandRange(minRange, maxRange);
        return Player.GlobalPosition + direction.Normalized() * distance;
    }

    private void OnXpChanged(float current, float needed)
    {
        if (!GodotObject.IsInstanceValid(_playerXpBar)) return;
        _playerXpBar.MaxValue = needed;
        _playerXpBar.Value = current;
    }

    private int _level = 1;
    private void OnLevelChanged(int level)
    {
        _level = level;
        UpdateLifeBar();
    }

    // Урон и лечение — сразу отражаем на полоске HP,
    // иначе игрок не видит, что умирает, и смерть выглядит как внезапный сброс.
    private void OnPlayerHpChanged(float _) => UpdateLifeBar();

    public void UpdateLifeBar()
    {
        if (Player == null) return;
        if (!GodotObject.IsInstanceValid(_playerLifeBar)) return;
        _playerLifeBar.MaxValue = Player.Stats.Final(StatType.MaxHealth);
        _playerLifeBar.Value = Player.CurrentHealth;
    }
}
