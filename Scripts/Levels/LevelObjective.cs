using Godot;
using SuperheroSurvivors.Enemies;

namespace SuperheroSurvivors.Levels;

/// Исполнитель задачи этажа (M4). Пара инстансов — наследники под данные
/// (ActivatePointsData/KillTargetData), как оружия под конфиги: никаких
/// свитчей по enum в GameManager. Живёт один уровень, Dispose чистит
/// подписки (урок дня 2).
public abstract class LevelObjective
{
    public abstract string Name { get; }
    public bool IsDone { get; protected set; }

    /// Тик задачи по игровому времени уровня (секунды с начала уровня).
    public abstract void Tick(double levelTimeSec);

    /// Уровень заканчивается (выход/смерть) — убрать подписки и ноды.
    public abstract void Dispose();
}
