using Godot;
using System.Collections.Generic;

namespace SuperheroSurvivors.Combat;

/// Серые прототипные эффекты серой прототипной игры: треугольная лента
/// по мировой полилинии (тот же приём, что у молнии) — кольцо AoE, след
/// рывка. Вершины в мировых координатах, нода TopLevel — иначе лента
/// уедет со смещением родителя (баг молнии, день 4). Эффект сам
/// удаляется из дерева через lifeSec. Визуальный пасс заменит это всё.
public static class FxRibbon
{
    /// Лента шириной width по точкам polyline (мировые координаты).
    public static void Stroke(Node parent, IReadOnlyList<Vector3> points, float width, Color color, float lifeSec)
    {
        if (parent == null || points.Count < 2 || width <= 0f || lifeSec <= 0f) return;

        var mesh = new ImmediateMesh();
        var instance = new MeshInstance3D
        {
            Mesh = mesh,
            TopLevel = true, // вершины мировые — не наследуем трансформ
            MaterialOverride = new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                AlbedoColor = color,
                EmissionEnabled = true,
                Emission = color,
                CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            },
        };
        parent.AddChild(instance);

        mesh.SurfaceBegin(Mesh.PrimitiveType.Triangles);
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
            EmitQuad(mesh, a - side, a + side, b - side, b + side);
        }
        mesh.SurfaceEnd();

        SelfFree(instance, lifeSec);
    }

    /// Кольцо радиусом radius вокруг center (на высоте центра).
    public static void Ring(Node parent, Vector3 center, float radius, float width, Color color, float lifeSec, int segments = 48)
    {
        var points = new List<Vector3>(segments + 1);
        for (int i = 0; i <= segments; i++)
        {
            float angle = Mathf.Tau * i / segments;
            points.Add(center + new Vector3(Mathf.Cos(angle) * radius, 0, Mathf.Sin(angle) * radius));
        }
        Stroke(parent, points, width, color, lifeSec);
    }

    private static void EmitQuad(ImmediateMesh mesh, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
    {
        mesh.SurfaceAddVertex(a);
        mesh.SurfaceAddVertex(b);
        mesh.SurfaceAddVertex(c);
        mesh.SurfaceAddVertex(a);
        mesh.SurfaceAddVertex(c);
        mesh.SurfaceAddVertex(d);
    }

    private static async void SelfFree(MeshInstance3D instance, float lifeSec)
    {
        await instance.ToSignal(instance.GetTree().CreateTimer(lifeSec), SceneTreeTimer.SignalName.Timeout);
        if (GodotObject.IsInstanceValid(instance))
            instance.QueueFree();
    }
}
