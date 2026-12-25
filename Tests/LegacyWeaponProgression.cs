using SuperheroSurvivors.Core;

namespace SuperheroSurvivors.Tests;

/// Исторический контракт до 22.12. Эти ожидания НЕ описывают текущую игру.
/// Запускаются только явно: dotnet run --project Tests -- --legacy.
internal static class LegacyWeaponProgression
{
    internal static void Run()
    {
        RunShopPrices();
        RunGrades();
    }

    private static void RunShopPrices()
    {
        Program.Check("Legacy цена: 2→25", ShopMath.WeaponLevelPrice(2) == 25);
        Program.Check("Legacy цена: 5→25", ShopMath.WeaponLevelPrice(5) == 25);
        Program.Check("Legacy цена: 6→50", ShopMath.WeaponLevelPrice(6) == 50);
        Program.Check("Legacy цена: 10→50", ShopMath.WeaponLevelPrice(10) == 50);
        Program.Check("Legacy цена: 11→100", ShopMath.WeaponLevelPrice(11) == 100);
        Program.Check("Legacy цена: 15→100", ShopMath.WeaponLevelPrice(15) == 100);
        Program.Check("Legacy цена: 16→175", ShopMath.WeaponLevelPrice(16) == 175);
        Program.Check("Legacy цена: 20→175", ShopMath.WeaponLevelPrice(20) == 175);
        Program.Check("Legacy цена: покупка = 0", ShopMath.WeaponLevelPrice(1) == 0);
        Program.Check("Legacy цена: 21 = 0", ShopMath.WeaponLevelPrice(21) == 0);
        Program.Check("Legacy цена: своя шкала 12→40",
            ShopMath.WeaponLevelPrice(12, new[] { 10, 20, 40, 80 }) == 40);
    }

    private static void RunGrades()
    {
        Program.Check("Legacy grade: ур.1 = серый", WeaponGrade.GradeForLevel(1) == 0);
        Program.Check("Legacy grade: ур.5 = серый", WeaponGrade.GradeForLevel(5) == 0);
        Program.Check("Legacy grade: ур.6 = зелёный", WeaponGrade.GradeForLevel(6) == 1);
        Program.Check("Legacy grade: ур.11 = синий", WeaponGrade.GradeForLevel(11) == 2);
        Program.Check("Legacy grade: ур.16 = фиолетовый", WeaponGrade.GradeForLevel(16) == 3);
        Program.Check("Legacy mult: зелёный = 1.15", Program.Eq(WeaponGrade.Mult(1), 1.15f));
        Program.Check("Legacy mult: фиолетовый = 1.6", Program.Eq(WeaponGrade.Mult(3), 1.6f));
        Program.Check("Legacy gate: ур.15 при синем", WeaponGrade.NeedsTierUp(15, 2));
        Program.Check("Legacy price: 10 = 200", WeaponGrade.TierUpCost(10) == 200);
        Program.Check("Legacy price: 15 = 350", WeaponGrade.TierUpCost(15) == 350);
        Program.Check("Legacy price: 20 = 550", WeaponGrade.TierUpCost(20) == 550);
        Program.Check("Legacy master: ур.20 фиолетовый", WeaponGrade.CanMasterUp(20, 3));
        Program.Check("Legacy effect: оранжевый усилен", WeaponGrade.EffectEnhanced(4));
    }
}
