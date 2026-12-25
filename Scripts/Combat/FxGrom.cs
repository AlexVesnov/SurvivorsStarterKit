using Godot;
using System.Collections.Generic;
using SuperheroSurvivors.Core;
using SuperheroSurvivors.Diagnostics;

namespace SuperheroSurvivors.Combat;

/// VFX-04: кинетический вертикальный образец «Гром». Направленная форма,
/// без порохового пламени, AoE-кольца, отдельного света и GPU-хвоста.
public static partial class Fx
{
    public static FxBurst GromRelease(Node parent, Vector3 pos, Color color,
        Vector3 dir, float scale = 1f)
    {
        if (PerfCounters.SuppressDecorativeFx) return null;
        return Acquire(parent, new FxBurstSpec(FxBurstKind.GromRelease, color,
            GromVfxMath.ReleaseLife, scale) { FlameDir = dir }, pos);
    }

    public static FxBurst GromImpact(Node parent, Vector3 pos, Color color, Vector3 dir)
    {
        if (PerfCounters.SuppressDecorativeFx) return null;
        return Acquire(parent, new FxBurstSpec(FxBurstKind.GromImpact, color,
            GromVfxMath.ImpactCoreLife, 0.55f) { FlameDir = dir }, pos);
    }
}

public partial class FxBurst
{
    private readonly List<MeshInstance3D> _gromStreaks = new();
    private readonly List<Vector3> _gromDirections = new();
    private StandardMaterial3D _gromStreakMat;

    public int DebugGromStreakCount => _gromStreaks.Count;

    private void BuildGromStructure(FxBurstSpec spec)
    {
        _coreMat = VfxResourceCache.CreateSpriteMaterial("fx_star", spec.Tint,
            additive: true, billboard: false);
        _core = new MeshInstance3D
        {
            Mesh = VfxResourceCache.UnitQuad,
            MaterialOverride = _coreMat,
            RotationDegrees = new Vector3(-90f, 0f, 0f),
        };
        AddChild(_core);
        _gromStreakMat = VfxResourceCache.CreateSpriteMaterial("fx_spark", spec.Tint,
            additive: true, billboard: false);
        int count = spec.Kind == FxBurstKind.GromRelease
            ? GromVfxMath.ReleaseStreakCount(VfxBudget.Current)
            : GromVfxMath.ImpactStreakCount(VfxBudget.Current);
        float[] angles = spec.Kind == FxBurstKind.GromRelease
            ? ReleaseAngles(count)
            : ImpactAngles(count);
        foreach (float angle in angles)
        {
            var streak = new MeshInstance3D
            {
                Mesh = VfxResourceCache.UnitQuad,
                MaterialOverride = _gromStreakMat,
                RotationDegrees = new Vector3(-90f, angle, 0f),
            };
            AddChild(streak);
            _gromStreaks.Add(streak);
            _gromDirections.Add(Vector3.Forward.Rotated(Vector3.Up, Mathf.DegToRad(angle)));
        }
    }

    private static float[] ReleaseAngles(int count) => count switch
    {
        >= 3 => new[] { -22f, 0f, 22f },
        2 => new[] { -14f, 14f },
        _ => new[] { 0f },
    };

    private static float[] ImpactAngles(int count) => count switch
    {
        >= 4 => new[] { -62f, -22f, 22f, 62f },
        3 => new[] { -48f, 0f, 48f },
        _ => new[] { -34f, 34f },
    };

    private void ActivateGrom(FxBurstSpec spec)
    {
        _spec = spec;
        _age = 0f;
        _coreFinished = false;
        _rootLife = spec.Kind == FxBurstKind.GromImpact
            ? GromVfxMath.ImpactResidualLife
            : spec.Life;
        Rotation = Vector3.Zero;
        Scale = Vector3.One;
        Visible = true;
        SetProcess(true);
        if (spec.FlameDir.HasValue)
        {
            Vector3 dir = spec.FlameDir.Value;
            Rotation = new Vector3(0f, Mathf.Atan2(-dir.X, -dir.Z), 0f);
        }
        VfxResourceCache.SetColor(_coreMat, spec.Tint);
        VfxResourceCache.SetColor(_gromStreakMat, spec.Tint);
        _core.Visible = true;
        _core.Scale = Vector3.One * 0.001f;
        // Ровно один roll вместо прежней muzzle-звезды. Для impact старый
        // Flash roll не выполнял, поэтому здесь используется фиксированный крен.
        float roll = spec.Kind == FxBurstKind.GromRelease
            ? (float)GD.RandRange(0f, 360f)
            : 45f;
        _core.RotationDegrees = new Vector3(-90f, 0f, roll);
        foreach (var streak in _gromStreaks)
        {
            streak.Visible = true;
            streak.Position = Vector3.Zero;
            streak.Scale = Vector3.One * 0.001f;
        }
    }

    private void PrepareGromForPool()
    {
        foreach (var streak in _gromStreaks) streak.Visible = false;
    }

    private void UpdateGrom(float dt)
    {
        _age += dt;
        float coreT = Mathf.Clamp(_age / _spec.Life, 0f, 1f);
        float residualT = _spec.Kind == FxBurstKind.GromImpact
            ? Mathf.Clamp(_age / GromVfxMath.ImpactResidualLife, 0f, 1f)
            : coreT;
        float ease = 1f - Mathf.Pow(1f - residualT, 3);
        if (!_coreFinished)
        {
            float coreScale = Mathf.Max(0.001f, _spec.FinalScale *
                (1f - Mathf.Pow(1f - coreT, 3)));
            _core.Scale = new Vector3(coreScale, coreScale, coreScale);
            var coreColor = _spec.Tint;
            coreColor.A = 1f - coreT;
            _coreMat.AlbedoColor = coreColor;
        }

        var streakColor = _spec.Tint;
        streakColor.A = Mathf.Pow(1f - residualT, 1.5f) * 0.9f;
        _gromStreakMat.AlbedoColor = streakColor;
        bool impact = _spec.Kind == FxBurstKind.GromImpact;
        float travel = impact ? 0.55f : 0.3f;
        float length = (impact ? 0.42f : 0.34f) * _spec.FinalScale;
        float width = (impact ? 0.055f : 0.065f) * _spec.FinalScale;
        for (int i = 0; i < _gromStreaks.Count; i++)
        {
            var streak = _gromStreaks[i];
            streak.Position = _gromDirections[i] * (0.05f + travel * ease);
            streak.Scale = new Vector3(
                Mathf.Max(0.001f, width * (1f - residualT * 0.55f)),
                Mathf.Max(0.001f, length * (0.35f + ease * 0.65f)), 1f);
        }

        if (coreT >= 1f && !_coreFinished)
        {
            _coreFinished = true;
            _core.Visible = false;
        }
        if (_age >= _rootLife) VfxRouter.Release(this);
    }
}
