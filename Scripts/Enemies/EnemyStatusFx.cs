using Godot;
using SuperheroSurvivors.Core;

namespace SuperheroSurvivors.Enemies;

/// Визуал висящих статусов врага (06.12, заход по FX): горение —
/// оранжевое пламя над врагом, замедление — падающие ледяные искры
/// вокруг тела. Узел создаётся лениво (первый статус), дальше владелец
/// (Enemy) только переключает Emitting — без аллокаций в бою. Умирает
/// вместе с врагом как ребёнок. Стартовые 12/10 частиц масштабируются
/// VfxBudget как Standard: статус не исчезает целиком даже на Low.
public partial class EnemyStatusFx : Node3D
{
    private GpuParticles3D _flame;
    private GpuParticles3D _frost;

    public override void _Ready()
    {
        _flame = BuildFlame();
        AddChild(_flame);
        _frost = BuildFrost();
        AddChild(_frost);
    }

    /// Переключение эмиттеров по факту статусов (зовётся каждый физтик
    /// владельцем — Emitting-флаг дёшев, частицы уже выпущенные догорают).
    public void SetActive(bool burning, bool slowed)
    {
        _flame.Emitting = burning;
        _frost.Emitting = slowed;
    }

    /// Пламя: языки fx_flame вверх над головой, аддитивные.
    private static GpuParticles3D BuildFlame()
    {
        return new GpuParticles3D
        {
            Position = new Vector3(0, 0.85f, 0),
            Amount = VfxBudget.ScaleParticleCount(12, VfxPriority.Standard),
            Lifetime = 0.35f,
            LocalCoords = true, // следует за врагом
            ProcessMaterial = new ParticleProcessMaterial
            {
                Direction = new Vector3(0, 1, 0),
                Spread = 30f,
                InitialVelocityMin = 1.2f,
                InitialVelocityMax = 2.2f,
                Gravity = new Vector3(0, 1.2f, 0), // подрагивание вверх
                ScaleMin = 0.3f,
                ScaleMax = 0.55f,
                EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Sphere,
                EmissionSphereRadius = 0.18f,
            },
            DrawPass1 = new QuadMesh(),
            MaterialOverride = MakeMat("fx_flame", new Color(1f, 0.6f, 0.2f), alpha: 0.9f),
        };
    }

    /// Иней: голубые glow-искры осыпаются вокруг тела.
    private static GpuParticles3D BuildFrost()
    {
        return new GpuParticles3D
        {
            Position = new Vector3(0, 0.7f, 0),
            Amount = VfxBudget.ScaleParticleCount(10, VfxPriority.Standard),
            Lifetime = 0.5f,
            LocalCoords = true,
            ProcessMaterial = new ParticleProcessMaterial
            {
                Direction = new Vector3(0, -1, 0),
                Spread = 55f,
                InitialVelocityMin = 0.4f,
                InitialVelocityMax = 1.0f,
                Gravity = Vector3.Zero,
                ScaleMin = 0.14f,
                ScaleMax = 0.26f,
                EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Sphere,
                EmissionSphereRadius = 0.38f,
            },
            DrawPass1 = new QuadMesh(),
            MaterialOverride = MakeMat("fx_glow", new Color(0.55f, 0.8f, 1f), alpha: 0.7f),
        };
    }

    private static StandardMaterial3D MakeMat(string texture, Color color, float alpha)
    {
        var c = color;
        c.A = alpha;
        return new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            AlbedoTexture = GD.Load<Texture2D>($"res://Objects/Textures/Fx/{texture}.png"),
            AlbedoColor = c,
            EmissionEnabled = true,
            Emission = color,
            EmissionEnergyMultiplier = 1.8f,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            BlendMode = BaseMaterial3D.BlendModeEnum.Add,
        };
    }
}
