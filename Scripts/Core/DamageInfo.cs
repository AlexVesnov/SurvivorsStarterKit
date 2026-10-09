using System.Collections.Generic;

namespace SuperheroSurvivors.Core;

/// Урон всегда передаётся как DamageInfo, никогда голым числом.
/// База для статусов, комбо-детектора и аналитики: у каждого попадания
/// есть источник, тип и флаг «способность или авто-оружие».
/// Класс намеренно без зависимостей от Godot — тестируется юнит-тестами.
public class DamageInfo
{
    private static readonly IReadOnlyList<StatusApplication> NoStatuses = new List<StatusApplication>();

    public float Amount { get; }
    public string SourceId { get; }
    public DamageType Type { get; }
    public bool IsAbility { get; }
    public bool IsCrit { get; }

    /// Идентификатор каста способности: все попадания одного применения
    /// (AoE по 20 врагам) несут один CastId. Нужен комбо-системе, чтобы
    /// лимиты целей (казнь — N за каст) работали на весь каст, а не на
    /// каждое попадание отдельно. Пусто — не способность / без каста.
    public string CastId { get; }

    /// Заявки на статусы, которые оружие клеит к этому удару.
    /// Пустой список — перебор в _PhysicsProcess не выделяет память.
    public IReadOnlyList<StatusApplication> Statuses { get; }

    private DamageInfo(float amount, string sourceId, DamageType type, bool isAbility, bool isCrit,
        IReadOnlyList<StatusApplication> statuses, string castId = "")
    {
        Amount = amount;
        SourceId = sourceId;
        Type = type;
        IsAbility = isAbility;
        IsCrit = isCrit;
        Statuses = statuses ?? NoStatuses;
        CastId = castId;
    }

    public static DamageInfo Auto(string sourceId, float amount, DamageType type)
        => new(amount, sourceId, type, isAbility: false, isCrit: false, statuses: null);

    public static DamageInfo Ability(string sourceId, float amount, DamageType type, string castId = "")
        => new(amount, sourceId, type, isAbility: true, isCrit: false, statuses: null, castId);

    public DamageInfo WithAmount(float newAmount) => new(newAmount, SourceId, Type, IsAbility, IsCrit, Statuses, CastId);

    public DamageInfo AsCrit() => new(Amount, SourceId, Type, IsAbility, isCrit: true, Statuses, CastId);

    public DamageInfo WithStatuses(IReadOnlyList<StatusApplication> statuses)
        => new(Amount, SourceId, Type, IsAbility, IsCrit, statuses, CastId);
}
