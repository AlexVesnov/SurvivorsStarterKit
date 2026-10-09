using Godot;
using SuperheroSurvivors.Combat;

/// Эволюция оружия (M1, прототип): оружие на максимальном уровне с
/// заполненным EvolvesTo заменяется на оружие другого конфига.
/// Рецепт полноценно будет данными вместе с пассивами и магазином (M4);
/// здесь — проверка механики замены без потери прогресса героя.
public static class EvolutionSystem
{
    public static void Evolve(AutoWeapon weapon)
    {
        string targetId = weapon.Current.EvolvesTo;
        var config = GD.Load<WeaponConfig>($"res://Resources/Weapons/{targetId}.tres");
        if (config == null || string.IsNullOrEmpty(config.WeaponScenePath))
        {
            GD.PushWarning($"Эволюция {weapon.WeaponId}: конфиг '{targetId}' не найден");
            return;
        }

        var scene = GD.Load<PackedScene>(config.WeaponScenePath);
        if (scene == null)
        {
            GD.PushWarning($"Эволюция {weapon.WeaponId}: сцена '{config.WeaponScenePath}' не найдена");
            return;
        }

        var parent = weapon.GetParent();
        int index = weapon.GetIndex();
        Vector3 position = weapon.GlobalPosition;

        var evolved = scene.Instantiate<AutoWeapon>();
        evolved.Config = config;
        evolved.SetLevel(1); // свежая прогрессия эволюции

        parent.AddChild(evolved);
        parent.MoveChild(evolved, index);
        evolved.GlobalPosition = position;

        GameEvents.RaiseWeaponEvolved(targetId);
        weapon.QueueFree();
    }
}
