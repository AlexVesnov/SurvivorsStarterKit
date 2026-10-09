using Godot;
using SuperheroSurvivors.Core;

namespace SuperheroSurvivors.Combat;

/// Godot-сторона заявки на статус: живёт в конфигах (.tres), сериализуется.
/// ToCore() отдаёт чистый Core-объект для DamageInfo (юнит-тестируемый).
[GlobalClass]
public partial class StatusApplicationSpec : Resource
{
    [Export] public StatusType Type { get; set; } = StatusType.Burning;
    [Export] public float Chance { get; set; } = 1f;
    [Export] public float DurationSec { get; set; } = 3f;
    [Export] public int Stacks { get; set; } = 1;

    public StatusApplication ToCore() => new(Type, DurationSec, Stacks);
}
