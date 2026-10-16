using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using SuperheroSurvivors.Core;

/// Витрина левел-апа: 4 случайных различных варианта из пула.
/// Апгрейды оружий — данные: для каждого оружия героя опция «уровень N+1»
/// с текстом из конфига (Note уровня). Каждая опция имеет ПОТРЕБИТЕЛЯ —
/// не предлагаем то, что ничего не делает.
public static class UpgradePool
{
    public static List<LevelUpOption> Roll(Player player, int count)
    {
        var pool = BuildPool(player);
        var picked = new List<LevelUpOption>();
        while (picked.Count < count && pool.Count > 0)
        {
            int i = GD.RandRange(0, pool.Count - 1);
            picked.Add(pool[i]);
            pool.RemoveAt(i);
        }
        return picked;
    }

    private static List<LevelUpOption> BuildPool(Player player)
    {
        var options = new List<LevelUpOption>
        {
            // --- Статовые опции (потребители: Player, AutoWeapon, GoldCoin) ---
            StatOption(player, "Здоровье +25", "Максимальное здоровье +25 и мгновенное лечение на 25.",
                StatType.MaxHealth, additive: 25f, healAfter: 25f),
            // M8.2: броня — единицы под таблицу обратной прогрессии
            // (DefenseMath): 2 единицы ≈ −14 % получаемого урона.
            StatOption(player, "Броня +2", "Броня +2 единицы: заметно меньше урона от каждого удара.",
                StatType.Armor, additive: 2f),
            StatOption(player, "Скорость +8%", "Герой двигается на 8% быстрее.",
                StatType.MoveSpeed, multiplicative: 1.08f),
            // M8.2: Damage — % аддитивный (база 0, итог ×(1 + v));
            // мультипликатор при нулевой базе обнулил бы урон навсегда.
            StatOption(player, "Урон +10%", "Всё оружие наносит на 10% больше урона.",
                StatType.Damage, additive: 0.10f),
            StatOption(player, "Крит +5%", "Шанс критического удара +5%. Крит наносит двойной урон.",
                StatType.CritChance, additive: 0.05f),
            StatOption(player, "Радиус подбора +25%", "Монетки притягиваются с большего расстояния.",
                StatType.PickupRadius, multiplicative: 1.25f),
        };

        // --- Апгрейды оружий — из конфигов (потребитель: AutoWeapon.Upgrade) ---
        // M6.4: 4-й уровень без купленного тир-апа — мёртвая опция (гейт
        // 4 → 5), в витрину не попадает; тир-ап покупается в магазине.
        foreach (var weapon in player.GetChildren().OfType<AutoWeapon>())
        {
            if (weapon.Config == null || weapon.Level >= weapon.MaxLevel || weapon.NeedsTierUp) continue;

            var nextLevel = weapon.Config.Levels[weapon.Level]; // Level 1-based → индекс следующего
            bool isEvolution = weapon.Level + 1 >= weapon.MaxLevel
                               && !string.IsNullOrEmpty(nextLevel.EvolvesTo);
            // SlotLabel (M8.4): при дублях «Мясорубка (рука 1)»/«(рука 2)» —
            // экземпляры качаются раздельно, опции должны их различать.
            string title = isEvolution
                ? $"{weapon.Config.DisplayName} ({weapon.SlotLabel}): эволюция!"
                : $"{weapon.Config.DisplayName} ({weapon.SlotLabel}) — уровень {weapon.Level + 1}";
            string note = string.IsNullOrEmpty(nextLevel.Note)
                ? weapon.Config.Description
                : nextLevel.Note;

            var w = weapon;
            options.Add(new LevelUpOption(title, note, _ => w.Upgrade()));
        }

        return options;
    }

    private static LevelUpOption StatOption(Player player, string title, string description,
        StatType stat, float additive = 0f, float multiplicative = 1f, float healAfter = 0f)
        => new(title, description, _ =>
        {
            player.Stats.AddModifier(stat, new StatModifier(Guid.NewGuid().ToString("N")[..8], additive, multiplicative));
            if (healAfter > 0f) player.Heal(healAfter);
            GameManager.Instance.UpdateLifeBar();
        });
}
