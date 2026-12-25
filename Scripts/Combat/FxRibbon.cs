using Godot;
using System.Collections.Generic;
using SuperheroSurvivors.Diagnostics;

namespace SuperheroSurvivors.Combat;

/// Ленты используют тот же generation-safe router, что и burst. Mesh и material
/// создаются один раз на pooled-узел; SceneTreeTimer больше не создаётся.
public static class FxRibbon
{
    public const string DiagnosticMeta = "perf_fx_ribbon";
    private const string PoolKey = "ribbon:world";

    public static void Stroke(Node parent, IReadOnlyList<Vector3> points, float width,
        Color color, float lifeSec)
    {
        if (parent == null || points.Count < 2 || width <= 0f || lifeSec <= 0f
            || PerfCounters.SuppressDecorativeFx) return;
        var instance = VfxRouter.Acquire(parent, PoolKey, isRibbon: true,
            () => FxRibbonInstance.Create());
        instance.Activate(points, width, color, lifeSec);
        if (PerfCounters.Enabled) PerfCounters.FxRibbonsCreated++;
    }

    public static void Ring(Node parent, Vector3 center, float radius, float width,
        Color color, float lifeSec, int segments = 48)
    {
        if (PerfCounters.SuppressDecorativeFx) return;
        var points = new List<Vector3>(segments + 1);
        for (int i = 0; i <= segments; i++)
        {
            float angle = Mathf.Tau * i / segments;
            points.Add(center + new Vector3(Mathf.Cos(angle) * radius, 0, Mathf.Sin(angle) * radius));
        }
        Stroke(parent, points, width, color, lifeSec);
    }

    internal static void EmitQuad(ImmediateMesh mesh, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
    {
        mesh.SurfaceAddVertex(a);
        mesh.SurfaceAddVertex(b);
        mesh.SurfaceAddVertex(c);
        mesh.SurfaceAddVertex(a);
        mesh.SurfaceAddVertex(c);
        mesh.SurfaceAddVertex(d);
    }
}

public partial class FxRibbonInstance : Node3D, IVfxPooledNode
{
    private ImmediateMesh _mesh;
    private StandardMaterial3D _material;
    private float _life;
    private float _age;

    public static FxRibbonInstance Create()
    {
        var node = new FxRibbonInstance { Name = "FxRibbon", TopLevel = true };
        node._mesh = new ImmediateMesh();
        node._material = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            EmissionEnabled = true,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
        };
        var meshInstance = new MeshInstance3D
        {
            Mesh = node._mesh,
            MaterialOverride = node._material,
        };
        node.AddChild(meshInstance);
        node.SetMeta(FxRibbon.DiagnosticMeta, true);
        node.SetProcess(false);
        return node;
    }

    public override void _ExitTree() => VfxRouter.HandleTreeExit(this);

    public void Activate(IReadOnlyList<Vector3> points, float width, Color color, float lifeSec)
    {
        _life = lifeSec;
        _age = 0f;
        Position = Vector3.Zero;
        Rotation = Vector3.Zero;
        Scale = Vector3.One;
        TopLevel = true;
        Visible = true;
        SetProcess(true);
        _material.AlbedoColor = color;
        _material.Emission = color;
        _mesh.ClearSurfaces();
        _mesh.SurfaceBegin(Mesh.PrimitiveType.Triangles);
        float half = width * 0.5f;
        for (int i = 0; i < points.Count - 1; i++)
        {
            Vector3 a = points[i];
            Vector3 b = points[i + 1];
            Vector3 dir = b - a;
            dir.Y = 0;
            if (dir.LengthSquared() < 1e-8f) continue;
            dir = dir.Normalized();
            Vector3 side = new(-dir.Z, 0, dir.X);
            side *= half;
            FxRibbon.EmitQuad(_mesh, a - side, a + side, b - side, b + side);
        }
        _mesh.SurfaceEnd();
    }

    public void PrepareForPool()
    {
        SetProcess(false);
        Visible = false;
        Position = Vector3.Zero;
        Rotation = Vector3.Zero;
        Scale = Vector3.One;
        _age = 0f;
        _mesh.ClearSurfaces();
    }

    public override void _Process(double delta)
    {
        _age += (float)delta;
        if (_age >= _life) VfxRouter.Release(this);
    }
}
