namespace SuperheroSurvivors.Core;

/// Данные вертикального образца «Гром». Только визуальные тайминги и число
/// mesh-штрихов; боевые значения остаются в Resources/Weapons/grom.tres.
public static class GromVfxMath
{
    public const float ReleaseLife = 0.1f;
    public const float ImpactCoreLife = 0.07f;
    public const float ImpactResidualLife = 0.24f;

    public static int ReleaseStreakCount(VfxQualityLevel quality) => quality switch
    {
        VfxQualityLevel.High => 3,
        VfxQualityLevel.Medium => 2,
        _ => 1,
    };

    public static int ImpactStreakCount(VfxQualityLevel quality) => quality switch
    {
        VfxQualityLevel.High => 4,
        VfxQualityLevel.Medium => 3,
        _ => 2,
    };
}
