using Godot;

namespace SuperheroSurvivors.Progression;

/// Базовые характеристики героя (M8.2, карточки сущностей) — один
/// .tres на героя, как WeaponConfig на тип оружия. Player переносит
/// значения в свой StatBlock при _Ready; модификаторы билда (левел-апы)
/// кладутся поверх баз. Новые герои = новый .tres + выбор перед забегом.
/// Список полей = карточка героя (docs/карточки/шаблон.md).
[GlobalClass]
public partial class HeroConfig : Resource
{
    [Export] public string HeroId { get; set; } = "";
    [Export] public string DisplayName { get; set; } = "";
    [Export] public string Symbol { get; set; } = "★";
    [Export] public string Concept { get; set; } = "";

    // ── Первичные ────────────────────────────────────────────────────────
    [Export] public float MaxHealth { get; set; } = 100f;
    /// Единицы брони → % снижения по таблице DefenseMath (кап 50 %).
    [Export] public float Armor { get; set; } = 2f;
    [Export] public float HealthRegen { get; set; } = 0f;   // HP за 1 с (дизайн v2.1)
    [Export] public float ShieldRegen { get; set; } = 0f;   // щит за 1 с (редкая механика)
    [Export] public float Dodge { get; set; } = 0f;         // доля, кап 0.8
    [Export] public float Lifesteal { get; set; } = 0f;     // доля урона → лечение
    [Export] public float MoveSpeed { get; set; } = 9f;     // м/с
    [Export] public float SpeedPercent { get; set; } = 0f;  // % к скорости
    [Export] public float ExperiencePercent { get; set; } = 0f;
    [Export] public float PickupRadius { get; set; } = 2.5f;
    [Export] public float DurationPercent { get; set; } = 0f;

    // ── Урон ─────────────────────────────────────────────────────────────
    [Export] public float Damage { get; set; } = 0f;        // % ко всему урону
    [Export] public float MeleeDamage { get; set; } = 0f;   // флэт за попадание
    [Export] public float RangedDamage { get; set; } = 0f;
    [Export] public float ElementalDamage { get; set; } = 0f;
    [Export] public float CommandDamage { get; set; } = 0f; // шкала «командование»
    [Export] public float AttackSpeed { get; set; } = 1f;   // множитель
    [Export] public float CritChance { get; set; } = 0f;
    [Export] public float CritMultiplier { get; set; } = 2f;
    [Export] public float RangeBonus { get; set; } = 0f;    // флэт, м
    [Export] public float ExplosionDamage { get; set; } = 0f;
    [Export] public float ExplosionRadius { get; set; } = 0f;
    [Export] public float KnockbackBonus { get; set; } = 0f;
    [Export] public float BounceBonus { get; set; } = 0f;
    [Export] public float PierceBonus { get; set; } = 0f;
    [Export] public float AreaScale { get; set; } = 1f;
    /// Самосовершенствование (дизайн 4б): редкость апгрейдов + добивание.
    [Export] public float SelfImprovement { get; set; } = 0f;
}
