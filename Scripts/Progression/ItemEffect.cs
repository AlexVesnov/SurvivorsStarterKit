using Godot;
using SuperheroSurvivors.Core;

/// Один эффект предмета магазина (шаг 2-4, дизайн-предметы 7.2):
/// модификатор одного стата. Multiplicative = false — аддитивный
/// StatModifier (итог + v), true — мультипликативный (итог × (1 + v)).
/// Применение — через StatBlock с SourceId инстанса `item:<ItemId>:<n>`:
/// покупка добавляет модификаторы, снятие — RemoveModifiersFrom (урок
/// StatModifier). Эффекты MaxHealth сопровождает мгновенное лечение
/// (как HealOnTake в UpgradePool).
[GlobalClass]
public partial class ItemEffect : Resource
{
    [Export] public StatType Stat = StatType.Damage;
    [Export] public float Value = 0f;
    [Export] public bool Multiplicative = false;
}
