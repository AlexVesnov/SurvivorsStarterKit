using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using SuperheroSurvivors.Combat;
using SuperheroSurvivors.Core;
using SuperheroSurvivors.Enemies;
using SuperheroSurvivors.Levels;
using SuperheroSurvivors.Progression;
using SuperheroSurvivors.UI;

public partial class GameManager : Node
{
    public static GameManager Instance { get; private set; }

    public Player Player { get; set; }
    public double GameTime { get; private set; } = 0;
    public bool IsLevelUpActive { get; set; }

    private EnemyManager _enemyManager;
    private LevelUpSystem _levelUp;
    private LevelFlow _levelFlow;
    private UpgradeView _upgradeView;
    private ShopData _shopData;

    /// M5: данные магазина между уровнями — читает ShopView.
    public ShopData Shop => _shopData;

    /// Тюнинг комбо-ряда (M6.2) — числа калибровки из ресурса.
    public ComboTuning ComboTuning { get; private set; }

    /// Комбо-ряд текущего забега (M6.2). Сбрасывается между уровнями.
    public ComboRow Row { get; private set; }
    public ComboLoadout Combos { get; private set; }

    /// «Уязвимость» короткой связки ложится на цели с ComboPriority
    /// >= этого порога (мини-боссы/боссы — орда не обязана).
    public int VulnerablePriorityThreshold => 10;

    /// Снимок состояния ряда для GDScript/headless-проверок: ComboRow —
    /// чистый C#-класс ядра, напрямую в Variant не маршаллится.
    public Godot.Collections.Dictionary GetComboRowSnapshot()
    {
        bool open = Row != null && Row.IsOpen;
        var symbols = new Godot.Collections.Array<string>();
        var bridges = new Godot.Collections.Array<int>();
        if (open)
        {
            foreach (var s in Row.OpenSymbols) symbols.Add(s.ToString());
            var (g, y, r) = Row.OpenBridges;
            bridges.Add(g); bridges.Add(y); bridges.Add(r);
        }
        return new Godot.Collections.Dictionary
        {
            ["open"] = open,
            ["length"] = open ? Row.OpenLength : 0,
            ["symbols"] = symbols,
            ["bridges"] = bridges,
            ["window_fraction"] = Row != null ? Row.WindowFraction(GameTime) : 1.0,
        };
    }

    /// Оркестратор текущего уровня цепочки (M4) — задача, портал, финал.
    public LevelFlow LevelFlow => _levelFlow;

    /// Доступ к спавнеру для задач этажа (маркированная цель) и финала.
    internal EnemyManager EnemyManagerRef => _enemyManager;

    /// Витрина выбора — сундуки (M4) показывают в неё же «1 из 3».
    public UpgradeView UpgradeView => _upgradeView;

    private const string HudRootPath = "/root/MainScene/HUD";
    private const string ComboCatalogPath = "res://Resources/Combos/combo_catalog.tres";
    private const string ComboTuningPath = "res://Resources/Combos/combo_tuning.tres";
    private const string ShopDataPath = "res://Resources/Economy/shop_data.tres";

    private double _spawnTimer;
    private Label _gameTimeLabel;
    private ProgressBar _playerXpBar;
    private ProgressBar _playerLifeBar;
    private Label _playerLevelLabel;   // HUD v2 (26.11): уровень у полосы HP
    private Label _playerKillsLabel;   // HUD v2 (26.11): счётчик убийств
    private TextureRect _playerPortrait; // HUD v2 (26.11): портрет героя
    private int _kills;
    private bool _runEndedByDeath; // телеметрия: reason предыдущего забега
    private bool _transitionInProgress;

    public LevelUpSystem LevelUp => _levelUp;

    /// Текущая ступень enrage (0 = до порога). Считается раз в тик,
    /// кривая ускоряется — спавнер получает готовое число.
    public int EnrageStage { get; private set; }

    /// Плейтест 17.10 (владелец): эскалационный контент 3-й сложности —
    /// только со 2-го блока (с 6-го уровня). Гейт общий: без enrage-стадий,
    /// без разносчиков и без мини-босса по расписанию на уровнях 1–5,
    /// иначе мини-босс в 165 с падает «из ниоткуда» без телеграфа шкалы.
    private bool EscalationGatedOff => _enemyManager.Model.DifficultyIndex == 2
        && RunState.LevelIndex < 5;

    private int PlayerLevel => _levelUp?.Level ?? 1;

    public override void _Ready()
    {
        Instance = this;
        ProcessMode = ProcessModeEnum.Always;

        _enemyManager = new EnemyManager(this);

        var catalog = GD.Load<ComboCatalog>(ComboCatalogPath);
        ComboSystem.Initialize(catalog != null ? catalog.Definitions : null);

        _shopData = GD.Load<ShopData>(ShopDataPath);

        ComboTuning = GD.Load<ComboTuning>(ComboTuningPath);
        Row = new ComboRow(ComboTuning != null ? ComboTuning.ToParams() : ComboTuningParams.Default);

        GameEvents.XpChanged += OnXpChanged;
        GameEvents.LevelChanged += OnLevelChanged;
        GameEvents.PlayerDamaged += OnPlayerHpChanged;
        GameEvents.PlayerHealed += OnPlayerHpChanged;
        // Призыв миньонов фазой босса (M3) — спавнит менеджер, уважая потолок.
        GameEvents.EnemyPhaseChanged += OnEnemyPhaseChanged;
        // Телеметрия: смерть героя — конец забега, reason для JSON (M3).
        GameEvents.PlayerDied += OnPlayerDied;

        RunTelemetry.Initialize();
        ItemProcs.Initialize(); // 2-7: проки предметов на шине GameEvents
        RunState.Resetting += ResetTransientRunState;

        ResolveHud();
    }

    private static void ResetTransientRunState()
    {
        ComboSystem.ResetTransient();
        TarSwarm.ResetForNewRun();
        ItemProcs.ResetForNewRun();
    }

    /// Автолоад переживает ReloadCurrentScene: узлы HUD из прошлого забега
    /// к этому моменту уничтожены, а _Ready снова не вызывается.
    /// Перепривязываемся к свежим узлам и сбрасываем состояние забега.
    private bool ResolveHud()
    {
        // Никаких принудительных GC.Collect: переход оформлен явным
        // lifecycle в ReloadScene, старые ссылки очищены до deferred reload.
        var hud = GetNodeOrNull(HudRootPath);
        if (hud == null) return false;

        _gameTimeLabel = hud.GetNodeOrNull<Label>("GameTime");
        _playerXpBar = hud.GetNodeOrNull<ProgressBar>("PlayerXPBar");
        _playerLifeBar = hud.GetNodeOrNull<ProgressBar>("PlayerLifeBar");
        _playerLevelLabel = hud.GetNodeOrNull<Label>("PlayerLevel");
        _playerKillsLabel = hud.GetNodeOrNull<Label>("PlayerKills");
        _playerPortrait = hud.GetNodeOrNull<TextureRect>("PlayerPortrait");
        GameEvents.EnemyDied -= OnEnemyDiedHud; // защита от повторного ResolveHud
        GameEvents.EnemyDied += OnEnemyDiedHud;
        _kills = 0;
        if (_playerKillsLabel != null) _playerKillsLabel.Text = "УБИТО: 0";

        var upgradeView = hud.GetNodeOrNull<UpgradeView>("UpgradeContainer");
        _upgradeView = upgradeView;
        _levelUp = new LevelUpSystem(this, upgradeView);

        // Телеметрия забега (M3): дописываем предыдущий забег ДО сброса времени.
        if (GameTime > 0)
            RunTelemetry.Flush(_runEndedByDeath ? "death" : "restart");
        _runEndedByDeath = false;
        RunTelemetry.MarkRunStart();

        // Телеграф эскалации/фаз (M3) — из кода, узла в сцене нет (урок дня 5).
        hud.AddChild(new EnrageAnnouncer());

        // M4: свежий уровень цепочки — расписания спавна и оркестратор.
        // Порядок важен: сначала Player (точки задачи спавнятся от его
        // позиции), потом LevelFlow, потом витрины HUD.
        _enemyManager.ResetSchedule();
        GameTime = 0;
        _spawnTimer = 0;
        // Комбо-ряд не живёт между уровнями: новый уровень — чистый ряд.
        Row?.Reset();

        // Сложность выбрана на экране старта (start_weapon.tscn, 26.11) —
        // применяем к модели ДО создания LevelFlow и первого тика спавна.
        _enemyManager.Model.DifficultyIndex = RunState.DifficultyIndex;

        // Не null: к моменту следующего физического тика новый Player уже создан,
        // иначе SpawnEnemy упадёт с NullReferenceException и забег «замерзнет».
        Player = GetNodeOrNull<Player>("/root/MainScene/Player");

        // Невидимые стены арены (плейтест 14.10) — до задачи: точки считают
        // границы арены, герой не уходит на тёмную область за полом.
        EnsureArenaWalls();

        _levelFlow?.Dispose();
        _levelFlow = _diagnosticsSuspendDirector ? null : new LevelFlow(this);

        // M6.5/арена: видимый блок (город/порт) по данным уровня цепочки.
        // Сцена перезагружается между уровнями — своп выполняется на загрузке.
        ApplyArenaBlock(_levelFlow?.CurrentLevel?.ArenaBlock ?? 1);

        // M4: переносим забег между уровнями — билд/HP/опыт/золото из RunState.
        ApplyRunState();

        // Специализация героя (25.11): один раз при старте СВЕЖЕГО забега —
        // модификаторы со SourceId hero_spec. На уровнях 2+ эффект уже
        // захвачен в RunState.Stats (портал) и восстановлен ApplyRunState —
        // повторное применение задублировало бы модификаторы.
        if (RunState.HeroPicked && !RunState.HasState)
            HeroSpec.Apply(Player, RunState.HeroIndex, RunState.SpecializationIndex);

        // Золото (M4) и таймлайн enrage (M4) — из кода (урок дня 5).
        hud.AddChild(new GoldCounter
        {
            // HUD v2: золото справа сверху, под счётчиком убийств.
            AnchorLeft = 1f, AnchorRight = 1f, AnchorTop = 0f, AnchorBottom = 0f,
            OffsetLeft = -220, OffsetRight = -20, OffsetTop = 70, OffsetBottom = 110,
            HorizontalAlignment = HorizontalAlignment.Right,
        });
        hud.AddChild(new EnrageTimeline());

        // HUD v2: портрет выбранного героя у полосы HP.
        if (_playerPortrait != null)
        {
            string artPath = RunState.HeroIndex switch
            {
                1 => "res://Resources/UI/Art/hero_tarantul.png",
                2 => "res://Resources/UI/Art/hero_elementalist.png",
                3 => "res://Resources/UI/Art/hero_deadpool.jpg",
                _ => "res://Resources/UI/Art/hero_oma.jpg",
            };
            var tex = GD.Load<Texture2D>(artPath);
            if (tex != null) _playerPortrait.Texture = tex;
        }
        if (_playerLevelLabel != null)
            _playerLevelLabel.Text = _level.ToString();

        // Квадраты кулдаунов способностей + открытая связка (M6.2+6.6).
        hud.AddChild(new ComboHud());

        // M6.4+/26.11: стартовое оружие выбрано на экране сложности (ДО
        // загрузки арены) — экипируем первой руке из RunState. Фолбэк:
        // первое ручное из каталога (прямой запуск main_scene без меню).
        if (!RunState.HasState && RunState.LevelIndex == 0
            && !Player.GetChildren().OfType<AutoWeapon>().Any())
            EquipStartWeapon();
        RefreshComboLoadout();
        _transitionInProgress = false;
        return true;
    }

    /// Пересоздать N−1 соседних способностей после покупки/продажи/перестановки.
    public void RefreshComboLoadout()
    {
        if (Player == null || !GodotObject.IsInstanceValid(Player)) return;
        Combos = Player.GetNodeOrNull<ComboLoadout>("ComboLoadout");
        if (Combos == null)
        {
            Combos = new ComboLoadout { Name = "ComboLoadout" };
            Player.AddChild(Combos);
        }
        Combos.Rebuild();
    }

    /// Экипировка стартового оружия первой руке (26.11): выбор сделан на
    /// экране сложности, id — в RunState.StartWeaponId. Имя ноды —
    /// PascalCase от WeaponId: переживает захват/восстановление RunState
    /// (поиск по имени идёт первым).
    private void EquipStartWeapon()
    {
        var catalog = _shopData?.CatalogFor(RunState.HeroIndex);
        if (catalog == null) return;
        var config = catalog.FirstOrDefault(c => c != null
            && c.Slot == WeaponSlot.Hand && c.WeaponId == RunState.StartWeaponId)
            ?? catalog.FirstOrDefault(c => c != null && c.Slot == WeaponSlot.Hand);
        if (config == null || string.IsNullOrEmpty(config.WeaponScenePath)) return;
        var scene = GD.Load<PackedScene>(config.WeaponScenePath);
        if (scene == null) return;
        var weapon = scene.Instantiate<AutoWeapon>();
        weapon.Config = config;
        // Схема 2: бесплатное стартовое оружие сразу боеспособно на базе 0.
        weapon.SetLevel(0);
        weapon.Name = string.Concat(config.WeaponId.Split('_')
            .Select(s => s.Length > 0 ? char.ToUpperInvariant(s[0]) + s[1..] : s));
        Player.AddChild(weapon);
    }

    public override void _PhysicsProcess(double delta)
    {
        if (GetTree().Paused) return;

        // После перезапуска сцены старые Label/ProgressBar уже освобождены —
        // без этой проверки каждый тик летит ObjectDisposedException.
        if (!GodotObject.IsInstanceValid(_gameTimeLabel) && !ResolveHud()) return;

        // Enrage (M3): ускорение кривой после порога. Ступень считаем здесь —
        // спавнер, телеграф и телеметрия читают одно число.
        // Баланс 16.10: старт enrage зависит от УРОВНЯ СЛОЖНОСТИ (1–2 без
        // эскалации, 3-я — позже, 4–5 — полный темп; решение владельца).
        // Плейтест 17.10 (владелец): эскалация 3-й сложности — только со
        // 2-го блока (с 6-го уровня): на уровнях 1–5 её нет совсем, даже
        // в затянувшемся бою с боссом.
        double enrageStart = _enemyManager.Model.EnrageStartSecFor(_enemyManager.Model.DifficultyIndex);
        if (EscalationGatedOff)
            enrageStart = double.MaxValue;
        int stage = ScalingMath.EnrageStage(GameTime, enrageStart, _enemyManager.Model.EnrageStageSec);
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

        // PERF-00: TickFill/GameTime/separation уже выполнены, но естественный
        // директор, задачи и автоспавн не добавляют неконтролируемую нагрузку.
        if (_diagnosticsSuspendDirector) return;

        // Элиты и мини-боссы по расписанию модели (M3).
        // M4: на финальном уровне мини-босс уровня не спавнится — там супербосс.
        if (_enemyManager.Enemies.Count < EnemyManager.MaxEnemies)
        {
            if (_enemyManager.ShouldSpawnElite(GameTime))
                _enemyManager.SpawnElite(GameTime, PlayerLevel, EnrageStage);
            if ((_levelFlow == null || !_levelFlow.IsFinal) && !EscalationGatedOff
                && _enemyManager.ShouldSpawnMiniBoss(GameTime))
                _enemyManager.SpawnMiniBoss(PlayerLevel);
            // M4: разносчики сундуков — только внутри enrage-стадии, без потолка.
            if (EnrageStage > 0 && _enemyManager.ShouldSpawnEnrageMiniBoss(GameTime))
                _enemyManager.SpawnEnrageMiniBoss(PlayerLevel);
        }

        // M4: оркестратор уровня (задача → портал; финал → супербосс → победа).
        _levelFlow?.Tick(GameTime);

        // Комбо-ряд (M6.2): связка, у которой кончилось окно без новых
        // ударов, закрывается здесь — финишер исполняет ComboFinisher.
        if (Row != null && Row.Tick(GameTime, out var comboResolution))
            ComboFinisher.Execute(comboResolution);

        _spawnTimer -= delta;
        // IsInstanceValid: в зазоре ReloadCurrentScene Player — уже мёртвый
        // объект (не null!), без проверки спавн падает на GlobalPosition /
        // /root/MainScene и тянет вылет (лог 20.12, переход на 3-й уровень).
        if (Player == null || !GodotObject.IsInstanceValid(Player)
            || _spawnTimer > 0 || _enemyManager.Enemies.Count >= EnemyManager.MaxEnemies) return;

        _spawnTimer = _enemyManager.SpawnInterval(GameTime, EnrageStage);
        // Ранняя волна (решение владельца 20.12): первые 30 с уровня HP от
        // времени не растёт (мёртвая зона в HordeHpMultiplier) — компенсируем
        // чуть более частым спавном: ×0.85 к интервалу ≈ +2–3 врага на
        // каждые 10 с раннего уровня (~+6–9 за 30 с против старого темпа).
        if (GameTime < ScalingMath.EarlyGrowthDelaySec)
            _spawnTimer *= 0.85f;
        int batch = _enemyManager.SpawnBatch(GameTime);
        for (int i = 0; i < batch; i++)
            _enemyManager.SpawnEnemy(GameTime, PlayerLevel, EnrageStage);
    }

    /// Призыв фазы босса: миньоны вокруг босса, текущие кривые уровня.
    private void OnEnemyPhaseChanged(Enemy source, string phaseName, Vector3 position, int summonCount)
    {
        if (summonCount > 0)
            _enemyManager.SummonMinions(source, position, summonCount, GameTime, PlayerLevel, EnrageStage);
    }

    private void OnPlayerDied() => _runEndedByDeath = true;

    internal void OnEnemyKilled(Enemy enemy)
    {
        // Опыт (M4, правка по плейтесту): начисляем сразу за убийство —
        // подбираемых гемов XP больше нет, по полю остаются только монетки.
        // M8.2: ×(1 + % опыта героя) — модификатор из карточки/билда.
        // Баланс 18.10 (ужатие пейсинга ×0,5): ×1,5 — компенсация убийств,
        // иначе темп прокачки героя вдвое просел бы.
        float xpMult = Player != null ? 1f + Player.Stats.Final(StatType.ExperiencePercent) : 1f;
        // PERF-00: уровень/оружие уже заданы билдом; всплывающая витрина
        // ставила бы дерево на паузу и превращала бы benchmark в ожидание UI.
        if (!_diagnosticsSuspendDirector)
            _levelUp?.AddXp(enemy.Experience * 1.5f * xpMult);

        var main = GetNodeOrNull("/root/MainScene");
        if (main == null) return;

        DropLoot(enemy, main);
    }

    /// Лут M4: золото падает только с убийств (решение владельца) — монетки
    /// подбираются радиусом; сундук — гарантированно с носителей (флаг
    /// DropsChest: мини-босс уровня/разносчик/цель задачи/супербосс) или
    /// по шансу из модели с орды/элит. Редкость — данные, в M4 уходит
    /// в телеметрию (пулы редких наград — отдельная проработка).
    private void DropLoot(Enemy enemy, Node main)
    {
        var model = _enemyManager.Model;

        // Монеты: матрица владельца 28.10 — GoldCoins >= 0 задаёт точное
        // число (всегда падает), −1 = старая схема модели (шанс с орды).
        int coins = enemy.GoldCoins >= 0 ? enemy.GoldCoins
            : enemy.ComboPriority >= Enemy.ComboLimitExemptPriority ? model.GoldCoinsMiniBoss
            : enemy.Class.IsElite() ? model.GoldCoinsElite
            // Баланс 15.10: с орды монетка падает по шансу (плотность выросла,
            // доход «убийство = монетка» разгонял экономику).
            : GD.Randf() < model.CoinDropChanceHorde ? model.GoldCoinsHorde
            : 0;
        for (int i = 0; i < coins; i++)
        {
            var coin = new GoldCoin { Value = 1 };
            main.AddChild(coin);
            // Разлетаются веером от трупа — подбор радиусом подхватит.
            var offset = new Vector3((float)GD.RandRange(-1f, 1f), 0f, (float)GD.RandRange(-1f, 1f));
            if (offset.LengthSquared() < 0.01f) offset = Vector3.Right;
            coin.GlobalPosition = enemy.GlobalPosition
                + offset.Normalized() * (float)GD.RandRange(0.4f, 1.2f);
        }

        string chestSource = null;
        if (enemy.DropsChest)
        {
            // Баланс 15.10 (плейтест): сундук с мини-босса — шанс 20%, со
            // супербосса — всегда (решение владельца: за уровень 1–2 сундука,
            // а не куча). Орда/элита — шансы модели (0.1% / 2%).
            bool drops = enemy.Class == EnemyClass.Boss || GD.Randf() < model.ChestChanceMiniBoss;
            if (drops)
                chestSource = enemy.Class == EnemyClass.Boss ? "Boss"
                    : enemy.Name == "EnrageMiniBoss" ? "EnrageMiniBoss"
                    : "MiniBoss";
        }
        else
        {
            float roll = GD.Randf();
            // ChestChance префаба (матрица 28.10) побеждает шансы модели.
            chestSource = enemy.ChestChance >= 0f
                ? (roll < enemy.ChestChance
                    ? (enemy.Class.IsElite() ? "Elite" : "Horde")
                    : null)
                : enemy.Class.IsElite()
                ? (roll < model.ChestDropChanceElite ? "Elite" : null)
                : (roll < model.ChestDropChanceHorde ? "Horde" : null);
        }
        if (chestSource == null) return;

        string rarity = "normal";
        float strongChance = chestSource switch
        {
            "MiniBoss" or "EnrageMiniBoss" or "Boss" => model.ChestStrongChanceMiniBoss,
            "Elite" => model.ChestStrongChanceElite,
            _ => model.ChestStrongChanceHorde,
        };
        if (GD.Randf() < strongChance) rarity = "strong";
        if (rarity == "strong" && GD.Randf() < model.ChestSuperChance) rarity = "super";

        var chest = new ChestPickup { Rarity = rarity };
        main.AddChild(chest);
        chest.GlobalPosition = enemy.GlobalPosition;
        GameEvents.RaiseChestDropped(chestSource);
    }

    // ── M4: перенос забега между уровнями цепочки ───────────────────────

    /// Снять состояние героя в RunState — вызывается при уходе через портал
    /// ДО перезагрузки сцены. Новый уровень применит его к свежему герою.
    public void CaptureRunState()
    {
        if (Player == null || !GodotObject.IsInstanceValid(Player)) return;

        RunState.Weapons.Clear();
        foreach (var weapon in Player.GetChildren().OfType<AutoWeapon>())
        {
            // Служебные имена вида «@Node3D@77» (конфликт при AddChild без
            // force_readable_name) не переживают перезагрузку сцены —
            // заменяем на читаемое уникальное, пока забег не потерял дубликат.
            string nodeName = weapon.Name;
            if (nodeName.StartsWith('@'))
            {
                nodeName = UniqueWeaponNodeName(weapon);
                weapon.Name = nodeName;
            }
            RunState.Weapons.Add(new RunState.WeaponBuild
            {
                NodeName = nodeName,
                InstanceId = weapon.InstanceId,
                ConfigPath = weapon.Config?.ResourcePath ?? "",
                Level = weapon.Level,
                Grade = weapon.Grade,
                InvestedGold = weapon.InvestedGold,
            });
        }

        RunState.Stats.Clear();
        foreach (var (stat, mod) in Player.Stats.AllModifiers())
        {
            // Сериализуем только permanent choices. Производные эффекты
            // предметов/оружия и временные баффы пересчитает новая сцена.
            if (!RunState.IsPersistentStatSource(mod.SourceId)) continue;
            RunState.Stats.Add(new RunState.StatBuild
            {
                Stat = stat,
                SourceId = mod.SourceId,
                Additive = mod.Additive,
                Multiplicative = mod.Multiplicative,
            });
        }

        RunState.Health = Player.CurrentHealth;
        RunState.PlayerLevel = _levelUp?.Level ?? 1;
        RunState.Xp = _levelUp?.XpCurrent ?? 0f;
        // Комбо-план: убрали/получили оружие — план приводим к экипировке.
        RunState.SyncComboOrder(RunState.Weapons.Select(w => w.InstanceId));
        RunState.MarkCaptured();
    }

    /// ConfigPath оружия в билде — «.../grom.tres» → «grom» (WeaponId).
    private static string NodeNameToWeaponId(RunState.WeaponBuild build)
    {
        if (string.IsNullOrEmpty(build.ConfigPath)) return build.NodeName;
        string file = build.ConfigPath.Replace("\\", "/");
        int slash = file.LastIndexOf('/');
        int dot = file.LastIndexOf('.');
        return dot > slash ? file.Substring(slash + 1, dot - slash - 1) : file.Substring(slash + 1);
    }

    /// Читаемое уникальное имя ноды оружия: «Grom», «Grom2», «Grom3»…
    /// Служебные «@Node3D@N» не переживают перезагрузку сцены — заменяем.
    private string UniqueWeaponNodeName(AutoWeapon weapon)
    {
        string baseName = weapon.WeaponId; // «grom» → «Grom»
        if (string.IsNullOrEmpty(baseName)) baseName = "Weapon";
        baseName = char.ToUpperInvariant(baseName[0]) + baseName.Substring(1);
        var taken = new HashSet<StringName>(Player.GetChildren().Select(c => c.Name));
        if (!taken.Contains(baseName)) return baseName;
        for (int i = 2; i < 100; i++)
        {
            string candidate = $"{baseName}{i}";
            if (!taken.Contains(candidate)) return candidate;
        }
        return baseName;
    }

    /// Применить RunState к свежему герою новой сцены (уровень 2+ цепочки).
    /// Оружия восстанавливаем повтором Upgrade() — переживает и эволюцию,
    /// и пересборку визуала уровня наследников.
    private void ApplyRunState()
    {
        if (!RunState.HasState || Player == null) return;

        // M8.4 (дубли): восстанавливаем последовательно, исключая уже
        // занятые ноды — иначе при двух одинаковых оружиях фолбэк по
        // ConfigPath мог бы применить уровень одного экземпляра другому.
        var restored = new HashSet<AutoWeapon>();
        int restoreIndex = 0;
        foreach (var build in RunState.Weapons)
        {
            restoreIndex++;
            // Сначала ищем по имени ноды (переживает эволюцию: эволюция
            // переиспользует сцену базового оружия), потом по конфигу,
            // потом создаём ноду — M5: оружие куплено в магазине, в свежей
            // сцене его детей нет. Служебные имена «@Node3D@N» не ищем:
            // на свежей сцене таких узлов нет, а созданная нода с таким
            // именем потерялась бы при следующем захвате.
            bool serviceName = string.IsNullOrEmpty(build.NodeName) || build.NodeName.StartsWith('@');
            AutoWeapon weapon = serviceName ? null : Player.GetNodeOrNull(build.NodeName) as AutoWeapon;
            if (weapon == null)
                weapon = Player.GetChildren().OfType<AutoWeapon>()
                    .FirstOrDefault(w => !restored.Contains(w)
                        && w.Config?.ResourcePath == build.ConfigPath);
            if (weapon == null)
            {
                var config = GD.Load<WeaponConfig>(build.ConfigPath);
                if (config == null || string.IsNullOrEmpty(config.WeaponScenePath)) continue;
                var scene = GD.Load<PackedScene>(config.WeaponScenePath);
                if (scene == null) continue;
                weapon = scene.Instantiate<AutoWeapon>();
                weapon.Config = config;
                weapon.SetInstanceId(!string.IsNullOrEmpty(build.InstanceId)
                    ? build.InstanceId : $"restored_{restoreIndex}_{NodeNameToWeaponId(build)}");
                // force_readable_name: конфликт «Grom»/«Grom» получит «Grom2»,
                // а не служебное «@Node3D@N» — дубликат переживёт уровень.
                if (!serviceName) weapon.Name = build.NodeName;
                Player.AddChild(weapon, forceReadableName: true);
            }
            // Помечаем ПОСЛЕ создания: созданная нода тоже занята — иначе
            // второй дубликат того же конфига находил её фолбэком и терялся
            // (баг: покупка двух одинаковых оружий, второе пропадало на
            // следующем уровне).
            restored.Add(weapon);
            weapon.SetInstanceId(!string.IsNullOrEmpty(build.InstanceId)
                ? build.InstanceId : $"restored_{restoreIndex}_{NodeNameToWeaponId(build)}");

            // Дизайн v2.1: грейд ДО цикла — иначе гейты 5/10 остановят
            // восстановление оружия за границами.
            weapon.SetGrade(build.Grade);
            weapon.InvestedGold = build.InvestedGold; // 2-8: вложения переживают уровень
            // Стартовое оружие 0 уровня: свежая сцена создаёт его с ур. 1
            // (дефолт конструктора) — возвращаем «спящее» состояние явно,
            // цикл Upgrade() ниже с нулевым билдом не крутится сам.
            if (build.Level == 0) weapon.SetLevel(0);

            int guard = 0; // защита от рассинхрона данных: не крутим вечно
            while (weapon.Level < build.Level && guard++ < 25)
                weapon.Upgrade();
        }

        RunState.Stats.RemoveAll(build => !RunState.IsPersistentStatSource(build.SourceId));
        // Свежий герой и восстановленное оружие могут уже создать свои
        // модификаторы. Удаляем только источники из снимка, затем восстанавливаем
        // весь мультисет: ни случайных GUID, ни накопления копий между уровнями.
        foreach (string sourceId in RunState.Stats.Select(build => build.SourceId).Distinct())
            Player.Stats.RemoveModifiersFrom(sourceId);
        foreach (var build in RunState.Stats)
            Player.Stats.AddModifier(build.Stat,
                new StatModifier(build.SourceId, build.Additive, build.Multiplicative));

        // Динамические предметы восстанавливаются из ItemCopies, а не из Stats.
        ItemDynamics.Refresh(Player);
        _levelUp?.Restore(RunState.PlayerLevel, RunState.Xp);

        float health = RunState.Health > 0f ? RunState.Health : Player.Stats.Final(StatType.MaxHealth);
        Player.SetHealth(health);
        GameEvents.RaiseGoldChanged(RunState.Gold);
        // План комбо: свежий уровень — свежая экипировка, приводим порядок.
        RunState.SyncComboOrder(Player.GetChildren().OfType<AutoWeapon>().Select(w => w.InstanceId));
        UpdateLifeBar();
    }

    /// M4: финальный супербосс убит — победа. Экран итогов, забег в архив.
    public void OnVictory()
    {
        var data = RunTelemetry.Flush("victory");
        var hud = GetNodeOrNull(HudRootPath);
        hud?.AddChild(new VictoryScreen(data));
        RunState.Reset(); // следующий забег начнётся с 1-го уровня
    }

    public void ReloadScene()
    {
        if (_transitionInProgress) return;
        _transitionInProgress = true;

        // Автолоад переживает сцену: сначала разрываем подписки и ссылки на
        // старые ноды, затем просим reload deferred, вне текущего callback.
        GameEvents.EnemyDied -= OnEnemyDiedHud;
        _levelFlow?.Dispose();
        _levelFlow = null;
        _levelUp = null;
        _upgradeView = null;
        Combos = null;
        Player = null;
        _gameTimeLabel = null;
        _playerXpBar = null;
        _playerLifeBar = null;
        _playerLevelLabel = null;
        _playerKillsLabel = null;
        _playerPortrait = null;
        ComboSystem.ResetTransient();
        TarSwarm.ResetForNewRun();
        VfxRouter.ResetForSceneChange();
        GetTree().Paused = false;
        GetTree().CallDeferred(SceneTree.MethodName.ReloadCurrentScene);
    }

    // ── M5: магазин между уровнями ──────────────────────────────────────

    /// Начислить золото забега (сундуки/награды/отладка). Публичный мост —
    /// из GDScript RunState не достать (C#-статик без глобального класса).
    public void GrantGold(int amount)
    {
        RunState.Gold = Mathf.Max(0, RunState.Gold + amount);
        GameEvents.RaiseGoldChanged(RunState.Gold);
    }

    // ── M6.5: отладка блоков (мосты для headless-чеков, как F9/F10) ──────

    /// Диагностический снимок для GDScript: чистые C# RunState/StatBlock и
    /// неэкспортированные свойства AutoWeapon иначе недоступны из Variant.
    /// Только чтение; боевые формулы и восстановление состояния не меняет.
    public Godot.Collections.Dictionary GetRunStateSnapshot()
    {
        var weapons = new Godot.Collections.Array<Godot.Collections.Dictionary>();
        var stats = new Godot.Collections.Array<Godot.Collections.Dictionary>();
        var finals = new Godot.Collections.Dictionary();
        if (Player != null && GodotObject.IsInstanceValid(Player))
        {
            foreach (var weapon in Player.GetChildren().OfType<AutoWeapon>().OrderBy(w => w.Name.ToString()))
            {
                var current = weapon.Current;
                weapons.Add(new Godot.Collections.Dictionary
                {
                    ["node_name"] = weapon.Name.ToString(),
                    ["weapon_id"] = weapon.WeaponId,
                    ["config_path"] = weapon.Config?.ResourcePath ?? "",
                    ["level"] = weapon.Level,
                    ["grade"] = weapon.Grade,
                    ["invested_gold"] = weapon.InvestedGold,
                    ["current"] = new Godot.Collections.Dictionary
                    {
                        ["damage"] = current.Damage,
                        ["cooldown"] = current.CooldownSec,
                        ["range"] = current.AttackRange,
                        ["area"] = current.AreaRadius,
                        ["amount"] = current.Amount,
                        ["projectile_speed"] = current.ProjectileSpeed,
                        ["lifetime"] = current.Lifetime,
                        ["crit_chance"] = current.CritChanceBonus,
                        ["crit_multiplier"] = current.CritMultiplier,
                        ["knockback"] = current.Knockback,
                        ["pierce"] = current.Pierce,
                        ["bounces"] = current.Bounces,
                        ["seek_radius"] = current.SeekRadius,
                        ["arc"] = current.ArcAngle,
                    },
                });
            }
            foreach (var (stat, mod) in Player.Stats.AllModifiers()
                .OrderBy(x => x.Stat.ToString()).ThenBy(x => x.Mod.SourceId))
            {
                stats.Add(new Godot.Collections.Dictionary
                {
                    ["stat"] = stat.ToString(), ["source_id"] = mod.SourceId,
                    ["additive"] = mod.Additive, ["multiplicative"] = mod.Multiplicative,
                });
            }
            foreach (StatType stat in Enum.GetValues<StatType>())
                finals[stat.ToString()] = Player.Stats.Final(stat);
        }
        return new Godot.Collections.Dictionary
        {
            ["level_index"] = RunState.LevelIndex,
            ["player_level"] = PlayerLevel,
            ["health"] = Player?.CurrentHealth ?? 0f,
            ["gold"] = RunState.Gold,
            ["weapons"] = weapons,
            ["stats"] = stats,
            ["final_stats"] = finals,
            ["scene_instance_id"] = (long)(GetTree().CurrentScene?.GetInstanceId() ?? 0),
        };
    }

    /// Детерминированная исходная точка integration-харнесса переходов.
    /// Не используется игрой: создаёт оружие, один модификатор и RunState.
    public void DebugPrepareTransitionBaseline(string configPath, int level, int grade, int investedGold)
    {
        if (Player == null || !GodotObject.IsInstanceValid(Player)) return;
        var config = GD.Load<WeaponConfig>(configPath);
        var scene = config != null ? GD.Load<PackedScene>(config.WeaponScenePath) : null;
        if (scene == null) return;
        var weapon = scene.Instantiate<AutoWeapon>();
        weapon.Config = config;
        Player.AddChild(weapon, forceReadableName: true);
        weapon.SetGrade(grade);
        weapon.SetLevel(level);
        weapon.InvestedGold = investedGold;
        Player.Stats.AddModifier(StatType.MaxHealth, new StatModifier("debug_transition", 25f, 1f));
        CaptureRunState();
    }

    /// Прыжок по цепочке уровней (0-based): захват состояния и перезагрузка
    /// сцены. Без прохождения — проверяем концы блоков и финал.
    public void DebugJumpToLevel(int index)
    {
        if (Player != null && GodotObject.IsInstanceValid(Player)) CaptureRunState();
        RunState.LevelIndex = Mathf.Max(0, index);
        ReloadScene();
    }

    /// Текущий индекс уровня цепочки (диагностика чеков).
    public int DebugLevelIndex => RunState.LevelIndex;

    /// Уровень героя (диагностика чеков пейсинга).
    public int DebugPlayerLevel => PlayerLevel;

    /// Начислить опыт напрямую (мост для headless-чеков витрины левел-апа:
    /// шаг 2, регресс «витрина — только характеристики героя»).
    public void DebugAddXp(float value) => _levelUp?.AddXp(value);

    /// Форсировать спавн супербосса (связка смерти → конец блока/победа).
    public Enemy DebugSpawnFinalBoss() => _enemyManager.SpawnFinalBoss(_levelUp?.Level ?? 1);

    /// Убить всех боссов уровня — без боя проверяем исход уровня.
    public void DebugKillBosses()
    {
        foreach (var enemy in _enemyManager.Enemies)
            if (GodotObject.IsInstanceValid(enemy) && enemy.Class == EnemyClass.Boss)
                enemy.TakeDamages(DamageInfo.Auto("debug", enemy.Lifepoints + 9999f, DamageType.Kinetic));
    }

    /// Канал портала завершён (LevelFlow.ExitLevel): вместо мгновенной
    /// перезагрузки — пауза и экран магазина. Покупки вносятся в билд
    /// героя сразу; финал уровня — в FinishLevelExit по кнопке «Дальше».
    public void OpenShop()
    {
        var hud = GetNodeOrNull(HudRootPath);
        if (hud == null || _shopData == null || !GodotObject.IsInstanceValid(Player)) { FinishLevelExit(); return; }
        GetTree().Paused = true;
        hud.AddChild(new ShopView());
    }

    /// Магазин закрыт — состояние в RunState, телеметрия, следующий уровень.
    /// Решение владельца (плейтест 12.10): между уровнями HP восстанавливается
    /// ПОЛНОСТЬЮ. Лечим ДО захвата состояния — RunState увезёт полный запас
    /// на следующий уровень (вариант «лечение за золото» пока не делаем,
    /// при желании станет предметом магазина).
    public void FinishLevelExit()
    {
        if (Player != null && GodotObject.IsInstanceValid(Player))
            Player.Heal(Player.Stats.Final(StatType.MaxHealth));
        CaptureRunState();
        RunTelemetry.Flush("level_complete");
        ReloadScene();
    }

    // ── Esc-меню паузы (запрос владельца 19.12): дублирует главное меню ────

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is not InputEventKey { Pressed: true, Echo: false } key) return;
        if (key.Keycode != Key.Escape) return;
        // Меню открыто — Esc закрывает его.
        if (_pauseMenu != null && GodotObject.IsInstanceValid(_pauseMenu))
        {
            ClosePauseMenu();
            return;
        }
        // Витрина левел-апа и выбор награды сундука — там висит ожидание
        // выбора, Esc туда лезть не должен. Магазин — можно (запрос 19.12).
        if (IsLevelUpActive) return;
        if (_upgradeView != null && _upgradeView.IsAwaitingChoice) return;
        if (Player == null || !GodotObject.IsInstanceValid(Player)) return;
        OpenPauseMenu();
    }

    private Control _pauseMenu;
    private bool _pausedBeforeMenu; // магазин держит паузу — вернуть как было

    private void OpenPauseMenu()
    {
        _pausedBeforeMenu = GetTree().Paused;
        GetTree().Paused = true;
        _pauseMenu = new Control { ProcessMode = ProcessModeEnum.Always, ZIndex = 400 };
        // Родитель — корневое окно, а не GameManager (Node): Control под
        // не-Control не получает размер и меню рисовалось в углу 0×0.
        _pauseMenu.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        var dim = ComicTheme.Dim(0.72f);
        _pauseMenu.AddChild(dim);
        dim.GuiInput += (@event) =>
        {
            if (@event is InputEventMouseButton { Pressed: true }) ClosePauseMenu();
        };

        var panel = ComicTheme.Card(ComicTheme.Blue, new Vector2(420, 380));
        panel.SetAnchorsPreset(Control.LayoutPreset.Center);
        panel.OffsetLeft = -210; panel.OffsetRight = 210;
        panel.OffsetTop = -190; panel.OffsetBottom = 190;
        _pauseMenu.AddChild(panel);

        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 14);
        panel.AddChild(box);
        box.AddChild(ComicTheme.Banner("ПАУЗА", 34));

        var resume = ComicTheme.ComicButton("ПРОДОЛЖИТЬ", ComicTheme.Green, 22, minWidth: 300);
        resume.Pressed += ClosePauseMenu;
        box.AddChild(resume);

        var mainMenu = ComicTheme.ComicButton("ГЛАВНОЕ МЕНЮ", ComicTheme.Blue, 22, minWidth: 300);
        mainMenu.Pressed += () =>
        {
            GetTree().Paused = false;
            _pauseMenu = null; // сцена уходит вместе с меню
            GetTree().ChangeSceneToFile("res://Scenes/main_menu.tscn");
        };
        box.AddChild(mainMenu);

        var quit = ComicTheme.ComicButton("ВЫЙТИ ИЗ ИГРЫ", ComicTheme.Red, 22, minWidth: 300);
        quit.Pressed += () => GetTree().Quit();
        box.AddChild(quit);

        GetTree().Root.AddChild(_pauseMenu);
    }

    private void ClosePauseMenu()
    {
        if (_pauseMenu != null && GodotObject.IsInstanceValid(_pauseMenu))
            _pauseMenu.QueueFree();
        _pauseMenu = null;
        GetTree().Paused = _pausedBeforeMenu; // магазин — с паузой, бой — без
    }

    public Enemy NearestEnemy(Vector3 from) => _enemyManager.Nearest(from);

    /// Приоритетный таргет комбо-способностей: супербосс > мини-босс >
    /// элита > орда (плейтест 17.10).
    public Enemy NearestEnemyForCombo(Vector3 from) => _enemyManager.NearestForCombo(from);

    /// Регистрация внешнего врага (манекен стенда test_arena) — попадает
    /// в списки таргетинга авто-оружия и комбо.
    public void AdoptEnemy(Enemy enemy) => _enemyManager.TrackExternal(enemy);

    /// Матмодель прогрессии (M3) — для enrage-ступеней и телеметрии.
    public ScalingModel Scaling => _enemyManager.Model;

    /// M4.1: доля БАЗОВОЙ скорости героя — цель разгона скорости врагов
    /// в enrage (индекс = число заспавненных разносчиков). Читают враги
    /// каждый тик — только чтение данных, математика в ScalingMath.
    public float EnrageSpeedFraction => ScalingMath.EnrageSpeedFraction(
        _enemyManager?.EnrageMiniBossSpawned ?? 0, _enemyManager?.Model.EnrageSpeedFractions);

    /// Все живые враги — для таргетинга цепи/отскока (линейные проходы).
    public IReadOnlyList<Enemy> Enemies => _enemyManager.Enemies;

    /// Половина стороны игровой арены, метры: спавны зажимаются в этот
    /// квадрат от центра (0,0), по краю стоят невидимые стены. Плейтест
    /// 14.10: без стен герой уходил на тёмную область за полом и падал
    /// в пустоту; пол визуально уходит за ±150 м, арена осмысленна меньше.
    /// Калибровка арены — это число.
    public const float ArenaHalfExtent = 60f;

    public Vector3 GetRandomPosAroundPlayer(float range) => GetRandomPosAroundPlayer(range, range);

    /// Случайная точка в кольце [minRange, maxRange] вокруг игрока.
    /// Минимальный радиус гарантирован: враги не появляются вплотную к герою.
    /// Кольцо зажато границами арены (плейтест 12.10: спавны за ареной).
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
        var pos = Player.GlobalPosition + direction.Normalized() * distance;
        return new Vector3(
            Mathf.Clamp(pos.X, -ArenaHalfExtent, ArenaHalfExtent),
            pos.Y,
            Mathf.Clamp(pos.Z, -ArenaHalfExtent, ArenaHalfExtent));
    }

    /// Блок арены по данным уровня цепочки (LevelData.ArenaBlock):
    /// оба комплекта (пол + реквизит) живут в MainScene, видимым
    /// остаётся один. Временная раскладка (владелец 24.11): блок 2 со
    /// 2-го уровня для проверки порта; вернуть последовательность —
    /// поменять ArenaBlock в level_chain.tres.
    private void ApplyArenaBlock(int block)
    {
        var main = GetNodeOrNull("/root/MainScene");
        if (main == null) return;
        int b = block <= 1 ? 1 : block >= 3 ? 3 : 2;
        SetNodeVisible(main, "ArenaBlock1", b == 1);
        SetNodeVisible(main, "ArenaBlock2", b == 2);
        SetNodeVisible(main, "ArenaBlock3", b == 3);
        _arenaBlockApplied = true;
    }

    private bool _arenaBlockApplied;

    /// Кэш исходных физических слоёв скрытых тел: у невидимого узла
    /// коллизии продолжают работать (Visible не отключает физику) —
    /// без гашения слоёв скрытый блок даёт «невидимые стены» (баг
    /// владельца 24.11). Ключ — InstanceId тела, значение — layer|mask.
    private readonly Dictionary<ulong, Vector2I> _hiddenCollision = new();

    private void SetNodeVisible(Node main, string name, bool visible)
    {
        var node = main.GetNodeOrNull(name);
        if (node is Node3D n3)
        {
            n3.Visible = visible;
            SetPhysicsEnabled(node, visible);
        }
    }

    private void SetPhysicsEnabled(Node node, bool enabled)
    {
        if (node is CollisionObject3D co)
        {
            ulong id = co.GetInstanceId();
            if (enabled)
            {
                if (_hiddenCollision.TryGetValue(id, out var lm))
                {
                    co.CollisionLayer = (uint)lm.X;
                    co.CollisionMask = (uint)lm.Y;
                    _hiddenCollision.Remove(id);
                }
            }
            else if (!_hiddenCollision.ContainsKey(id))
            {
                _hiddenCollision[id] = new Vector2I((int)co.CollisionLayer, (int)co.CollisionMask);
                co.CollisionLayer = 0;
                co.CollisionMask = 0;
            }
        }
        foreach (var child in node.GetChildren())
            SetPhysicsEnabled(child, enabled);
    }

    /// Четыре невидимые стены по краю арены — в MainScene один комплект.
    /// Слой 1: герой (mask 9) и враги (mask 15) упираются, снаряды маской 2
    /// летят сквозь (не застревают у границы).
    private void EnsureArenaWalls()
    {
        var main = GetNodeOrNull("/root/MainScene");
        if (main == null || main.GetNodeOrNull("ArenaWalls") != null) return;

        var walls = new StaticBody3D { Name = "ArenaWalls", CollisionLayer = 1, CollisionMask = 0 };
        const float h = ArenaHalfExtent + 0.5f; // чуть за линией, чтобы не щемить
        const float height = 12f;
        AddWall(walls, new Vector3(0, height / 2, -h), new Vector3(2f * h, height, 1f));
        AddWall(walls, new Vector3(0, height / 2, h), new Vector3(2f * h, height, 1f));
        AddWall(walls, new Vector3(-h, height / 2, 0), new Vector3(1f, height, 2f * h));
        AddWall(walls, new Vector3(h, height / 2, 0), new Vector3(1f, height, 2f * h));
        main.AddChild(walls);
    }

    private static void AddWall(Node parent, Vector3 position, Vector3 size)
    {
        var body = new StaticBody3D { Position = position, CollisionLayer = 1, CollisionMask = 0 };
        body.AddChild(new CollisionShape3D
        {
            Shape = new BoxShape3D { Size = size },
        });
        parent.AddChild(body);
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
        if (_playerLevelLabel != null && GodotObject.IsInstanceValid(_playerLevelLabel))
            _playerLevelLabel.Text = level.ToString();
        UpdateLifeBar();
    }

    /// HUD v2 (26.11): счётчик убийств в правом верхнем углу.
    private void OnEnemyDiedHud(Enemy _, DamageResult _result)
    {
        _kills++;
        if (_playerKillsLabel != null && GodotObject.IsInstanceValid(_playerKillsLabel))
            _playerKillsLabel.Text = $"УБИТО: {_kills}";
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
