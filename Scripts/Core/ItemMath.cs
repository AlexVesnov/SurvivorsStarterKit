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
    /// (гейтинг MinRunLevel); rankWeights — веса рангов (RarityMath.
    /// RankWeights): предметы падают взвешенно, нулевой вес ранг не
    /// выпадает вовсе. Детерминировано при seeded Random.
    ///
    /// preset (2-9): заблокированные карточки — непустые ShowcaseCard
    /// встают на свои слоты как есть и из розыгрыша не участвуют;
    /// excludeItems — индексы каталога, исключённые из пула (чтобы
    /// заблокированный предмет не выпал дублем в свободный слот).
    public static List<ShowcaseCard> RollShowcase(
        IReadOnlyList<int> eligibleWeapons,
        IReadOnlyList<ItemEntry> catalog,
        IReadOnlyDictionary<string, int> ownedCopies,
        int runLevel,
        IReadOnlyList<float> rankWeights,
        int count,
        float firstSlotWeaponChance,
        Random rng,
        IReadOnlyList<ShowcaseCard> preset = null,
        IReadOnlySet<int> excludeItems = null)
    {
        var result = new List<ShowcaseCard>(count);
        for (int i = 0; i < count; i++)
            result.Add(preset != null && i < preset.Count && !preset[i].IsEmpty
                ? preset[i]
                : ShowcaseCard.Empty());

        // Пулы кандидатов (без возврата внутри одного ролла). Веса предметов
        // — по фиксированному рангу и строке уровня; недоступные (гейт,
        // копии, нулевой вес, исключение блокировкой) не попадают в пул.
        var weapons = new List<int>();      // индексы eligibleWeapons
        if (eligibleWeapons != null)
            for (int i = 0; i < eligibleWeapons.Count; i++) weapons.Add(i);
        var items = new List<int>();        // индексы catalog
        var itemWeights = new List<float>();
        if (catalog != null)
        {
            for (int i = 0; i < catalog.Count; i++)
            {
                if (excludeItems != null && excludeItems.Contains(i)) continue;
                if (!catalog[i].IsAvailable(runLevel, ownedCopies)) continue;
                float weight = rankWeights != null && catalog[i].Rank < rankWeights.Count
                    ? rankWeights[catalog[i].Rank]
                    : 0f;
                if (weight <= 0f) continue;
                items.Add(i);
                itemWeights.Add(weight);
            }
        }

        if (count == 0 || (weapons.Count == 0 && items.Count == 0)) return result;

        // Слот 0: шанс карточки уровня оружия (заблокированный слот 0
        // пропускаем).
        if (result[0].IsEmpty && weapons.Count > 0 && rng.NextDouble() < firstSlotWeaponChance)
            result[0] = DrawWeapon(weapons, rng);

        // Остальные слоты (и промах слота 0) — общий пул: оружие и предметы
        // в одной корзине, у предметов вес ранга, без возврата. preset-
        // слоты пропускаются.
        for (int i = result[0].IsEmpty ? 0 : 1; i < count && (weapons.Count > 0 || items.Count > 0); i++)
        {
            if (!result[i].IsEmpty) continue; // заблокированная карточка
            result[i] = DrawMixed(weapons, items, itemWeights, rng);
        }

        return result;
    }

    private static ShowcaseCard DrawWeapon(List<int> weapons, Random rng)
    {
        int k = rng.Next(weapons.Count);
        int index = weapons[k];
        weapons.RemoveAt(k);
        return ShowcaseCard.Weapon(index);
    }

    /// Вес карточки уровня оружия в общем пуле слотов 2–5 (решение
    /// владельца 18.10): 2 — удвоение относительно базового 1. Это НЕ
    /// новое оружие, а покупка уровня экипированного. С 1 стволом и 60
    /// предметами: 2/62 ≈ 3,2 % на слот; со 2 стволами: 4/64 ≈ 6,25 %.
    public const float WeaponCardWeight = 2f;

    /// Розыгрыш одной карточки из объединённого пула: предметы взвешены
    /// (вес ранга по уровню забега), оружие — WeaponCardWeight, без
    /// возврата.
    private static ShowcaseCard DrawMixed(List<int> weapons, List<int> items, List<float> itemWeights, Random rng)
    {
        float weaponWeight = weapons.Count * WeaponCardWeight;
        float total = weaponWeight;
        foreach (float w in itemWeights) total += w;
        float roll = (float)rng.NextDouble() * total;
        if (roll < weaponWeight) return DrawWeapon(weapons, rng);

        float acc = weaponWeight;
        for (int i = 0; i < items.Count; i++)
        {
            acc += itemWeights[i];
            if (roll < acc)
            {
                int index = items[i];
                items.RemoveAt(i);
                itemWeights.RemoveAt(i);
                return ShowcaseCard.Item(index);
            }
        }
        // Защита от края с плавающей точкой: забираем последний.
        int last = items[^1];
        items.RemoveAt(items.Count - 1);
        itemWeights.RemoveAt(itemWeights.Count - 1);
        return ShowcaseCard.Item(last);
    }

    /// Развёртка копий прока в список шансов (шаг 2-7): copies копий предмета,
    /// каждая несёт chance прока. Дальше список идёт в ProcChanceCombined.
    public static List<float> ProcChances(float chance, int copies)
    {
        var list = new List<float>(Math.Max(0, copies));
        for (int i = 0; i < copies; i++) list.Add(chance);
        return list;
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
