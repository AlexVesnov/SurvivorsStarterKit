using SuperheroSurvivors.Combat;

namespace SuperheroSurvivors.Core;

/// Конвейер урона героя (M8.2, карточки сущностей) — чистые функции,
/// юнит-тестируются. Порядок применения зафиксирован с владельцем 16.10:
/// флэт-шкала → % урону → % взрывного → крит → падения на отскоке/
/// пробивании (множители перемножаются — считают снаряды).
public static class HeroMath
{
    /// Итоговый крит: оружие × герой (например, 1,75 × 1,1 = 1,925).
    public static float CritMultiplier(float weaponMultiplier, float heroMultiplier)
        => System.Math.Max(weaponMultiplier, 0.01f) * heroMultiplier;

    /// Флэт-бонус за попадание по шкале урона оружия (DamageScale).
    public static float FlatBonusFor(DamageScale scale, float melee, float ranged,
        float elemental, float command) => scale switch
    {
        DamageScale.Melee => melee,
        DamageScale.Ranged => ranged,
        DamageScale.Elemental => elemental,
        _ => command,
    };

    /// Урон за попадание до крита и падений на траектории.
    /// pctDamage / pctExplosion — в долях (0.10 = +10 %).
    public static float AttackDamage(float baseAmount, float flat, float pctDamage,
        float pctExplosion, bool isExplosive)
        => (baseAmount + flat) * (1f + System.Math.Max(0f, pctDamage))
             * (isExplosive ? 1f + System.Math.Max(0f, pctExplosion) : 1f);

    /// Коэффициент скорости оружия для флэт-бонуса ВЫВЕДЕН (22.12,
    /// оружие-v2): вместо него — коэффициенты влияния ModDamage/
    /// ModAttackSpeed/ModRange в конфиге оружия.

    /// Порог добивания «Самосовершенствованием» (дизайн 4б, 1д): доля
    /// от базовых ОЗ = стату (1 ед. = 1 %), кап 20 % на обычных врагах.
    public static float ExecuteThresholdPercent(float selfImprovement)
        => System.Math.Clamp(selfImprovement * 0.01f, 0f, 0.20f);

    /// Длительность эффекта с учётом % продолжительности героя.
    public static float StatusDuration(float baseSec, float pctDuration)
        => baseSec * (1f + System.Math.Max(0f, pctDuration));

    /// Коэффициент флэт-бонуса дальности по типу оружия (решение
    /// владельца 16.10): ближний 0,5, дальний 1,0, призванные 0,75.
    public static float RangeCoeff(DamageScale scale) => scale switch
    {
        DamageScale.Melee => 0.5f,
        DamageScale.Command => 0.75f,
        _ => 1f,
    };

    /// Множитель дальности от % статов предметов/апгрейдов (доля,
    /// 0.15 = +15 %). Кламп 0,2: стопка штрафов не выключает оружие
    /// (баг плейтеста 18.10 — флэт-метры уводили дальность в ноль).
    public static float RangePercentMult(float pctRange)
        => System.Math.Max(0.2f, 1f + pctRange);

    /// Взрывное оружие — носитель DamageType Fire (гранатомёт «Кувалда»,
    /// ракетница «Залп»): на него действуют % взрывного урона/радиуса.
    public static bool IsExplosive(DamageType type) => type == DamageType.Fire;
}
