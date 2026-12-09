using Godot;

namespace SuperheroSurvivors.Combat;

/// Визуал снаряда-трассера (24.11): вытянутое светящееся тело + ореол +
/// частичный хвост. Добавляется РЕБЁНКОМ инстанса пули (RigidBody3D) —
/// вращение не наследуется (lock_rotation у пули), поэтому ориентация
/// считается по LinearVelocity каждый кадр. Заменяет сферу-«кругляшок»
/// из bullet.tscn (CSG-ноду оружие прячет при аттаче).
/// Параметры — Export: конкретное оружие настраивает длину/цвет/хвост.
public partial class TracerFx : Node3D
{
    [Export]
    public Color Tint { get; set; } = new Color(1f, 0.85f, 0.4f);

    /// Длина светящегося тела, м (визуальный «снаряд»).
    [Export]
    public float BodyLength { get; set; } = 0.55f;

    /// Толщина тела, м.
    [Export]
    public float BodyRadius { get; set; } = 0.032f;

    /// Множитель размера ореола относительно тела.
    [Export]
    public float HaloScale { get; set; } = 2.2f;

    /// Короткий светящийся след (частицы позади снаряда).
    [Export]
    public bool Trail { get; set; } = true;

    private RigidBody3D _body;
    private MeshInstance3D _bodyMesh;
    private MeshInstance3D _haloMesh;
    private MeshInstance3D _headGlow;
    private GpuParticles3D _trail;
    private StandardMaterial3D _bodyMat;
    private StandardMaterial3D _haloMat;

    /// Аттач трассера к инстансу пули: прячет сферу-заглушку bullet.tscn
    /// (CSGSphere3D) и ВСТРОЕННЫЕ частицы префаба (зелёные кругляшки-хвост
    /// китового префаба — их дублирует наш Trail), вешает TracerFx.
    /// Общая точка входа для всех снарядных оружий (24.11).
    public static TracerFx Attach(RigidBody3D bullet, Color tint,
        float length = 0.55f, float radius = 0.032f, bool trail = true)
    {
        var csg = bullet.GetNodeOrNull<CsgSphere3D>("CSGSphere3D");
        if (csg != null) csg.Visible = false;
        foreach (var child in bullet.GetChildren())
        {
            if (child is GpuParticles3D old)
            {
                old.Emitting = false;
                old.Visible = false;
            }
        }
        var tracer = new TracerFx
        {
            Name = "TracerFx", // имя: пул ищет уже прикреплённый трассер
            Tint = tint,
            BodyLength = length,
            BodyRadius = radius,
            Trail = trail,
        };
        bullet.AddChild(tracer);
        return tracer;
    }

    /// Аттач с переиспользованием (этап C, пулинг): пуля из пула может
    /// нести трассер прошлой жизни — если параметры совпали, оставляем
    /// как есть (меши/материалы не пересобираются), иначе пересобираем.
    public static TracerFx AttachOrConfigure(RigidBody3D bullet, Color tint,
        float length = 0.55f, float radius = 0.032f, bool trail = true)
    {
        var existing = bullet.GetNodeOrNull<TracerFx>("TracerFx");
        if (existing == null) return Attach(bullet, tint, length, radius, trail);
        existing.Configure(tint, length, radius, trail);
        existing.RestartTrail();
        return existing;
    }

    /// Смена параметров на лету: совпадение — ничего не делаем, иначе
    /// старые меши снимаем и визуал пересобирается с новыми полями.
    /// Ссылки на старые дочерние ноды ОБНУЛЯЕМ до BuildVisuals: QueueFree
    /// освобождает их в конце кадра, а при Trail=false BuildTrail не
    /// пересоздаёт _trail — RestartTrail ловил disposed-ноду (баг
    /// плейтеста 08.12: «Мясорубка молчит», исключение рвало залп и
    /// обработку атаки оружия целиком).
    public void Configure(Color tint, float length, float radius, bool trail)
    {
        if (Tint == tint && BodyLength == length && BodyRadius == radius && Trail == trail)
            return;
        Tint = tint;
        BodyLength = length;
        BodyRadius = radius;
        Trail = trail;
        foreach (var child in GetChildren())
            child.QueueFree();
        _bodyMesh = null;
        _haloMesh = null;
        _headGlow = null;
        _trail = null;
        BuildVisuals();
    }

    /// Обнулить хвост частиц (при переиспользовании трассера пулем).
    public void RestartTrail()
    {
        if (_trail != null && GodotObject.IsInstanceValid(_trail))
            _trail.Restart();
    }

    public override void _Ready()
    {
        _body = GetParent() as RigidBody3D;
        BuildVisuals();
        SnapOrientation();
    }

    /// Ориентация по скорости ДО первого _Process: иначе цилиндр стоит
    /// вертикально (дочерний поворот не разворачивает ноду) и камера
    /// сверху читает его круглой точкой — «пуля круглая на старте».
    private void SnapOrientation()
    {
        if (_body == null || !GodotObject.IsInstanceValid(_body)) return;
        Vector3 vel = _body.LinearVelocity;
        if (vel.LengthSquared() < 0.001f) return;
        LookAt(GlobalPosition + vel.Normalized(), Vector3.Up);
    }

    private void BuildVisuals()
    {
        _bodyMat = MakeMat(Tint, halo: false);
        _haloMat = MakeMat(Tint, halo: true);

        // тело: цилиндр, ось Y → поворотом кладём вдоль Z (направление полёта)
        _bodyMesh = new MeshInstance3D
        {
            Mesh = new CylinderMesh
            {
                TopRadius = BodyRadius, BottomRadius = BodyRadius,
                Height = BodyLength, RadialSegments = 8,
            },
            MaterialOverride = _bodyMat,
            RotationDegrees = new Vector3(90f, 0f, 0f),
        };
        AddChild(_bodyMesh);

        // ореол: прозрачный аддитивный цилиндр поверх тела
        _haloMesh = new MeshInstance3D
        {
            Mesh = new CylinderMesh
            {
                TopRadius = BodyRadius * HaloScale, BottomRadius = BodyRadius * HaloScale,
                Height = BodyLength * 1.15f, RadialSegments = 8,
            },
            MaterialOverride = _haloMat,
            RotationDegrees = new Vector3(90f, 0f, 0f),
        };
        AddChild(_haloMesh);

        // Головное свечение (FX-2): мягкий глоу-спрайт на носу — снаряд
        // читается как «энергия», а не голая геометрия.
        _headGlow = new MeshInstance3D
        {
            Mesh = new QuadMesh { Size = new Vector2(BodyRadius * 9f, BodyRadius * 9f) },
            MaterialOverride = new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                AlbedoTexture = GD.Load<Texture2D>("res://Objects/Textures/Fx/fx_glow.png"),
                AlbedoColor = Tint,
                EmissionEnabled = true,
                Emission = Tint,
                EmissionEnergyMultiplier = 2f,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                BlendMode = BaseMaterial3D.BlendModeEnum.Add,
                BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled,
                CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            },
            Position = new Vector3(0, 0, -BodyLength * 0.5f),
        };
        AddChild(_headGlow);

        if (Trail) BuildTrail();
    }

    private void BuildTrail()
    {
        var curve = new Curve();
        curve.AddPoint(new Vector2(0, 1));
        curve.AddPoint(new Vector2(1, 0));
        var pm = new ParticleProcessMaterial
        {
            // локально +Z — позади снаряда (LookAt смотрит -Z вперёд)
            Direction = new Vector3(0, 0, 1),
            Spread = 12f,
            InitialVelocityMin = 0.4f,
            InitialVelocityMax = 1.2f,
            Gravity = Vector3.Zero,
            ScaleCurve = new CurveTexture { Curve = curve },
            ScaleMin = BodyRadius * 6f,
            ScaleMax = BodyRadius * 10f,
        };
        _trail = new GpuParticles3D
        {
            Amount = 10,
            Lifetime = 0.18f,
            ProcessMaterial = pm,
            LocalCoords = false,   // след остаётся в мире
            // FX-2: мягкие glow-спрайты вместо сфер-мыльниц
            DrawPass1 = new QuadMesh(),
            MaterialOverride = new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                AlbedoTexture = GD.Load<Texture2D>("res://Objects/Textures/Fx/fx_glow.png"),
                AlbedoColor = new Color(Tint, 0.35f),
                EmissionEnabled = true,
                Emission = Tint,
                EmissionEnergyMultiplier = 1.4f,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                BlendMode = BaseMaterial3D.BlendModeEnum.Add,
            },
        };
        AddChild(_trail);
    }

    public override void _Process(double delta)
    {
        if (_body == null || !GodotObject.IsInstanceValid(_body)) return;
        Vector3 vel = _body.LinearVelocity;
        if (vel.LengthSquared() < 0.001f) return;
        // LookAt кладёт -Z на цель — цилиндр лежит вдоль скорости
        LookAt(GlobalPosition + vel.Normalized(), Vector3.Up);
        // Пульсация ореола — «энергия», а не статичная геометрия.
        if (_haloMesh != null)
        {
            float pulse = 1f + 0.18f * Mathf.Sin(Time.GetTicksMsec() / 45f);
            _haloMesh.Scale = new Vector3(pulse, 1f, pulse);
        }
    }

    private static StandardMaterial3D MakeMat(Color color, bool halo)
    {
        var c = color;
        if (halo) c.A = 0.28f;
        return new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            AlbedoColor = c,
            EmissionEnabled = true,
            Emission = color,
            EmissionEnergyMultiplier = halo ? 1.2f : 2.2f,
            Transparency = halo ? BaseMaterial3D.TransparencyEnum.Alpha : BaseMaterial3D.TransparencyEnum.Disabled,
            BlendMode = halo ? BaseMaterial3D.BlendModeEnum.Add : BaseMaterial3D.BlendModeEnum.Mix,
        };
    }
}
