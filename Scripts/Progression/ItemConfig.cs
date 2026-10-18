using Godot;
using Godot.Collections;
using SuperheroSurvivors.Core;

/// Конфигурация предмета магазина (шаг 2-4, дизайн-предметы 7.2) —
/// один .tres на предмет, пул 60 штук собирается в подэтапе 2-5.
/// Ранг ФИКСИРОВАННЫЙ (как у 208 предметов Brotato, решение владельца
/// 18.10): ролла ранга на витрине нет, цены честные по рангам.
/// Description: {0}, {1} — подстановка значений эффектов (UI).
[GlobalClass]
public partial class ItemConfig : Resource
{
    [Export] public string ItemId = "";
    [Export] public string DisplayName = "";
    [Export] public string Description = "";
    /// Условный значок карточки (как Symbol в WeaponConfig) — арт потом.
    [Export] public string Symbol = "◆";
    [Export] public RarityRank Rank = RarityRank.Green;
    [Export] public int Price = 20;
    /// 0 = без лимита копий. Копии стекаются аддитивно (те же модификаторы
    /// с новым SourceId инстанса); шансы проков — по PAP (дизайн 7.2).
    [Export] public int MaxCopies = 0;
    /// Гейтинг витрины по уровню забега (1 = всегда; синие с 3-го,
    /// фиолетовые с 6-го, оранжевые с 11-го — по таблице 7.3).
    [Export] public int MinRunLevel = 1;
    [Export] public Array<ItemEffect> Effects = new();
    /// Проки (7.5) — реализация в подэтапе 2-7, массив уже в конфиге.
    [Export] public Array<ItemProc> Procs = new();
    /// Динамический эффект (шаг 2-5) — пересчёт по тику, а не статичный
    /// модификатор: см. ItemDynamic. У большинства предметов — None.
    [Export] public ItemDynamic Dynamic = ItemDynamic.None;

    /// Плоская Godot-free обёртка для ItemMath (Core) — аналог Entries()
    /// в ShopData. Эффекты/проки роллу витрины не нужны — только мета.
    public ItemEntry Entry() => new(ItemId, (int)Rank, Price, MaxCopies, MinRunLevel);
}
