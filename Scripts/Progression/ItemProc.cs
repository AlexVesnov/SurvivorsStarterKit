using Godot;
using SuperheroSurvivors.Core;

/// Прок предмета (шаг 2-7, дизайн-предметы 7.5): триггер на шине
/// GameEvents + шанс за копию + эффект с параметрами. Шансы копий
/// одного предмета стекаются по PAP (ItemMath.ProcChanceCombined).
/// Массив Procs живёт в ItemConfig с шага 2-4 — ресурсы миграции
/// не потребовали.
[GlobalClass]
public partial class ItemProc : Resource
{
    [Export] public ItemProcTrigger Trigger { get; set; }
    [Export] public float Chance { get; set; } = 0.5f;  // за одну копию, 0..1
    [Export] public ItemProcEffect Effect { get; set; }
    [Export] public float Param1 { get; set; }  // HealSelf: ОЗ; Explosion: урон
    [Export] public float Param2 { get; set; }  // Explosion: радиус вокруг героя
    /// Доля макс. ОЗ: прок срабатывает, только если здоровье НИЖЕ порога
    /// (>0 включает проверку; 0 = без условия). Для «Последнего шанса».
    [Export] public float HealthBelow { get; set; }
    /// Один раз за уровень: повторный срабатывание запрещён до
    /// LevelStarted. Сброс флага — в обработчике OnLevelStart.
    [Export] public bool OncePerLevel { get; set; }
}
