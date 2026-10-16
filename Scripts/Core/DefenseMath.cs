namespace SuperheroSurvivors.Core;

/// Математика защиты героя (M8.2, чистые функции — юнит-тесты).
/// Модель брони — решение владельца 16.10: обратная прогрессия,
/// каждая единица даёт меньше, кап снижения 50 %.
public static class DefenseMath
{
    /// Первая единица брони, вторая, затем 3–5-я, 6–9-я, 10+ (до капа).
    private static readonly float[] EarlySteps = { 8f, 6f, 4f, 4f, 4f, 3f, 3f, 3f, 3f };

    /// Снижение урона в долях (0.14 = −14 %). Единицы ≤ 0 — ноль.
    /// 1 → 8 %, 2 → 14 %, 5 → 26 %, 9 → 38 %, 15 → 50 % (кап).
    public static float ArmorReduction(int units)
    {
        if (units <= 0) return 0f;
        float total = 0f;
        for (int i = 0; i < units && total < 50f; i++)
            total += i < EarlySteps.Length ? EarlySteps[i] : 2f;
        return System.Math.Min(50f, total) / 100f;
    }

    /// Кап уклонения 80 % (решение владельца 16.10). Отрицательное — 0.
    public static float EffectiveDodge(float dodgeFraction)
        => System.Math.Clamp(dodgeFraction, 0f, 0.8f);

    /// Урон после брони: снижение в долях, минимум 1 за удар
    /// (нуля не бывает — иначе орда бессильна против любой брони).
    public static float Mitigate(float damage, float reductionFraction)
        => System.Math.Max(1f, damage * (1f - System.Math.Clamp(reductionFraction, 0f, 0.95f)));
}
