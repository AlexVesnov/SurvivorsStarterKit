using Godot;

namespace SuperheroSurvivors.Levels;

/// Цепочка уровней забега (M4, решение владельца: 5–7 уровней, калибровка
/// под 5, длина в данных). RunState.LevelIndex — индекс текущего уровня.
[GlobalClass]
public partial class LevelChainData : Resource
{
    [Export] public Godot.Collections.Array<LevelData> Levels { get; set; } = new();

    public LevelData Get(int index)
        => Levels.Count > 0 ? Levels[index % Levels.Count] : null;
}
