using System.Collections.Generic;
using Godot;

namespace SuperheroSurvivors.Core;

/// Специализации героя (решение владельца 25.11, расширено 16.12):
/// дешёвый способ размножить билды без новых 3D-моделей. Игрок выбирает
/// на экране героя, эффект — набор модификаторов StatBlock, применяемый
/// один раз при старте забега. Числа — финальные значения по специализациям
/// из документов/супергерои.xlsx (лист «Супергерои», 16.12); модификаторы
/// здесь — дельты от базовой строки «Сбалансированный», которая синхронизирована
/// с hero_*.tres (OMA и Ricochet синхронизированы 16.12).
public static class HeroSpec
{
    public class Spec
    {
        public string Name;
        public string Icon;      // эмодзи-символ строки специализации
        public string Desc;      // что даёт (плюсы и минусы)
        public (StatType stat, float add, float mul)[] Mods;
    }

    // ---------- One-Man-Army (база: ОЗ 50, броня 1, скорость 9) ----------

    public static readonly Spec[] OneManArmy =
    {
        new()
        {
            Name = "Сбалансированный", Icon = "★",
            Desc = "Чистая база платформы без профиля.",
            Mods = System.Array.Empty<(StatType, float, float)>(),
        },
        new()
        {
            Name = "Дальнобой", Icon = "🎯",
            Desc = "ОЗ 40, дальний урон +2 и дальность +10 %, " +
                   "мили −3, опыт −10 %, скорость −10 %.",
            Mods = new[]
            {
                (StatType.MaxHealth, -10f, 1f),
                (StatType.ExperiencePercent, -0.10f, 1f),
                (StatType.SpeedPercent, 0f, 0.90f),
                (StatType.MeleeDamage, -3f, 1f),
                (StatType.RangedDamage, 2f, 1f),
                (StatType.RangePercent, 0.10f, 1f),
            },
        },
        new()
        {
            Name = "Ближний контакт", Icon = "👊",
            Desc = "ОЗ 60, броня 2, мили +3 и скорость атаки +5 %, " +
                   "дальний урон −3, командование −3.",
            Mods = new[]
            {
                (StatType.MaxHealth, 10f, 1f),
                (StatType.Armor, 1f, 1f),
                (StatType.MeleeDamage, 3f, 1f),
                (StatType.RangedDamage, -3f, 1f),
                (StatType.CommandDamage, -3f, 1f),
                (StatType.AttackSpeed, 0f, 1.05f),
            },
        },
        new()
        {
            Name = "Техно", Icon = "⚡",
            Desc = "Без брони, стихийный урон +2, скорость −5 %.",
            Mods = new[]
            {
                (StatType.Armor, -1f, 1f),
                (StatType.SpeedPercent, 0f, 0.95f),
                (StatType.ElementalDamage, 2f, 1f),
            },
        },
        new()
        {
            Name = "Роботизация", Icon = "🤖",
            Desc = "Командование +2, дальность сбора 4 м.",
            Mods = new[]
            {
                (StatType.PickupRadius, 1.5f, 1f),
                (StatType.CommandDamage, 2f, 1f),
            },
        },
    };

    // ---------- Тарантул (база: ОЗ 35, уклонение 15 %, вампиризм 5 %, скорость 10) ----------

    public static readonly Spec[] Tarantul =
    {
        new()
        {
            Name = "Сбалансированный", Icon = "🕷",
            Desc = "Чистая база охотника без профиля.",
            Mods = System.Array.Empty<(StatType, float, float)>(),
        },
        new()
        {
            Name = "Хитин", Icon = "🛡",
            Desc = "ОЗ 45, броня 1, уклонение 25 %, мили +3, стихийный −2.",
            Mods = new[]
            {
                (StatType.MaxHealth, 10f, 1f),
                (StatType.Armor, 1f, 1f),
                (StatType.Dodge, 0.10f, 1f),
                (StatType.MeleeDamage, 3f, 1f),
                (StatType.ElementalDamage, -2f, 1f),
            },
        },
        new()
        {
            Name = "Паутина", Icon = "🕸",
            Desc = "Уклонение 20 %, стихийный урон +3, мили −3.",
            Mods = new[]
            {
                (StatType.Dodge, 0.05f, 1f),
                (StatType.MeleeDamage, -3f, 1f),
                (StatType.ElementalDamage, 3f, 1f),
            },
        },
        new()
        {
            Name = "Токсин", Icon = "☠",
            Desc = "Мили +2 и стихийный +2 (ядовитые доты), командование −3.",
            Mods = new[]
            {
                (StatType.MeleeDamage, 2f, 1f),
                (StatType.ElementalDamage, 2f, 1f),
                (StatType.CommandDamage, -3f, 1f),
            },
        },
        new()
        {
            Name = "Рой", Icon = "🐜",
            Desc = "Командование +3 (рой мехопаучков), мили −3.",
            Mods = new[]
            {
                (StatType.MeleeDamage, -3f, 1f),
                (StatType.CommandDamage, 3f, 1f),
            },
        },
    };

    // ---------- The Elementalist (база: ОЗ 35, скорость 8, флэты +2 по всем шкалам) ----------

    public static readonly Spec[] Elementalist =
    {
        new()
        {
            Name = "Сбалансированный", Icon = "✦",
            Desc = "Чистая база стеклянной пушки без профиля.",
            Mods = System.Array.Empty<(StatType, float, float)>(),
        },
        new()
        {
            Name = "Огонь", Icon = "🔥",
            Desc = "ОЗ 30, длительность эффектов +10 %, дальность +5 %, " +
                   "радиус взрыва +10 %; все флэт-уроны −1…−2.",
            Mods = new[]
            {
                (StatType.MaxHealth, -5f, 1f),
                (StatType.DurationPercent, 0.10f, 1f),
                (StatType.RangePercent, 0.05f, 1f),
                (StatType.ExplosionRadius, 0.10f, 1f),
                (StatType.MeleeDamage, -2f, 1f),
                (StatType.RangedDamage, -2f, 1f),
                (StatType.ElementalDamage, -1f, 1f),
                (StatType.CommandDamage, -2f, 1f),
            },
        },
        new()
        {
            Name = "Вода", Icon = "🌊",
            Desc = "ОЗ 40, броня 1; дальний урон и командование −2.",
            Mods = new[]
            {
                (StatType.MaxHealth, 5f, 1f),
                (StatType.Armor, 1f, 1f),
                (StatType.RangedDamage, -2f, 1f),
                (StatType.CommandDamage, -2f, 1f),
            },
        },
        new()
        {
            Name = "Земля", Icon = "⛰",
            Desc = "ОЗ 40, броня 2, командование +2; стихийный −2, скорость −5 %.",
            Mods = new[]
            {
                (StatType.MaxHealth, 5f, 1f),
                (StatType.Armor, 2f, 1f),
                (StatType.SpeedPercent, 0f, 0.95f),
                (StatType.ElementalDamage, -2f, 1f),
                (StatType.CommandDamage, 2f, 1f),
            },
        },
        new()
        {
            Name = "Воздух", Icon = "🌪",
            Desc = "ОЗ 30, без брони, уклонение +10 %, скорость +10 %, " +
                   "скорость атаки +10 %, стихийный +1.",
            Mods = new[]
            {
                (StatType.MaxHealth, -5f, 1f),
                (StatType.Armor, -1f, 1f),
                (StatType.Dodge, 0.10f, 1f),
                (StatType.SpeedPercent, 0f, 1.10f),
                (StatType.AttackSpeed, 0f, 1.10f),
                (StatType.ElementalDamage, 1f, 1f),
            },
        },
    };

    // ---------- Рикошет (база: ОЗ 40, реген 1, уклонение 5 %, крит 5 %, скорость 9) ----------

    public static readonly Spec[] Ricochet =
    {
        new()
        {
            Name = "Сбалансированный", Icon = "✚",
            Desc = "Чистая база наёмника без профиля.",
            Mods = System.Array.Empty<(StatType, float, float)>(),
        },
        new()
        {
            Name = "Мастер ближнего боя", Icon = "👊",
            Desc = "ОЗ 50, реген 2, мили +3, шанс крита 15 %, крит-урон ×2; " +
                   "дальний урон −1.",
            Mods = new[]
            {
                (StatType.MaxHealth, 10f, 1f),
                (StatType.HealthRegen, 1f, 1f),
                (StatType.MeleeDamage, 2f, 1f),
                (StatType.RangedDamage, -2f, 1f),
                (StatType.CritChance, 0.10f, 1f),
                (StatType.CritMultiplier, 0.5f, 1f),
            },
        },
        new()
        {
            Name = "Стрелок", Icon = "🎯",
            Desc = "ОЗ 30, дальний урон +3, шанс крита 10 %, дальность +5 %, " +
                   "пробивание +1; мили −1, скорость −5 %.",
            Mods = new[]
            {
                (StatType.MaxHealth, -10f, 1f),
                (StatType.SpeedPercent, 0f, 0.95f),
                (StatType.MeleeDamage, -2f, 1f),
                (StatType.RangedDamage, 2f, 1f),
                (StatType.CritChance, 0.05f, 1f),
                (StatType.RangePercent, 0.05f, 1f),
                (StatType.PierceBonus, 1f, 1f),
            },
        },
        new()
        {
            Name = "Ниндзя", Icon = "🥷",
            Desc = "Реген 2, уклонение 15 %, скорость +10 %, скорость атаки +10 %, " +
                   "мили +2, шанс крита 15 %; дальний урон −1.",
            Mods = new[]
            {
                (StatType.HealthRegen, 1f, 1f),
                (StatType.Dodge, 0.10f, 1f),
                (StatType.SpeedPercent, 0f, 1.10f),
                (StatType.AttackSpeed, 0f, 1.10f),
                (StatType.MeleeDamage, 1f, 1f),
                (StatType.RangedDamage, -2f, 1f),
                (StatType.CritChance, 0.10f, 1f),
            },
        },
    };

    /// Набор специализаций выбранного героя (HeroIndex из RunState:
    /// 0 OMA, 1 Тарантул, 2 Элементалист, 3 Рикошет).
    public static Spec[] For(int heroIndex) => heroIndex switch
    {
        1 => Tarantul,
        2 => Elementalist,
        3 => Ricochet,
        _ => OneManArmy,
    };

    public const string SourceId = "hero_spec";

    /// Применить выбранную специализацию к герою (один раз при старте
    /// забега). Модификаторы помечены SourceId — снимаются как группа.
    public static void Apply(Player player, int heroIndex, int specIndex)
    {
        var all = For(heroIndex);
        if (player == null || specIndex < 0 || specIndex >= all.Length) return;
        foreach (var (stat, add, mul) in all[specIndex].Mods)
            player.Stats.AddModifier(stat, new StatModifier(SourceId, add, mul));
    }
}
