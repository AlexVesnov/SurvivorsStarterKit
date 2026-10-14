using Godot;

namespace SuperheroSurvivors.Levels;

/// Задача «уничтожить маркированную цель» (M4): сильная элита с HP-баром —
/// «босс уровня» гейта. Цель спавнится не раньше TargetAtSec: задача обязана
/// занимать минимум ~2 минуты (решение владельца 10.10), иначе цепочка
/// превращается в забег по 40–60 секунд на уровень.
[GlobalClass]
public partial class KillTargetData : LevelObjectiveData
{
    /// Когда спавнить цель, секунды уровня.
    [Export] public float TargetAtSec { get; set; } = 150f;

    /// HP цели = уровень игрока × k (как мини-босс — VS-автобаланс).
    [Export] public float HpPerPlayerLevel { get; set; } = 40f;

    /// Урон цели = эта база + уровень игрока × k. База из данных задачи, а
    /// не префаба (плейтест M6.1: база босс-префаба 30 + k×уровень давала
    /// ~63/удар на 2-м уровне — ваншот при ~100 HP героя).
    [Export] public float BaseDamage { get; set; } = 15f;
    [Export] public float DamagePerPlayerLevel { get; set; } = 4f;

    /// Визуальная маркировка: масштаб и тонировка «золотая цель».
    [Export] public float Scale { get; set; } = 2f;
    [Export] public Color Tint { get; set; } = new(1f, 0.8f, 0.15f);

    public override LevelObjective Create(GameManager gameManager)
        => new KillTargetObjective(this, gameManager);
}
