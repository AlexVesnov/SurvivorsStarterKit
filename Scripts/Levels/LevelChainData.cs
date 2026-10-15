using Godot;

namespace SuperheroSurvivors.Levels;

/// Цепочка уровней забега (M4; блоки — M6.5: 3 блока по 5 уровней, у
/// концов блоков IsFinal + супербосс, последний уровень — победа).
/// RunState.LevelIndex — индекс текущего уровня.
[GlobalClass]
public partial class LevelChainData : Resource
{
    [Export] public Godot.Collections.Array<LevelData> Levels { get; set; } = new();

    public LevelData Get(int index)
        => Levels.Count > 0 ? Levels[index % Levels.Count] : null;
}
