using Godot;
using SuperheroSurvivors.Core;

namespace SuperheroSurvivors.Combat;

/// Характеристики одного уровня оружия. Плоский набор: ноль (или единица
/// у CritMultiplier) означает «у этого оружия этого нет». Прогрессия —
/// добавление механик уровнями, не «+1 к урону».
[GlobalClass]
public partial class WeaponLevelData : Resource
{
    [Export] public float Damage = 1f;
    [Export] public float CooldownSec = 1f;   // итог = база / AttackSpeed героя
    [Export] public float AttackRange = 10f;  // дистанция поиска цели
    [Export] public float AreaRadius;         // зона поражения; × AreaScale героя
    [Export] public int Amount = 1;           // снарядов/ударов/сфер за атаку
    [Export] public float ProjectileSpeed;    // снарядные
    [Export] public float Lifetime = 3f;      // жизнь снаряда/зоны
    [Export] public float CritChanceBonus;    // + к CritChance героя
    [Export] public float CritMultiplier = 1f; // × к CritMultiplier героя
    [Export] public float LifestealPercent;   // доля урона, уходящая в лечение
    [Export] public float Knockback;          // импульс отталкивания
    [Export] public int Pierce;               // скольких врагов пробивает снаряд
    [Export] public float PierceDamageFalloff = 1f; // множ. урона за пробитую цель
                                              // (1 = без падения; слито с бронебойностью — пробивание снижает и броню)
    [Export] public int Bounces;              // переходов к следующей цели
    [Export] public float SeekRadius;         // радиус поиска цели отскока; × AreaScale
    [Export] public float DamageFalloff = 1f; // множитель урона за прыжок цепи
    [Export] public float FalloffFloor = 0.5f; // нижняя граница падения
    [Export] public float OrbitSpeed;         // сферы: скорость вращения
    [Export] public float TickInterval;       // зоновые: тик урона (0 = не нужен)
    [Export] public float ArcAngle = 100f;    // мили: сектор удара, градусы
    [Export] public Godot.Collections.Array<StatusApplicationSpec> StatusApplications = new();
    [Export] public string EvolvesTo = "";    // id конфига эволюции ("" = нет)

    /// Что даёт именно этот уровень — текст опции в витрине левел-апа.
    [Export] public string Note = "";
}
