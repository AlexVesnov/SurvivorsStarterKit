using System;

namespace SuperheroSurvivors.Core;

/// Чистые правила lifecycle VFX. Не зависят от Godot и проверяются офлайн.
public static class VfxLifecycleMath
{
    /// Консервативное окно one-shot эмиттера: последняя партия может появиться
    /// к концу фазы emission и затем прожить полный собственный Lifetime.
    public static float ParticleResidual(float lifetime, float explosiveness)
    {
        if (lifetime <= 0f) return 0f;
        float explosive = Math.Clamp(explosiveness, 0f, 1f);
        return lifetime * (2f - explosive);
    }

    public static float RootLifetime(float coreLife, params float[] residualWindows)
    {
        float result = Math.Max(0f, coreLife);
        if (residualWindows == null) return result;
        foreach (float window in residualWindows) result = Math.Max(result, window);
        return result;
    }

    public static bool IsCurrentGeneration(ulong activeGeneration, ulong capturedGeneration,
        ulong activeSceneGeneration, ulong capturedSceneGeneration)
        => activeGeneration != 0 && activeGeneration == capturedGeneration
           && activeSceneGeneration == capturedSceneGeneration;

    public static bool CanStore(int keyCount, int totalCount, int perKeyLimit, int totalLimit)
        => keyCount >= 0 && totalCount >= 0 && keyCount < perKeyLimit && totalCount < totalLimit;
}
