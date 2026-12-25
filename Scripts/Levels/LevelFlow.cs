using Godot;
using SuperheroSurvivors.Core;
using SuperheroSurvivors.Enemies;

namespace SuperheroSurvivors.Levels;

/// Оркестратор уровня в цепочке забега (M4). Один инстанс на уровень —
/// создаётся и Dispose'ится в GameManager.ResolveHud (переживает только
/// сцену, как LevelUpSystem). Отвечает за: задачу этажа (гейт), портал
/// выхода, супербосса конца блока и победу, события телеметрии.
///
/// M6.5 (решение владельца 14.10): забег — БЛОКИ по 5 уровней (3 блока,
/// 15 уровней в цепочке). Уровень с супербоссом (IsFinal) — конец блока:
/// его смерть на ПОСЛЕДНЕМ уровне цепочки = победа, на остальных =
/// обычный конец уровня (магазин → следующий уровень). Мини-боссы —
/// текущим расписанием (165 с + каждые 300 с + разносчики эскалации).
///
/// Обычный уровень: задача → портал (канал 7 с) → следующий уровень.
/// Конец блока: супербосс в FinalBossAtSec, без задачи/портала.
public class LevelFlow
{
    private const string ChainPath = "res://Resources/Levels/level_chain.tres";
    private const float PortalChannelSec = 7f;    // решение владельца: канал 7 с
    private const float PortalRadius = 12f;       // как маяки задач — кайт в зоне
    private const float PortalDecayPerSec = 0.1f; // медленное таяние вне зоны
    // 20.12 (решение владельца): эвакуатор спавнится ВДАЛЕКЕ от героя —
    // идти к нему через орду = финальная драма уровня. Было 12–20 (рядом).
    private const float PortalSpawnMin = 30f;
    private const float PortalSpawnMax = 45f;

    private readonly GameManager _gameManager;
    private readonly LevelChainData _chain;
    private readonly LevelObjective _objective;
    private ExitPortal _portal;
    private bool _portalOpened;
    private bool _finalBossSpawned;
    private bool _done; // выход/победа уже случились — тикать дальше не надо

    public LevelData CurrentLevel { get; }

    /// Уровень с супербоссом — конец блока (LevelData.IsFinal).
    public bool IsFinal => CurrentLevel != null && CurrentLevel.IsFinal;

    /// Последний уровень цепочки: смерть супербосса здесь = победа в забеге.
    /// На прочих супербосс-уровнях (концы блоков 1 и 2) — обычный выход.
    public bool IsRunEnd => IsFinal && _chain != null
        && RunState.LevelIndex >= _chain.Levels.Count - 1;

    public LevelFlow(GameManager gameManager)
    {
        _gameManager = gameManager;
        _chain = GD.Load<LevelChainData>(ChainPath);
        CurrentLevel = _chain != null ? _chain.Get(RunState.LevelIndex) : null;

        if (CurrentLevel == null)
            GD.PushWarning($"LevelFlow: цепочка уровней не найдена по {ChainPath} — уровень без гейта.");

        GameEvents.RaiseLevelStarted(RunState.LevelIndex, CurrentLevel?.DisplayName ?? "?");

        // ТЕСТОВЫЙ РЕЖИМ (28.10, решение владельца): промежуточные цели
        // отключены — портал открывается на 1-й секунде у центра арены.
        // ВОССТАНОВИТЬ: вернуть создание _objective и в Tick гейт
        // OpenPortal по _objective.IsDone (блок сохранён ниже).
        // if (!IsFinal && CurrentLevel?.Objective != null)
        //     _objective = CurrentLevel.Objective.Create(gameManager);

        if (IsFinal)
            GameEvents.EnemyDied += OnEnemyDied; // смерть супербосса = конец блока/победа
    }

    public void Tick(double levelTimeSec)
    {
        if (_done) return;

        if (IsFinal)
        {
            TickSuperBoss(levelTimeSec);
            return;
        }

        // ТЕСТОВЫЙ РЕЖИМ (28.10): портал без целей, по таймеру.
        // ВОССТАНОВИТЬ канон (цель → портал):
        // _objective?.Tick(levelTimeSec);
        // if (_objective != null && _objective.IsDone && !_portalOpened) OpenPortal();
        // 20.12 (решение владельца): появление с 30-й секунды на всех уровнях.
        if (!_portalOpened && levelTimeSec >= 30.0) OpenPortal();
    }

    // ── Обычный уровень ────────────────────────────────────────────────────

    private void OpenPortal()
    {
        _portalOpened = true;
        GameEvents.RaiseObjectiveCompleted(_objective?.Name ?? "TestPortal", _gameManager.GameTime);
        GameEvents.RaisePortalOpened();

        _portal = new ExitPortal();
        _portal.Setup(PortalChannelSec, PortalRadius, PortalDecayPerSec);
        // Позиция — только после входа в дерево (GlobalPosition до AddChild
        // падает с "!is_inside_tree()").
        _gameManager.GetNode("/root/MainScene").AddChild(_portal);
        // 20.12 (решение владельца): самолёт-эвакуатор появляется в одной из
        // 4 точек ВДАЛЕКЕ от героя (сектор случайный ±джиттер, дистанция из
        // кольца PortalSpawn*), носом к герою. Вместо тестового центра (28.10).
        _portal.GlobalPosition = PickPortalSpawnPoint();
        var playerPos = _gameManager.Player.GlobalPosition;
        _portal.LookAt(new Vector3(playerPos.X, _portal.GlobalPosition.Y, playerPos.Z),
            Vector3.Up, useModelFront: false);
    }

    /// 1 из 4 секторов вокруг героя (решение владельца 20.12: «3–4 точки
    /// вдалеке»): углы 0/90/180/270° + небольшой джиттер, дистанция —
    // случайная из кольца. Точки зажаты границами арены (как спавны врагов).
    private Vector3 PickPortalSpawnPoint()
    {
        const int sectors = 4;
        float angle = Mathf.Tau * GD.RandRange(0, sectors - 1) / sectors
                      + (float)GD.RandRange(-0.35, 0.35);
        float dist = (float)GD.RandRange(PortalSpawnMin, PortalSpawnMax);
        var p = _gameManager.Player.GlobalPosition;
        var pos = p + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * dist;
        return new Vector3(
            Mathf.Clamp(pos.X, -GameManager.ArenaHalfExtent, GameManager.ArenaHalfExtent),
            0f,
            Mathf.Clamp(pos.Z, -GameManager.ArenaHalfExtent, GameManager.ArenaHalfExtent));
    }

    /// Канал портала завершён — магазин между уровнями (M5), дальше
    /// GameManager.FinishLevelExit: состояние в RunState → следующий уровень.
    public void ExitLevel()
    {
        if (_done) return;
        _done = true;

        RunState.LevelIndex++;
        _gameManager.OpenShop();
    }

    // ── Супербосс: конец блока / конец забега ───────────────────────────

    private void TickSuperBoss(double levelTimeSec)
    {
        if (!_finalBossSpawned && levelTimeSec >= CurrentLevel.FinalBossAtSec)
        {
            _finalBossSpawned = true;
            _gameManager.EnemyManagerRef.SpawnFinalBoss(_gameManager.LevelUp.Level);
        }
    }

    private void OnEnemyDied(Enemy enemy, DamageResult result)
    {
        if (_done || !GodotObject.IsInstanceValid(enemy)) return;
        if (enemy.Class != EnemyClass.Boss) return; // только супербосс (имя ноды = класс)

        // M6.5: конец блока ≠ конец забега. Последний уровень цепочки —
        // победа; прочие супербосс-уровни (5-й, 10-й) — обычный выход
        // с уровня: магазин и следующий блок.
        if (IsRunEnd)
        {
            _done = true;
            GameEvents.RaiseVictory();
            _gameManager.OnVictory();
        }
        else
        {
            ExitLevel();
        }
    }

    public void Dispose()
    {
        GameEvents.EnemyDied -= OnEnemyDied;
        _objective?.Dispose();
    }
}
