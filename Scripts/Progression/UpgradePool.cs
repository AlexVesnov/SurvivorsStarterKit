using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using SuperheroSurvivors.Core;

/// Витрина левел-апа (M9.1а, дизайн v2.1): 4 опции. Статовые опции имеют
/// РАНГ РЕДКОСТИ (зелёный/синий/фиолетовый/оранжевый) — таблица 20×4 по
/// уровню забега, правило жалости, сдвиг ступенью сложности и статом
/// «Самосовершенствование». Цвет = только редкость (ветка оружия — иконкой).
/// Апгрейды оружий — безранговые (ранги оружейных улучшений придут в сундуках, 1е).
/// Пул шкал — дизайн v2.1 (16 характеристик): регенерация ОЗ/щита — «в
/// секунду», тик восстановления 1 с (1б). Опции щита гейтятся наличием
/// щита у героя (редкая механика). Фильтра по шкалам урона НЕТ — задача
/// игрока (принцип Brotato).
public static class UpgradePool
{
    public static List<LevelUpOption> Roll(Player player, int count)
    {
        // Ось — уровень ЗАБЕГА (1–20 = индекс цепочки + 1), НЕ уровень
        // героя: тиры M9.1 по уровню героя заменены решением 17.10.
        int runLevel = RunState.LevelIndex + 1;
        int difficulty = GameManager.Instance?.Scaling?.DifficultyIndex ?? 0;
        float selfImp = player.Stats.Final(StatType.SelfImprovement);
        int effectiveLevel = RarityMath.EffectiveRunLevel(runLevel, difficulty, selfImp);
        var ranks = RarityMath.RollRanks(effectiveLevel, count, () => GD.Randf());

        var candidates = BuildCandidates(player);
        var picked = PickWeightedDistinct(candidates, count);

        // Ранги по очереди достаются только статовым опциям.
        var options = new List<LevelUpOption>(picked.Count);
        int rankIndex = 0;
        foreach (var candidate in picked)
        {
            RarityRank? rank = candidate is StatCandidate ? ranks[Math.Min(rankIndex++, ranks.Length - 1)] : null;
            options.Add(candidate.Build(rank));
        }
        return options;
    }

    // ── Статовые опции: шкалы по рангам (дизайн v2.1) ────────────────────
    private sealed class StatDef
    {
        public string Name;           // «Здоровье»
        public string Desc;           // описание (value подставляется при сборке)
        public StatType Stat;
        public float[] Values;        // зелёный…оранжевый; короткие шкалы клампятся
        public bool Percent;          // вывод ×100 %
        public bool Multiplicative;   // модификатор (1 + v) вместо аддитивного
        public bool HealOnTake;       // мгновенное лечение на величину бонуса
        public Func<Player, bool> Available; // фильтр (броня у капа и т.п.)
        public float Weight = 1f;     // «Самосовершенствование» ×0,5 (дизайн 4б)
    }

    private static readonly StatDef[] StatDefs =
    {
        new() { Name = "Здоровье", Stat = StatType.MaxHealth, Values = new[] { 10f, 15f, 20f, 30f },
                HealOnTake = true,
                Desc = "Максимальное здоровье +{0} и мгновенное лечение на {0}." },
        new() { Name = "Броня", Stat = StatType.Armor, Values = new[] { 1f, 2f, 3f },
                Available = p => DefenseMath.ArmorReduction((int)p.Stats.Final(StatType.Armor)) < 0.5f,
                Desc = "Броня +{0} ед.: меньше урона от каждого удара (таблица, кап 50 %)." },
        new() { Name = "Скорость", Stat = StatType.SpeedPercent, Values = new[] { 0.02f, 0.03f, 0.05f, 0.08f },
                Percent = true, Multiplicative = true,
                Desc = "Герой двигается на {0} быстрее." },
        new() { Name = "Урон", Stat = StatType.Damage, Values = new[] { 0.04f, 0.06f, 0.10f, 0.16f },
                Percent = true,
                Desc = "Всё оружие наносит на {0} больше урона." },
        new() { Name = "Крит", Stat = StatType.CritChance, Values = new[] { 0.03f, 0.05f, 0.07f, 0.10f },
                Percent = true,
                Desc = "Шанс критического удара +{0}. Крит наносит ×2 урона." },
        new() { Name = "Дальность сбора", Stat = StatType.PickupRadius, Values = new[] { 0.10f, 0.15f, 0.20f, 0.30f },
                Percent = true, Multiplicative = true,
                Desc = "Монетки и сундуки притягиваются с большего расстояния (+{0})." },
        // 1б: тик регенерации 1 с (Player) — значения честные.
        new() { Name = "Регенерация", Stat = StatType.HealthRegen, Values = new[] { 1f, 2f, 3f, 5f },
                Desc = "Восстановление здоровья +{0} ОЗ каждую секунду." },
        // Дизайн v2.1: щит — редкая механика; опция живёт только когда у
        // героя есть щит (базово или от предметов/оружия).
        new() { Name = "Восстановление щита", Stat = StatType.ShieldRegen, Values = new[] { 4f, 6f, 8f, 12f },
                Available = p => p.Stats.Final(StatType.ShieldRegen) > 0f || p.ShieldPoints > 0f,
                Desc = "Щит восстанавливается на {0} каждую секунду (до величины заряда)." },
        new() { Name = "Уклонение", Stat = StatType.Dodge, Values = new[] { 0.03f, 0.05f, 0.07f, 0.10f },
                Percent = true,
                Desc = "Шанс полностью увернуться от атаки +{0} (кап 80 %)." },
        new() { Name = "Кража жизни", Stat = StatType.Lifesteal, Values = new[] { 0.01f, 0.02f, 0.03f, 0.05f },
                Percent = true,
                Desc = "{0} нанесённого личного урона возвращается здоровьем." },
        new() { Name = "Скорость атаки", Stat = StatType.AttackSpeed, Values = new[] { 0.05f, 0.10f, 0.15f, 0.25f },
                Percent = true, Multiplicative = true,
                Desc = "Всё оружие атакует на {0} чаще." },
        new() { Name = "Дальность атаки", Stat = StatType.RangeBonus, Values = new[] { 6f, 10f, 16f, 24f },
                Desc = "Дальность атаки всего оружия +{0} м (множитель по типу оружия)." },
        new() { Name = "Урон ближнего боя", Stat = StatType.MeleeDamage, Values = new[] { 3f, 5f, 8f, 12f },
                Desc = "+{0} к урону за попадание оружием ближнего боя." },
        new() { Name = "Урон дальнего боя", Stat = StatType.RangedDamage, Values = new[] { 2f, 3f, 5f, 8f },
                Desc = "+{0} к урону за попадание оружием дальнего боя." },
        new() { Name = "Стихийный урон", Stat = StatType.ElementalDamage, Values = new[] { 2f, 3f, 5f, 8f },
                Desc = "+{0} к стихийному урону за попадание." },
        new() { Name = "Командование", Stat = StatType.CommandDamage, Values = new[] { 2f, 3f, 5f, 8f },
                Desc = "+{0} к урону призванных боевых единиц (шкала «командование»)." },
        // Дизайн 4б: стат редкости; вес ×0,5 — иначе сам себя разгонит.
        new() { Name = "Самосовершенствование", Stat = StatType.SelfImprovement, Values = new[] { 1f, 2f, 3f, 5f },
                Weight = 0.5f,
                Desc = "+{0} к «Самосовершенствованию»: более редкие апгрейды в витринах." },
    };

    private abstract class Candidate
    {
        public float Weight;
        public abstract LevelUpOption Build(RarityRank? rank);
    }

    private sealed class StatCandidate : Candidate
    {
        private readonly Player _player;
        private readonly StatDef _def;

        public StatCandidate(Player player, StatDef def)
        {
            _player = player;
            _def = def;
            Weight = def.Weight;
        }

        public override LevelUpOption Build(RarityRank? rank)
        {
            float value = RarityMath.RankValue(_def.Values, rank ?? RarityRank.Green);
            string shown = _def.Percent ? $"{value * 100f:0}%" : $"{value:0}";
            string rankSuffix = rank.HasValue ? $" · {RankName(rank.Value)}" : "";
            var def = _def;
            var player = _player;
            return new LevelUpOption(
                $"{def.Name} +{shown}{rankSuffix}",
                string.Format(def.Desc, shown),
                p =>
                {
                    p.Stats.AddModifier(def.Stat, new StatModifier(
                        Guid.NewGuid().ToString("N")[..8],
                        def.Multiplicative ? 0f : value,
                        def.Multiplicative ? 1f + value : 1f));
                    if (def.HealOnTake) p.Heal(value);
                    GameManager.Instance.UpdateLifeBar();
                },
                rank);
        }

        private static string RankName(RarityRank rank) => rank switch
        {
            RarityRank.Green => "зелёный",
            RarityRank.Blue => "синий",
            RarityRank.Purple => "фиолетовый",
            _ => "оранжевый",
        };
    }

    private static List<Candidate> BuildCandidates(Player player)
    {
        var candidates = new List<Candidate>();
        foreach (var def in StatDefs)
        {
            if (def.Available != null && !def.Available(player)) continue;
            candidates.Add(new StatCandidate(player, def));
        }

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
            candidates.Add(new SimpleCandidate(1f, () => new LevelUpOption(title, note, _ => w.Upgrade())));
        }
        return candidates;
    }

    private sealed class SimpleCandidate : Candidate
    {
        private readonly Func<LevelUpOption> _build;
        public SimpleCandidate(float weight, Func<LevelUpOption> build)
        {
            Weight = weight;
            _build = build;
        }
        public override LevelUpOption Build(RarityRank? rank) => _build();
    }

    /// Взвешенный выбор count РАЗЛИЧНЫХ кандидатов (вес ×0,5 у
    /// «Самосовершенствования» работает именно здесь).
    private static List<Candidate> PickWeightedDistinct(List<Candidate> pool, int count)
    {
        var picked = new List<Candidate>();
        var available = new List<Candidate>(pool);
        while (picked.Count < count && available.Count > 0)
        {
            float total = 0f;
            foreach (var c in available) total += c.Weight;
            float roll = GD.Randf() * total;
            float acc = 0f;
            int chosen = available.Count - 1;
            for (int i = 0; i < available.Count; i++)
            {
                acc += available[i].Weight;
                if (roll < acc) { chosen = i; break; }
            }
            picked.Add(available[chosen]);
            available.RemoveAt(chosen);
        }
        return picked;
    }
}
