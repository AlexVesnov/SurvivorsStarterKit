using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SuperheroSurvivors.Core;

/// Пул сундуков (M9.1е, дизайн 4а): сундук даёт ТОЛЬКО оружие и механики
/// оружия. 3 опции на выбор: прокачка экипированного оружия (безранговая)
/// и ранговые механики (отскок/пробивание/отталкивание/радиус взрыва).
/// Ранг — RarityMath.RollChestRank (не ниже синего, диапазон по блоку).
/// Мягкий фильтр: механики предлагаются только под экипированное оружие
/// (отскок — если есть цепное, пробивание — если есть снарядное и т.п.) —
/// минимум 2 из 3 опций релевантны билду; 1 может не подходить (владелец).
public static class ChestPool
{

    /// Ролл содержимого сундука: count опций.
    public static List<LevelUpOption> Roll(Player player, int count)
    {
        var candidates = BuildCandidates(player);
        if (candidates.Count == 0) return new List<LevelUpOption>();
        int runLevel = RunState.LevelIndex + 1;

        var picked = PickDistinct(candidates, count);
        var options = new List<LevelUpOption>(picked.Count);
        foreach (var candidate in picked)
        {
            // Ранг — для ранговых механик; прокачка оружия безранговая.
            RarityRank? rank = candidate.Ranked
                ? RarityMath.RollChestRank(runLevel, GD.Randf())
                : null;
            options.Add(candidate.Build(rank));
        }
        return options;
    }

    private sealed class Candidate
    {
        public bool Ranked;
        public Func<RarityRank?, LevelUpOption> Build;
    }

    /// Ранговые механики оружия (дизайн 4а): значения зелёный…оранжевый —
    /// сундук не опускается ниже синего, но таблица полная (сдвиги
    /// сложности/«Самосовершенствования» могут поднять ось позже).
    private sealed class MechanicDef
    {
        public string Name;
        public string Desc;
        public StatType Stat;
        public float[] Values;      // зелёный…оранжевый
        public bool Percent;
        /// Релевантность билду: есть ли экипированное оружие, которое
        /// этой механикой пользуется.
        public Func<List<AutoWeapon>, bool> Relevant;
    }

    private static readonly MechanicDef[] MechanicDefs =
    {
        new() { Name = "Отскок", Stat = StatType.BounceBonus, Values = new[] { 1f, 1f, 2f, 2f },
                Relevant = ws => ws.Any(w => w.Current.Bounces > 0 || w.Current.SeekRadius > 0f),
                Desc = "Снаряды перескакивают на +{0} доп. цели(ей) после попадания." },
        new() { Name = "Пробивание", Stat = StatType.PierceBonus, Values = new[] { 1f, 1f, 2f, 2f },
                Relevant = ws => ws.Any(w => w.Current.Pierce > 0 || w.Current.ProjectileSpeed > 0f),
                Desc = "Снаряды пробивают на +{0} доп. цель(и); бонус одновременно снижает броню врагов." },
        new() { Name = "Отталкивание", Stat = StatType.KnockbackBonus, Values = new[] { 1f, 2f, 3f, 4f },
                Relevant = ws => ws.Any(w => w.Current.Knockback > 0f),
                Desc = "Попадания отбрасывают врагов сильнее: +{0} к импульсу." },
        new() { Name = "Радиус взрыва", Stat = StatType.ExplosionRadius, Values = new[] { 0.10f, 0.15f, 0.20f, 0.30f },
                Percent = true,
                Relevant = ws => ws.Any(w => HeroMath.IsExplosive(w.Config.DamageType)),
                Desc = "Взрывное оружие поражает область на {0} больше." },
    };

    private static List<Candidate> BuildCandidates(Player player)
    {
        var weapons = player.GetChildren().OfType<AutoWeapon>()
            .Where(w => w.Config != null).ToList();
        var candidates = new List<Candidate>();

        // Прокачка экипированного оружия: обычные уровни не требуют грейдов;
        // снапшот следующего уровня учитывает уже купленный грейд.
        foreach (var weapon in weapons)
        {
            if (weapon.Level >= weapon.MaxLevel) continue;
            var w = weapon;
            var nextLevel = w.Config.GetLevel(w.Level + 1, w.Grade);
            string title = $"{w.Config.DisplayName} ({w.SlotLabel}) — уровень {w.Level + 1}";
            string note = string.IsNullOrEmpty(nextLevel.Note) ? w.Config.Description : nextLevel.Note;
            candidates.Add(new Candidate
            {
                Ranked = false,
                Build = _ => new LevelUpOption(title, note, p => w.Upgrade()),
            });
        }

        // Механики — только релевантные экипировке (мягкий фильтр 4а).
        var mechanics = MechanicDefs.Where(m => m.Relevant(weapons)).ToList();
        if (mechanics.Count == 0) mechanics.AddRange(MechanicDefs); // ничего не подошло — любые
        foreach (var def in mechanics)
        {
            var captured = def;
            candidates.Add(new Candidate
            {
                Ranked = true,
                Build = rank =>
                {
                    float value = RarityMath.RankValue(captured.Values, rank ?? RarityRank.Blue);
                    string shown = captured.Percent ? $"{value * 100f:0}%" : $"{value:0}";
                    return new LevelUpOption(
                        $"{captured.Name} +{shown} · {RankName(rank ?? RarityRank.Blue)}",
                        string.Format(captured.Desc, shown),
                        p => p.Stats.AddModifier(captured.Stat, new StatModifier(
                            Guid.NewGuid().ToString("N")[..8], value)),
                        rank);
                },
            });
        }
        return candidates;
    }

    private static string RankName(RarityRank rank) => rank switch
    {
        RarityRank.Blue => "синий",
        RarityRank.Purple => "фиолетовый",
        _ => "оранжевый",
    };

    /// Равновероятный выбор count РАЗЛИЧНЫХ кандидатов.
    private static List<Candidate> PickDistinct(List<Candidate> pool, int count)
    {
        var picked = new List<Candidate>();
        var available = new List<Candidate>(pool);
        while (picked.Count < count && available.Count > 0)
        {
            int chosen = (int)(GD.Randf() * available.Count);
            chosen = Math.Min(chosen, available.Count - 1);
            picked.Add(available[chosen]);
            available.RemoveAt(chosen);
        }
        return picked;
    }
}
