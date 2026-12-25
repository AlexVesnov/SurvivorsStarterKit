using Godot;
using SuperheroSurvivors.Core;
using SuperheroSurvivors.Diagnostics;

/// Золотая монета (M4): падает только с убитых врагов (решение владельца),
/// подбирается радиусом с магнитом — как гем опыта. Визуал (15.12) —
/// героический жетон pickup_hero_token.glb вместо кодовой заглушки-цилиндра.
/// Золото живёт в RunState — переживает переход между уровнями;
/// телеметрия пишет.
public partial class GoldCoin : Node3D
{
    public int Value = 1;

    private const float CollectDistance = 0.8f;
    private const float Lifetime = 40f;
    /// Масштаб жетона (модель ~1 м в исходнике; 16.12 — увеличен в 2 раза
    /// от первой посадки 0.55).
    private const float TokenScale = 1.1f;

    private double _lifetime;

    public override void _Ready()
    {
        if (PerfCounters.Enabled) PerfCounters.CoinsCreated++;
        var scene = GD.Load<PackedScene>(
            "res://Objects/Models/Environment/Crate and token/pickup_hero_token.glb");
        if (scene != null)
        {
            var token = scene.Instantiate<Node3D>();
            token.Scale = new Vector3(TokenScale, TokenScale, TokenScale);
            AddChild(token);
            AddBlueGlow(token);
        }
    }

    /// Небольшое синее свечение жетона (16.12, решение владельца):
    /// точечный свет + слабая эмиссия на всех поверхностях модели —
    /// жетон читается с высоты камеры и не сливается с полом арены.
    private void AddBlueGlow(Node3D token)
    {
        var light = new OmniLight3D
        {
            LightColor = new Color(0.45f, 0.7f, 1f),
            LightEnergy = 0.6f,
            OmniRange = 2.2f,
            Position = new Vector3(0f, 0.5f, 0f),
        };
        token.AddChild(light);

        // Эмиссия: материалы GLB живут на меш-ресурсе, оверрайдов нет —
        // дублируем материал поверхности и красим его слабым синим светом.
        foreach (var node in token.GetChildren())
        {
            if (node is not MeshInstance3D mesh || mesh.Mesh == null) continue;
            for (int s = 0; s < mesh.Mesh.GetSurfaceCount(); s++)
            {
                if (mesh.Mesh.SurfaceGetMaterial(s) is not StandardMaterial3D src) continue;
                var mat = (StandardMaterial3D)src.Duplicate();
                mat.EmissionEnabled = true;
                mat.Emission = new Color(0.4f, 0.65f, 1f);
                mat.EmissionEnergyMultiplier = 0.4f;
                mesh.SetSurfaceOverrideMaterial(s, mat);
            }
        }
    }

    public override void _ExitTree()
    {
        if (PerfCounters.Enabled) PerfCounters.CoinsFreed++;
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
