using Godot;

namespace SuperheroSurvivors.Levels;

/// Один уровень цепочки (M4). Обычный: орда + элиты + мини-босс + задача.
/// Финальный: без задачи/портала — супербосс, его смерть = победа в забеге.
[GlobalClass]
public partial class LevelData : Resource
{
    [Export] public string DisplayName { get; set; } = "Уровень";

    /// Задача этажа (гейт портала). Пусто = без задачи (финальный уровень).
    [Export] public LevelObjectiveData Objective { get; set; }

    /// Финальный уровень: супербосс завершает забег.
    [Export] public bool IsFinal { get; set; } = false;

    /// Когда спавнить финального супербосса, секунды уровня.
    [Export] public float FinalBossAtSec { get; set; } = 240f;
}
