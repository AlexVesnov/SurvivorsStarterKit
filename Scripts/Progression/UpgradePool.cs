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

    // ── Статовые опции: тиры по уровню героя (M9.1) ─────────────────────
    // Тиров 3 (кривая XP даёт ~10–15 уровней за забег); пороги —
    // тир II с 4-го уровня, III с 8-го. Детерминировано, без Luck.
    private static readonly int[] TierThresholds = { 4, 8 };

    private static List<LevelUpOption> BuildPool(Player player)
    {
        int heroLevel = GameManager.Instance?.HeroLevel ?? 1;
        int tier = UpgradeMath.TierForLevel(heroLevel, TierThresholds);
        string tierMark = $" · тир {tier}";
        float hp = UpgradeMath.TierValue(new[] { 15f, 25f, 40f }, tier);
        float armor = UpgradeMath.TierValue(new[] { 1f, 2f, 3f }, tier);
        float speedPct = UpgradeMath.TierValue(new[] { 0.05f, 0.08f, 0.12f }, tier);
        float dmgPct = UpgradeMath.TierValue(new[] { 0.06f, 0.10f, 0.16f }, tier);
        float critPct = UpgradeMath.TierValue(new[] { 0.03f, 0.05f, 0.08f }, tier);
        float pickupPct = UpgradeMath.TierValue(new[] { 0.15f, 0.25f, 0.40f }, tier);

        var options = new List<LevelUpOption>
        {
            StatOption(player, $"Здоровье +{hp:0}{tierMark}",
                $"Максимальное здоровье +{hp:0} и мгновенное лечение на {hp:0}.",
                StatType.MaxHealth, additive: hp, healAfter: hp),
            // M8.2: броня — единицы под таблицу обратной прогрессии
            // (DefenseMath): 2 единицы ≈ −14 % получаемого урона, кап 50 %.
            StatOption(player, $"Броня +{armor:0}{tierMark}",
                $"Броня +{armor:0} ед.: меньше урона от каждого удара (таблица, кап 50 %).",
                StatType.Armor, additive: armor),
            StatOption(player, $"Скорость +{speedPct * 100f:0}%{tierMark}",
                $"Герой двигается на {speedPct * 100f:0}% быстрее.",
                StatType.MoveSpeed, multiplicative: 1f + speedPct),
            // M8.2: Damage — % аддитивный (база 0, итог ×(1 + v));
            // мультипликатор при нулевой базе обнулил бы урон навсегда.
            StatOption(player, $"Урон +{dmgPct * 100f:0}%{tierMark}",
                $"Всё оружие наносит на {dmgPct * 100f:0}% больше урона.",
                StatType.Damage, additive: dmgPct),
            StatOption(player, $"Крит +{critPct * 100f:0}%{tierMark}",
                $"Шанс критического удара +{critPct * 100f:0}%. Крит наносит ×2 урона.",
                StatType.CritChance, additive: critPct),
            StatOption(player, $"Радиус подбора +{pickupPct * 100f:0}%{tierMark}",
                "Монетки притягиваются с большего расстояния.",
                StatType.PickupRadius, multiplicative: 1f + pickupPct),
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
