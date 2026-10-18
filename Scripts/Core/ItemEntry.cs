using System.Collections.Generic;

namespace SuperheroSurvivors.Core;

/// Плоское описание предмета магазина для ItemMath (Core, Godot-free) —
/// аналог ShopEntry. Ранг ФИКСИРОВАННЫЙ (как у 208 предметов Brotato,
/// решение владельца 18.10): ролла ранга на витрине нет.
public readonly struct ItemEntry
{
    public readonly string ItemId;
    public readonly int Rank;        // (int)RarityRank — фиксированный ранг
    public readonly int Price;       // золото
    public readonly int MaxCopies;   // 0 = без лимита копий
    public readonly int MinRunLevel; // гейтинг витрины по уровню забега

    public ItemEntry(string itemId, int rank, int price, int maxCopies = 0, int minRunLevel = 1)
    {
        ItemId = itemId;
        Rank = rank;
        Price = price;
        MaxCopies = maxCopies;
        MinRunLevel = minRunLevel;
    }

    /// Доступен ли предмет на уровне забега с учётом купленных копий
    /// (фильтр витрины, дизайн-предметы 7.2).
    public bool IsAvailable(int runLevel, IReadOnlyDictionary<string, int> ownedCopies)
    {
        if (runLevel < MinRunLevel) return false;
        if (MaxCopies > 0 && ownedCopies != null
            && ownedCopies.TryGetValue(ItemId, out int owned) && owned >= MaxCopies)
            return false;
        return true;
    }
}

/// Одна карточка витрины магазина (шаг 2-4): либо уровень экипированного
/// оружия, либо предмет, либо пустой слот. Индексы — во внешние списки
/// (eligibleWeapons / каталог предметов), которые передаются в RollShowcase.
public readonly struct ShowcaseCard
{
    public readonly int WeaponIndex; // ≥ 0 — карточка уровня оружия
    public readonly int ItemIndex;   // ≥ 0 — карточка предмета

    public bool IsEmpty => WeaponIndex < 0 && ItemIndex < 0;
    public bool IsWeapon => WeaponIndex >= 0;
    public bool IsItem => ItemIndex >= 0;

    private ShowcaseCard(int weaponIndex, int itemIndex)
    {
        WeaponIndex = weaponIndex;
        ItemIndex = itemIndex;
    }

    public static ShowcaseCard Weapon(int index) => new(index, -1);
    public static ShowcaseCard Item(int index) => new(-1, index);
    public static ShowcaseCard Empty() => new(-1, -1);
}
