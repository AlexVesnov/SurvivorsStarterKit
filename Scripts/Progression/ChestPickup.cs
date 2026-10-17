using Godot;
using SuperheroSurvivors.Core;

/// Сундук с картой усиления (M4, гемблинг enrage): подбор = пауза + выбор
/// 1 из 3 из пула сундуков (M9.1е, дизайн 4а): только оружие и механики
/// оружия, ранг не ниже синего. Рулетка — отдельной задачей позже.
/// Визуал из кода (урок дня 5).
public partial class ChestPickup : Node3D
{
    public string Rarity = "normal"; // normal/strong/super — телеметрия калибровки

    private const float CollectDistance = 1.0f;
    private const float Lifetime = 60f;

    private double _lifetime;
    private bool _opening;

    public override void _Ready()
    {
        var box = new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = new Vector3(0.9f, 0.6f, 0.6f) },
            Position = new Vector3(0, 0.4f, 0),
        };
        var mat = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.55f, 0.35f, 0.15f),
            Roughness = 0.6f,
        };
        box.SetSurfaceOverrideMaterial(0, mat);
        AddChild(box);

        var lid = new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = new Vector3(0.95f, 0.18f, 0.65f) },
            Position = new Vector3(0, 0.78f, 0),
        };
        var band = new StandardMaterial3D
        {
            AlbedoColor = new Color(1f, 0.8f, 0.25f),
            Metallic = 0.7f,
            EmissionEnabled = true,
            Emission = new Color(1f, 0.75f, 0.2f),
            EmissionEnergyMultiplier = 0.5f,
        };
        lid.SetSurfaceOverrideMaterial(0, band);
        AddChild(lid);
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_opening) return;

        _lifetime += delta;
        if (_lifetime > Lifetime)
        {
            QueueFree();
            return;
        }

        var player = GameManager.Instance?.Player;
        if (player == null || !GodotObject.IsInstanceValid(player)) return;
        if (GameManager.Instance.IsLevelUpActive) return; // витрина занята

        float dist = (player.GlobalPosition - GlobalPosition).Length();
        if (dist > CollectDistance) return;

        _opening = true;
        _ = OpenAsync();
    }

    private async System.Threading.Tasks.Task OpenAsync()
    {
        var gameManager = GameManager.Instance;
        gameManager.GetTree().Paused = true;

        var options = ChestPool.Roll(gameManager.Player, 3);
        if (options.Count == 0) // пул пуст (всё на максимуме) — пустой сундук
        {
            gameManager.GetTree().Paused = false;
            QueueFree();
            return;
        }

        var result = await gameManager.UpgradeView.WaitChoiceAsync(options);
        var picked = result.Option;
        picked.Apply(gameManager.Player);
        gameManager.UpgradeView.ClearChoices();
        GameEvents.RaiseChestOpened(picked.Title);
        RunTelemetry.ChestOpened(Rarity, picked.Title);

        gameManager.GetTree().Paused = false;
        QueueFree();
    }
}
