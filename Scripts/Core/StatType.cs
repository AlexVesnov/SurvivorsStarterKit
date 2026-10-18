namespace SuperheroSurvivors.Core;

public enum StatType
{
    MaxHealth,
    Armor,           // единицы брони → % снижения по таблице DefenseMath
    MoveSpeed,       // абсолютная скорость, м/с (база — конфиг героя)
    SpeedPercent,    // M8.2: % к скорости (итог = MoveSpeed × (1 + %))
    Damage,          // % ко всему урону героя (0.10 = +10 %; итог × (1 + v))
    MeleeDamage,     // M8.2: флэт-бонус за попадание (был множителем до M8.2)
    RangedDamage,    // M8.2: флэт-бонус за попадание
    ElementalDamage, // M8.2: флэт-бонус шкалы «стихийный»
    CommandDamage,   // M8.2: флэт-бонус шкалы «командование» (призванные юниты)
    AttackSpeed,     // глобальный множитель скорости атаки
    CritChance,
    CritMultiplier,
    HealthRegen,     // M8.2: HP за 5 секунд
    ShieldRegen,     // M8.2: щит за 5 секунд (пул щита — редкая механика орудий)
    Dodge,           // M8.2: % уклонения; кап 80 % (DefenseMath.EffectiveDodge)
    Lifesteal,       // M8.2: % урона героя → лечение (личный урон, не юниты)
    ExperiencePercent, // M8.2: % к получаемому опыту
    PickupRadius,
    AreaScale,       // радиус эффектов способностей и оружий
    DurationPercent, // M8.2: % к длительности эффектов (статусы, горение)
    RangeBonus,      // M8.2: флэт-бонус дальности атаки, м (коэфф. по типу)
    ExplosionDamage, // M8.2: % к урону взрывного оружия (DamageType Fire)
    ExplosionRadius, // M8.2: % к радиусу взрывного оружия
    KnockbackBonus,  // M8.2: флэт-бонус отталкивания, м
    BounceBonus,     // M8.2: + переходов отскока снаряда
    PierceBonus,     // M8.2: + пробиваемых целей (и бронебойность)
    SelfImprovement, // M9.1а (дизайн 4б): редкость апгрейдов + добивание (1д)
    // Процент к дальности атаки (0.15 = +15 %; итог × (1 + v), кламп 20 %
    // в AutoWeapon.EffectiveRange). Штрафы дальности предметов — ТОЛЬКО в
    // этой стате: флэт-метры уводили дальность в ноль/минус и оружие
    // молчало (баг плейтеста 18.10 — владелец). Порядок в enum не менять:
    // ординалы зашиты в .tres ресурсах.
    RangePercent,
}
