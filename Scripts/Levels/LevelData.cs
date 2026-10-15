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
}
