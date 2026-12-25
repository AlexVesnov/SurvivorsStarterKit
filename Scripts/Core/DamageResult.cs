namespace SuperheroSurvivors.Core;

/// Итог одного применения урона. Разделяет исходную базу, атакующие
/// модификаторы, защиту цели и фактически снятые HP. Не зависит от Godot.
public sealed class DamageResult
{
    public DamageInfo Info { get; }
    public float RequestedAmount { get; }
    public float OffensiveAmount { get; }
    public float AfterMitigation { get; }
    public float ActualHpRemoved { get; }
    public float Overkill { get; }
    public bool Killed { get; }
    public bool Ignored { get; }

    public string SourceId => Info.SourceId;
    public DamageType Type => Info.Type;
    public bool IsAbility => Info.IsAbility;
    public bool IsCrit => Info.IsCrit;
    public string CastId => Info.CastId;

    public DamageResult(DamageInfo info, float afterMitigation, float actualHpRemoved,
        float overkill, bool killed, bool ignored = false)
    {
        Info = info;
        RequestedAmount = info.RequestedAmount;
        OffensiveAmount = info.Amount;
        AfterMitigation = afterMitigation;
        ActualHpRemoved = actualHpRemoved;
        Overkill = overkill;
        Killed = killed;
        Ignored = ignored;
    }

    public static DamageResult IgnoredHit(DamageInfo info)
        => new(info, 0f, 0f, 0f, killed: false, ignored: true);
}

/// Чистая математика результата урона врага. Enemy только применяет его к HP
/// и публикует события; одинаковые правила доступны unit-тестам без сцены.
public static class EnemyDamageMath
{
    public static DamageResult Resolve(DamageInfo info, float hpBefore,
        float vulnerablePct, float markedPct, int armorUnits)
    {
        float hp = System.Math.Max(0f, hpBefore);
        if (hp <= 0f) return DamageResult.IgnoredHit(info);

        float afterMitigation;
        if (info.IsExecute)
        {
            // Типизированное добивание снимает остаток HP независимо от брони.
            afterMitigation = hp;
        }
        else
        {
            afterMitigation = System.Math.Max(0f, EnemyMath.IncomingDamage(
                info.Amount, vulnerablePct, markedPct, armorUnits, autoAttackResist: 0f, info.IsAbility));
            // Положительный прямой удар не исчезает из-за округления/брони.
            // Периодический урон остаётся дробным и суммируется в HP.
            if (!info.IsPeriodic && info.Amount > 0f)
                afterMitigation = System.Math.Max(1f, afterMitigation);
        }

        float actual = System.Math.Min(hp, afterMitigation);
        float overkill = System.Math.Max(0f, afterMitigation - hp);
        return new DamageResult(info, afterMitigation, actual, overkill, actual >= hp);
    }
}
