using Godot;
using System.Collections.Generic;
using SuperheroSurvivors.Core;
using SuperheroSurvivors.Diagnostics;

namespace SuperheroSurvivors.Combat;

/// Публичный API эффектов сохранён: gameplay по-прежнему вызывает Fx.*.
/// VFX-02/03: структура и ресурсы переиспользуются через VfxRouter, а ядро,
/// residual-частицы, свет и camera shake имеют независимые lifecycle-окна.
public static partial class Fx
{
    public static FxBurst Flash(Node parent, Vector3 pos, Color color,
        float scale = 1f, float life = 0.16f)
    {
        if (PerfCounters.SuppressDecorativeFx) return null;
        return Acquire(parent, new FxBurstSpec(FxBurstKind.Glow, color, life, scale), pos);
    }

    public static FxBurst MuzzleFlash(Node parent, Vector3 pos, Color color,
        float scale = 1f, Vector3? dir = null)
    {
        if (PerfCounters.SuppressDecorativeFx) return null;
        var flameCol = color.Lerp(new Color(1f, 0.55f, 0.15f), 0.8f);
        var node = Acquire(parent, new FxBurstSpec(FxBurstKind.Flame, flameCol, 0.12f, scale)
        {
            FlameDir = dir,
        }, pos);
        var coreCol = new Color(1f, 0.85f, 0.4f).Lerp(color, 0.2f);
        if (VfxBudget.Preset.SecondarySprites)
        {
            Acquire(parent, new FxBurstSpec(FxBurstKind.Star, coreCol, 0.09f, scale * 0.55f), pos);
        }
        else
        {
            // Пресет качества не меняет последовательность общего gameplay RNG.
            _ = GD.RandRange(0f, 360f);
        }
        if (VfxBudget.Preset.ExtraGlow)
            Flash(parent, pos, flameCol, scale * 0.5f, 0.08f);
        return node;
    }

    public static FxBurst Explosion(Node parent, Vector3 pos, float radius,
        Color color, float life = 0.45f, bool withLight = true)
    {
        if (PerfCounters.SuppressDecorativeFx) return null;
        var node = Acquire(parent, new FxBurstSpec(FxBurstKind.Explosion, color, life, radius)
        {
            Light = withLight,
        }, pos);
        if (VfxBudget.Preset.ExtraGlow)
        {
            var flashCol = color.Lerp(new Color(1f, 0.98f, 0.92f), 0.75f);
            Flash(parent, pos, flashCol, radius * 0.85f, 0.14f);
        }
        Shake(parent, pos, radius);
        return node;
    }

    public static FxBurst Shockwave(Node parent, Vector3 pos, float radius,
        Color color, float life = 0.4f)
    {
        if (PerfCounters.SuppressDecorativeFx) return null;
        return Acquire(parent, new FxBurstSpec(FxBurstKind.Shockwave, color, life, radius), pos);
    }

    private static FxBurst Acquire(Node caller, FxBurstSpec spec, Vector3 pos)
    {
        string key = FxBurstSpec.PoolKey(spec);
        var node = VfxRouter.Acquire(caller, key, isRibbon: false,
            () => FxBurst.Create(key, spec));
        node.GlobalPosition = pos;
        node.Activate(spec);
        if (PerfCounters.Enabled) PerfCounters.FxBurstsCreated++;
        return node;
    }

    /// GameFeel — единственный владелец итогового смещения камеры. Здесь нет
    /// поиска Camera3D и независимой записи Position от каждого взрыва.
    public static void Shake(Node caller, Vector3 blastPos, float radius)
        => GameFeel.Instance?.ShakeWorld(blastPos, strength: 0.55f,
            reach: Mathf.Max(radius * 3f, 2f), durationSec: 1f / 1.7f, priority: 1);
}

public enum FxBurstKind
{
    Glow,
    Star,
    Flame,
    Explosion,
    Shockwave,
    GromRelease,
    GromImpact,
}

public readonly struct FxBurstSpec
{
    public FxBurstKind Kind { get; }
    public Color Tint { get; }
    public float Life { get; }
    public float FinalScale { get; }
    public Vector3? FlameDir { get; init; }
    public bool Light { get; init; }

    public FxBurstSpec(FxBurstKind kind, Color tint, float life, float finalScale)
    {
        Kind = kind;
        Tint = tint;
        Life = Mathf.Max(0.05f, life);
        FinalScale = finalScale;
        FlameDir = null;
        Light = false;
    }

    public static string PoolKey(FxBurstSpec spec)
        => $"burst:{spec.Kind}:{VfxBudget.Current}:{spec.Light}";
}

/// Переиспользуемый узел эффекта. PoolKey фиксирует структуру поддерева;
/// Activate заново задаёт все изменяемые параметры, материалы и emitters.
public partial class FxBurst : Node3D, IVfxPooledNode
{
    private FxBurstSpec _spec;
    private float _age;
    private float _rootLife;
    private bool _coreFinished;
    private MeshInstance3D _core;
    private MeshInstance3D _fireA;
    private MeshInstance3D _fireB;
    private MeshInstance3D _ringMesh;
    private OmniLight3D _light;
    private StandardMaterial3D _coreMat;
    private StandardMaterial3D _ringMat;
    private readonly List<GpuParticles3D> _particles = new();
    private readonly List<GpuParticles3D> _tintedParticles = new();
    private bool _lightLease;

    public static FxBurst Create(string poolKey, FxBurstSpec spec)
    {
        var node = new FxBurst { Name = "FxBurst" };
        node.BuildStructure(spec);
        return node;
    }

    public override void _ExitTree()
    {
        VfxRouter.HandleTreeExit(this);
        ReleaseLight();
    }

    private void BuildStructure(FxBurstSpec spec)
    {
        _spec = spec;
        switch (spec.Kind)
        {
            case FxBurstKind.Glow:
                AddCore("fx_glow", billboard: true);
                break;
            case FxBurstKind.Star:
                AddCore("fx_star", billboard: false);
                break;
            case FxBurstKind.Flame:
                AddCore("fx_flame", billboard: false);
                break;
            case FxBurstKind.Explosion:
                BuildExplosionStructure(spec);
                break;
            case FxBurstKind.Shockwave:
                AddRing();
                AddDust();
                break;
            case FxBurstKind.GromRelease:
            case FxBurstKind.GromImpact:
                BuildGromStructure(spec);
                break;
        }
        SetProcess(false);
    }

    private void AddCore(string texture, bool billboard)
    {
        _coreMat = VfxResourceCache.CreateSpriteMaterial(texture, Colors.White,
            additive: true, billboard: billboard);
        _core = new MeshInstance3D
        {
            Mesh = VfxResourceCache.UnitQuad,
            MaterialOverride = _coreMat,
        };
        AddChild(_core);
    }

    private void AddRing()
    {
        _ringMat = VfxResourceCache.CreateSpriteMaterial("fx_ring", Colors.White, additive: true);
        _ringMesh = new MeshInstance3D
        {
            Mesh = VfxResourceCache.UnitQuad,
            MaterialOverride = _ringMat,
            RotationDegrees = new Vector3(-90f, 0f, 0f),
            Position = new Vector3(0f, 0.06f, 0f),
        };
        AddChild(_ringMesh);
    }

    private void AddLight()
    {
        if (!_spec.Light) return;
        _light = new OmniLight3D
        {
            OmniRange = 6f,
            ShadowEnabled = false,
            Visible = false,
        };
        AddChild(_light);
    }

    private void AddSparks()
    {
        int count = VfxBudget.ScaleParticleCount(22, VfxPriority.Decorative);
        if (count == 0) return;
        var material = VfxResourceCache.CreateSpriteMaterial("fx_spark", Colors.White, additive: true);
        var particles = AddParticles(count, 0.55f, 0.9f, VfxResourceCache.SparksProcess, material);
        _tintedParticles.Add(particles);
    }

    private void AddDust()
    {
        int count = VfxBudget.ScaleParticleCount(12, VfxPriority.Decorative);
        if (count == 0) return;
        var material = VfxResourceCache.CreateSpriteMaterial("fx_smoke",
            new Color(0.6f, 0.6f, 0.62f, 0.4f), additive: false);
        AddParticles(count, 0.55f, 0.9f, VfxResourceCache.DustProcess, material);
    }

    private void AddFire()
    {
        int count = VfxBudget.ScaleParticleCount(14, VfxPriority.Standard);
        if (count == 0) return;
        var material = VfxResourceCache.CreateSpriteMaterial("fx_flame", Colors.White, additive: true);
        var particles = AddParticles(count, 0.32f, 0.8f, VfxResourceCache.FireProcess, material);
        _tintedParticles.Add(particles);
    }

    private void AddSmoke()
    {
        int count = VfxBudget.ScaleParticleCount(10, VfxPriority.Decorative);
        if (count == 0) return;
        var material = VfxResourceCache.CreateSpriteMaterial("fx_smoke",
            new Color(0.32f, 0.32f, 0.34f, 0.5f), additive: false);
        AddParticles(count, 0.9f, 0.35f, VfxResourceCache.SmokeProcess, material);
    }

    private GpuParticles3D AddParticles(int count, float lifetime, float explosiveness,
        ParticleProcessMaterial processMaterial, StandardMaterial3D material)
    {
        var particles = new GpuParticles3D
        {
            Amount = count,
            Lifetime = lifetime,
            OneShot = true,
            Explosiveness = explosiveness,
            LocalCoords = false,
            ProcessMaterial = processMaterial,
            DrawPass1 = VfxResourceCache.UnitQuad,
            MaterialOverride = material,
            Emitting = false,
        };
        AddChild(particles);
        _particles.Add(particles);
        return particles;
    }

    public void Activate(FxBurstSpec spec)
    {
        if (spec.Kind == FxBurstKind.Explosion)
        {
            ActivateExplosion(spec);
            return;
        }
        if (spec.Kind == FxBurstKind.GromRelease || spec.Kind == FxBurstKind.GromImpact)
        {
            ActivateGrom(spec);
            return;
        }
        _spec = spec;
        _age = 0f;
        _coreFinished = false;
        _rootLife = spec.Life;
        foreach (var particles in _particles)
            _rootLife = Mathf.Max(_rootLife,
                VfxLifecycleMath.ParticleResidual((float)particles.Lifetime, particles.Explosiveness));

        Rotation = Vector3.Zero;
        Scale = Vector3.One;
        Visible = true;
        SetProcess(true);
        VfxResourceCache.SetColor(_coreMat, spec.Tint);
        VfxResourceCache.SetColor(_ringMat, spec.Tint);
        foreach (var particles in _tintedParticles)
            VfxResourceCache.SetColor(particles.MaterialOverride as StandardMaterial3D, spec.Tint);

        if (_fireA != null)
        {
            _fireA.Visible = true;
            _fireA.Scale = Vector3.One * 0.001f;
            _fireA.RotationDegrees = new Vector3(0f, 0f, (float)GD.RandRange(0f, 360f));
            float secondaryRoll = (float)GD.RandRange(0f, 360f);
            if (_fireB != null)
            {
                _fireB.Visible = true;
                _fireB.Scale = Vector3.One * 0.001f;
                _fireB.RotationDegrees = new Vector3(0f, 0f, secondaryRoll);
            }
        }
        else if (_core != null)
        {
            _core.Visible = true;
            _core.Scale = Vector3.One * 0.001f;
            if (spec.Kind == FxBurstKind.Star)
                _core.RotationDegrees = new Vector3(-90f, 0f, (float)GD.RandRange(0f, 360f));
            else if (spec.Kind == FxBurstKind.Flame)
            {
                float yaw = spec.FlameDir.HasValue
                    ? Mathf.RadToDeg(Mathf.Atan2(-spec.FlameDir.Value.X, -spec.FlameDir.Value.Z))
                    : 0f;
                _core.RotationDegrees = new Vector3(-90f, yaw, 0f);
            }
            else
            {
                _core.RotationDegrees = Vector3.Zero;
            }
        }
        if (_ringMesh != null)
        {
            _ringMesh.Visible = true;
            _ringMesh.Scale = Vector3.One * 0.001f;
        }
        if (_light != null)
        {
            _lightLease = VfxBudget.TryAcquireShortLight();
            _light.Visible = _lightLease;
            _light.LightColor = spec.Tint;
            _light.LightEnergy = _lightLease ? 6f : 0f;
        }
        foreach (var particles in _particles)
        {
            particles.Visible = true;
            particles.Restart();
            particles.Emitting = true;
        }
    }

    public void PrepareForPool()
    {
        SetProcess(false);
        Visible = false;
        Position = Vector3.Zero;
        Rotation = Vector3.Zero;
        Scale = Vector3.One;
        _age = 0f;
        _coreFinished = true;
        ReleaseLight();
        foreach (var particles in _particles) particles.Emitting = false;
        if (_core != null) _core.Visible = false;
        if (_fireA != null) _fireA.Visible = false;
        if (_fireB != null) _fireB.Visible = false;
        if (_ringMesh != null) _ringMesh.Visible = false;
        PrepareExplosionForPool();
        PrepareGromForPool();
    }

    private void ReleaseLight()
    {
        if (_light != null)
        {
            _light.Visible = false;
            _light.LightEnergy = 0f;
        }
        if (!_lightLease) return;
        _lightLease = false;
        VfxBudget.ReleaseShortLight();
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        if (_spec.Kind == FxBurstKind.Explosion)
        {
            UpdateExplosion(dt);
            return;
        }
        if (_spec.Kind == FxBurstKind.GromRelease || _spec.Kind == FxBurstKind.GromImpact)
        {
            UpdateGrom(dt);
            return;
        }
        _age += dt;
        float t = Mathf.Clamp(_age / _spec.Life, 0f, 1f);
        float k = 1f - Mathf.Pow(1f - t, 3);
        float scale = Mathf.Max(0.001f, _spec.FinalScale * k);
        var col = _spec.Tint;
        col.A = 1f - t;

        if (!_coreFinished)
        {
            if (_fireA != null)
            {
                _fireA.Scale = new Vector3(scale, scale, scale);
                _fireA.RotationDegrees += new Vector3(0, 0, 260f * dt);
                if (_fireB != null)
                {
                    _fireB.Scale = _fireA.Scale * 0.8f;
                    _fireB.RotationDegrees -= new Vector3(0, 0, 190f * dt);
                }
                _coreMat.AlbedoColor = col;
            }
            else if (_core != null)
            {
                _core.Scale = _spec.FlameDir.HasValue
                    ? new Vector3(scale * 0.75f, scale * 1.6f, scale)
                    : new Vector3(scale, scale, scale);
                _coreMat.AlbedoColor = col;
            }
            if (_ringMesh != null)
            {
                float rk = 1f - Mathf.Pow(1f - Mathf.Min(t * 1.15f, 1f), 2);
                float rs = Mathf.Max(0.001f, _spec.FinalScale * 1.25f * rk);
                _ringMesh.Scale = new Vector3(rs, rs, rs);
                _ringMat.AlbedoColor = col;
            }
            if (_lightLease) _light.LightEnergy = 6f * (1f - t);
        }

        if (t >= 1f && !_coreFinished)
        {
            _coreFinished = true;
            if (_core != null) _core.Visible = false;
            if (_fireA != null) _fireA.Visible = false;
            if (_fireB != null) _fireB.Visible = false;
            if (_ringMesh != null) _ringMesh.Visible = false;
            ReleaseLight();
        }
        if (_age >= _rootLife) VfxRouter.Release(this);
    }
}
