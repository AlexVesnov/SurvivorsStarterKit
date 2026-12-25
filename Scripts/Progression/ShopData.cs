using System.Collections.Generic;
using Godot;
using SuperheroSurvivors.Core;
using SuperheroSurvivors.Combat;

/// Данные магазина между уровнями (M5, решения владельца 11.10):
/// каталог оружий, число слотов по типам (2 руки / 2 плеча / спина),
/// размер витрины и цена платного реролла. Эволюции в каталог не
/// включаем — они остаются за прокачкой внутри уровня.
[GlobalClass]
public partial class ShopData : Resource
{
    [Export] public Godot.Collections.Array<WeaponConfig> Catalog { get; set; } = new();
    /// Каталог Тарантула (15.12): его руки/чутьё/спина продаются вместо
    /// арсенала OMA, когда выбран HeroIndex 1. Пусто — фолбэк на Catalog.
    [Export] public Godot.Collections.Array<WeaponConfig> TarantulCatalog { get; set; } = new();
    /// Каталог Рикошета (14.12): его руки/плечи/спина продаются вместо
    /// арсенала OMA, когда выбран HeroIndex 3. Пусто — фолбэк на Catalog.
    [Export] public Godot.Collections.Array<WeaponConfig> RicochetCatalog { get; set; } = new();
    /// Каталог Элементалиста (15.12): руки/единение/аура продаются вместо
    /// арсенала OMA, когда выбран HeroIndex 2. Пусто — фолбэк на Catalog.
    [Export] public Godot.Collections.Array<WeaponConfig> ElementalistCatalog { get; set; } = new();

    /// Каталог по выбранному герою: у Тарантула, Элементалиста и Рикошета
    /// — свой арсенал.
    public Godot.Collections.Array<WeaponConfig> CatalogFor(int heroIndex)
        => heroIndex switch
        {
            1 when TarantulCatalog != null && TarantulCatalog.Count > 0 => TarantulCatalog,
            2 when ElementalistCatalog != null && ElementalistCatalog.Count > 0 => ElementalistCatalog,
            3 when RicochetCatalog != null && RicochetCatalog.Count > 0 => RicochetCatalog,
            _ => Catalog,
        };
    [Export] public int MaxHand { get; set; } = 2;
    [Export] public int MaxShoulder { get; set; } = 2;
    [Export] public int MaxBack { get; set; } = 1;
    [Export] public int OfferCount { get; set; } = 5;
    [Export] public int RerollCost { get; set; } = 15;

    /// Шаг 2-2 (магазин v2, 18.10): реролл ряда экипировки — свой,
    /// дешевле витрины (покупка в слот подсказана свободной ячейкой).
    [Export] public int EquipmentRerollCost { get; set; } = 10;

    /// Шанс карточки уровня оружия в слоте 1 витрины (при наличии
    /// экипированного оружия, которому можно купить уровень).
    [Export] public float FirstSlotWeaponChance { get; set; } = 0.75f;

    /// Цены улучшений оружия по сегментам схемы 2: уровни 1–5 / 6–10.
    [Export] public Godot.Collections.Array<int> LevelPrices { get; set; } = new() { 25, 50 };

    /// Пул предметов магазина (шаг 2-5): 60 конфигов по дизайн-предметы
    /// 7.3. Витрина миксует их с карточками уровней оружия через
    /// ItemMath.RollShowcase (фильтр MinRunLevel и лимитов копий).
    [Export] public Godot.Collections.Array<ItemConfig> ItemCatalog { get; set; } = new();

    // ── Гейтинг слотов по прогрессу (плейтест M6.1, решение владельца):
    // руки доступны сразу, плечи — после сдачи N уровней (витрина перед
    // входом на уровень N+1), спина — после сдачи блока. Пороги в СДАННЫХ
    // уровнях: в момент открытия магазина RunState.LevelIndex уже
    // инкрементирован (LevelFlow.ExitLevel) и равен числу сданных уровней.
    [Export] public int ShoulderUnlockAfterLevels { get; set; } = 2; // плечи с 3-го уровня блока
    [Export] public int BackUnlockAfterLevels { get; set; } = 5;     // спина после блока (5 ур.)

    /// Вторая рука (M6.4+, решение владельца 15.10): стартовое оружие —
    /// одно, выбранное в начале рана; второй слот руки открывается после
    /// сдачи 1-го уровня (гейтинг как у плеч: порог в СДАННЫХ уровнях).
    [Export] public int SecondHandUnlockAfterLevels { get; set; } = 1;

    /// Каталог плоскими элементами для ShopMath (Core, Godot-free).
    public List<ShopEntry> Entries()
    {
        var list = new List<ShopEntry>();
        foreach (var config in Catalog)
        {
            if (config == null) continue;
            list.Add(new ShopEntry(config.WeaponId, (int)config.Slot, config.Price));
        }
        return list;
    }

    /// Лимиты слотов по типам — массив индексов = (int)WeaponSlot.
    /// Без аргумента — полные лимиты (совместимость). В магазине зовём
    /// SlotCapsFor с числом сданных уровней: пока вторая рука закрыта
    /// гейтингом, лимит рук = 1 (решение владельца 15.10). Имена разные
    /// (не перегрузка): GDScript не резолвит перегруженные C#-методы.
    public List<int> SlotCapsFor(int completedLevels)
    {
        int hands = ShopMath.HandCap(MaxHand, completedLevels, SecondHandUnlockAfterLevels);
        return new List<int> { hands, MaxShoulder, MaxBack };
    }

    public List<int> SlotCaps() => new() { MaxHand, MaxShoulder, MaxBack };

    /// Открытые типы слотов после `completedLevels` сданных уровней:
    /// руки всегда; плечи/спина — по порогам гейтинга. Индексы = (int)WeaponSlot.
    public HashSet<int> UnlockedSlots(int completedLevels)
    {
        var set = new HashSet<int> { (int)WeaponSlot.Hand };
        if (completedLevels >= ShoulderUnlockAfterLevels) set.Add((int)WeaponSlot.Shoulder);
        if (completedLevels >= BackUnlockAfterLevels) set.Add((int)WeaponSlot.Back);
        return set;
    }
}
