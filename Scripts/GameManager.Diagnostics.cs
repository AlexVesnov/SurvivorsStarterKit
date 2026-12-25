using Godot;
using System;
using System.Linq;
using SuperheroSurvivors.Combat;
using SuperheroSurvivors.Core;
using SuperheroSurvivors.Diagnostics;
using SuperheroSurvivors.Enemies;

/// PERF-00/01: мосты для внешнего benchmark-харнесса. Все режимы выключены
/// до явного DebugBeginPerformanceScenario из Tools/bench_p0.gd. Обычный
/// запуск не приостанавливает директор, не подавляет FX и не меняет героя.
public partial class GameManager
{
    private bool _diagnosticsSuspendDirector;
    private string _diagnosticsScenario = "";
    private int _diagnosticCoinSerial;
    private int _diagnosticFxSerial;

    public void DebugBeginPerformanceScenario(string scenarioId, long seed, int difficulty = 0)
    {
        _diagnosticsScenario = scenarioId;
        _diagnosticsSuspendDirector = true;
        _diagnosticCoinSerial = 0;
        _diagnosticFxSerial = 0;
        RunState.Reset();
        RunState.HeroIndex = scenarioId == "B05" ? 2 : 0;
        RunState.HeroPicked = true;
        RunState.SpecializationIndex = 0;
        RunState.DifficultyIndex = Mathf.Clamp(difficulty, 0, 4);
        RunState.StartWeaponId = "grom";
        GD.Seed((ulong)seed);
        PerfCounters.ResetForScenario();
        PerfCounters.Enabled = true;
    }

    public void DebugEndPerformanceScenario()
    {
        _diagnosticsSuspendDirector = false;
        _diagnosticsScenario = "";
        PerfCounters.Enabled = false;
        PerfCounters.SuppressDecorativeFx = false;
        if (Player != null && GodotObject.IsInstanceValid(Player))
            Player.Invulnerable = false;
    }

    /// Применяется к каждой свежей MainScene, включая переходы B10/B11.
    public void DebugPreparePerformanceScene()
    {
        if (Player == null || !GodotObject.IsInstanceValid(Player)) return;
        GetTree().Paused = false;
        Player.Invulnerable = true;
        Player.ExternalVelocity = Vector3.Zero;
        Player.Velocity = Vector3.Zero;
        Player.GlobalPosition = Vector3.Zero;
        Player.SetHealth(Player.Stats.Final(StatType.MaxHealth));
        if (Player.GetNodeOrNull<Camera3D>("Camera3D") is Camera3D camera)
            camera.Current = true;
    }

    public void DebugSetDecorativeFxSuppressed(bool suppressed)
        => PerfCounters.SuppressDecorativeFx = suppressed;

    public void DebugResetPerformanceCounters() => PerfCounters.ResetTotals();

    public void DebugRemoveWeapons()
    {
        if (Player == null || !GodotObject.IsInstanceValid(Player)) return;
        foreach (var weapon in Player.GetChildren().OfType<AutoWeapon>().ToArray())
        {
            Player.RemoveChild(weapon);
            weapon.QueueFree();
        }
        RefreshComboLoadout();
    }

    /// Фиксированный билд из данных, без магазина и изменения цен/уровней.
    public void DebugEquipWeapons(Godot.Collections.Array<string> configPaths, int level = 10, int grade = 3)
    {
        if (Player == null || !GodotObject.IsInstanceValid(Player)) return;
        DebugRemoveWeapons();
        foreach (string path in configPaths)
        {
            var config = GD.Load<WeaponConfig>(path);
            var scene = config != null ? GD.Load<PackedScene>(config.WeaponScenePath) : null;
            if (scene == null)
            {
                GD.PushError($"[PERF] не найдено оружие: {path}");
                continue;
            }
            var weapon = scene.Instantiate<AutoWeapon>();
            weapon.Config = config;
            weapon.SetGrade(grade);
            Player.AddChild(weapon, forceReadableName: true);
            weapon.SetLevel(level);
        }
        RefreshComboLoadout();
    }

    public void DebugFillHorde(int targetCount)
        => _enemyManager.BeginFillHorde(0.0, 20, 0, targetCount);

    public void DebugSpawnEnemies(string className, int count)
    {
        if (!Enum.TryParse(className, true, out EnemyClass enemyClass))
        {
            GD.PushError($"[PERF] неизвестный EnemyClass: {className}");
            return;
        }
        for (int i = 0; i < Mathf.Max(0, count); i++)
            _enemyManager.SpawnDiagnostic(enemyClass, 0.0, 20, 0);
    }

    private const string DiagnosticBossBlockMeta = "perf_boss_block";

    public Enemy DebugSpawnFinalBossForBlock(int block)
    {
        block = Mathf.Clamp(block, 0, 2);
        RunState.LevelIndex = block * 5;
        var boss = _enemyManager.SpawnFinalBoss(20);
        boss.SetMeta(DiagnosticBossBlockMeta, block);
        return boss;
    }

    /// B08: поддерживает по одному супербоссу каждого блока без превышения
    /// общего лимита орды. Смерть босса остаётся настоящей боевой смертью.
    public void DebugMaintainFinalBossTrio()
    {
        bool[] present = new bool[3];
        foreach (var enemy in _enemyManager.Enemies)
        {
            if (!GodotObject.IsInstanceValid(enemy) || enemy.IsDead
                || !enemy.HasMeta(DiagnosticBossBlockMeta)) continue;
            int block = Mathf.Clamp((int)enemy.GetMeta(DiagnosticBossBlockMeta), 0, 2);
            present[block] = true;
        }
        for (int block = 0; block < 3; block++)
            if (!present[block] && _enemyManager.Enemies.Count < EnemyManager.MaxEnemies)
                DebugSpawnFinalBossForBlock(block);
    }

    /// B03: один долгоживущий миньон даёт оружию цель, но не создаёт орду.
    public Enemy DebugSpawnDurableTarget()
    {
        var target = _enemyManager.SpawnDiagnostic(EnemyClass.Minion, 0.0, 20, 0);
        target.Lifepoints = 1_000_000_000f;
        target.Damages = 0;
        target.SetupMaxLifepoints();
        if (Player != null && GodotObject.IsInstanceValid(Player))
            target.GlobalPosition = Player.GlobalPosition + Vector3.Right * 8f;
        return target;
    }

    /// B09: поддерживает заданное число монет; вызывается раз в секунду.
    /// Точки детерминированы золотым углом, вне стартового радиуса подбора.
    public void DebugSetDiagnosticCoinCount(int target)
    {
        var scene = GetTree().CurrentScene;
        if (scene == null) return;
        int existing = 0;
        foreach (var child in scene.GetChildren())
            if (child is GoldCoin) existing++;
        for (int i = existing; i < Mathf.Max(0, target); i++)
        {
            int serial = _diagnosticCoinSerial++;
            float angle = serial * 2.39996323f;
            float radius = 12f + (serial % 24) * 1.25f;
            var coin = new GoldCoin { Value = 1 };
            scene.AddChild(coin);
            coin.GlobalPosition = new Vector3(
                Mathf.Cos(angle) * radius, 0.25f, Mathf.Sin(angle) * radius);
        }
    }

    /// B06: управляемый синтетический VFX-поток поверх реального билда.
    /// Не наносит урон и не создаёт gameplay-телеграфов.
    public void DebugSpawnFxPulse(int explosions = 6, int flashes = 18, int ribbons = 4)
    {
        var scene = GetTree().CurrentScene;
        if (scene == null) return;
        if (PerfCounters.Enabled) PerfCounters.SyntheticFxPulses++;
        int pulse = _diagnosticFxSerial++;
        for (int i = 0; i < explosions; i++)
        {
            float angle = (pulse * explosions + i) * 0.61803398875f * Mathf.Tau;
            Vector3 pos = new(Mathf.Cos(angle) * 10f, 0.2f, Mathf.Sin(angle) * 10f);
            Fx.Explosion(scene, pos, 2.5f, new Color(1f, 0.35f, 0.12f), withLight: true);
        }
        for (int i = 0; i < flashes; i++)
        {
            float angle = (pulse * flashes + i) * 0.38196601125f * Mathf.Tau;
            Vector3 pos = new(Mathf.Cos(angle) * 8f, 0.5f, Mathf.Sin(angle) * 8f);
            Fx.Flash(scene, pos, new Color(0.35f, 0.75f, 1f), 1.2f, 0.25f);
        }
        for (int i = 0; i < ribbons; i++)
        {
            float angle = (pulse + i) * 0.37f * Mathf.Tau;
            Vector3 pos = new(Mathf.Cos(angle) * 7f, 0.15f, Mathf.Sin(angle) * 7f);
            FxRibbon.Ring(scene, pos, 3f, 0.18f, new Color(0.5f, 0.4f, 1f), 0.6f);
        }
    }

    /// B11: настоящий Player.Die с отложенным ReloadScene, но без ввода.
    public void DebugKillPlayerForDiagnostics()
    {
        if (Player == null || !GodotObject.IsInstanceValid(Player)) return;
        Player.Invulnerable = false;
        float damage = (Player.Stats.Final(StatType.MaxHealth) + Player.ShieldPoints + 1000f) * 10f;
        Player.TakeDamages(DamageInfo.Auto("diagnostic_death", damage, DamageType.Kinetic));
    }

    /// B11: production-точка OnVictory, затем тот же guarded ReloadScene.
    public void DebugVictoryAndReloadForDiagnostics()
    {
        OnVictory();
        GetTree().Paused = false;
        ReloadScene();
    }

    /// Снимок активных объектов — только по запросу харнесса (обычно 1 Гц).
    /// Накопители копируются из PerfCounters; обхода дерева в production нет.
    public Godot.Collections.Dictionary DebugGetPerformanceSnapshot()
    {
        int enemiesAlive = 0, enemiesTotal = 0;
        int fxBursts = 0, fxRibbons = 0, tracers = 0;
        int particles = 0, particlesEmitting = 0, omniLights = 0;
        int labels = 0, coins = 0, statusFx = 0;
        int animControllers = 0, visualAnimators = 0, telegraphs = 0;

        void Visit(Node node)
        {
            switch (node)
            {
                case Enemy enemy:
                    enemiesTotal++;
                    if (!enemy.IsDead) enemiesAlive++;
                    break;
                case FxBurst: fxBursts++; break;
                case TracerFx: tracers++; break;
                case GoldCoin: coins++; break;
                case EnemyStatusFx: statusFx++; break;
                case EnemyAnimationController: animControllers++; break;
                case EnemyVisualAnimator: visualAnimators++; break;
                case EnemyTelegraph: telegraphs++; break;
            }
            if (node.HasMeta(FxRibbon.DiagnosticMeta)) fxRibbons++;
            if (node is GpuParticles3D gpu)
            {
                particles++;
                if (gpu.Emitting) particlesEmitting++;
            }
            if (node is OmniLight3D light && light.IsVisibleInTree()) omniLights++;
            if (node is Label && node.GetParent() is DamageLabelManager) labels++;
            foreach (var child in node.GetChildren()) Visit(child);
        }
        Visit(GetTree().Root);

        var result = new Godot.Collections.Dictionary
        {
            ["scenario"] = _diagnosticsScenario,
            ["game_time"] = GameTime,
            ["run_level_index"] = RunState.LevelIndex,
            ["hero_index"] = RunState.HeroIndex,
            ["difficulty_index"] = RunState.DifficultyIndex,
            ["decorative_fx_suppressed"] = PerfCounters.SuppressDecorativeFx,
            ["vfx_quality"] = VfxBudget.Current.ToString().ToLowerInvariant(),
            ["vfx_short_lights_active"] = VfxBudget.ActiveShortLights,
            ["vfx_pool_active"] = VfxRouter.DebugActiveCount,
            ["vfx_pool_cached"] = VfxRouter.DebugCachedCount,
            ["vfx_scene_generation"] = (long)VfxRouter.DebugSceneGeneration,
            ["scene_instance_id"] = (long)(GetTree().CurrentScene?.GetInstanceId() ?? 0),
            ["enemies_alive"] = enemiesAlive,
            ["enemies_total"] = enemiesTotal,
            ["pool_active"] = ProjectilePool.DebugActiveCount,
            ["pool_cached"] = ProjectilePool.DebugCachedCount,
            ["elem_projectiles_active"] = PerfCounters.ElemProjectilesActive,
            ["fx_bursts"] = fxBursts,
            ["fx_ribbons"] = fxRibbons,
            ["tracers"] = tracers,
            ["gpu_particles"] = particles,
            ["gpu_particles_emitting"] = particlesEmitting,
            ["omni_lights"] = omniLights,
            ["damage_labels"] = labels,
            ["gold_coins"] = coins,
            ["enemy_status_fx"] = statusFx,
            ["enemy_anim_controllers"] = animControllers,
            ["enemy_visual_animators"] = visualAnimators,
            ["enemy_telegraphs"] = telegraphs,
        };
        foreach (var pair in PerfCounters.Snapshot()) result[pair.Key] = pair.Value;
        var pools = new Godot.Collections.Dictionary();
        foreach (var pair in ProjectilePool.DebugPoolSnapshot()) pools[pair.Key] = pair.Value;
        result["pools_by_key"] = pools;
        var vfxPools = new Godot.Collections.Dictionary();
        foreach (var pair in VfxRouter.DebugPoolSnapshot()) vfxPools[pair.Key] = pair.Value;
        result["vfx_pools_by_key"] = vfxPools;
        return result;
    }
}
