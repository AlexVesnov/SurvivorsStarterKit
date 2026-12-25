using System.Collections.Generic;

namespace SuperheroSurvivors.Core;

/// Урон всегда передаётся как DamageInfo, никогда голым числом.
/// База для статусов, комбо-детектора и аналитики: у каждого попадания
/// есть источник, тип и флаг «способность или авто-оружие».
/// Класс намеренно без зависимостей от Godot — тестируется юнит-тестами.
public class DamageInfo
{
    private static readonly IReadOnlyList<StatusApplication> NoStatuses = new List<StatusApplication>();

    /// Исходная база до крита и внешних фильтров; WithAmount её сохраняет.
    public float RequestedAmount { get; }
    /// Текущая атакующая сумма после крита и pre-damage фильтров.
    public float Amount { get; }
    public string SourceId { get; }
    public string InstanceId { get; }
    public DamageType Type { get; }
    public bool IsAbility { get; }
    public bool IsCrit { get; }
    /// Периодический DoT: дробный урон без минимума 1 за тик.
    public bool IsPeriodic { get; }
    /// Явное добивание обычной цели: снимает фактический остаток HP после защиты.
    public bool IsExecute { get; }

    /// Идентификатор каста способности: все попадания одного применения
    /// (AoE по 20 врагам) несут один CastId. Нужен комбо-системе, чтобы
    /// лимиты целей (казнь — N за каст) работали на весь каст, а не на
    /// каждое попадание отдельно. Пусто — не способность / без каста.
    public string CastId { get; }

    /// Заявки на статусы, которые оружие клеит к этому удару.
    /// Пустой список — перебор в _PhysicsProcess не выделяет память.
    public IReadOnlyList<StatusApplication> Statuses { get; }

    private DamageInfo(float requestedAmount, float amount, string sourceId, string instanceId,
        DamageType type, bool isAbility, bool isCrit, bool isPeriodic, bool isExecute,
        IReadOnlyList<StatusApplication> statuses, string castId = "")
    {
        RequestedAmount = requestedAmount;
        Amount = amount;
        SourceId = sourceId;
        InstanceId = instanceId ?? "";
        Type = type;
        IsAbility = isAbility;
        IsCrit = isCrit;
        IsPeriodic = isPeriodic;
        IsExecute = isExecute;
        Statuses = statuses ?? NoStatuses;
        CastId = castId;
    }

    public static DamageInfo Auto(string sourceId, float amount, DamageType type)
        => new(amount, amount, sourceId, "", type, false, false, false, false, null);

    public static DamageInfo Ability(string sourceId, float amount, DamageType type, string castId = "")
        => new(amount, amount, sourceId, "", type, true, false, false, false, null, castId);

    public DamageInfo WithAmount(float newAmount)
        => new(RequestedAmount, newAmount, SourceId, InstanceId, Type, IsAbility, IsCrit, IsPeriodic, IsExecute, Statuses, CastId);

    public DamageInfo AsCrit()
        => new(RequestedAmount, Amount, SourceId, InstanceId, Type, IsAbility, true, IsPeriodic, IsExecute, Statuses, CastId);

    public DamageInfo AsPeriodic()
        => new(RequestedAmount, Amount, SourceId, InstanceId, Type, IsAbility, IsCrit, true, IsExecute, Statuses, CastId);

    public DamageInfo AsExecute()
        => new(RequestedAmount, Amount, SourceId, InstanceId, Type, IsAbility, IsCrit, IsPeriodic, true, Statuses, CastId);

    public DamageInfo WithInstance(string instanceId)
        => new(RequestedAmount, Amount, SourceId, instanceId, Type, IsAbility, IsCrit, IsPeriodic, IsExecute, Statuses, CastId);

    public DamageInfo WithCast(string castId)
        => new(RequestedAmount, Amount, SourceId, InstanceId, Type, IsAbility, IsCrit, IsPeriodic, IsExecute, Statuses, castId);

    public DamageInfo WithStatuses(IReadOnlyList<StatusApplication> statuses)
        => new(RequestedAmount, Amount, SourceId, InstanceId, Type, IsAbility, IsCrit, IsPeriodic, IsExecute, statuses, CastId);
}
