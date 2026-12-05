using Godot;
using System.Collections.Generic;

namespace SuperheroSurvivors.Combat;

/// Библиотека боевых эффектов (24.11, замена серым прототипам FxRibbon):
/// вспышки, взрывы, шоквейвы. Все эффекты — самоудаляющиеся узлы FxBurst;
/// родитель нужен только для AddChild (CurrentScene или оружие).
/// Каждый эффект = ядро (сфера/кольцо, unshaded emissive, аддитив) +
/// опционально свет и GPU-частицы. Пассив — _Process (headless-безопасно,
/// без твинов): масштаб ease-out, альфа 1→0, в конце QueueFree.
public static class Fx
{
    /// Короткая вспышка попадания/выстрела: растущая сфера без кольца.
    public static FxBurst Flash(Node parent, Vector3 pos, Color color,
        float scale = 1f, float life = 0.16f)
    {
        var node = new FxBurst(color, life) { FinalScale = scale };
        node.BuildCore(new SphereMesh
        {
            Radius = 0.4f, Height = 0.8f, RadialSegments = 12, Rings = 8,
        });
        parent.AddChild(node);
        node.GlobalPosition = pos;
        return node;
    }

    /// Взрыв: расширяющееся кольцо по земле + ядро + осколки + свет.
    public static FxBurst Explosion(Node parent, Vector3 pos, float radius,
        Color color, float life = 0.45f, bool withLight = true)
    {
        var node = new FxBurst(color, life)
        {
            FinalScale = radius, Ring = true, Light = withLight, Shards = true,
        };
        node.BuildCore(new SphereMesh
        {
            Radius = 0.5f, Height = 1.0f, RadialSegments = 14, Rings = 10,
        });
        parent.AddChild(node);
        node.GlobalPosition = pos;
        return node;
    }

    /// Шоквейв («Толчок»): плоское расширяющееся кольцо + пыль по краю,
    /// без ядра-сферы — именно волна, а не круг на земле.
    public static FxBurst Shockwave(Node parent, Vector3 pos, float radius,
        Color color, float life = 0.4f)
    {
        var node = new FxBurst(color, life)
        {
            FinalScale = radius, Ring = true, Flat = true, Shards = true,
        };
        node.BuildRingOnly();
        parent.AddChild(node);
        node.GlobalPosition = pos;
        return node;
    }
}

/// Узел одноразового эффекта. Собирается фабриками Fx.*; живёт life
/// секунд, анимирует себя в _Process и удаляется. Не добавлять в сцену
/// вручную — только через Fx.* (они ставят GlobalPosition ПОСЛЕ AddChild).
public partial class FxBurst : Node3D
{
    public Color Tint;
    public float Life = 0.4f;
    public float FinalScale = 1f;
    public bool Ring;
    public bool Flat;      // шоквейв: кольцо без ядра
    public bool Light;
    public bool Shards;

    private float _age;
    private MeshInstance3D _core;
    private MeshInstance3D _ringMesh;
    private OmniLight3D _light;
    private GpuParticles3D _shards;
    private StandardMaterial3D _coreMat;
    private StandardMaterial3D _ringMat;

    public FxBurst(Color tint, float life)
    {
        Tint = tint;
        Life = Mathf.Max(0.05f, life);
    }

    public void BuildCore(SphereMesh coreMesh)
    {
        _coreMat = MakeMat(Tint, additive: true);
        _core = new MeshInstance3D { Mesh = coreMesh, MaterialOverride = _coreMat };
        AddChild(_core);
        if (Ring) AddRing();
        if (Light)
        {
            _light = new OmniLight3D
            {
                LightColor = Tint, LightEnergy = 6f,
                OmniRange = 6f, ShadowEnabled = false,
            };
            AddChild(_light);
        }
        if (Shards) AddShardParticles();
    }

    public void BuildRingOnly()
    {
        _core = null;
        AddRing();
        AddShardParticles();
    }

    private void AddRing()
    {
        _ringMat = MakeMat(Tint, additive: true);
        _ringMesh = new MeshInstance3D { Mesh = BuildRingMesh(), MaterialOverride = _ringMat };
        AddChild(_ringMesh);
    }

    /// Плоское кольцо-лента (внутренний радиус 0.82 от внешнего),
    /// вершины в локальных координатах — масштаб узла и есть радиус.
    private static ImmediateMesh BuildRingMesh()
    {
        const int seg = 40;
        var mesh = new ImmediateMesh();
        mesh.SurfaceBegin(Mesh.PrimitiveType.Triangles);
        for (int i = 0; i < seg; i++)
        {
            float a0 = Mathf.Tau * i / seg;
            float a1 = Mathf.Tau * (i + 1) / seg;
            Vector3 o0 = new(Mathf.Cos(a0), 0, Mathf.Sin(a0));
            Vector3 o1 = new(Mathf.Cos(a1), 0, Mathf.Sin(a1));
            Vector3 i0 = o0 * 0.82f;
            Vector3 i1 = o1 * 0.82f;
            // двусторонне: снизу не видно, но камера низко — добавим фейс вверх
            mesh.SurfaceAddVertex(i0); mesh.SurfaceAddVertex(o0); mesh.SurfaceAddVertex(o1);
            mesh.SurfaceAddVertex(i0); mesh.SurfaceAddVertex(o1); mesh.SurfaceAddVertex(i1);
        }
        mesh.SurfaceEnd();
        return mesh;
    }

    private void AddShardParticles()
    {
        var curve = new Curve();
        curve.AddPoint(new Vector2(0, 1));
        curve.AddPoint(new Vector2(1, 0));
        var pm = new ParticleProcessMaterial
        {
            Direction = new Vector3(0, 1, 0),
            Spread = 60f,
            InitialVelocityMin = 4f,
            InitialVelocityMax = 9f,
            Gravity = new Vector3(0, -14f, 0),
            ScaleCurve = new CurveTexture { Curve = curve },
            EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Sphere,
            EmissionSphereRadius = 0.3f,
        };
        _shards = new GpuParticles3D
        {
            Amount = 24, Lifetime = Mathf.Min(0.6f, Life),
            OneShot = true, Explosiveness = 0.9f,
            ProcessMaterial = pm, LocalCoords = false,
            DrawPass1 = new SphereMesh { Radius = 0.07f, Height = 0.14f, RadialSegments = 6, Rings = 4 },
            MaterialOverride = MakeMat(Tint, additive: true),
        };
        AddChild(_shards);
        _shards.Emitting = true;
        _shards.Restart();
    }

    private static StandardMaterial3D MakeMat(Color color, bool additive)
    {
        return new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            AlbedoColor = color,
            EmissionEnabled = true,
            Emission = color,
            EmissionEnergyMultiplier = 1.6f,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            BlendMode = additive ? BaseMaterial3D.BlendModeEnum.Add : BaseMaterial3D.BlendModeEnum.Mix,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
        };
    }

    public override void _Process(double delta)
    {
        _age += (float)delta;
        float t = Mathf.Clamp(_age / Life, 0f, 1f);
        // масштаб: быстрый выход на 90 %, затем дотяжка (ease-out cubic)
        float k = 1f - Mathf.Pow(1f - t, 3);
        float scale = Mathf.Max(0.001f, FinalScale * k);
        var col = Tint;
        col.A = 1f - t;

        if (_core != null)
        {
            _core.Scale = new Vector3(scale, Flat ? 0.2f : scale, scale);
            _coreMat.AlbedoColor = col;
        }
        if (_ringMesh != null)
        {
            // кольцо бежит чуть впереди ядра и затухает позже
            float rk = 1f - Mathf.Pow(1f - Mathf.Min(t * 1.15f, 1f), 2);
            float rs = Mathf.Max(0.001f, FinalScale * rk);
            _ringMesh.Scale = new Vector3(rs, 1f, rs);
            _ringMat.AlbedoColor = col;
        }
        if (_light != null)
            _light.LightEnergy = 6f * (1f - t);
        if (_ringMat != null && _core == null && t >= 1f) { } // кольцо удалится ниже

        if (t >= 1f) QueueFree();
    }
}
