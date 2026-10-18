using System;
using System.Collections.Generic;

namespace SuperheroSurvivors.Core;

/// Математика предметов и смешанной витрины магазина (шаг 2-4, дизайн-
/// предметы 7.2) — чистые функции без Godot, юнит-тестируются.
///
/// Витрина: count карточек смешанного пула. Слот 0 — с шансом
/// firstSlotWeaponChance карточка уровня экипированного оружия (при
/// непустом пуле оружия); при промахе и слоты 1..count−1 — равновесный
/// розыгрыш из общего пула «предметы + оружие» БЕЗ возврата (решение
/// владельца 18.10: без гарантий и правила жалости). Истощение пула =
/// пустые карточки. Веса пока равные для всех кандидатов — точные веса
/// по рангам калибруются плейтестами.
public static class ItemMath
{
    /// Смешанная витрина: eligibleWeapons — индексы экипированного оружия,
    /// которому можно купить уровень (не максимум, не гейт грейд-апа);
    /// catalog — пул предметов; ownedCopies — ItemId → число купленных
    /// копий (лимиты MaxCopies); runLevel — текущий уровень забега
    /// (гейтинг MinRunLevel). Детерминировано при seeded Random.
    public static List<ShowcaseCard> RollShowcase(
        IReadOnlyList<int> eligibleWeapons,
        IReadOnlyList<ItemEntry> catalog,
        IReadOnlyDictionary<string, int> ownedCopies,
        int runLevel,
        int count,
        float firstSlotWeaponChance,
        Random rng)
    {
        var result = new List<ShowcaseCard>(count);
        for (int i = 0; i < count; i++) result.Add(ShowcaseCard.Empty());

        // Пулы кандидатов (без возврата внутри одного ролла).
        var weapons = new List<int>();      // индексы eligibleWeapons
        if (eligibleWeapons != null)
            for (int i = 0; i < eligibleWeapons.Count; i++) weapons.Add(i);
        var items = new List<int>();        // индексы catalog
        if (catalog != null)
            for (int i = 0; i < catalog.Count; i++)
                if (catalog[i].IsAvailable(runLevel, ownedCopies)) items.Add(i);

        if (count == 0 || (weapons.Count == 0 && items.Count == 0)) return result;

        // Слот 0: шанс карточки уровня оружия.
        if (weapons.Count > 0 && rng.NextDouble() < firstSlotWeaponChance)
            result[0] = DrawWeapon(weapons, rng);

        // Остальные слоты (и промах слота 0) — общий равновесный пул.
        for (int i = result[0].IsEmpty ? 0 : 1; i < count && (weapons.Count > 0 || items.Count > 0); i++)
            result[i] = DrawMixed(weapons, items, rng);

        return result;
    }

    private static ShowcaseCard DrawWeapon(List<int> weapons, Random rng)
    {
        int k = rng.Next(weapons.Count);
        int index = weapons[k];
        weapons.RemoveAt(k);
        return ShowcaseCard.Weapon(index);
    }

    /// Розыгрыш одной карточки из объединённого пула: равные веса, без
    /// возврата. Предметы и оружие в одной корзине — «как повезёт».
    private static ShowcaseCard DrawMixed(List<int> weapons, List<int> items, Random rng)
    {
        int total = weapons.Count + items.Count;
        int k = rng.Next(total);
        if (k < weapons.Count) return DrawWeapon(weapons, rng);
        int index = items[k - weapons.Count];
        items.RemoveAt(k - weapons.Count);
        return ShowcaseCard.Item(index);
    }

    /// PAP-стек шансов проков (решение владельца 18.10, дизайн 7.2):
    /// итог = 1 − Π(1−pᵢ). Копии предмета стекаются по этой формуле —
    /// 4 копии по 25 % ≈ 68 %, не 100 %. Шансы клампятся в [0, 1].
    public static float ProcChanceCombined(IReadOnlyList<float> chances)
    {
        if (chances == null || chances.Count == 0) return 0f;
        float noProc = 1f;
        foreach (float p in chances)
            noProc *= 1f - Math.Clamp(p, 0f, 1f);
        return 1f - noProc;
    }
}
