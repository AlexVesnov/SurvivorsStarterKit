using Godot;
using SuperheroSurvivors.Core;

namespace SuperheroSurvivors.Combat;

/// Конфигурация способности — один .tres на способность (M2).
/// Плоский набор характеристик, как в WeaponLevelData: ноль = «нет».
/// Задел под магазин M4 и прокачку способностей позже.
[GlobalClass]
public partial class AbilityConfig : Resource
{
    [Export] public string AbilityId = "";
    [Export] public string DisplayName = "";
    [Export] public DamageType DamageType { get; set; } = DamageType.Kinetic;
    [Export] public float CooldownSec { get; set; } = 4f;
    [Export] public float Damage { get; set; } = 0f;      // базовый урон по площади/пути
    [Export] public float Radius { get; set; } = 0f;      // AoE вокруг героя, м
    [Export] public float Distance { get; set; } = 0f;    // рывок: дистанция, м
    [Export] public float DurationSec { get; set; } = 0f; // рывок: время прохождения, с
    /// Эффект финишера короткой связки (M6.3, реестр 5.4): id — по WeaponId
    /// носителя (см. ComboEffects); числа эффекта — здесь, в данных.
    [Export] public string EffectId { get; set; } = "";
    [Export] public float EffectPercent { get; set; } = 0f;   // сила эффекта (0.1 = +/−10%)
    [Export] public float EffectDurationSec { get; set; } = 0f; // длительность эффекта, с
    [Export] public int EffectCount { get; set; } = 0;        // число повторов (ракеты, цепь)
    [Export] public float EffectRadius { get; set; } = 0f;    // радиус эффекта, м
    [Export] public Godot.Collections.Array<StatusApplicationSpec> StatusApplications { get; set; } = new();
}
