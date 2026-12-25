using Godot;
using SuperheroSurvivors.Combat;
using SuperheroSurvivors.Core;
using SuperheroSurvivors.Diagnostics;

/// VFX-04: изолированный технический показ «Грома» без врагов и урона.
public partial class GromVfxSmoke : Node
{
    private int _failures;
    private Node3D _world;

    public override async void _Ready()
    {
        _world = new Node3D { Name = "GromVfxSmokeWorld" };
        GetTree().Root.AddChild(_world);
        GetTree().CurrentScene = _world;
        VfxRouter.ResetForSceneChange();
        VfxBudget.Current = VfxQualityLevel.High;
        PerfCounters.ResetForScenario();
        PerfCounters.Enabled = true;
        Vector3 pos = new(3f, 0.6f, -2f);
        Vector3 dir = new Vector3(1f, 0f, -1f).Normalized();
        Color tint = new(1f, 0.85f, 0.3f);

        var release = Fx.GromRelease(_world, pos, tint, dir);
        var impact = Fx.GromImpact(_world, pos, tint, dir);
        var genericFlash = Fx.Flash(_world, pos, tint);
        Check(release.GlobalPosition.DistanceTo(pos) < 0.001f
            && impact.GlobalPosition.DistanceTo(pos) < 0.001f
            && genericFlash.GlobalPosition.DistanceTo(pos) < 0.001f,
            "position: release/impact и общий pooled Flash сохраняют мировую позицию");
        Check(release.DebugGromStreakCount == 3 && impact.DebugGromStreakCount == 4,
            "high: release=3 лепестка, impact=4 контактных штриха");

        await ToSignal(GetTree().CreateTimer(0.1), SceneTreeTimer.SignalName.Timeout);
        Check(GodotObject.IsInstanceValid(impact) && impact.IsInsideTree()
            && !release.IsInsideTree(),
            "residual: impact пережил core 0.07 с после завершения release");
        await ToSignal(GetTree().CreateTimer(0.2), SceneTreeTimer.SignalName.Timeout);
        Check(VfxRouter.DebugActiveCount == 0 && VfxRouter.DebugCachedCount == 3,
            "release: все три High-структуры сохранены в pool");

        Fx.GromRelease(_world, pos, tint, dir);
        Fx.GromImpact(_world, pos, tint, dir);
        Check(PerfCounters.VfxPoolCreated == 3 && VfxRouter.DebugCachedCount == 1,
            "reuse: повторные release/impact не создали новые узлы");

        VfxBudget.Current = VfxQualityLevel.Low;
        var lowRelease = Fx.GromRelease(_world, pos, tint, dir);
        var lowImpact = Fx.GromImpact(_world, pos, tint, dir);
        Check(lowRelease.DebugGromStreakCount == 1 && lowImpact.DebugGromStreakCount == 2,
            "low: основной силуэт и 1/2 направленных штриха сохранены");
        Check(PerfCounters.VfxPoolCreated == 5,
            "quality: отдельный pool key создал только две Low-структуры");

        var bullet = new RigidBody3D { Name = "GromVisualOnly", Freeze = true };
        _world.AddChild(bullet);
        bullet.LinearVelocity = dir * 30f;
        VfxBudget.Current = VfxQualityLevel.High;
        var tracer = TracerFx.AttachOrConfigure(bullet, tint, trail: false,
            style: TracerVisualStyle.GromKinetic);
        var core = tracer.GetNodeOrNull<MeshInstance3D>("GromTracerCore");
        Check(tracer.Style == TracerVisualStyle.GromKinetic
            && core?.Mesh is CylinderMesh coreMesh && coreMesh.RadialSegments == 4
            && coreMesh.BottomRadius < coreMesh.TopRadius && coreMesh.Height > 0.55f
            && tracer.GetNodeOrNull("GromCopperJacket") != null
            && tracer.GetNodeOrNull("GromStabilizerL") != null
            && tracer.GetNodeOrNull("GromStabilizerR") != null,
            "flight: гранёный дротик, медная основа и V-стабилизаторы построены");
        var highHalo = tracer.GetNodeOrNull<MeshInstance3D>("GromTracerHalo");
        Check(tracer.GetChildren().Count == 6
            && highHalo?.Mesh is CylinderMesh haloMesh && haloMesh.Height > 0.55f
            && tracer.GetNodeOrNull("GromTracerWake") != null && !HasQuadMesh(tracer),
            "flight high: дротик, стабилизаторы и отдельный штрих без круглого glow");

        VfxBudget.Current = VfxQualityLevel.Medium;
        tracer.Configure(tint, 0.55f, 0.032f, false, TracerVisualStyle.GromKinetic);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        Check(tracer.GetChildren().Count == 5
            && CountMeshes<CylinderMesh>(tracer) == 3 && CountMeshes<BoxMesh>(tracer) == 2
            && !HasQuadMesh(tracer),
            "flight medium: фирменный дротик и ореол сохранены без заднего штриха");

        VfxBudget.Current = VfxQualityLevel.Low;
        tracer.Configure(tint, 0.55f, 0.032f, false, TracerVisualStyle.GromKinetic);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        Check(tracer.GetChildren().Count == 4
            && CountMeshes<CylinderMesh>(tracer) == 2 && CountMeshes<BoxMesh>(tracer) == 2
            && !HasQuadMesh(tracer),
            "flight low: дротик и V-стабилизаторы сохранены без вторичных слоёв");

        VfxRouter.ResetForSceneChange();
        Check(VfxRouter.DebugActiveCount == 0 && VfxRouter.DebugCachedCount == 0,
            "reset: все quality-пулы «Грома» очищены");
        PerfCounters.Enabled = false;
        _world.QueueFree();
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        if (_failures == 0) GD.Print("GROM_VFX_SMOKE_OK");
        GetTree().Quit(_failures == 0 ? 0 : 1);
    }

    private static int CountMeshes<T>(Node node) where T : Mesh
    {
        int count = 0;
        foreach (var child in node.GetChildren())
        {
            if (child is MeshInstance3D mesh && mesh.Mesh is T) count++;
        }
        return count;
    }

    private static bool HasQuadMesh(Node node)
    {
        foreach (var child in node.GetChildren())
        {
            if (child is MeshInstance3D mesh && mesh.Mesh is QuadMesh) return true;
        }
        return false;
    }

    private void Check(bool condition, string label)
    {
        if (condition)
        {
            GD.Print("ok: ", label);
            return;
        }
        _failures++;
        GD.PushError("FAIL: " + label);
    }
}
