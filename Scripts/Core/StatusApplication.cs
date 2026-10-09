namespace SuperheroSurvivors.Core;

/// Заявка на наложение статуса: клеится к DamageInfo в момент удара,
/// враг сам решает (по шансу), применять ли. Без зависимостей от Godot —
/// тестируется юнит-тестами.
public class StatusApplication
{
    public StatusType Type { get; }
    public float DurationSec { get; }
    public int Stacks { get; }

    public StatusApplication(StatusType type, float durationSec, int stacks)
    {
        Type = type;
        DurationSec = durationSec;
        Stacks = stacks;
    }
}
