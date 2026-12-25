using Godot;
using System.Collections.Generic;
using SuperheroSurvivors.Combat;
using SuperheroSurvivors.Core;
using SuperheroSurvivors.Enemies;

namespace SuperheroSurvivors.Levels;

/// Стенд test_arena (M3, обещан в день 5): честный стресс-тест урона и
/// проверка приоритетов комбо/фаз без случайностей забега. Манекены стоят
/// и не атакуют (Enemy.Mannequin), герой неуязвим — стенд про УРОН, не про
/// выживание. Ключи: 1–5 — орда/элита, 6 — мини-босс, 7 — супербосс,
/// 0 — очистить, R — сброс DPS-метра.
///
/// Манекены регистрируются в EnemyManager (AdoptEnemy), чтобы авто-оружие
/// и комбо их видели как обычных врагов.
public partial class TestArena : Node3D
{
    private const float MannequinHp = 1_000_000f;
    private const float RowZ = -8f;
    private const float RowSpacing = 3f;

    private readonly PackedScene[] _hordePrefabs = new PackedScene[4];
    private PackedScene _bossPrefab;
    private ScalingModel _model;
    private Player _player;
    private Label _dpsLabel;
    private CanvasLayer _hudLayer;

    /// Окно DPS-метра: (игровое время, урон). Комбо-казнь считаем отдельно,
    /// иначе 1 000 000 по манекену-орде роняет честную статистику.
    private readonly List<(double At, float Amount)> _damageWindow = new();
    private const double WindowSec = 10.0;
    private float _comboDamage;

    public override void _Ready()
    {
        _model = GD.Load<ScalingModel>("res://Resources/Enemies/scaling_model.tres") ?? new ScalingModel();
        _hordePrefabs[0] = GD.Load<PackedScene>("res://Prefabs/Enemies/enemy_minion.tscn");
        _hordePrefabs[1] = GD.Load<PackedScene>("res://Prefabs/Enemies/enemy_warrior.tscn");
        _hordePrefabs[2] = GD.Load<PackedScene>("res://Prefabs/Enemies/enemy_gunner.tscn");
        _hordePrefabs[3] = GD.Load<PackedScene>("res://Prefabs/Enemies/enemy_rifleman.tscn");
        _bossPrefab = GD.Load<PackedScene>("res://Prefabs/Enemies/enemy_boss.tscn");

        _player = GetNode<Player>("Player");
        _player.Invulnerable = true; // стенд про урон, не про выживание

        _hudLayer = new CanvasLayer();
        AddChild(_hudLayer);
        _dpsLabel = new Label
        {
            Position = new Vector2(12, 12),
            Text = "DPS: —"
        };
        _dpsLabel.AddThemeFontSizeOverride("font_size", 20);
        _hudLayer.AddChild(_dpsLabel);

        GameEvents.EnemyDamaged += OnEnemyDamaged;
        SpawnRow();
    }

    public override void _ExitTree()
    {
        GameEvents.EnemyDamaged -= OnEnemyDamaged;
    }

    public override void _PhysicsProcess(double delta)
    {
        HandleKeys();

        // DPS-метра: выметаем урон старше окна, считаем среднее.
        double now = GameManager.Instance.GameTime;
        _damageWindow.RemoveAll(pair => now - pair.At > WindowSec);
        float sum = 0f;
        foreach (var pair in _damageWindow) sum += pair.Amount;
        float dps = _damageWindow.Count > 0 ? sum / (float)WindowSec : 0f;
        _dpsLabel.Text = $"DPS (10 с): {dps:0}   комбо-казнь: {_comboDamage:0}   манекенов: {CountMannequins()}";
    }

    private void HandleKeys()
    {
        for (int i = 0; i < _hordePrefabs.Length; i++)
            if (Input.IsKeyPressed((Key)((int)Key.Key1 + i)))
                SpawnMannequin(_hordePrefabs[i], ((EnemyClass)i).ToString(), (EnemyClass)((int)EnemyClass.Minion + i), i);

        if (Input.IsKeyPressed(Key.Key5)) SpawnEliteMannequin();
        if (Input.IsKeyPressed(Key.Key6)) SpawnBossMannequin(EnemyClass.MiniBoss, _model.MiniBossHpPerPlayerLevel, _model.MiniBossPhases, 2f);
        if (Input.IsKeyPressed(Key.Key7)) SpawnBossMannequin(EnemyClass.Boss, _model.BossHpPerPlayerLevel, _model.BossPhases, 3f);
        if (Input.IsKeyPressed(Key.Key0)) ClearMannequins();
        if (Input.IsKeyPressed(Key.R)) { _damageWindow.Clear(); _comboDamage = 0; }
    }

    /// Стартовый ряд: по одному манекену каждого класса — карта стенда.
    private void SpawnRow()
    {
        for (int i = 0; i < _hordePrefabs.Length; i++)
            SpawnMannequin(_hordePrefabs[i], ((EnemyClass)i).ToString(), EnemyClass.Minion + i, i);
        SpawnEliteMannequin();
        SpawnBossMannequin(EnemyClass.MiniBoss, _model.MiniBossHpPerPlayerLevel, _model.MiniBossPhases, 2f);
        SpawnBossMannequin(EnemyClass.Boss, _model.BossHpPerPlayerLevel, _model.BossPhases, 3f);
    }

    private void SpawnMannequin(PackedScene prefab, string name, EnemyClass cls, int slot)
    {
        var enemy = prefab.Instantiate<Enemy>();
        SetupMannequin(enemy, name, cls);
        enemy.Lifepoints = (int)MannequinHp;
        enemy.SetupMaxLifepoints();
        enemy.Position = RowPosition(slot);
        Adopt(enemy);
    }

    private void SpawnEliteMannequin()
    {
        var affix = _model.PickRandomAffix();
        var enemy = _hordePrefabs[1].Instantiate<Enemy>(); // воин — средний по HP
        SetupMannequin(enemy, "EliteMannequin", EnemyClass.Elite);
        enemy.Lifepoints = (int)(MannequinHp * (affix?.HpMultiplier ?? 1.5f));
        enemy.StunResist = affix?.StunResist ?? 0.5f;
        if (affix != null)
        {
            float s = affix.Scale;
            enemy.Scale = new Vector3(s, s, s);
        }
        enemy.SetupMaxLifepoints();
        enemy.Position = RowPosition(4);
        Adopt(enemy);
    }

    /// scale — абсолютный масштаб модели (префаб босса рисуется с 3).
    private void SpawnBossMannequin(EnemyClass cls, float hpPerLevel, Godot.Collections.Array<BossPhaseData> phases, float scale)
    {
        var enemy = _bossPrefab.Instantiate<Enemy>();
        SetupMannequin(enemy, cls.ToString(), cls);
        // HP от уровня героя — проверяем автобаланс честно.
        int level = GameManager.Instance.LevelUp?.Level ?? 1;
        enemy.Lifepoints = Mathf.CeilToInt(level * hpPerLevel);
        enemy.SetPhases(phases);
        enemy.SetupMaxLifepoints();
        enemy.Scale = new Vector3(scale, scale, scale);
        enemy.Position = RowPosition(cls == EnemyClass.MiniBoss ? 5 : 6);
        Adopt(enemy);
    }

    private static void SetupMannequin(Enemy enemy, string name, EnemyClass cls)
    {
        enemy.Name = name;
        enemy.Class = cls;
        enemy.Mannequin = true;
    }

    private Vector3 RowPosition(int slot)
        => new Vector3((slot - 3) * RowSpacing, 0, RowZ);

    /// Регистрация в EnemyManager — авто-оружие/комбо видят манекенов.
    private void Adopt(Enemy enemy) => GameManager.Instance.AdoptEnemy(enemy);

    private void ClearMannequins()
    {
        foreach (var enemy in GameManager.Instance.Enemies)
            if (GodotObject.IsInstanceValid(enemy) && enemy.Mannequin)
                enemy.QueueFree();
    }

    private int CountMannequins()
    {
        int count = 0;
        foreach (var enemy in GameManager.Instance.Enemies)
            if (GodotObject.IsInstanceValid(enemy) && enemy.Mannequin) count++;
        return count;
    }

    private void OnEnemyDamaged(Enemy enemy, DamageResult result)
    {
        var info = result.Info;
        if (!GodotObject.IsInstanceValid(enemy) || !enemy.Mannequin) return;
        if (info.SourceId == ComboSystem.ExecuteSourceId)
        {
            _comboDamage += result.ActualHpRemoved;
            return;
        }
        _damageWindow.Add((GameManager.Instance.GameTime, result.ActualHpRemoved));
    }
}
