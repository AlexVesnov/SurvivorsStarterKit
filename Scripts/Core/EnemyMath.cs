namespace SuperheroSurvivors.Core;

/// Математика входящего урона врага (M8.3, карточки сущностей) —
/// чистые функции, юнит-тестируются. Порядок применения зафиксирован:
/// +% от Vulnerable/Marked → броня (единицы, таблица обратной
/// прогрессии) → резист к автоатакам (элиты/боссы, ScalingModel).
/// Все срезания мультипликативны — порядок брони/резиста на итог
/// не влияет, зафиксирован для читаемости отчётов урона.
public static class EnemyMath
{
    /// Сумма урона, которая реально снимется с HP врага.
    /// Броня режет весь входящий урон, включая DoT (горение):
    /// кусок меньше единицы при снятии целочисленного HP округлится
    /// вниз — толстая броня заметно глушит доки, это осознанно
    /// (ниша брони — элиты/боссы, решение владельца 16.10).
    public static float IncomingDamage(float amount, float vulnerablePct, float markedPct,
        int armorUnits, float autoAttackResist, bool isAbility)
    {
        // Vulnerable/Marked: +% урона от всех источников, ДО срезаний —
        // срезания считаются от уже раздутой суммы.
        float taken = amount * (1f + System.Math.Max(0f, vulnerablePct + markedPct));
        taken *= 1f - DefenseMath.ArmorReduction(armorUnits);
        if (!isAbility)
            taken *= 1f - System.Math.Clamp(autoAttackResist, 0f, 0.95f);
        return taken;
    }
}
