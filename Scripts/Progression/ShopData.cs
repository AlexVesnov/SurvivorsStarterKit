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
    [Export] public int MaxHand { get; set; } = 2;
    [Export] public int MaxShoulder { get; set; } = 2;
    [Export] public int MaxBack { get; set; } = 1;
    [Export] public int OfferCount { get; set; } = 5;
    [Export] public int RerollCost { get; set; } = 15;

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
    public List<int> SlotCaps() => new() { MaxHand, MaxShoulder, MaxBack };
}
