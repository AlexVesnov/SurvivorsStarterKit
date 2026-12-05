using Godot;

namespace SuperheroSurvivors.Levels;

/// Один уровень цепочки (M4; блоки — M6.5). Обычный: орда + элиты +
/// мини-боссы (расписание) + задача. Конец блока (IsFinal): без задачи/
/// портала — супербосс; его смерть = конец уровня, а победа в забеге —
/// только на последнем уровне цепочки (LevelFlow.IsRunEnd).
[GlobalClass]
public partial class LevelData : Resource
{
    [Export] public string DisplayName { get; set; } = "Уровень";

    /// Задача этажа (гейт портала). Пусто = без задачи (конец блока).
    [Export] public LevelObjectiveData Objective { get; set; }

    /// Конец блока: супербосс завершает уровень (не обязательно забег).
    [Export] public bool IsFinal { get; set; } = false;

    /// Когда спавнить супербосса, секунды уровня.
    [Export] public float FinalBossAtSec { get; set; } = 240f;

    /// Блок арены (1 = город, 2 = порт): узлы обоих блоков живут в MainScene,
    /// видимым остаётся один. Раскладка по уровням — в level_chain.tres.
    /// Временное решение владельца 24.11: блок 2 со 2-го уровня цепочки,
    /// чтобы смотреть дизайн-модель порта без прохождения блока 1.
    [Export] public int ArenaBlock { get; set; } = 1;
}
