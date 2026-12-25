using System;

namespace SuperheroSurvivors.Core;

/// Визуальный монтаж взрыва. Не содержит боевых радиусов, урона или таймеров
/// оружия: coreLife по-прежнему задаёт вызов Fx.Explosion.
public static class ExplosionVfxMath
{
    public const float MaxFlashLife = 0.09f;
    public const float MaxRingLife = 0.22f;

    public static float FlashLife(float coreLife)
        => MathF.Min(MaxFlashLife, MathF.Max(coreLife, 0.05f) * 0.32f);

    public static float RingLife(float coreLife)
        => MathF.Min(MaxRingLife, MathF.Max(coreLife, 0.05f) * 0.65f);

    public static int FireLobeCount(VfxQualityLevel quality) => quality switch
    {
        VfxQualityLevel.High => 4,
        VfxQualityLevel.Medium => 3,
        _ => 2,
    };
}
