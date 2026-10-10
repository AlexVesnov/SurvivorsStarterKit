using Godot;

namespace SuperheroSurvivors.Levels;

/// Задача «активировать N точек» (M4): точки разбросаны по арене,
/// местоположение неизвестно — надо найти (DRG-стиль, решение владельца
/// 10.10; отменяет «без беготни по карте» из дня 7 — смена решения
/// зафиксирована в заметках). Каждая точка — независимый канал времени.
[GlobalClass]
public partial class ActivatePointsData : LevelObjectiveData
{
    /// Сколько точек активировать.
    [Export] public int PointCount { get; set; } = 3;

    /// Длительность канала одной точки, сек (решение владельца: 10).
    [Export] public float ChannelSec { get; set; } = 10f;

    /// Радиус зоны точки: внутри можно двигаться, прогресс идёт.
    [Export] public float PointRadius { get; set; } = 3.5f;

    /// Доля полной шкалы, тающая за секунду вне зоны (0.1 = полный спад за 10 с).
    [Export] public float DecayFractionPerSec { get; set; } = 0.1f;

    /// Радиус разброса точек от центра арены: «найти», а не «дойти за 5 сек».
    [Export] public float ScatterRadius { get; set; } = 55f;

    /// Точки не ближе этого расстояния к старту героя (центр арены).
    [Export] public float MinDistanceFromStart { get; set; } = 18f;

    public override LevelObjective Create(GameManager gameManager)
        => new ActivatePointsObjective(this, gameManager);
}
