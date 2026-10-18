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

    /// Коэффициент скорости оружия для флэт-бонуса (дизайн v2.1, 1г):
    /// быстрые оружия получают меньше от «+N к урону» — иначе скорострельное
    /// оружие с флэтом обгоняет медленное в разы (плейтест-аргументация
    /// владельца 17.10; пример из Brotato: SMG получает меньше, чем пистолет).
    /// sqrt от базового кулдауна (сек), кламп 0,4–1,0: кулдаун ≥ 1 с —
    /// полный флэт, 0,16 с и быстрее — нижний кламп 0,4.
    public static float FlatDamageSpeedCoeff(float baseCooldownSec)
        => System.Math.Clamp(System.MathF.Sqrt(System.MathF.Max(baseCooldownSec, 0f)), 0.4f, 1.0f);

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
