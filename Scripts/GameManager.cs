using Godot;
using System.Collections.Generic;
using SuperheroSurvivors.Combat;
using SuperheroSurvivors.Core;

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

    public LevelUpSystem LevelUp => _levelUp;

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

        // Debug: кнопка спавна босса из Input Map проекта
        if (Input.IsActionJustPressed("SpawnBoss"))
            _enemyManager.SpawnBoss(GameTime);

        // Debug: F9 — манекен босса (проверка приоритета комбо), F10 — доливка орды до 100.
        // F8 не используем: в редакторе Godot она останавливает запущенную сцену.
        if (Input.IsActionJustPressed("DebugSpawnBoss"))
            _enemyManager.SpawnDebugBossMannequin();
        if (Input.IsActionJustPressed("DebugFillHorde"))
            _enemyManager.BeginFillHorde(GameTime, 100);
        _enemyManager.TickFill();

        GameTime += delta;
        _gameTimeLabel.Text = $"{Mathf.FloorToInt(GameTime / 60):00}:{Mathf.FloorToInt(GameTime % 60):00}";

        _enemyManager.TickSeparation();

        _spawnTimer -= delta;
        if (Player == null || _spawnTimer > 0 || _enemyManager.Enemies.Count >= EnemyManager.MaxEnemies) return;

        _spawnTimer = _enemyManager.SpawnInterval(GameTime);
        int batch = _enemyManager.SpawnBatch(GameTime);
        for (int i = 0; i < batch; i++)
            _enemyManager.SpawnEnemy(GameTime);
    }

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
