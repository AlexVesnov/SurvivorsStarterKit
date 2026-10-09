namespace SuperheroSurvivors.Core;

public enum StatType
{
    MaxHealth,
    Armor,
    MoveSpeed,
    Damage,          // глобальный множитель урона героя
    MeleeDamage,     // множитель урона ближнего боя (тег оружия)
    RangedDamage,    // множитель урона дальнего боя (тег оружия)
    AttackSpeed,     // глобальный множитель скорости атаки
    CritChance,
    CritMultiplier,
    PickupRadius,
    AreaScale,       // радиус эффектов способностей и оружий
}
