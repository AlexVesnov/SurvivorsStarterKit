using System;
using SuperheroSurvivors.Diagnostics;

namespace SuperheroSurvivors.Core;

/// Назначение визуального слоя. Critical зарезервирован для фактической
/// угрозы и телеграфов: такие слои не сокращаются пресетом качества.
public enum VfxPriority
{
    Critical,
    Standard,
    Decorative,
}

/// Небольшой независимый от Godot enum позволяет проверять правила бюджета
/// в офлайн-тестах. QualityManager выполняет однозначное преобразование.
public enum VfxQualityLevel
{
    Low,
    Medium,
    High,
}

/// Только используемые сейчас параметры. Специализированные burst/beam/ribbon
/// пресеты появятся вместе с соответствующим контентом, а не заранее.
public readonly struct VfxQualityPreset
{
    public int MaxShortLights { get; }
    public int StandardParticlePercent { get; }
    public int DecorativeParticlePercent { get; }
    public bool SpecialGpuTrails { get; }
    public bool Distortion { get; }
    public bool SecondarySprites { get; }
    public bool ExtraGlow { get; }

    public VfxQualityPreset(int maxShortLights, int standardParticlePercent,
        int decorativeParticlePercent, bool specialGpuTrails, bool distortion,
        bool secondarySprites, bool extraGlow)
    {
        MaxShortLights = maxShortLights;
        StandardParticlePercent = standardParticlePercent;
        DecorativeParticlePercent = decorativeParticlePercent;
        SpecialGpuTrails = specialGpuTrails;
        Distortion = distortion;
        SecondarySprites = secondarySprites;
        ExtraGlow = extraGlow;
    }
}

/// VFX-01: стартовые проектные бюджеты, не измеренные оптимумы. Здесь нет
/// router/пулов и нет gameplay-решений: только допуск и плотность визуала.
public static class VfxBudget
{
    public static VfxQualityLevel Current { get; set; } = VfxQualityLevel.High;

    /// Активные короткие FX-огни, не все OmniLight сцены. Gauge переживает
    /// ResetTotals и уменьшается владельцем огня при выходе из дерева.
    public static int ActiveShortLights { get; private set; }

    public static VfxQualityPreset Preset => For(Current);

    public static VfxQualityPreset For(VfxQualityLevel quality) => quality switch
    {
        VfxQualityLevel.Low => new VfxQualityPreset(
            maxShortLights: 0, standardParticlePercent: 50,
            decorativeParticlePercent: 0, specialGpuTrails: false,
            distortion: false, secondarySprites: false, extraGlow: false),
        VfxQualityLevel.Medium => new VfxQualityPreset(
            maxShortLights: 3, standardParticlePercent: 75,
            decorativeParticlePercent: 50, specialGpuTrails: true,
            distortion: false, secondarySprites: true, extraGlow: false),
        _ => new VfxQualityPreset(
            maxShortLights: 6, standardParticlePercent: 100,
            decorativeParticlePercent: 100, specialGpuTrails: true,
            distortion: true, secondarySprites: true, extraGlow: true),
    };

    /// Плотность одного слоя частиц. Standard сохраняет хотя бы одну частицу,
    /// Decorative на Low исчезает целиком, Critical никогда не уменьшается.
    public static int ScaleParticleCount(int requested, VfxPriority priority)
    {
        if (requested <= 0) return 0;
        if (PerfCounters.Enabled) PerfCounters.VfxParticleLayerRequests++;
        if (priority == VfxPriority.Critical) return requested;

        int percent = priority == VfxPriority.Decorative
            ? Preset.DecorativeParticlePercent
            : Preset.StandardParticlePercent;
        int scaled = percent <= 0
            ? 0
            : Math.Max(1, (int)MathF.Floor(requested * percent / 100f));
        if (scaled == 0 && PerfCounters.Enabled)
            PerfCounters.VfxParticleLayersSkipped++;
        return scaled;
    }

    /// Trail=true у TracerFx означает запрос спецснаряда, а не обычной пули.
    public static bool AllowsSpecialGpuTrail(bool requested)
    {
        if (!requested) return false;
        if (PerfCounters.Enabled) PerfCounters.VfxGpuTrailRequests++;
        bool allowed = Preset.SpecialGpuTrails;
        if (!allowed && PerfCounters.Enabled) PerfCounters.VfxGpuTrailsSkipped++;
        return allowed;
    }

    /// Аренда короткого света. Узел создаётся только после true; владелец
    /// обязан ровно один раз вызвать ReleaseShortLight при выходе из дерева.
    public static bool TryAcquireShortLight()
    {
        if (PerfCounters.Enabled) PerfCounters.VfxLightRequests++;
        if (ActiveShortLights >= Preset.MaxShortLights)
        {
            if (PerfCounters.Enabled) PerfCounters.VfxLightRejected++;
            return false;
        }
        ActiveShortLights++;
        if (PerfCounters.Enabled) PerfCounters.VfxLightAdmitted++;
        return true;
    }

    public static void ReleaseShortLight()
    {
        if (ActiveShortLights > 0) ActiveShortLights--;
    }
}
