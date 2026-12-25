using System.Collections.Generic;

namespace SuperheroSurvivors.Diagnostics;

/// Накопительные счётчики PERF-01. По умолчанию выключены: production не
/// выполняет дополнительных обходов и не собирает словари. Горячие места
/// увеличивают только integer-поля под проверкой Enabled.
///
/// Snapshot вызывается диагностическим харнессом раз в секунду/на отчёте,
/// а не из production-кадра. Это телеметрия, не игровая механика.
public static class PerfCounters
{
    public static bool Enabled;
    public static bool SuppressDecorativeFx;

    public static long SeparationPairs;
    public static long SeparationCandidates;
    public static long SpatialQueries;
    public static long SpatialCandidates;
    public static long Hits;
    public static long EnemiesSpawned;
    public static long EnemiesFreed;
    public static long PoolAcquires;
    public static long PoolCreated;
    public static long PoolReleaseRequests;
    public static long PoolStored;
    public static long Raycasts;
    public static long FxBurstsCreated;
    public static long FxBurstsFreed;
    public static long FxRibbonsCreated;
    public static long FxRibbonsFreed;
    public static long LabelsShown;
    public static long LabelsReturned;
    public static long ElemProjectilesCreated;
    public static long ElemProjectilesFreed;
    public static long CoinsCreated;
    public static long CoinsFreed;
    public static long PooledShotTimers;
    public static long SyntheticFxPulses;
    public static long VfxLightRequests;
    public static long VfxLightAdmitted;
    public static long VfxLightRejected;
    public static long VfxParticleLayerRequests;
    public static long VfxParticleLayersSkipped;
    public static long VfxGpuTrailRequests;
    public static long VfxGpuTrailsSkipped;
    public static long VfxPoolAcquires;
    public static long VfxPoolCreated;
    public static long VfxPoolReleases;
    public static long VfxPoolStored;
    public static long VfxPoolDropped;
    public static long VfxPoolGenerationRejects;

    /// Активность ElemCast не выводится из разницы Created−Freed: totals
    /// обнуляются на границе measurement, а активность должна пережить её.
    public static int ElemProjectilesActive { get; set; }

    public static void ResetForScenario()
    {
        ResetTotals();
        ElemProjectilesActive = 0;
        SuppressDecorativeFx = false;
    }

    /// Сброс только накоплений на начало окна измерения. Флаги и активность
    /// не меняются, чтобы warmup не исчезал из живых gauges.
    public static void ResetTotals()
    {
        SeparationPairs = 0;
        SeparationCandidates = 0;
        SpatialQueries = 0;
        SpatialCandidates = 0;
        Hits = 0;
        EnemiesSpawned = 0;
        EnemiesFreed = 0;
        PoolAcquires = 0;
        PoolCreated = 0;
        PoolReleaseRequests = 0;
        PoolStored = 0;
        Raycasts = 0;
        FxBurstsCreated = 0;
        FxBurstsFreed = 0;
        FxRibbonsCreated = 0;
        FxRibbonsFreed = 0;
        LabelsShown = 0;
        LabelsReturned = 0;
        ElemProjectilesCreated = 0;
        ElemProjectilesFreed = 0;
        CoinsCreated = 0;
        CoinsFreed = 0;
        PooledShotTimers = 0;
        SyntheticFxPulses = 0;
        VfxLightRequests = 0;
        VfxLightAdmitted = 0;
        VfxLightRejected = 0;
        VfxParticleLayerRequests = 0;
        VfxParticleLayersSkipped = 0;
        VfxGpuTrailRequests = 0;
        VfxGpuTrailsSkipped = 0;
        VfxPoolAcquires = 0;
        VfxPoolCreated = 0;
        VfxPoolReleases = 0;
        VfxPoolStored = 0;
        VfxPoolDropped = 0;
        VfxPoolGenerationRejects = 0;
    }

    public static IReadOnlyDictionary<string, long> Snapshot() => new Dictionary<string, long>
    {
        ["separation_pairs"] = SeparationPairs,
        ["separation_candidates"] = SeparationCandidates,
        ["spatial_queries"] = SpatialQueries,
        ["spatial_candidates"] = SpatialCandidates,
        ["hits"] = Hits,
        ["enemies_spawned"] = EnemiesSpawned,
        ["enemies_freed"] = EnemiesFreed,
        ["pool_acquires"] = PoolAcquires,
        ["pool_created"] = PoolCreated,
        ["pool_release_requests"] = PoolReleaseRequests,
        ["pool_stored"] = PoolStored,
        ["raycasts"] = Raycasts,
        ["fx_bursts_created"] = FxBurstsCreated,
        ["fx_bursts_freed"] = FxBurstsFreed,
        ["fx_ribbons_created"] = FxRibbonsCreated,
        ["fx_ribbons_freed"] = FxRibbonsFreed,
        ["labels_shown"] = LabelsShown,
        ["labels_returned"] = LabelsReturned,
        ["elem_projectiles_created"] = ElemProjectilesCreated,
        ["elem_projectiles_freed"] = ElemProjectilesFreed,
        ["coins_created"] = CoinsCreated,
        ["coins_freed"] = CoinsFreed,
        ["pooled_shot_timers"] = PooledShotTimers,
        ["synthetic_fx_pulses"] = SyntheticFxPulses,
        ["vfx_light_requests"] = VfxLightRequests,
        ["vfx_light_admitted"] = VfxLightAdmitted,
        ["vfx_light_rejected"] = VfxLightRejected,
        ["vfx_particle_layer_requests"] = VfxParticleLayerRequests,
        ["vfx_particle_layers_skipped"] = VfxParticleLayersSkipped,
        ["vfx_gpu_trail_requests"] = VfxGpuTrailRequests,
        ["vfx_gpu_trails_skipped"] = VfxGpuTrailsSkipped,
        ["vfx_pool_acquires"] = VfxPoolAcquires,
        ["vfx_pool_created"] = VfxPoolCreated,
        ["vfx_pool_releases"] = VfxPoolReleases,
        ["vfx_pool_stored"] = VfxPoolStored,
        ["vfx_pool_dropped"] = VfxPoolDropped,
        ["vfx_pool_generation_rejects"] = VfxPoolGenerationRejects,
    };
}
