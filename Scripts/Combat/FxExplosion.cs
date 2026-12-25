using Godot;
using System.Collections.Generic;
using SuperheroSurvivors.Core;

namespace SuperheroSurvivors.Combat;

/// Многофазный визуал общего взрыва. Структура создаётся один раз на pool key;
/// Activate полностью восстанавливает цвета, transforms, свет и emitters.
public partial class FxBurst
{
    private MeshInstance3D _explosionFlash;
    private StandardMaterial3D _explosionFlashMat;
    private StandardMaterial3D _explosionFlameMat;
    private readonly List<MeshInstance3D> _explosionLobes = new();
    private readonly List<Vector3> _explosionLobeDirections = new();

    public int DebugExplosionLobeCount => _explosionLobes.Count;
    public int DebugExplosionParticleSystemCount => _particles.Count;
    public bool DebugExplosionFlashVisible => _explosionFlash != null && _explosionFlash.Visible;
    public bool DebugExplosionFireVisible => _fireA != null && _fireA.Visible;
    public bool DebugExplosionRingVisible => _ringMesh != null && _ringMesh.Visible;
    public float DebugExplosionColumnAspect => _fireA == null
        ? 0f : _fireA.Scale.Y / Mathf.Max(_fireA.Scale.X, 0.0001f);
    public bool DebugExplosionGroundLobesFlat
    {
        get
        {
            foreach (var lobe in _explosionLobes)
            {
                if (Mathf.Abs(lobe.RotationDegrees.X + 90f) > 0.01f
                    || lobe.Position.Y > 0.041f) return false;
            }
            return true;
        }
    }

    private void BuildExplosionStructure(FxBurstSpec spec)
    {
        _coreMat = VfxResourceCache.CreateSpriteMaterial("fx_flame", Colors.White,
            additive: true, billboard: true);
        _fireA = NewExplosionSprite("ExplosionFireA", _coreMat);
        if (VfxBudget.Preset.SecondarySprites)
            _fireB = NewExplosionSprite("ExplosionFireB", _coreMat);
        _core = null;

        _explosionFlashMat = VfxResourceCache.CreateSpriteMaterial("fx_star", Colors.White,
            additive: true, billboard: true);
        _explosionFlash = NewExplosionSprite("ExplosionFlash", _explosionFlashMat);

        _explosionFlameMat = VfxResourceCache.CreateSpriteMaterial("fx_flame", Colors.White,
            additive: true, billboard: false);
        int count = ExplosionVfxMath.FireLobeCount(VfxBudget.Current);
        for (int i = 0; i < count; i++)
        {
            var lobe = NewExplosionSprite($"ExplosionFlameLobe{i}", _explosionFlameMat);
            _explosionLobes.Add(lobe);
            float angle = Mathf.Tau * i / count + 0.35f;
            _explosionLobeDirections.Add(new Vector3(Mathf.Cos(angle), 0f,
                Mathf.Sin(angle)).Normalized());
        }

        AddRing();
        AddLight();
        AddSparks();
        AddFire();
        AddSmoke();
    }

    private MeshInstance3D NewExplosionSprite(string name, Material material)
    {
        var sprite = new MeshInstance3D
        {
            Name = name,
            Mesh = VfxResourceCache.UnitQuad,
            MaterialOverride = material,
        };
        AddChild(sprite);
        return sprite;
    }

    private void ActivateExplosion(FxBurstSpec spec)
    {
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
        VfxResourceCache.SetColor(_explosionFlameMat, spec.Tint.Lerp(Colors.White, 0.12f));
        VfxResourceCache.SetColor(_ringMat, spec.Tint);
        Color hot = spec.Tint.Lerp(Colors.White, 0.82f);
        VfxResourceCache.SetColor(_explosionFlashMat, hot);

        // Два roll, как у прежнего Explosion, независимо от quality. Новые
        // языки и вспышка используют детерминированные смещения этих углов.
        float primaryRoll = (float)GD.RandRange(0f, 360f);
        float secondaryRoll = (float)GD.RandRange(0f, 360f);
        _fireA.Visible = true;
        _fireA.Scale = Vector3.One * 0.001f;
        _fireA.Position = Vector3.Zero;
        _fireA.RotationDegrees = new Vector3(0f, 0f,
            Mathf.Lerp(-7f, 7f, primaryRoll / 360f));
        if (_fireB != null)
        {
            _fireB.Visible = true;
            _fireB.Scale = Vector3.One * 0.001f;
            _fireB.Position = Vector3.Zero;
            _fireB.RotationDegrees = new Vector3(0f, 0f,
                Mathf.Lerp(9f, -9f, secondaryRoll / 360f));
        }

        _explosionFlash.Visible = true;
        _explosionFlash.Scale = Vector3.One * 0.001f;
        _explosionFlash.Position = Vector3.Up * (spec.FinalScale * 0.25f);
        _explosionFlash.RotationDegrees = new Vector3(0f, 0f, primaryRoll + 45f);
        for (int i = 0; i < _explosionLobes.Count; i++)
        {
            var lobe = _explosionLobes[i];
            lobe.Visible = true;
            lobe.Scale = Vector3.One * 0.001f;
            lobe.Position = Vector3.Up * 0.04f;
            lobe.RotationDegrees = new Vector3(-90f,
                secondaryRoll + i * 360f / _explosionLobes.Count, 0f);
        }

        _ringMesh.Visible = true;
        _ringMesh.Scale = Vector3.One * 0.001f;
        if (_light != null)
        {
            _lightLease = VfxBudget.TryAcquireShortLight();
            _light.Visible = _lightLease;
            _light.LightColor = spec.Tint;
            _light.LightEnergy = _lightLease ? 6f : 0f;
        }

        float particleScale = Mathf.Clamp(spec.FinalScale / 2f, 0.65f, 1.8f);
        foreach (var particles in _particles)
        {
            particles.Visible = true;
            particles.Scale = Vector3.One * particleScale;
            particles.Restart();
            particles.Emitting = true;
        }
        foreach (var particles in _tintedParticles)
            VfxResourceCache.SetColor(particles.MaterialOverride as StandardMaterial3D, spec.Tint);
    }

    private void PrepareExplosionForPool()
    {
        if (_explosionFlash != null) _explosionFlash.Visible = false;
        foreach (var lobe in _explosionLobes) lobe.Visible = false;
    }

    private void UpdateExplosion(float dt)
    {
        _age += dt;
        float t = Mathf.Clamp(_age / _spec.Life, 0f, 1f);
        float k = 1f - Mathf.Pow(1f - t, 3);
        float radius = _spec.FinalScale;

        float flashT = Mathf.Clamp(_age / ExplosionVfxMath.FlashLife(_spec.Life), 0f, 1f);
        if (flashT < 1f)
        {
            float flashK = 1f - Mathf.Pow(1f - flashT, 2);
            float flashScale = Mathf.Max(0.001f, radius * (0.18f + 0.72f * flashK));
            _explosionFlash.Scale = Vector3.One * flashScale;
            var flashColor = _spec.Tint.Lerp(Colors.White, 0.82f);
            flashColor.A = Mathf.Pow(1f - flashT, 2);
            _explosionFlashMat.AlbedoColor = flashColor;
        }
        else
        {
            _explosionFlash.Visible = false;
        }

        if (!_coreFinished)
        {
            var fireColor = _spec.Tint;
            fireColor.A = Mathf.Pow(1f - t, 1.35f);
            _coreMat.AlbedoColor = fireColor;
            float columnWidth = radius * (0.68f + 0.22f * k);
            float columnHeight = radius * (1.05f + 1.25f * k);
            _fireA.Scale = new Vector3(columnWidth, columnHeight, 1f);
            _fireA.Position = Vector3.Up * (columnHeight * 0.48f);
            if (_fireB != null)
            {
                float innerWidth = radius * (0.46f + 0.18f * k);
                float innerHeight = radius * (0.85f + 0.85f * k);
                _fireB.Scale = new Vector3(innerWidth, innerHeight, 1f);
                _fireB.Position = Vector3.Up * (innerHeight * 0.5f + radius * 0.04f);
            }

            var flameColor = _spec.Tint.Lerp(Colors.White, 0.12f);
            flameColor.A = Mathf.Pow(1f - t, 1.6f) * 0.9f;
            _explosionFlameMat.AlbedoColor = flameColor;
            for (int i = 0; i < _explosionLobes.Count; i++)
            {
                var lobe = _explosionLobes[i];
                // Только плоский огненный скат у земли, не отдельные столбы.
                lobe.Position = _explosionLobeDirections[i] * (radius * (0.08f + 0.18f * k))
                    + Vector3.Up * 0.04f;
                float lobeScale = Mathf.Max(0.001f, radius * (0.3f + 0.25f * k));
                lobe.Scale = new Vector3(lobeScale * 0.6f, lobeScale * 1.4f, 1f);
            }

            float ringT = Mathf.Clamp(_age / ExplosionVfxMath.RingLife(_spec.Life), 0f, 1f);
            if (ringT < 1f)
            {
                float ringK = 1f - Mathf.Pow(1f - ringT, 2);
                float ringScale = Mathf.Max(0.001f, radius * (0.12f + 0.93f * ringK));
                _ringMesh.Scale = Vector3.One * ringScale;
                var ringColor = _spec.Tint;
                ringColor.A = Mathf.Pow(1f - ringT, 2) * 0.8f;
                _ringMat.AlbedoColor = ringColor;
            }
            else
            {
                _ringMesh.Visible = false;
            }
            if (_lightLease) _light.LightEnergy = 6f * Mathf.Pow(1f - t, 2);
        }

        if (t >= 1f && !_coreFinished)
        {
            _coreFinished = true;
            _fireA.Visible = false;
            if (_fireB != null) _fireB.Visible = false;
            _explosionFlash.Visible = false;
            foreach (var lobe in _explosionLobes) lobe.Visible = false;
            _ringMesh.Visible = false;
            ReleaseLight();
        }
        if (_age >= _rootLife) VfxRouter.Release(this);
    }
}
