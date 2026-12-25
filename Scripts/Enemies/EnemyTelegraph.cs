using Godot;

namespace SuperheroSurvivors.Enemies;

/// Технические телеграфы специальных атак: плоская зона/линия/сектор на полу.
/// Это читаемый gameplay-слой, не финальный VFX. Узлы не содержат урона и
/// самостоятельно удаляются по времени; подготовку владелец может отменить раньше.
public partial class EnemyTelegraph : Node3D
{
    private float _lifeLeft;
    private MeshInstance3D _mesh;

    public static EnemyTelegraph Disk(Node parent, Vector3 center, float radius,
        float durationSec, Color color)
    {
        var node = Create(parent, durationSec);
        node.GlobalPosition = new Vector3(center.X, 0.035f, center.Z);
        node.SetDisk(radius, color);
        return node;
    }

    public static EnemyTelegraph Line(Node parent, Vector3 from, Vector3 to,
        float width, float durationSec, Color color)
    {
        var node = Create(parent, durationSec);
        node.SetLine(from, to, width, color);
        return node;
    }

    public static EnemyTelegraph Sector(Node parent, Vector3 origin, Vector3 direction,
        float radius, float angleDegrees, float durationSec, Color color)
    {
        var node = Create(parent, durationSec);
        node.GlobalPosition = new Vector3(origin.X, 0.04f, origin.Z);
        node.SetSector(direction, radius, angleDegrees, color);
        return node;
    }

    private static EnemyTelegraph Create(Node parent, float durationSec)
    {
        var node = new EnemyTelegraph { _lifeLeft = durationSec };
        parent.AddChild(node);
        return node;
    }

    public void SetLine(Vector3 from, Vector3 to, float width, Color color)
    {
        Vector3 delta = to - from;
        delta.Y = 0f;
        float length = Mathf.Max(delta.Length(), 0.05f);
        GlobalPosition = new Vector3((from.X + to.X) * 0.5f, 0.035f, (from.Z + to.Z) * 0.5f);
        if (delta.LengthSquared() > 0.0001f)
            LookAt(GlobalPosition + delta.Normalized(), Vector3.Up, true);
        if (_mesh == null)
        {
            _mesh = new MeshInstance3D
            {
                Mesh = new BoxMesh(),
                MaterialOverride = Material(color),
            };
            AddChild(_mesh);
        }
        // Линия любого рывка следует за героем каждый физический тик замаха:
        // меняем размер существующего меша, не создаём Mesh/Material 60 раз/с.
        ((BoxMesh)_mesh.Mesh).Size = new Vector3(Mathf.Max(width, 0.03f), 0.025f, length);
    }

    private void SetDisk(float radius, Color color)
    {
        _mesh = new MeshInstance3D();
        AddChild(_mesh);
        _mesh.Mesh = new CylinderMesh
        {
            TopRadius = Mathf.Max(radius, 0.05f), BottomRadius = Mathf.Max(radius, 0.05f),
            Height = 0.025f, RadialSegments = 48,
        };
        _mesh.MaterialOverride = Material(color);
    }

    private void SetSector(Vector3 direction, float radius, float angleDegrees, Color color)
    {
        Vector3 forward = direction;
        forward.Y = 0f;
        forward = forward.LengthSquared() > 0.0001f ? forward.Normalized() : Vector3.Forward;
        var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);
        const int segments = 24;
        float half = Mathf.DegToRad(angleDegrees) * 0.5f;
        for (int i = 0; i < segments; i++)
        {
            float a = Mathf.Lerp(-half, half, (float)i / segments);
            float b = Mathf.Lerp(-half, half, (float)(i + 1) / segments);
            surface.AddVertex(Vector3.Zero);
            surface.AddVertex(forward.Rotated(Vector3.Up, a) * radius);
            surface.AddVertex(forward.Rotated(Vector3.Up, b) * radius);
        }
        _mesh = new MeshInstance3D { Mesh = surface.Commit(), MaterialOverride = Material(color) };
        AddChild(_mesh);
    }

    private static StandardMaterial3D Material(Color color) => new()
    {
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        AlbedoColor = new Color(color.R, color.G, color.B, Mathf.Clamp(color.A, 0.08f, 0.65f)),
        NoDepthTest = false,
        CullMode = BaseMaterial3D.CullModeEnum.Disabled,
    };

    public override void _PhysicsProcess(double delta)
    {
        if (_lifeLeft <= 0f) return; // бесконечный — владелец управляет вручную
        _lifeLeft -= (float)delta;
        if (_lifeLeft <= 0f) QueueFree();
    }
}
