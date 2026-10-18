using System;

namespace SuperheroSurvivors.Core;

/// Грейды оружия 1–20 (дизайн v2.1, раздел 4в) — чистые функции, тестируются.
/// Пять грейдов: серый (стартовый, 1–5) → зелёный (6–10) → синий (11–15)
/// → фиолетовый (16–20, открывает эффект) → оранжевый (ап на 20-м,
/// усиливает эффект). Апы — покупки на границах 5/10/15/20. Уровни оружия
/// НЕ привязаны к уровням блоков: качаются покупками в витрине магазина
/// (25/50/100/175 по сегментам) и сундуками (шаг 2-1/2-2, 18.10).
public static class WeaponGrade
{
    public const int MaxGrade = 4;   // 0 серый … 4 оранжевый
    public const int LevelsPerGrade = 5;
    public const int MaxLevel = 20;

    /// Грейд, соответствующий уровню (без учёта апгрейда на 20-м:
    /// у 20-го уровня максимум фиолетовый, оранжевый — только покупкой).
    public static int GradeForLevel(int level)
        => Math.Clamp((Math.Clamp(level, 1, MaxLevel) - 1) / LevelsPerGrade, 0, 3);

    /// Множитель характеристик грейда (урон/дальность/отброс ×,
    /// кулдаун ÷). Согласовано с владельцем 17.10 вечер (×1,15/1,35/1,6/2),
    /// код синхронизирован 18.10 — мастер-таблица: дизайн-документ 0.3, раздел 7.
    public static float Mult(int grade) => grade switch
    {
        1 => 1.15f,
        2 => 1.35f,
        3 => 1.60f,
        4 => 2.00f,
        _ => 1.00f,
    };

    /// Точки апа, на которых без покупки нельзя взять следующий уровень.
    public static bool IsTierGate(int level) => level is 5 or 10 or 15;

    /// Цена апа на уровне (золото). 20-й — «мастерство» до оранжевого.
    public static int TierUpCost(int level) => level switch
    {
        5 => 100,
        10 => 200,
        15 => 350,
        20 => 550,
        _ => 0,
    };

    /// Гейт качения: на 5/10/15 следующий уровень закрыт, пока грейд
    /// не поднят покупкой (магазин зовёт BuyGradeUp).
    public static bool NeedsTierUp(int level, int grade)
        => IsTierGate(level) && grade <= GradeForLevel(level);

    /// Покупка апа на 20-м (оранжевый): максимальный уровень + фиолетовый.
    public static bool CanMasterUp(int level, int grade)
        => level >= MaxLevel && grade == 3;

    /// Доп. эффект оружия живёт с фиолетового грейда; оранжевый усиливает.
    public static bool EffectActive(int grade) => grade >= 3;
    public static bool EffectEnhanced(int grade) => grade >= 4;

    public static string Name(int grade) => grade switch
    {
        1 => "зелёный",
        2 => "синий",
        3 => "фиолетовый",
        4 => "оранжевый",
        _ => "серый",
    };
}
