using Godot;
using SuperheroSurvivors.Core;

namespace SuperheroSurvivors.Combat;

/// Конфигурация типа оружия — один .tres на тип. Экземпляры оружия
/// создаются из конфига; числа живут здесь, не в сценах и не в коде.
/// Задел под магазин M4: продажа/реролл/комбайн оперируют конфигами.
[GlobalClass]
public partial class WeaponConfig : Resource
{
    [Export] public string WeaponId = "";
    [Export] public string DisplayName = "";
    [Export] public string Description = "";
    [Export] public DamageType DamageType { get; set; } = DamageType.Kinetic;
    [Export] public AttackStyle Style { get; set; } = AttackStyle.Ranged;
    /// Путь к сцене оружия — строкой, не ссылкой: PackedScene здесь
    /// дал бы цикл «сцена → конфиг → сцена» (ResourceLoader отказывается).
    /// Грузится в момент эволюции (EvolutionSystem).
    [Export] public string WeaponScenePath { get; set; } = "";
    [Export] public Godot.Collections.Array<WeaponLevelData> Levels { get; set; } = new();
}
