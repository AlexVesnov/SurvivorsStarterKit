using Godot;
using SuperheroSurvivors.Core;

namespace SuperheroSurvivors.Levels;

/// Задача «уничтожить маркированную цель» (M4): сильная элита с HP-баром
/// («босс уровня» гейта) спавнится в TargetAtSec — задача обязана занимать
/// минимум ~2 минуты (решение владельца). Смерть цели → задача выполнена.
/// Подписка на EnemyDied с отпиской в Dispose (урок дня 2).
public class KillTargetObjective : LevelObjective
{
    private readonly KillTargetData _data;
    private readonly GameManager _gameManager;
    private bool _spawned;

    public override string Name => _data.DisplayName;

    public KillTargetObjective(KillTargetData data, GameManager gameManager)
    {
        _data = data;
        _gameManager = gameManager;
        GameEvents.EnemyDied += OnEnemyDied;
    }

    public override void Tick(double levelTimeSec)
    {
        if (_spawned || levelTimeSec < _data.TargetAtSec) return;
        _spawned = true;
        _gameManager.EnemyManagerRef.SpawnObjectiveTarget(_data, _gameManager.LevelUp.Level);
    }

    private void OnEnemyDied(Enemy enemy, DamageResult result)
    {
        if (!GodotObject.IsInstanceValid(enemy)) return;
        if (enemy.Name == EnemyManager.ObjectiveTargetName && !IsDone)
            IsDone = true; // LevelFlow поднимет событие и откроет портал
    }

    public override void Dispose()
    {
        GameEvents.EnemyDied -= OnEnemyDied;
    }
}
