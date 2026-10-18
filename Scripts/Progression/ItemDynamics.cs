using System;
using System.Linq;
using SuperheroSurvivors.Core;
using SuperheroSurvivors.Combat;

/// Динамические предметы (шаг 2-5): эффекты, которые нельзя выразить
/// статичным StatModifier — пересчитываются на 1-с тике игрока (там же,
/// где реген). Модификаторы кладутся со СТАБИЛЬНЫМИ SourceId
/// (`itemdyn:<kind>`): каждый тик старое значение снимается и кладётся
/// свежее — урон/скорость всегда от текущего состояния боя. Между
/// уровнями динамические модификаторы переживают перенос через RunState
/// как обычные модификаторы (снимутся первым же тиком и пересчитаются).
public static class ItemDynamics
{
    public const string SourcePrefix = "itemdyn:";

    /// Пересчёт всех динамических эффектов по купленным копиям
    /// (RunState.ItemCopies × каталог магазина). Вызывается из Player.
    public static void Refresh(Player player)
    {
        var stats = player.Stats;
        Clear(stats);

        var catalog = GameManager.Instance?.Shop?.ItemCatalog;
        if (catalog == null || RunState.ItemCopies.Count == 0) return;

        int enemies = GameManager.Instance?.EnemyManagerRef?.Enemies.Count ?? 0;
        int distinctWeapons = player.GetChildren().OfType<AutoWeapon>()
            .Select(w => w.WeaponId).Distinct().Count();

        foreach (var config in catalog)
        {
            if (config == null || config.Dynamic == ItemDynamic.None) continue;
            if (!RunState.ItemCopies.TryGetValue(config.ItemId, out int copies) || copies <= 0) continue;

            switch (config.Dynamic)
            {
                case ItemDynamic.MomentumDamage:
                    // «Накопитель момента»: +1 % урона за каждые 5 ед. отброса.
                    SetAdditive(stats, StatType.Damage, "momentum",
                        stats.Final(StatType.KnockbackBonus) / 5f * 0.01f * copies);
                    break;
                case ItemDynamic.CommandDamageScale:
                    // «Тактический гений»: +1 % урона за каждые 4 ед. командования.
                    SetAdditive(stats, StatType.Damage, "tactician",
                        stats.Final(StatType.CommandDamage) / 4f * 0.01f * copies);
                    break;
                case ItemDynamic.EnemyAttackSpeed:
                    // «Центр внимания»: +1 % ск. атаки за каждых 10 живых врагов.
                    SetAdditive(stats, StatType.AttackSpeed, "center",
                        (enemies / 10) * 0.01f * copies);
                    break;
                case ItemDynamic.WeaponAttackSpeedPenalty:
                    // «Абсолютная концентрация»: −3 % ск. атаки за разное оружие.
                    SetAdditive(stats, StatType.AttackSpeed, "focus",
                        -0.03f * distinctWeapons * copies);
                    break;
                case ItemDynamic.SelfDot:
                    // «Хищный инстинкт»: 1 урон/с себе за копию, без неуязвимости.
                    player.SelfDamageNoInvuln(1f * copies);
                    break;
                case ItemDynamic.FreezeHealth:
                    // «Железная воля»: текущие ОЗ зафиксированы.
                    player.HealthFrozen = true;
                    break;
            }
        }
    }

    /// Снять все динамические модификаторы (перед перекладкой свежих).
    public static void Clear(StatBlock stats)
    {
        stats.RemoveModifiersFrom(SourcePrefix + "momentum");
        stats.RemoveModifiersFrom(SourcePrefix + "tactician");
        stats.RemoveModifiersFrom(SourcePrefix + "center");
        stats.RemoveModifiersFrom(SourcePrefix + "focus");
    }

    private static void SetAdditive(StatBlock stats, StatType stat, string kind, float value)
    {
        if (Math.Abs(value) < 1e-6f) return;
        stats.AddModifier(stat, new StatModifier(SourcePrefix + kind, value, 1f));
    }
}
