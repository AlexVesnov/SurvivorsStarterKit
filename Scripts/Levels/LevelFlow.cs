using Godot;
using SuperheroSurvivors.Core;
using SuperheroSurvivors.Enemies;

namespace SuperheroSurvivors.Levels;

/// Оркестратор уровня в цепочке забега (M4). Один инстанс на уровень —
/// создаётся и Dispose'ится в GameManager.ResolveHud (переживает только
/// сцену, как LevelUpSystem). Отвечает за: задачу этажа (гейт), портал
/// выхода, финального супербосса и победу, события телеметрии.
///
/// Обычный уровень: задача → портал (канал 10 с) → следующий уровень.
/// Финальный: супербосс в FinalBossAtSec, его смерть = победа, без задачи.
public class LevelFlow
{
    private const string ChainPath = "res://Resources/Levels/level_chain.tres";
    private const float PortalChannelSec = 7f;    // решение владельца: канал 7 с
    private const float PortalRadius = 12f;       // как маяки задач — кайт в зоне
    private const float PortalDecayPerSec = 0.1f; // медленное таяние вне зоны
    private const float PortalSpawnMin = 12f;     // рядом с героем, но не на нём
    private const float PortalSpawnMax = 20f;

    private readonly GameManager _gameManager;
    private readonly LevelObjective _objective;
    private ExitPortal _portal;
    private bool _portalOpened;
    private bool _finalBossSpawned;
    private bool _done; // выход/победа уже случились — тикать дальше не надо

    public LevelData CurrentLevel { get; }
    public bool IsFinal => CurrentLevel != null && CurrentLevel.IsFinal;

    public LevelFlow(GameManager gameManager)
    {
        _gameManager = gameManager;
        var chain = GD.Load<LevelChainData>(ChainPath);
        CurrentLevel = chain != null ? chain.Get(RunState.LevelIndex) : null;

        if (CurrentLevel == null)
            GD.PushWarning($"LevelFlow: цепочка уровней не найдена по {ChainPath} — уровень без гейта.");

        GameEvents.RaiseLevelStarted(RunState.LevelIndex, CurrentLevel?.DisplayName ?? "?");

        if (!IsFinal && CurrentLevel?.Objective != null)
            _objective = CurrentLevel.Objective.Create(gameManager);

        if (IsFinal)
            GameEvents.EnemyDied += OnEnemyDied; // смерть супербосса = победа
    }

    public void Tick(double levelTimeSec)
    {
        if (_done) return;

        if (IsFinal)
        {
            TickFinal(levelTimeSec);
            return;
        }

        _objective?.Tick(levelTimeSec);
        if (_objective != null && _objective.IsDone && !_portalOpened)
            OpenPortal();
    }

    // ── Обычный уровень ────────────────────────────────────────────────────

    private void OpenPortal()
    {
        _portalOpened = true;
        GameEvents.RaiseObjectiveCompleted(_objective.Name, _gameManager.GameTime);
        GameEvents.RaisePortalOpened();

        _portal = new ExitPortal();
        _portal.Setup(PortalChannelSec, PortalRadius, PortalDecayPerSec);
        // Позиция — только после входа в дерево (GlobalPosition до AddChild
        // падает с "!is_inside_tree()").
        _gameManager.GetNode("/root/MainScene").AddChild(_portal);
        _portal.GlobalPosition = _gameManager.GetRandomPosAroundPlayer(PortalSpawnMin, PortalSpawnMax);
    }

    /// Канал портала завершён — уходим на следующий уровень.
    public void ExitLevel()
    {
        if (_done) return;
        _done = true;

        RunState.LevelIndex++;
        _gameManager.CaptureRunState(); // билд/HP/золото/опыт — в RunState
        RunTelemetry.Flush("level_complete");
        _gameManager.ReloadScene();
    }

    // ── Финальный уровень ──────────────────────────────────────────────────

    private void TickFinal(double levelTimeSec)
    {
        if (!_finalBossSpawned && levelTimeSec >= CurrentLevel.FinalBossAtSec)
        {
            _finalBossSpawned = true;
            _gameManager.EnemyManagerRef.SpawnFinalBoss(_gameManager.LevelUp.Level);
        }
    }

    private void OnEnemyDied(Enemy enemy)
    {
        if (_done || !GodotObject.IsInstanceValid(enemy)) return;
        if (enemy.Class != EnemyClass.Boss) return; // только супербосс (имя ноды = класс)
        _done = true;
        GameEvents.RaiseVictory();
        _gameManager.OnVictory();
    }

    public void Dispose()
    {
        GameEvents.EnemyDied -= OnEnemyDied;
        _objective?.Dispose();
    }
}
