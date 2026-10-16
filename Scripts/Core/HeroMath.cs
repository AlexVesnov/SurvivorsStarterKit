using SuperheroSurvivors.Combat;

namespace SuperheroSurvivors.Core;

/// Конвейер урона героя (M8.2, карточки сущностей) — чистые функции,
/// юнит-тестируются. Порядок применения зафиксирован с владельцем 16.10:
/// флэт-шкала → % урону → % взрывного → крит → падения на отскоке/
/// пробивании (множители перемножаются — считают снаряды).
public static class HeroMath
{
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

    /// Взрывное оружие — носитель DamageType Fire (гранатомёт «Кувалда»,
    /// ракетница «Залп»): на него действуют % взрывного урона/радиуса.
    public static bool IsExplosive(DamageType type) => type == DamageType.Fire;
}
