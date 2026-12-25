using System;

namespace SuperheroSurvivors.Core;

/// Версионированный контракт данных прогрессии оружия.
/// Это НЕ магазинная логика: боевой resolver и ShopMath подключаются отдельно.
/// Схема 3: база 0 и десять независимых улучшений; грейды и их цены отделены.
public static class WeaponProgressionSchema
{
    public const int CurrentVersion = 3;
    public const int BaseLevel = 0;
    public const int UpgradeCount = 10;
    public const int MaxLevel = BaseLevel + UpgradeCount;
    public const int FirstGradeGate = 5;
    public const int MasteryGate = 10;
    public const int EarlyUpgradePrice = 25;
    public const int LateUpgradePrice = 50;
    public const int FirstGradePrice = 100;
    public const int MasteryPrice = 350;
    public const int FreeWeaponFullInvestment = 825;

    /// Цена перехода fromLevel → fromLevel + 1. Уровень 0 уже боеспособен.
    public static int UpgradePrice(int fromLevel)
    {
        if (fromLevel < BaseLevel || fromLevel >= MaxLevel)
            throw new ArgumentOutOfRangeException(nameof(fromLevel));
        return fromLevel < FirstGradeGate ? EarlyUpgradePrice : LateUpgradePrice;
    }

    /// Цена грейд-апа ПОСЛЕ указанного улучшения; в остальных точках её нет.
    public static int GradePrice(int completedLevel,
        int firstGradePrice = FirstGradePrice, int masteryPrice = MasteryPrice) => completedLevel switch
    {
        FirstGradeGate => firstGradePrice,
        MasteryGate => masteryPrice,
        >= BaseLevel and < MaxLevel => 0,
        _ => throw new ArgumentOutOfRangeException(nameof(completedLevel)),
    };

    /// Все десять улучшений и оба грейд-апа; покупка самого оружия не входит.
    /// Аргументы позволяют считать полную стоимость с индивидуальными ценами.
    public static int FullProgressionInvestment(
        int firstGradePrice = FirstGradePrice, int masteryPrice = MasteryPrice)
    {
        int total = 0;
        for (int level = BaseLevel; level < MaxLevel; level++)
            total += UpgradePrice(level) + GradePrice(level + 1, firstGradePrice, masteryPrice);
        return total;
    }

    public static int FullInvestment(int purchasePrice,
        int firstGradePrice = FirstGradePrice, int masteryPrice = MasteryPrice)
    {
        if (purchasePrice < 0) throw new ArgumentOutOfRangeException(nameof(purchasePrice));
        return purchasePrice + FullProgressionInvestment(firstGradePrice, masteryPrice);
    }
}
