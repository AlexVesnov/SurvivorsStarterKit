using Godot;

/// Прок предмета — заглушка на шаг 2-4 (дизайн-предметы 7.2/7.5).
/// Поля (триггер, шанс, эффект) и подписка на шину GameEvents —
/// в подэтапе 2-7; шансы копий стекаются по PAP
/// (ItemMath.ProcChanceCombined). Массив Procs уже живёт в ItemConfig,
/// чтобы пул предметов (2-5) мог описывать проки без миграции ресурсов.
[GlobalClass]
public partial class ItemProc : Resource
{
}
