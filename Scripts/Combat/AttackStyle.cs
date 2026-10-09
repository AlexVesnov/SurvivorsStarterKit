namespace SuperheroSurvivors.Combat;

/// Тег боя оружия: ближний или дальний. Поведение задаётся набором
/// характеристик, тег нужен для отдельной прокачки мили/ренджа
/// (StatType.MeleeDamage / RangedDamage) и синергий.
public enum AttackStyle
{
    Melee,
    Ranged,
}
