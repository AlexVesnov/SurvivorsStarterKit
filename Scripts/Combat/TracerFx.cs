using Godot;
using SuperheroSurvivors.Core;
using SuperheroSurvivors.Diagnostics;

namespace SuperheroSurvivors.Combat;

public enum TracerVisualStyle
{
    Generic,
    GromKinetic,
}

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

    public TracerVisualStyle Style { get; private set; } = TracerVisualStyle.Generic;

    /// Длина светящегося тела, м (визуальный «снаряд»).
    [Export]
    public float BodyLength { get; set; } = 0.55f;

    /// Толщина тела, м.
    [Export]
    public float BodyRadius { get; set; } = 0.032f;

    /// Множитель размера ореола относительно тела.
    [Export]
    public float HaloScale { get; set; } = 2.2f;

    /// Запрос короткого GPU-следа СПЕЦСНАРЯДА. Обычные пули используют
    /// mesh/ribbon без GPU-хвоста; пресет может запретить даже спецслой.
    [Export]
    public bool Trail { get; set; } = false;

    private RigidBody3D _body;
    private MeshInstance3D _bodyMesh;
    private MeshInstance3D _haloMesh;
    private MeshInstance3D _headGlow;
    private GpuParticles3D _trail;
    private StandardMaterial3D _bodyMat;
    private StandardMaterial3D _haloMat;
    private bool _builtSecondarySprites;
    private bool _builtExtraGlow;
    private bool _builtTrail;
    private float _pulsePhase;

    /// Аттач трассера к инстансу пули: прячет сферу-заглушку bullet.tscn
    /// (CSGSphere3D) и ВСТРОЕННЫЕ частицы префаба (зелёные кругляшки-хвост
    /// китового префаба — их дублирует наш Trail), вешает TracerFx.
    /// Общая точка входа для всех снарядных оружий (24.11).
    public static TracerFx Attach(RigidBody3D bullet, Color tint,
        float length = 0.55f, float radius = 0.032f, bool trail = false,
        TracerVisualStyle style = TracerVisualStyle.Generic)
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
        if (PerfCounters.SuppressDecorativeFx) return null;
        var tracer = new TracerFx
        {
            Name = "TracerFx", // имя: пул ищет уже прикреплённый трассер
            Tint = tint,
            BodyLength = length,
            BodyRadius = radius,
            Trail = trail,
            Style = style,
        };
        bullet.AddChild(tracer);
        return tracer;
    }

    /// Аттач с переиспользованием (этап C, пулинг): пуля из пула может
    /// нести трассер прошлой жизни — если параметры совпали, оставляем
    /// как есть (меши/материалы не пересобираются), иначе пересобираем.
    public static TracerFx AttachOrConfigure(RigidBody3D bullet, Color tint,
        float length = 0.55f, float radius = 0.032f, bool trail = false,
        TracerVisualStyle style = TracerVisualStyle.Generic)
    {
        var existing = bullet.GetNodeOrNull<TracerFx>("TracerFx");
        if (existing == null) return Attach(bullet, tint, length, radius, trail, style);
        if (PerfCounters.SuppressDecorativeFx)
        {
            existing.SetDiagnosticSuppressed(true);
            return existing;
        }
        existing.SetDiagnosticSuppressed(false);
        existing.Configure(tint, length, radius, trail, style);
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
    public void Configure(Color tint, float length, float radius, bool trail,
        TracerVisualStyle style = TracerVisualStyle.Generic)
    {
        var preset = VfxBudget.Preset;
        bool trailAllowed = VfxBudget.AllowsSpecialGpuTrail(trail);
        if (Tint == tint && BodyLength == length && BodyRadius == radius && Trail == trail
            && Style == style
            && _builtSecondarySprites == preset.SecondarySprites
            && _builtExtraGlow == preset.ExtraGlow && _builtTrail == trailAllowed)
            return;
        Tint = tint;
        BodyLength = length;
        BodyRadius = radius;
        Trail = trail;
        Style = style;
        foreach (var child in GetChildren())
            child.QueueFree();
        _bodyMesh = null;
        _haloMesh = null;
        _headGlow = null;
        _trail = null;
        BuildVisuals(trailAllowed);
    }

    /// B02: скрыть старый трассер из пула и остановить его GPU-хвост.
    /// Геометрию не пересобираем; при следующем обычном выпуске восстановим.
    private void SetDiagnosticSuppressed(bool suppressed)
    {
        Visible = !suppressed;
        if (_trail != null && GodotObject.IsInstanceValid(_trail))
            _trail.Emitting = !suppressed;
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
        _pulsePhase = (GetInstanceId() % 997) * 0.61803398875f;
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

    private void BuildVisuals(bool? trailAllowed = null)
    {
        var preset = VfxBudget.Preset;
        bool buildTrail = trailAllowed ?? VfxBudget.AllowsSpecialGpuTrail(Trail);
        _builtSecondarySprites = preset.SecondarySprites;
        _builtExtraGlow = preset.ExtraGlow;
        _builtTrail = buildTrail;
        if (Style == TracerVisualStyle.GromKinetic)
        {
            BuildGromVisuals(buildTrail);
            return;
        }
        _bodyMat = MakeMat(Tint, halo: false);
        _haloMat = null;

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

        // ореол: прозрачный аддитивный цилиндр поверх тела. Low сохраняет
        // основной силуэт тела, но не строит вторичный прозрачный слой.
        if (preset.SecondarySprites)
        {
            _haloMat = MakeMat(Tint, halo: true);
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
        }

        // Головное свечение (FX-2): дополнительный glow только High.
        // На Medium/Low форму несут тело и, соответственно, ореол.
        if (preset.ExtraGlow)
        {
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
        }

        if (buildTrail) BuildTrail();
    }

    private void BuildGromVisuals(bool buildTrail)
    {
        _haloMat = null;
        var hotCore = Tint.Lerp(Colors.White, 0.55f);
        var copper = new Color(0.95f, 0.42f, 0.08f);
        var copperMat = MakeMat(copper, halo: false);
        _bodyMat = MakeMat(hotCore, halo: false);

        // Гранёный дротик: заострённый нос (-Z), широкая база и длина,
        // заметно большая поперечного сечения. Не повторяем Generic-цилиндр.
        _bodyMesh = new MeshInstance3D
        {
            Name = "GromTracerCore",
            Mesh = new CylinderMesh
            {
                TopRadius = BodyRadius * 0.8f,
                BottomRadius = BodyRadius * 0.12f,
                Height = BodyLength * 1.35f,
                RadialSegments = 4,
            },
            MaterialOverride = _bodyMat,
            RotationDegrees = new Vector3(90f, 0f, 0f),
            Position = new Vector3(0f, 0f, -BodyLength * 0.08f),
        };
        AddChild(_bodyMesh);

        var jacket = new MeshInstance3D
        {
            Name = "GromCopperJacket",
            Mesh = new CylinderMesh
            {
                TopRadius = BodyRadius * 0.95f,
                BottomRadius = BodyRadius * 0.65f,
                Height = BodyLength * 0.24f,
                RadialSegments = 4,
            },
            MaterialOverride = copperMat,
            RotationDegrees = new Vector3(90f, 0f, 0f),
            Position = new Vector3(0f, 0f, BodyLength * 0.5f),
        };
        AddChild(jacket);

        // V-образные стабилизаторы — основной отличительный силуэт кинетики.
        // Это вытянутые меши, а не круглые спрайты; они остаются даже на Low.
        for (int i = 0; i < 2; i++)
        {
            float side = i == 0 ? -1f : 1f;
            var fin = new MeshInstance3D
            {
                Name = side < 0f ? "GromStabilizerL" : "GromStabilizerR",
                Mesh = new BoxMesh
                {
                    Size = new Vector3(BodyRadius * 0.32f,
                        BodyRadius * 0.32f, BodyLength * 0.55f),
                },
                MaterialOverride = copperMat,
                Position = new Vector3(side * BodyRadius * 1.05f, 0f, BodyLength * 0.25f),
                RotationDegrees = new Vector3(0f, side * 14f, 0f),
            };
            AddChild(fin);
        }

        // Отдельный короткий штрих позади дротика: декоративный разрыв следа
        // только High, без GPU particles и billboard-кругляшка.
        if (VfxBudget.Preset.ExtraGlow)
        {
            var wake = new MeshInstance3D
            {
                Name = "GromTracerWake",
                Mesh = new CylinderMesh
                {
                    TopRadius = BodyRadius * 0.3f,
                    BottomRadius = BodyRadius * 0.18f,
                    Height = BodyLength * 0.34f,
                    RadialSegments = 4,
                },
                MaterialOverride = copperMat,
                RotationDegrees = new Vector3(90f, 0f, 0f),
                Position = new Vector3(0f, 0f, BodyLength * 0.86f),
            };
            AddChild(wake);
        }

        if (VfxBudget.Preset.SecondarySprites)
        {
            _haloMat = MakeMat(Tint, halo: true);
            _haloMesh = new MeshInstance3D
            {
                Name = "GromTracerHalo",
                Mesh = new CylinderMesh
                {
                    TopRadius = BodyRadius * 1.45f,
                    BottomRadius = BodyRadius * 0.5f,
                    Height = BodyLength * 1.4f,
                    RadialSegments = 8,
                },
                MaterialOverride = _haloMat,
                RotationDegrees = new Vector3(90f, 0f, 0f),
                Position = new Vector3(0f, 0f, -BodyLength * 0.08f),
            };
            AddChild(_haloMesh);
        }
        if (buildTrail) BuildTrail();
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
            float pulse = 1f + 0.18f * Mathf.Sin(_pulsePhase + Time.GetTicksMsec() / 45f);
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
