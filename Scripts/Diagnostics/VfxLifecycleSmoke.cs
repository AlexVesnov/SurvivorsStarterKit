using Godot;
using SuperheroSurvivors.Combat;
using SuperheroSurvivors.Core;
using SuperheroSurvivors.Diagnostics;

/// Изолированный VFX-02/03 lifecycle smoke: без врагов, оружия, урона и benchmark.
public partial class VfxLifecycleSmoke : Node
{
    private int _failures;
    private Node3D _world;

    public override async void _Ready()
    {
        _world = new Node3D { Name = "VfxLifecycleSmokeWorld" };
        GetTree().Root.AddChild(_world);
        GetTree().CurrentScene = _world;
        VfxRouter.ResetForSceneChange();
        VfxBudget.Current = VfxQualityLevel.High;
        PerfCounters.ResetForScenario();
        PerfCounters.Enabled = true;

        var explosion = Fx.Explosion(_world, Vector3.Zero, 2f,
            new Color(1f, 0.35f, 0.12f), 0.45f, withLight: true);
        FxRibbon.Ring(_world, Vector3.Zero, 2f, 0.1f, Colors.Cyan, 0.2f, 24);
        await ToSignal(GetTree().CreateTimer(0.55), SceneTreeTimer.SignalName.Timeout);
        Check(GodotObject.IsInstanceValid(explosion) && explosion.IsInsideTree(),
            "residual: explosion пережил core lifetime");
        Check(VfxRouter.DebugActiveCount == 1,
            "residual: flash/ribbon завершены, smoke/sparks ещё активны");

        await ToSignal(GetTree().CreateTimer(1.15), SceneTreeTimer.SignalName.Timeout);
        Check(VfxRouter.DebugActiveCount == 0 && VfxRouter.DebugCachedCount == 3,
            "release: три структуры отсоединены и сохранены");
        Check(PerfCounters.VfxPoolCreated == 3 && PerfCounters.VfxPoolStored == 3,
            "pool: фактически созданы и сохранены ровно три узла");

        Fx.Explosion(_world, Vector3.Zero, 2f,
            new Color(1f, 0.35f, 0.12f), 0.45f, withLight: true);
        FxRibbon.Ring(_world, Vector3.Zero, 2f, 0.1f, Colors.Cyan, 0.2f, 24);
        Check(PerfCounters.VfxPoolCreated == 3 && VfxRouter.DebugCachedCount == 0,
            "reuse: второй цикл не создал новые burst/ribbon root");
        Check(VfxRouter.DebugActiveCount == 3 && VfxBudget.ActiveShortLights == 1,
            "acquire: активные реестры и light lease восстановлены");

        VfxRouter.ResetForSceneChange();
        Check(VfxRouter.DebugActiveCount == 0 && VfxRouter.DebugCachedCount == 0,
            "reset: active и idle pools очищены");
        Check(VfxBudget.ActiveShortLights == 0, "reset: короткий свет возвращён в бюджет");

        // Прямой переход/уничтожение CurrentScene без явного router reset.
        Fx.Explosion(_world, Vector3.Zero, 2f,
            new Color(1f, 0.35f, 0.12f), 2f, withLight: true);
        Check(VfxRouter.DebugActiveCount == 2 && VfxBudget.ActiveShortLights == 1,
            "external exit: эффекты заново активны перед удалением сцены");
        _world.QueueFree();
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        Check(VfxRouter.DebugActiveCount == 0 && VfxBudget.ActiveShortLights == 0,
            "external exit: _ExitTree снял active registry и light lease");
        PerfCounters.Enabled = false;
        if (_failures == 0) GD.Print("VFX_LIFECYCLE_SMOKE_OK");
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
