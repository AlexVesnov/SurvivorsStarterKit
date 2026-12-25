using System.Collections.Generic;
using System.Linq;
using Godot;
using SuperheroSurvivors.Core;

namespace SuperheroSurvivors.Combat;

/// Центрально строит N−1 способностей для соседних пар экипировки.
/// Все ссылки ведут на стабильные InstanceId, поэтому A+A+B не схлопывается.
public partial class ComboLoadout : Node
{
    private const string ComboStrikeScenePath = "res://Prefabs/Powerups/combo_strike.tscn";
    private static readonly string[] Actions = { "ability_hand1", "ability_hand2", "ability_shoulder1", "ability_shoulder2" };
    private readonly List<ComboStrike> _abilities = new();
    public IReadOnlyList<ComboStrike> Abilities => _abilities;

    public void Rebuild()
    {
        foreach (var child in GetChildren())
        {
            RemoveChild(child);
            child.QueueFree();
        }
        _abilities.Clear();
        GameManager.Instance?.Row.Reset();

        if (GetParent() is not Player player) return;
        var equipped = player.GetChildren().OfType<AutoWeapon>()
            .Where(w => w.Config != null).ToList();
        RunState.SyncComboOrder(equipped.Select(w => w.InstanceId));
        var ordered = new List<AutoWeapon>();
        foreach (string id in RunState.ComboOrder)
        {
            var weapon = equipped.FirstOrDefault(w => w.InstanceId == id);
            if (weapon != null) ordered.Add(weapon);
        }

        int count = System.Math.Min(ordered.Count - 1, Actions.Length);
        var scene = GD.Load<PackedScene>(ComboStrikeScenePath);
        if (scene == null) return;
        for (int i = 0; i < count; i++)
        {
            var first = ordered[i];
            var second = ordered[i + 1];
            var ability = scene.Instantiate<ComboStrike>();
            ability.First = first;
            ability.Second = second;
            ability.PairIndex = i;
            ability.ActionName = Actions[i];
            ability.Config = LoadPairConfig(first, second, i);
            ability.Name = $"Pair_{i}_{first.InstanceId}_{second.InstanceId}";
            AddChild(ability);
            _abilities.Add(ability);
        }
    }

    private static AbilityConfig LoadPairConfig(AutoWeapon first, AutoWeapon second, int index)
    {
        string path = !string.IsNullOrEmpty(second.Config.AbilityConfigPath)
            ? second.Config.AbilityConfigPath
            : first.Config.AbilityConfigPath;
        var config = !string.IsNullOrEmpty(path) ? GD.Load<AbilityConfig>(path) : null;
        if (config != null) return config;
        // Пассивные/недоделанные оружия всё равно образуют играбельную пару.
        return new AbilityConfig
        {
            AbilityId = $"combo_pair_{index}",
            DisplayName = $"{first.Config.DisplayName} + {second.Config.DisplayName}",
            DamageType = second.Config.DamageType,
            CooldownSec = 4f,
            Radius = 2f,
        };
    }
}
