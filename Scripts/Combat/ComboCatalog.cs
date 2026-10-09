using Godot;

namespace SuperheroSurvivors.Combat;

/// Реестр комбо-определений — один catalog.tres со списком ComboDefinition.
/// GameManager грузит его при старте и отдаёт ComboSystem.
[GlobalClass]
public partial class ComboCatalog : Resource
{
    [Export] public Godot.Collections.Array<ComboDefinition> Definitions { get; set; } = new();
}
