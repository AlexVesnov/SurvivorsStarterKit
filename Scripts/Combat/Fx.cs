using Godot;
using System.Collections.Generic;

namespace SuperheroSurvivors.Combat;

/// Библиотека боевых эффектов (FX-2, 06.12: переход с процедурных сфер
/// на текстурные спрайты — сгенерированы Tools/gen_fx_sprites.py в
/// Objects/Textures/Fx/, тонируются цветом в материале):
/// — Flash: glow-ядро (попадания, выстрелы);
/// — MuzzleFlash: звезда + глоу у дула, случайный поворот;
/// — Explosion: файрбол (2 встречно вращающихся спрайта) + языки пламени
///   + дым + искры-штрихи + кольцо по земле + свет + тряска камеры;
/// — Shockwave: текстурное кольцо + пыль по краю.
/// Все эффекты — самоудаляющиеся узлы FxBurst; родителю нужен только
/// GetTree (эффекты якорятся к миру — AttachToWorld, см. ниже).
public static class Fx
{
    private const string TexDir = "res://Objects/Textures/Fx/";

    // Спрайты грузим один раз на сессию: эффекты спавнятся десятки раз
    // в минуту, кэш обязателен.
    private static Texture2D _glow;
    private static Texture2D _spark;
    private static Texture2D _smoke;
    private static Texture2D _flame;
    private static Texture2D _star;
    private static Texture2D _ring;
    private static Texture2D _fireball;

    private static Texture2D Tex(ref Texture2D field, string name)
        => field ??= GD.Load<Texture2D>(TexDir + name + ".png");

    /// Короткая вспышка попадания/выстрела: растущий glow-спрайт.
    public static FxBurst Flash(Node parent, Vector3 pos, Color color,
        float scale = 1f, float life = 0.16f)
    {
        var node = new FxBurst(color, life) { FinalScale = scale };
        node.BuildGlow(Tex(ref _glow, "fx_glow"));
        AttachToWorld(parent, node, pos);
        return node;
    }

    /// Дульный огонь (FX-2): четырёхлучевая звезда со случайным поворотом
    /// + глоу. 0.12 с — огонёк выстрела, а не «круглая пуля», но заметный
    /// (плейтест 06.12: 0.06 с при текущем зуме не читался).
    public static FxBurst MuzzleFlash(Node parent, Vector3 pos, Color color, float scale = 1f)
    {
        var node = new FxBurst(color, 0.12f) { FinalScale = scale, Star = true };
        node.BuildGlow(Tex(ref _star, "fx_star"));
        AttachToWorld(parent, node, pos);
        return node;
    }

    /// Взрыв: файрбол + пламя + дым + искры + кольцо + свет + тряска.
    public static FxBurst Explosion(Node parent, Vector3 pos, float radius,
        Color color, float life = 0.45f, bool withLight = true)
    {
        var node = new FxBurst(color, life)
        {
            FinalScale = radius, Fireball = true, Ring = true,
            Light = withLight, Sparks = true, Fire = true, Smoke = true,
        };
        node.BuildGlow(Tex(ref _fireball, "fx_fireball"));
        AttachToWorld(parent, node, pos);
        Shake(parent, pos, radius);
        return node;
    }

    /// Шоквейв («Толчок»): текстурное кольцо + пыль, без ядра.
    public static FxBurst Shockwave(Node parent, Vector3 pos, float radius,
        Color color, float life = 0.4f)
    {
        var node = new FxBurst(color, life)
        {
            FinalScale = radius, Ring = true, Flat = true, Sparks = true,
        };
        node.BuildRingOnly();
        AttachToWorld(parent, node, pos);
        return node;
    }

    /// Якорь эффекта — МИР, а не звонящий: оружие — ребёнок героя, и
    /// эффект, посаженный на него, «ехал» бы за героем (взрывы/вспышки
    /// следовали за персонажем — баг плейтеста 06.12). Фолбэк при
    /// отсутствии текущей сцены (бенчи/тулзы) — звонящий, как раньше.
    private static void AttachToWorld(Node caller, FxBurst node, Vector3 pos)
    {
        var world = caller.GetTree()?.CurrentScene;
        (world ?? caller).AddChild(node);
        node.GlobalPosition = pos;
    }

    /// Тряска камеры от взрыва: амплитуда падает с дистанцией до героя.
    /// Сильная только рядом — дальние взрывы орды экран не трясут.
    public static void Shake(Node caller, Vector3 blastPos, float radius)
    {
        var player = GameManager.Instance?.Player;
        if (player == null) return;
        float reach = Mathf.Max(radius * 3f, 2f);
        float dist = (player.GlobalPosition - blastPos).Length();
        if (dist >= reach) return;
        var cam = caller.GetTree()?.CurrentScene
            ?.FindChild("Camera3D", true, false) as Camera3D;
        if (cam == null) return;
        var shaker = cam.GetNodeOrNull<CameraShaker>("CameraShaker");
        if (shaker == null)
        {
            shaker = new CameraShaker();
            cam.AddChild(shaker);
        }
        shaker.AddTrauma(0.55f * (1f - dist / reach));
    }
}

/// Тряска камеры (FX-2): trauma-модель — смещение = trauma², затухание
/// со временем. Сидит ребёнком камеры, запоминает её локальную позицию
/// и возвращает точно в неё после окончания (камера — ребёнок игрока,
/// локальная позиция постоянна).
public partial class CameraShaker : Node
{
    private Camera3D _cam;
    private Vector3 _base;
    private float _trauma;

    public override void _Ready()
    {
        _cam = GetParent() as Camera3D;
        if (_cam != null) _base = _cam.Position;
    }

    public void AddTrauma(float amount) => _trauma = Mathf.Min(1f, _trauma + amount);

    public override void _Process(double delta)
    {
        if (_cam == null || !GodotObject.IsInstanceValid(_cam)) { QueueFree(); return; }
        if (_trauma <= 0f)
        {
            if (_cam.Position != _base) _cam.Position = _base;
            return;
        }
        _trauma = Mathf.Max(0f, _trauma - (float)delta * 1.7f);
        float s = _trauma * _trauma * 0.3f; // квадрат: мягкий старт/стоп
        _cam.Position = _base + new Vector3(
            (float)GD.RandRange(-s, s), 0f, (float)GD.RandRange(-s, s));
        if (_trauma <= 0f) _cam.Position = _base;
    }
}

/// Узел одноразового эффекта. Собирается фабриками Fx.*; живёт life
/// секунд, анимирует ядро/кольцо в _Process и удаляется. Частицы
/// (искры/пламя/дым) — OneShot GPUParticles3D, догорают сами.
/// Не добавлять в сцену вручную — только через Fx.* (они ставят
/// GlobalPosition ПОСЛЕ AddChild и якорят эффект к миру).
public partial class FxBurst : Node3D
{
    public Color Tint;
    public float Life = 0.4f;
    public float FinalScale = 1f;
    public bool Ring;       // кольцо по земле
    public bool Flat;       // шоквейв: кольцо без ядра
    public bool Light;      // вспышка света
    public bool Sparks;     // разлетающиеся искры-штрихи
    public bool Fire;       // радиальный залп языков пламени
    public bool Smoke;      // поднимающийся дым
    public bool Fireball;   // ядро — два встречно вращающихся спрайта
    public bool Star;       // дульная звезда: случайный крен при спавне

    private float _age;
    private MeshInstance3D _core;
    private MeshInstance3D _fireA;
    private MeshInstance3D _fireB;
    private MeshInstance3D _ringMesh;
    private OmniLight3D _light;
    private StandardMaterial3D _coreMat;
    private StandardMaterial3D _ringMat;

    public FxBurst(Color tint, float life)
    {
        Tint = tint;
        Life = Mathf.Max(0.05f, life);
    }

    /// Ядро: билборд-квад с текстурой (глоу/файрбол/звезда).
    public void BuildGlow(Texture2D texture)
    {
        _coreMat = MakeSpriteMat(texture, Tint, additive: true, billboard: !Star);
        _core = new MeshInstance3D { Mesh = new QuadMesh { Size = Vector2.One }, MaterialOverride = _coreMat };
        AddChild(_core);
        if (Fireball)
        {
            // второй спрайт файрбола встречного вращения — «кипение» ядра
            _fireA = _core;
            _fireB = new MeshInstance3D { Mesh = new QuadMesh { Size = Vector2.One }, MaterialOverride = _coreMat };
            AddChild(_fireB);
            _core = null; // анимируем пару отдельно
        }
        if (Star)
            // Звезда лежит на земле (камера сверху), крен случайный.
            // Крен — на самом кваде: билборд-материал поворот ноды съел бы.
            _core.RotationDegrees = new Vector3(-90f, 0f, (float)GD.RandRange(0f, 360f));
        if (Ring) AddRing();
        if (Light) AddLight();
        if (Sparks) AddSparks();
        if (Fire) AddFire();
        if (Smoke) AddSmoke();
    }

    public void BuildRingOnly()
    {
        AddRing();
        AddSparks(count: 12, speedMax: 5f, tex: "fx_smoke", smoke: true);
    }

    private void AddRing()
    {
        _ringMat = MakeSpriteMat(GD.Load<Texture2D>("res://Objects/Textures/Fx/fx_ring.png"), Tint, additive: true);
        _ringMesh = new MeshInstance3D
        {
            Mesh = new QuadMesh { Size = Vector2.One },
            MaterialOverride = _ringMat,
            RotationDegrees = new Vector3(-90f, 0f, 0f), // лежит на земле
            Position = new Vector3(0f, 0.06f, 0f),
        };
        AddChild(_ringMesh);
    }

    private void AddLight()
    {
        _light = new OmniLight3D
        {
            LightColor = Tint, LightEnergy = 6f,
            OmniRange = 6f, ShadowEnabled = false,
        };
        AddChild(_light);
    }

    /// Искры-штрихи: сферический залп с гравитацией, текстура fx_spark.
    private void AddSparks(int count = 22, float speedMax = 11f, string tex = "fx_spark", bool smoke = false)
    {
        AddChild(new GpuParticles3D
        {
            Amount = count,
            Lifetime = 0.55f,
            OneShot = true,
            Explosiveness = 0.9f,
            LocalCoords = false,
            ProcessMaterial = new ParticleProcessMaterial
            {
                Direction = new Vector3(0, 1, 0),
                Spread = 180f,
                InitialVelocityMin = speedMax * 0.45f,
                InitialVelocityMax = speedMax,
                Gravity = new Vector3(0, -13f, 0),
                ScaleMin = smoke ? 0.25f : 0.08f,
                ScaleMax = smoke ? 0.6f : 0.18f,
            },
            DrawPass1 = new QuadMesh(),
            MaterialOverride = MakeSpriteMat(
                GD.Load<Texture2D>("res://Objects/Textures/Fx/" + tex + ".png"),
                smoke ? new Color(0.6f, 0.6f, 0.62f, 0.4f) : Tint,
                additive: !smoke),
            Emitting = true,
        });
    }

    /// Пламя: языки fx_flame вверх из точки взрыва.
    private void AddFire()
    {
        AddChild(new GpuParticles3D
        {
            Amount = 14,
            Lifetime = 0.32f,
            OneShot = true,
            Explosiveness = 0.8f,
            LocalCoords = false,
            ProcessMaterial = new ParticleProcessMaterial
            {
                Direction = new Vector3(0, 1, 0),
                Spread = 55f,
                InitialVelocityMin = 2.5f,
                InitialVelocityMax = 5f,
                Gravity = new Vector3(0, 2f, 0),
                ScaleMin = 0.35f,
                ScaleMax = 0.7f,
            },
            DrawPass1 = new QuadMesh(),
            MaterialOverride = MakeSpriteMat(
                GD.Load<Texture2D>("res://Objects/Textures/Fx/fx_flame.png"), Tint, additive: true),
            Emitting = true,
        });
    }

    /// Дым: широкие клубы fx_smoke, МИКС-бленд (не светится), поднимаются.
    private void AddSmoke()
    {
        var grow = new Curve();
        grow.AddPoint(new Vector2(0, 0.4f));
        grow.AddPoint(new Vector2(1, 1.5f));
        AddChild(new GpuParticles3D
        {
            Amount = 10,
            Lifetime = 0.9f,
            OneShot = true,
            Explosiveness = 0.35f,
            LocalCoords = false,
            ProcessMaterial = new ParticleProcessMaterial
            {
                Direction = new Vector3(0, 1, 0),
                Spread = 35f,
                InitialVelocityMin = 0.8f,
                InitialVelocityMax = 1.6f,
                Gravity = new Vector3(0, 1.2f, 0),
                ScaleCurve = new CurveTexture { Curve = grow },
            },
            DrawPass1 = new QuadMesh(),
            MaterialOverride = MakeSpriteMat(
                GD.Load<Texture2D>("res://Objects/Textures/Fx/fx_smoke.png"),
                new Color(0.32f, 0.32f, 0.34f, 0.5f), additive: false),
            Emitting = true,
        });
    }

    private static StandardMaterial3D MakeSpriteMat(Texture2D texture, Color color,
        bool additive, bool billboard = true)
    {
        return new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            AlbedoTexture = texture,
            AlbedoColor = color,
            EmissionEnabled = true,
            Emission = color,
            EmissionEnergyMultiplier = additive ? 1.6f : 0f,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            BlendMode = additive ? BaseMaterial3D.BlendModeEnum.Add : BaseMaterial3D.BlendModeEnum.Mix,
            BillboardMode = billboard
                ? BaseMaterial3D.BillboardModeEnum.Enabled
                : BaseMaterial3D.BillboardModeEnum.Disabled,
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

        if (_fireA != null) // файрбол: два встречных вращения
        {
            _fireA.Scale = new Vector3(scale, Flat ? scale * 0.3f : scale, scale);
            _fireA.RotationDegrees += new Vector3(0, 0, 260f * (float)delta);
            _fireB.Scale = _fireA.Scale * 0.8f;
            _fireB.RotationDegrees -= new Vector3(0, 0, 190f * (float)delta);
            _coreMat.AlbedoColor = col;
        }
        else if (_core != null)
        {
            _core.Scale = new Vector3(scale, Flat ? scale * 0.3f : scale, scale);
            _coreMat.AlbedoColor = col;
        }
        if (_ringMesh != null)
        {
            // кольцо бежит вперёд ядра и затухает позже
            float rk = 1f - Mathf.Pow(1f - Mathf.Min(t * 1.15f, 1f), 2);
            float rs = Mathf.Max(0.001f, FinalScale * 1.25f * rk);
            _ringMesh.Scale = new Vector3(rs, rs, rs);
            _ringMat.AlbedoColor = col;
        }
        if (_light != null)
            _light.LightEnergy = 6f * (1f - t);

        if (t >= 1f) QueueFree();
    }
}
