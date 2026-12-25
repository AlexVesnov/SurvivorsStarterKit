using Godot;
using SuperheroSurvivors.Combat;
using SuperheroSurvivors.Core;
using SuperheroSurvivors.Diagnostics;

/// Изолированный показ общего взрыва без врагов, оружия, урона и benchmark.
public partial class ExplosionVfxSmoke : Node
{
    private int _failures;
    private Node3D _world;

    public override async void _Ready()
    {
        _world = new Node3D { Name = "ExplosionVfxSmokeWorld" };
        GetTree().Root.AddChild(_world);
        GetTree().CurrentScene = _world;
        VfxRouter.ResetForSceneChange();
        PerfCounters.ResetForScenario();
        PerfCounters.Enabled = true;
        VfxBudget.Current = VfxQualityLevel.High;
        Vector3 pos = new(3f, 0.2f, -2f);
        Color tint = new(1f, 0.38f, 0.08f);

        var high = Fx.Explosion(_world, pos, 2.4f, tint, life: 0.35f, withLight: false);
        Check(high.GlobalPosition.DistanceTo(pos) < 0.001f && VfxBudget.ActiveShortLights == 0,
            "position/light: взрыв сохраняет мировую позицию и не берёт запрещённый свет");
        Check(high.DebugExplosionLobeCount == 4 && high.DebugExplosionParticleSystemCount == 3
            && high.DebugExplosionFlashVisible && high.DebugExplosionFireVisible
            && high.DebugExplosionRingVisible && high.DebugExplosionGroundLobesFlat,
            "high: один столб, плоский огненный скат 4, sparks/fire/smoke и короткая вспышка");

        await ToSignal(GetTree().CreateTimer(0.12), SceneTreeTimer.SignalName.Timeout);
        Check(!high.DebugExplosionFlashVisible && high.DebugExplosionFireVisible
            && high.DebugExplosionRingVisible && high.DebugExplosionColumnAspect > 1.4f,
            "phase 1: вспышка погасла, вертикальный столб и кольцо продолжаются");

        await ToSignal(GetTree().CreateTimer(0.16), SceneTreeTimer.SignalName.Timeout);
        Check(!high.DebugExplosionRingVisible && high.DebugExplosionFireVisible,
            "phase 2: кольцо закончилось раньше центрального огненного столба");

        await ToSignal(GetTree().CreateTimer(0.15), SceneTreeTimer.SignalName.Timeout);
        Check(high.IsInsideTree() && !high.DebugExplosionFireVisible,
            "residual: root и частицы живут после исчезновения столба");

        await ToSignal(GetTree().CreateTimer(1.1), SceneTreeTimer.SignalName.Timeout);
        Check(VfxRouter.DebugActiveCount == 0 && VfxRouter.DebugCachedCount == 2
            && PerfCounters.VfxPoolCreated == 2,
            "release: explosion и High glow сохранены в pool");

        Fx.Explosion(_world, pos, 2.4f, tint, life: 0.35f, withLight: false);
        Check(PerfCounters.VfxPoolCreated == 2 && VfxRouter.DebugCachedCount == 0,
            "reuse: повторный High взрыв не создал новые pooled root");

        VfxBudget.Current = VfxQualityLevel.Medium;
        var medium = Fx.Explosion(_world, pos, 2.4f, tint, life: 0.35f, withLight: false);
        Check(medium.DebugExplosionLobeCount == 3 && medium.DebugExplosionParticleSystemCount == 3
            && PerfCounters.VfxPoolCreated == 3,
            "medium: один столб и скат 3 сохранены в отдельном quality pool");

        VfxBudget.Current = VfxQualityLevel.Low;
        var low = Fx.Explosion(_world, pos, 2.4f, tint, life: 0.35f, withLight: false);
        Check(low.DebugExplosionLobeCount == 2 && low.DebugExplosionParticleSystemCount == 1
            && PerfCounters.VfxPoolCreated == 4,
            "low: столб, вспышка, кольцо и скат 2 сохранены без decorative emitters");

        VfxRouter.ResetForSceneChange();
        Check(VfxRouter.DebugActiveCount == 0 && VfxRouter.DebugCachedCount == 0,
            "reset: active и все quality pools очищены");
        PerfCounters.Enabled = false;
        _world.QueueFree();
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        if (_failures == 0) GD.Print("EXPLOSION_VFX_SMOKE_OK");
        GetTree().Quit(_failures == 0 ? 0 : 1);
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
