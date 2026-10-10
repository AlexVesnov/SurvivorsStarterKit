using Godot;
using SuperheroSurvivors.Core;

namespace SuperheroSurvivors.Combat;

/// Определение комбо — данные, не код (дизайн-документ): «способность X
/// по врагу со статусом Y → эффект Z». Один .tres на комбо; набор
/// определений собирает ComboCatalog. Задел под конструктор комбо
/// для игрока (M4+): новое комбо = новый ресурс, без кода.
[GlobalClass]
public partial class ComboDefinition : Resource
{
    [Export] public string DisplayName = "";

    /// Способность-триггер. Пустая строка = любая способность (например,
    /// казнь работает от любого попадания по оглушённому).
    [Export] public string TriggerAbilityId = "";

    /// Статус на враге, без которого комбо не срабатывает.
    [Export] public StatusType RequiredStatus { get; set; } = StatusType.Burning;

    /// Множитель урона триггер-способности по цели со статусом. 1 = без
    /// модификатора (тогда определение работает только на казнь/бонусы).
    [Export] public float DamageMultiplier { get; set; } = 1f;

    /// Съесть статус после срабатывания (детонация расходует поджог).
    [Export] public bool ConsumeStatus { get; set; }

    /// Казнь: цель со статусом умирает от любого попадания способности.
    /// Против элиты/боссов (M3) заменено на «доля макс. HP» — см. ExecuteEliteFraction.
    [Export] public bool ExecuteTarget { get; set; }

    /// Доля макс. HP, которую снимает казнь по элите/мини-боссу/боссу
    /// (Enemy.ComboPriority >= 10). Осознанно: стан + казнь не должны
    /// убивать босса мгновенно (решение дня 5, замена казни в M3).
    [Export] public float ExecuteEliteFraction { get; set; } = 0.15f;

    /// Максимум целей на одно срабатывание (0 = без лимита): множитель —
    /// на столько подожжённых, казнь — на столько оглушённых за каст.
    /// Способность перебирает цели по приоритету (Enemy.ComboPriority),
    /// поэтому лимит всегда съедают боссы/элиты первыми, орда — остаток.
    [Export] public int MaxTargets { get; set; } = 0;

    // Тайминг-поощрение (дизайн: «идеальное нажатие» в широком окне =
    // бонус, промах ничего не срывает). Окно в секундах, решается
    // ComboMath в физических тиках.
    [Export] public float WindowSec { get; set; } = 0f;        // 0 = без окна
    [Export] public float WindowAreaBonus { get; set; } = 0f;   // +доля к радиусу, 0.5 = +50%

    public bool Matches(string abilityId)
        => TriggerAbilityId.Length == 0 || TriggerAbilityId == abilityId;

    /// Множитель применяется, только если он вообще есть.
    public bool HasMultiplier => DamageMultiplier > 1f;

    /// Бонус площади настраивается, только если настроено окно.
    public bool HasWindowBonus => WindowSec > 0f && WindowAreaBonus > 0f;
}
