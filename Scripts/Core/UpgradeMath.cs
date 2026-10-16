using System.Collections.Generic;

namespace SuperheroSurvivors.Core;

/// Тиры апгрейдов левел-апа (M9.1) — чистые функции, тестируются.
/// Формат заимствован у Brotato (гарантированные тиры по росту уровня),
/// но: тиров 3, не 4 (наша кривая XP даёт ~10–15 уровней за забег),
/// редкость детерминированная (без Luck — стат пока не заведён).
/// Привязка — к УРОВНЮ ГЕРОЯ, а не уровню в блоке: уровень героя
/// монотонен весь забег (XP переживает переходы уровней цепочки),
/// а уровень в блоке сбрасывается каждые 5 уровней и уводил бы тиры
/// назад на старте каждого блока.
public static class UpgradeMath
{
    /// Тир апгрейда по уровню героя. thresholds[i] = минимальный уровень
    /// героя для тира (i + 2): { 4, 8 } = тир II с 4-го, III с 8-го.
    /// Пустой массив — всегда тир I. Неупорядоченные пороги не ломают:
    /// считаем сколько порогов пройдено.
    public static int TierForLevel(int heroLevel, IReadOnlyList<int> thresholds)
    {
        int tier = 1;
        if (thresholds == null) return tier;
        for (int i = 0; i < thresholds.Count; i++)
            if (heroLevel >= thresholds[i]) tier = i + 2;
        return tier;
    }

    /// Значение бонуса тира: values[0] — тир I. Индекс за пределами
    /// массива — последний элемент (защита от кривых данных).
    public static float TierValue(IReadOnlyList<float> values, int tier)
    {
        if (values == null || values.Count == 0) return 0f;
        return values[System.Math.Clamp(tier - 1, 0, values.Count - 1)];
    }
}
