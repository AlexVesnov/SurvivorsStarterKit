using System.Collections.Generic;
using Godot;

namespace SuperheroSurvivors.Core;

/// Специализации героя (решение владельца 25.11): дешёвый способ
/// размножить билды без новых 3D-моделей. Игрок выбирает на экране героя,
/// эффект — набор модификаторов StatBlock, применяемый один раз при старте
/// забега. Числа — из переписки 25.11 (черновик баланса).
public static class HeroSpec
{
    public class Spec
    {
        public string Name;
        public string Icon;      // эмодзи-символ строки специализации
        public string Desc;      // что даёт (плюсы и минусы)
        public (StatType stat, float add, float mul)[] Mods;
    }

    public static readonly Spec[] All =
    {
        new()
        {
            Name = "Сбалансированная", Icon = "⚖",
            Desc = "Без профиля: только +2 к броне.",
            Mods = new[] { (StatType.Armor, 2f, 1f) },
        },
        new()
        {
            Name = "Стрелковая", Icon = "🎯",
            Desc = "+1 к дальнему урону, +10 % к дальности атаки, " +
                   "−5 к ближнему урону, −10 % к скорости передвижения.",
            Mods = new[]
            {
                (StatType.RangedDamage, 1f, 1f),
                (StatType.RangePercent, 0f, 1.10f),
                (StatType.MeleeDamage, -5f, 1f),
                (StatType.SpeedPercent, 0f, 0.90f),
            },
        },
        new()
        {
            Name = "Ближний бой", Icon = "👊",
            Desc = "+2 к ближнему урону, +1 к броне, +5 % к скорости атаки, " +
                   "−3 к дальнему урону, −3 к командованию.",
            Mods = new[]
            {
                (StatType.MeleeDamage, 2f, 1f),
                (StatType.Armor, 1f, 1f),
                (StatType.AttackSpeed, 0f, 1.05f),
                (StatType.RangedDamage, -3f, 1f),
                (StatType.CommandDamage, -3f, 1f),
            },
        },
        new()
        {
            Name = "Технологичная", Icon = "⚡",
            Desc = "+3 к стихийному урону, +1 к регенерации, " +
                   "−2 к броне, −5 % к скорости передвижения.",
            Mods = new[]
            {
                (StatType.ElementalDamage, 3f, 1f),
                (StatType.HealthRegen, 1f, 1f),
                (StatType.Armor, -2f, 1f),
                (StatType.SpeedPercent, 0f, 0.95f),
            },
        },
    };

    public const string SourceId = "hero_spec";

    /// Применить выбранную специализацию к герою (один раз при старте
    /// забега). Модификаторы помечены SourceId — снимаются как группа.
    public static void Apply(Player player, int specIndex)
    {
        if (player == null || specIndex < 0 || specIndex >= All.Length) return;
        foreach (var (stat, add, mul) in All[specIndex].Mods)
            player.Stats.AddModifier(stat, new StatModifier(SourceId, add, mul));
    }
}
