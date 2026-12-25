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

    // ── Шаг 2-2 (магазин v2, решения владельца 18.10) ─────────────────────

    /// Схема 2: покупка улучшений 1–5 / 6–10. База 0 уже экипирована
    /// (стартовая — бесплатно, купленная — за Price самого оружия).
    public static readonly int[] DefaultLevelPrices = { 25, 50 };

    /// Цена перехода на `nextLevel` (1…10). Вне диапазона — 0: покупка
    /// недоступна. Старые ресурсы с четырьмя ценами совместимы: используются
    /// только первые два сегмента; новый контракт задаётся Schema.
    public static int WeaponLevelPrice(int nextLevel, IReadOnlyList<int> segmentPrices = null)
    {
        if (nextLevel < 1 || nextLevel > WeaponProgressionSchema.MaxLevel) return 0;
        segmentPrices ??= DefaultLevelPrices;
        if (segmentPrices.Count < 2)
            throw new ArgumentException("Нужны цены двух сегментов: улучшения 1–5 и 6–10", nameof(segmentPrices));
        // Калибровка ресурса может менять числа, но не границы сегментов.
        // Грейд-ап оплачивается отдельно и не добавляет скрытой цены уровню.
        return nextLevel <= WeaponProgressionSchema.FirstGradeGate ? segmentPrices[0] : segmentPrices[1];
    }

    /// Витрина уровней оружия: какие карточки попадают в слоты витрины.
    /// eligible — индексы экипированного оружия, которому можно купить
    /// уровень (не максимум, не гейт грейд-апа). Слот 0 — с шансом
    /// firstSlotWeaponChance карточка уровня (при непустом пуле);
    /// остальные слоты — из оставшегося пула без возврата.
    /// Результат: count значений, индекс в eligible или −1 (пустой слот —
    /// позже туда лягут предметы). Детерминировано при seeded Random.
    public static List<int> RollLevelCards(IReadOnlyList<int> eligible, int count, float firstSlotWeaponChance, Random rng)
    {
        var result = new List<int>(count);
        for (int i = 0; i < count; i++) result.Add(-1);
        var pool = new List<int>(eligible);
        if (count == 0 || pool.Count == 0) return result;

        if (rng.NextDouble() < firstSlotWeaponChance)
        {
            int idx = rng.Next(pool.Count);
            result[0] = pool[idx];
            pool.RemoveAt(idx);
        }
        for (int i = 1; i < count && pool.Count > 0; i++)
        {
            int idx = rng.Next(pool.Count);
            result[i] = pool[idx];
            pool.RemoveAt(idx);
        }
        return result;
    }

    /// Продажа оружия (шаг 2-8, решение владельца 18.10): возврат 50 %
    /// от ВСЕХ вложений в экземпляр — покупка + лвл-апы + грейд-апы —
    /// округление вниз (в Brotato 25 % от покупки — сочтено жёстким).
    public static int SellPrice(int investedGold) => System.Math.Max(0, investedGold) / 2;
}
