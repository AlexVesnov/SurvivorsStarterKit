using System;
using System.Collections.Generic;

namespace SuperheroSurvivors.Core;

/// Элемент каталога магазина в виде плоских данных — Godot-free обёртка
/// над WeaponConfig (M5): тесты линкуют только Core, поэтому ShopMath
/// оперирует этой структурой, а ShopData адаптирует конфиги.
public readonly struct ShopEntry
{
    public readonly string Id;     // WeaponId конфига
    public readonly int Slot;      // (int)WeaponSlot
    public readonly int Price;     // золото

    public ShopEntry(string id, int slot, int price)
    {
        Id = id;
        Slot = slot;
        Price = price;
    }
}

/// Математика магазина между уровнями (M5) — чистые функции без Godot.
/// Решения владельца 11.10: 5 слотов (2 руки / 2 плеча / спина), платный
/// реролл, покупка — только оружие (апгрейды — за опыт в уровне).
/// M8.4: дубли разрешены — купленное оружие можно взять ещё раз в
/// свободный слот; экземпляры качаются и тир-апятся раздельно.
public static class ShopMath
{
    /// M6.4: тир-ап 4 → 5 за золото. Цена фиксированная (плейтест 15.10:
    /// растущая цена не давала купить второй тир-ап в тот же визит магазина
    /// при выполненных условиях). Калибровка — здесь.
    public const int TierUpBasePrice = 100;

    /// Цена тир-апа — всегда базовая, независимо от числа купленных.
    public static int TierUpPrice(int tierUpsBought) => TierUpBasePrice;

    /// M6.4+: вторая рука открывается после сдачи unlockAfter уровней
    /// (решение владельца 15.10). Пока закрыта — лимит рук 1.
    public static int HandCap(int maxHand, int completedLevels, int unlockAfter)
        => completedLevels >= unlockAfter ? maxHand : 1;

    /// Слот принимает ещё одно оружие этого типа?
    public static bool CanAccept(int occupied, int max) => occupied < max;

    /// Сколько мест осталось в слоте типа (не ниже нуля).
    public static int FreeSlots(int occupied, int max) => System.Math.Max(0, max - occupied);

    /// Кандидаты в витрину: тип слота открыт прогрессом и его слот ещё не
    /// заполнен. Возвращает ИНДЕКСЫ каталога, порядок исходный.
    /// unlockedSlots — открытые типы слотов (гейтинг M6.1: плечи/спина
    /// открываются по ходу блока); null = гейтинга нет, считаем всё открытым.
    /// excludeOwned: true — купленные не предлагаем (старое поведение);
    /// false — дубли разрешены (M8.4): купленное оружие можно взять ещё
    /// раз в свободный слот; экземпляры качаются и тир-апятся раздельно.
    public static List<int> EligibleIndices(IReadOnlyList<ShopEntry> catalog, IReadOnlySet<string> ownedIds, IReadOnlyList<int> occupiedBySlot, IReadOnlyList<int> maxBySlot, IReadOnlySet<int> unlockedSlots = null, bool excludeOwned = true)
    {
        var result = new List<int>();
        for (int i = 0; i < catalog.Count; i++)
        {
            var entry = catalog[i];
            if (excludeOwned && ownedIds != null && ownedIds.Contains(entry.Id)) continue;
            if (entry.Slot < 0 || entry.Slot >= occupiedBySlot.Count || entry.Slot >= maxBySlot.Count) continue;
            if (unlockedSlots != null && !unlockedSlots.Contains(entry.Slot)) continue;
            if (!CanAccept(occupiedBySlot[entry.Slot], maxBySlot[entry.Slot])) continue;
            result.Add(i);
        }
        return result;
    }

    /// Случайная витрина из `count` различных кандидатов (без возврата).
    /// Детерминировано при переданном seeded Random — тестируется.
    /// Кандидатов меньше count — берём все. excludeOwned — см. EligibleIndices.
    public static List<int> RollOfferIndices(IReadOnlyList<ShopEntry> catalog, IReadOnlySet<string> ownedIds, IReadOnlyList<int> occupiedBySlot, IReadOnlyList<int> maxBySlot, int count, Random rng, IReadOnlySet<int> unlockedSlots = null, bool excludeOwned = true)
    {
        var eligible = EligibleIndices(catalog, ownedIds, occupiedBySlot, maxBySlot, unlockedSlots, excludeOwned);
        // Fisher–Yates: перемешиваем, отрезаем нужное число
        for (int i = eligible.Count - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            (eligible[i], eligible[j]) = (eligible[j], eligible[i]);
        }
        if (eligible.Count > count) eligible.RemoveRange(count, eligible.Count - count);
        return eligible;
    }
}
