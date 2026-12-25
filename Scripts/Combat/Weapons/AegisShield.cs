using Godot;
using SuperheroSurvivors.Combat;
using SuperheroSurvivors.Core;

/// Авто-оружие (M6, «Эгида»): генератор щита — каждые CooldownSec секунд
/// полностью перезаряжает щит героя до величины Damage уровня (реестр:
/// «каждые n сек поглощает m урона»). Щит поглощает урон до обнуления
/// (логика — в Player.TakeDamages), между уровнями не переносится.
/// Визуал — полупрозрачная сфера вокруг героя, пока щит не ноль.
public partial class AegisShield : AutoWeapon
{
    /// Число сегментов кольца зарядов: горящие сегменты = доля щита.
    private const int Segments = 6;

    private MeshInstance3D _bubble;
    private MeshInstance3D[] _segArcs = new MeshInstance3D[Segments];

    public override void _Ready()
    {
        base._Ready();
        var tint = Config != null ? Config.Tint : new Color(0.4f, 0.7f, 1f);
        _bubble = new MeshInstance3D
        {
            Mesh = new SphereMesh { Radius = 1.1f, Height = 2.2f, RadialSegments = 20, Rings = 14 },
            Position = new Vector3(0, 1f, 0),
            Visible = false,
            MaterialOverride = new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                BlendMode = BaseMaterial3D.BlendModeEnum.Add,
                AlbedoColor = new Color(tint, 0.12f),
                EmissionEnabled = true,
                Emission = tint,
                EmissionEnergyMultiplier = 1.4f,
                CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            },
        };
        AddChild(_bubble);

        // Кольцо сегментов зарядов (24.11): пояс из дуг вокруг героя —
        // горящие сегменты показывают остаток щита, погасшие — потраченное.
        float arc = Mathf.Tau / Segments;
        for (int i = 0; i < Segments; i++)
        {
            var seg = new MeshInstance3D
            {
                Mesh = BuildArcMesh(1.4f, arc * 0.78f),
                Position = new Vector3(0, 0.65f, 0),
                Visible = false,
                Rotation = new Vector3(0, arc * i, 0),
                MaterialOverride = new StandardMaterial3D
                {
                    ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                    Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                    BlendMode = BaseMaterial3D.BlendModeEnum.Add,
                    AlbedoColor = new Color(tint, 0.85f),
                    EmissionEnabled = true,
                    Emission = tint,
                    EmissionEnergyMultiplier = 2f,
                    CullMode = BaseMaterial3D.CullModeEnum.Disabled,
                },
            };
            AddChild(seg);
            _segArcs[i] = seg;
        }
    }

    /// Плоская дуга в локальной плоскости XZ, развёрнутая от -Z против
    /// часовой: меш из 8 квадов ленты (как FxRibbon, но сегмент окружности).
    private static ImmediateMesh BuildArcMesh(float radius, float arcRad)
    {
        const int steps = 8;
        const float width = 0.14f;
        var mesh = new ImmediateMesh();
        mesh.SurfaceBegin(Mesh.PrimitiveType.Triangles);
        for (int i = 0; i < steps; i++)
        {
            float a0 = arcRad * i / steps;
            float a1 = arcRad * (i + 1) / steps;
            Vector3 o0 = new(Mathf.Sin(a0) * (radius + width), 0, Mathf.Cos(a0) * (radius + width));
            Vector3 o1 = new(Mathf.Sin(a1) * (radius + width), 0, Mathf.Cos(a1) * (radius + width));
            Vector3 i0 = new(Mathf.Sin(a0) * (radius - width), 0, Mathf.Cos(a0) * (radius - width));
            Vector3 i1 = new(Mathf.Sin(a1) * (radius - width), 0, Mathf.Cos(a1) * (radius - width));
            mesh.SurfaceAddVertex(i0); mesh.SurfaceAddVertex(o0); mesh.SurfaceAddVertex(o1);
            mesh.SurfaceAddVertex(i0); mesh.SurfaceAddVertex(o1); mesh.SurfaceAddVertex(i1);
        }
        mesh.SurfaceEnd();
        return mesh;
    }

    protected override void OnTick(double delta)
    {
        if (_bubble == null || Owner == null) return;
        bool up = Owner.ShieldPoints > 0.05f;
        _bubble.Visible = up;
        // Слабая пульсация, пока щит держится.
        if (up)
            _bubble.Scale = Vector3.One * (1f + 0.03f * Mathf.Sin((float)Time.GetTicksMsec() / 200f));

        // Сегменты зарядов: доля остатка щита от ёмкости уровня.
        float capacity = Mathf.Max(Current.Damage, 0.01f);
        int lit = Mathf.Clamp(Mathf.RoundToInt(Owner.ShieldPoints / capacity * Segments), 0, Segments);
        for (int i = 0; i < Segments; i++)
            _segArcs[i].Visible = up && i < lit;

        // Грейд-эффект (4в): при пробитии щита — волна отброса вокруг
        // героя (Param1 — радиус, Param2 — импульс); с оранжевого волна
        // ещё и наносит урон щита уровня.
        if (_shieldUp && !up)
            Nova();
        _shieldUp = up;
    }

    private bool _shieldUp;

    private void Nova()
    {
        if (!HasGradeEffect(WeaponGradeEffect.ShieldNova)) return;

        float radius = Mathf.Max(Config.GradeEffectParam1, 0.1f);
        float radiusSq = radius * radius;
        float knock = Config.GradeEffectParam2;
        Vector3 origin = GlobalPosition;

        foreach (var enemy in GameManager.Instance.Enemies)
        {
            if (!GodotObject.IsInstanceValid(enemy)) continue;
            Vector3 to = enemy.GlobalPosition - origin;
            to.Y = 0;
            if (to.LengthSquared() > radiusSq) continue;
            if (to.LengthSquared() > 0.0001f)
                enemy.ApplyKnockback(to.Normalized() * ScalingMath.KnockbackImpulseForMeters(knock));
            if (GradeEffectEnhanced)
                DealDamage(enemy, Current.Damage);
        }

        Fx.Shockwave(this, origin, radius, Config.Tint, 0.35f);
    }

    protected override void OnAttackReady()
    {
        if (Owner == null) return;
        Owner.SetShield(Current.Damage);
    }
}
