using Godot;
using SuperheroSurvivors.Core;

/// Золотая монета (M4): падает только с убитых врагов (решение владельца),
/// подбирается радиусом с магнитом — как гем опыта. Визуал из кода (урок
/// дня 5). Золото живёт в RunState — переживает переход между уровнями;
/// тратить пока негде (магазин — M5), телеметрия пишет.
public partial class GoldCoin : Node3D
{
    public int Value = 1;

    private const float CollectDistance = 0.8f;
    private const float Lifetime = 40f;

    private double _lifetime;
    private MeshInstance3D _mesh;

    public override void _Ready()
    {
        _mesh = new MeshInstance3D
        {
            Mesh = new CylinderMesh
            {
                TopRadius = 0.28f,
                BottomRadius = 0.28f,
                Height = 0.08f,
                RadialSegments = 12,
            },
            RotationDegrees = new Vector3(90f, 0f, 0f),
            Position = new Vector3(0, 0.5f, 0),
        };
        var mat = new StandardMaterial3D
        {
            AlbedoColor = new Color(1f, 0.82f, 0.2f),
            Metallic = 0.8f,
            Roughness = 0.25f,
            EmissionEnabled = true,
            Emission = new Color(1f, 0.7f, 0.1f),
            EmissionEnergyMultiplier = 0.35f,
        };
        _mesh.SetSurfaceOverrideMaterial(0, mat);
        AddChild(_mesh);
    }

    public override void _PhysicsProcess(double delta)
    {
        _lifetime += delta;
        if (_lifetime > Lifetime)
        {
            QueueFree();
            return;
        }

        var player = GameManager.Instance?.Player;
        if (player == null || !GodotObject.IsInstanceValid(player)) return;

        float dist = (player.GlobalPosition - GlobalPosition).Length();
        float pickupRadius = player.Stats.Final(StatType.PickupRadius);

        if (dist < pickupRadius)
        {
            float speed = 6f + (pickupRadius - dist) * 6f;
            GlobalPosition += (player.GlobalPosition - GlobalPosition).Normalized() * (float)delta * speed;
        }

        if (dist < CollectDistance)
        {
            RunState.Gold += Value;
            RunTelemetry.GoldCollected(Value);
            GameEvents.RaiseGoldChanged(RunState.Gold);
            GameEvents.RaiseCoinPicked(); // 2-7: проки на подборе монеты
            QueueFree();
        }
    }
}
