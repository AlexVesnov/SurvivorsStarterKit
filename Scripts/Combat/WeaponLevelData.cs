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

    // Отдельные сущности, которые раньше ошибочно смешивались со снарядами,
    // уроном и дальностью. Их исполнение подключается поэтапно; здесь —
    // строгий типизированный контракт данных без перегрузки общих полей.
    [Export] public int MaxCount;              // активных мин/турелей/дронов
    [Export] public int CommandBonus;          // собственный бонус Командования
    [Export] public float ExplosionDamageBonus;// доля к урону только взрыва
    [Export] public float GlobalRangeBonus;    // метры дальности всему оружию героя
    [Export] public bool OrbitMode;            // орбита включается только грейдом 2

    [Export] public float ShieldCapacity;
    [Export] public float ShieldRecoverySec;
    [Export] public float ShieldMeleeScale;
    [Export] public float ShieldAttackSpeedScale;
    [Export] public bool ShieldSlowEnabled;
    [Export] public float ShieldSlowPercent;
    [Export] public float ShieldSlowDurationSec;
    [Export] public bool ShieldBurstEnabled;
    [Export] public float ShieldBurstRadius;
    [Export] public float ShieldBurstDamageFraction;

    [Export] public float HealingAmount;
    [Export] public float HealingIntervalSec;
    [Export] public float PlacementCooldownSec;
    [Export] public float FirstPlacementDelaySec;
    [Export] public float ActivationDelaySec;
    [Export] public float LeashRange;
    [Export] public float LeashRangeMod;
    [Export] public float DisappearanceTimeoutSec;
    [Export] public float ContinuousFireSec;
    [Export] public float OverheatCooldownSec;
    [Export] public float BeamWidth;

    [Export] public bool EmpZoneEnabled;
    [Export] public float EmpZoneRadius;
    [Export] public float EmpZoneLifetimeSec;
    [Export] public float EmpZoneCooldownSec;
    [Export] public float EmpZoneDamageFraction;
    [Export] public float EmpZoneTickSec;
    [Export] public float EmpZoneSlowPercent;
    [Export] public float EmpZonePullMinSec;
    [Export] public float EmpZonePullMaxSec;

    [Export] public bool PlasmaArmorEnabled;
    [Export] public float ArmorBonus;
    [Export] public float ArmorEffectDurationSec;
    [Export] public bool PlasmaStripEnabled;
    [Export] public float PlasmaStripWidth;
    [Export] public float PlasmaStripLifetimeSec;
    [Export] public float PlasmaStripTickSec;
    [Export] public float PlasmaStripDamageFraction;

    [Export] public bool StunEnabled;
    [Export] public float StunIntervalSec;
    [Export] public float StunDurationSec;
    [Export] public bool ShrapnelEnabled;
    [Export] public float ShrapnelDamageFraction;
    [Export] public float ShrapnelCount;
    [Export] public bool DischargeEnabled;
    [Export] public float DischargeRadius;
    [Export] public float DischargeIntervalSec;
    [Export] public float DischargeDamageFraction;
    [Export] public float DischargeSlowPercent;
    [Export] public float DischargeSlowDurationSec;
    [Export] public bool TeslaNetworkEnabled;
    [Export] public float LinkRange;
    [Export] public float LinkDamagePerOther;
    [Export] public float LinkLightningDamageFraction;
    [Export] public bool RocketEnabled;
    [Export] public float RocketIntervalSec;
    [Export] public float RocketRadius;
    [Export] public float RocketDamageFraction;
    [Export] public bool BurningZoneEnabled;
    [Export] public float BurningZoneLifetimeSec;
    [Export] public float BurningZoneTickSec;
    [Export] public float BurningZoneDamageFraction;

    [Export] public Godot.Collections.Array<StatusApplicationSpec> StatusApplications = new();
    [Export] public string EvolvesTo = "";    // id конфига эволюции ("" = нет)

    /// Что даёт именно этот уровень — текст опции в витрине левел-апа.
    [Export] public string Note = "";
}
