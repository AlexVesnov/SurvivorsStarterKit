using System.Collections.Generic;
using System.Linq;
using Godot;
using SuperheroSurvivors.Core;
using SuperheroSurvivors.Progression;

namespace SuperheroSurvivors.Combat;

/// Эффекты финишеров коротких связок (2–3 удара) — реестр 5.4 дизайн-
/// документа: 12 способностей MVP-набора + 6 Технологичной ветки (M10).
/// Диспетчер по WeaponId последнего
/// удара связки; числа силы/длительности/радиуса — в конфиге способности
/// (.tres), множители урона эффектов — здесь (калибровка по телеметрии).
/// Длинные связки (4–5) эффект не применяют — там большой урон (ComboFinisher).
public static class ComboEffects
{
    /// Исполнить эффект короткой связки. false — не на что класть (нет целей).
    public static bool Execute(ComboChainResolution resolution, Player player, ComboTuning tuning)
    {
        var gm = GameManager.Instance;
        if (gm == null || player == null || resolution == null) return false;

        var weapon = player.GetChildren().OfType<AutoWeapon>()
            .FirstOrDefault(w => w.InstanceId == resolution.LastWeaponInstanceId);
        if (weapon == null) return false;
        var cfg = gm.Combos?.Abilities
            .LastOrDefault(a => a.Second.InstanceId == resolution.LastWeaponInstanceId)?.Config;
        if (cfg == null && !string.IsNullOrEmpty(weapon.Config.AbilityConfigPath))
            cfg = GD.Load<AbilityConfig>(weapon.Config.AbilityConfigPath);
        if (cfg == null) return false;

        // Цель эффекта — сильнейший враг в радиусе финишера (приоритет,
        // внутри приоритета — ближний). Эффекты реестра про босса: пусть
        // босс и получает, а без босса — элита/ближний.
        var target = StrongestInRadius(player, tuning.FinisherRadius);
        if (target == null) return false;

        var tint = weapon.Config.Tint;
        float baseDamage = weapon.Current.Damage * (float)resolution.Multiplier;
        double mult = resolution.Multiplier;

        switch (cfg.EffectId)
        {
            case "shredder_queue": // «Гром» — «Очередь»: пробитая броня
                target.ApplyVulnerable(cfg.EffectPercent, cfg.EffectDurationSec);
                Announce(cfg, player, tint);
                FxRibbon.Ring(player, target.GlobalPosition, 2f, 0.14f, tint, 0.25f);
                return true;

            case "shredder_point_blank": // «Мясорубка» — «В упор»: урон + отброс
                Hit(player, target, baseDamage * 2f, weapon.Config.DamageType);
                Knockback(target, player.GlobalPosition, 14f);
                Announce(cfg, player, tint);
                FxRibbon.Ring(player, target.GlobalPosition, 2.5f, 0.16f, tint, 0.25f);
                return true;

            case "shredder_mark": // «Дальнобой» — «Меткий выстрел»: пометка
                target.ApplyMarked(cfg.EffectPercent, cfg.EffectDurationSec);
                Announce(cfg, player, tint);
                FxRibbon.Ring(player, target.GlobalPosition, 2f, 0.12f, tint, 0.3f);
                FxRibbon.Ring(player, target.GlobalPosition, 1.2f, 0.12f, tint, 0.2f);
                return true;

            case "shredder_cassette": // «Кувалда» — «Кассета»: урон по зоне + замедление
                ZoneDamage(player, target.GlobalPosition, cfg.EffectRadius,
                    baseDamage * 1.5f, weapon.Config.DamageType, Slow(cfg, stacks: 2));
                Announce(cfg, player, tint);
                return true;

            case "shredder_salvo": // «Залп» — «Залповый огонь»: 4 ракеты в цель
                Salvo(player, target, cfg.EffectCount <= 0 ? 4 : cfg.EffectCount,
                    baseDamage * 0.6f, weapon.Config.DamageType, tint);
                Announce(cfg, player, tint);
                return true;

            case "shredder_siege": // «Циклон» — «Осадный режим»: +скорострельность всем
                BuffAttackSpeed(player, 1f + cfg.EffectPercent, cfg.EffectDurationSec);
                ZoneDamage(player, player.GlobalPosition, cfg.EffectRadius,
                    baseDamage, weapon.Config.DamageType, null);
                Announce(cfg, player, tint);
                return true;

            case "melee_cross": // «Титановые клинки» — «Перекрестие»: урон босса −%
                target.ApplyWeaken(cfg.EffectPercent, cfg.EffectDurationSec);
                Announce(cfg, player, tint);
                FxRibbon.Ring(player, target.GlobalPosition, 2f, 0.14f, tint, 0.25f);
                return true;

            case "melee_discharge": // «Электросабли» — «Разрядник»: замедление атаки + цепь
                target.ApplyAttackSlow(cfg.EffectPercent, cfg.EffectDurationSec);
                Chain(player, target, cfg.EffectCount <= 0 ? 3 : cfg.EffectCount,
                    baseDamage * 0.5f, weapon.Config.DamageType, tint);
                Announce(cfg, player, tint);
                return true;

            case "melee_scythe": // «Нагината» — «Коса»: большая дуга −скорость
                ZoneDamage(player, player.GlobalPosition, cfg.EffectRadius,
                    baseDamage * 1.5f, weapon.Config.DamageType, Slow(cfg, stacks: 2));
                Announce(cfg, player, tint);
                return true;

            case "melee_blender": // «Цепные мечи» — «Вертушка»: круг + отброс орды
                foreach (var enemy in EnemiesInRadius(player, cfg.EffectRadius))
                {
                    Hit(player, enemy, baseDamage * 1.5f, weapon.Config.DamageType);
                    Knockback(enemy, player.GlobalPosition, 10f);
                }
                FxRibbon.Ring(player, player.GlobalPosition, cfg.EffectRadius, 0.18f, tint, 0.3f);
                Announce(cfg, player, tint);
                return true;

            case "melee_wall": // «Эгида» — «Стена»: большой щит 5 с
                player.SetShield(cfg.EffectPercent * player.Stats.Final(StatType.MaxHealth),
                    cfg.EffectDurationSec);
                Announce(cfg, player, new Color(0.5f, 0.85f, 1f));
                FxRibbon.Ring(player, player.GlobalPosition, 2f, 0.16f,
                    new Color(0.5f, 0.85f, 1f), 0.35f);
                return true;

            case "melee_quake": // «Толчок» — «Землетряс»: урон + сильное замедление всех
                ZoneDamage(player, player.GlobalPosition, cfg.EffectRadius,
                    baseDamage * 2f, weapon.Config.DamageType, Slow(cfg, stacks: 4));
                Announce(cfg, player, tint);
                return true;

            // ── Технологичная ветка (M10, шаг «Технологичная») ──

            case "tech_impulse": // Репульсоры — «Импульс»: сильный отброс + стан
                Hit(player, target, baseDamage, weapon.Config.DamageType);
                Knockback(target, player.GlobalPosition, 18f);
                target.ApplyStatus(new StatusApplication(StatusType.Stunned,
                    cfg.EffectDurationSec > 0f ? cfg.EffectDurationSec : 1f, 1));
                Announce(cfg, player, tint);
                FxRibbon.Ring(player, target.GlobalPosition, 2.5f, 0.16f, tint, 0.25f);
                return true;

            case "tech_overheat": // Плазменные иглы — «Перегрев»: 3 стака дота
                Hit(player, target, baseDamage * 0.5f, weapon.Config.DamageType);
                target.ApplyStatus(new StatusApplication(StatusType.Burning,
                    cfg.EffectDurationSec > 0f ? cfg.EffectDurationSec : 4f, 3));
                Announce(cfg, player, tint);
                FxRibbon.Ring(player, target.GlobalPosition, 2f, 0.14f, tint, 0.25f);
                return true;

            case "tech_cryo": // Крио-бластер — «Криогенная граната»: зона + сильное замедление
                ZoneDamage(player, target.GlobalPosition, cfg.EffectRadius,
                    baseDamage, weapon.Config.DamageType, Slow(cfg, stacks: 5));
                Announce(cfg, player, tint);
                return true;

            case "tech_pierce": // Рельсотрон — «Пробой»: урон по линии сквозь цель
                Hit(player, target, baseDamage, weapon.Config.DamageType);
                LineDamage(player, target.GlobalPosition, 18f, 1.2f,
                    baseDamage, weapon.Config.DamageType);
                Announce(cfg, player, tint);
                return true;

            case "tech_plasma": // Плазмаган — «Плазменный взрыв»: всплеск + поджог
                ZoneDamage(player, target.GlobalPosition, cfg.EffectRadius,
                    baseDamage * 1.5f, weapon.Config.DamageType,
                    new StatusApplication(StatusType.Burning, cfg.EffectDurationSec, 2));
                Announce(cfg, player, tint);
                return true;

            case "tech_emi": // ЭМИ-мортира — «ЭМИ-удар»: −скорость атаки + урон по зоне
                target.ApplyAttackSlow(cfg.EffectPercent, cfg.EffectDurationSec);
                ZoneDamage(player, target.GlobalPosition, cfg.EffectRadius,
                    baseDamage * 0.75f, weapon.Config.DamageType, null);
                Announce(cfg, player, tint);
                return true;

            default:
                // Неизвестный/будущий эффект — общая «Уязвимость» (заглушка M6.2).
                target.ApplyVulnerable((float)(tuning.VulnerablePct * Mathf.Max(mult, 0.3)),
                    tuning.VulnerableSec);
                return true;
        }
    }

    // ── помощники ────────────────────────────────────────────────────────

    private static StatusApplication Slow(AbilityConfig cfg, int stacks)
        => new(StatusType.Slowed, cfg.EffectDurationSec, stacks);

    private static Enemy StrongestInRadius(Player player, double radius)
    {
        Enemy best = null;
        foreach (var enemy in EnemiesInRadius(player, radius))
        {
            if (best == null
                || enemy.ComboPriority > best.ComboPriority
                || (enemy.ComboPriority == best.ComboPriority
                    && enemy.GlobalPosition.DistanceSquaredTo(player.GlobalPosition)
                        < best.GlobalPosition.DistanceSquaredTo(player.GlobalPosition)))
                best = enemy;
        }
        return best;
    }

    private static List<Enemy> EnemiesInRadius(Player player, double radius)
    {
        var result = new List<Enemy>();
        float rSq = (float)(radius * radius);
        foreach (var enemy in GameManager.Instance.Enemies)
        {
            if (!GodotObject.IsInstanceValid(enemy)) continue;
            if (enemy.GlobalPosition.DistanceSquaredTo(player.GlobalPosition) <= rSq)
                result.Add(enemy);
        }
        return result;
    }

    private static void ZoneDamage(Player player, Vector3 center, float radius,
        float amount, DamageType type, StatusApplication status)
    {
        var victims = new List<Enemy>();
        float rSq = radius * radius;
        foreach (var enemy in GameManager.Instance.Enemies)
        {
            if (!GodotObject.IsInstanceValid(enemy)) continue;
            if (enemy.GlobalPosition.DistanceSquaredTo(center) > rSq) continue;
            Hit(player, enemy, amount, type);
            if (status != null)
                enemy.ApplyStatus(status);
            victims.Add(enemy);
        }
        if (victims.Count > 0)
            FxRibbon.Ring(player, center, radius, 0.14f,
                new Color(1f, 1f, 1f, 0.7f), 0.28f);
    }

    private static void Knockback(Enemy enemy, Vector3 from, float force)
    {
        var dir = enemy.GlobalPosition - from;
        dir.Y = 0f;
        if (dir.LengthSquared() > 0.0001f)
            enemy.ApplyKnockback(dir.Normalized() * force);
    }

    /// Цепь: следующие ближайшие враги в радиусе 7 м от предыдущего.
    private static void Chain(Player player, Enemy first, int jumps,
        float amount, DamageType type, Color tint)
    {
        var from = first;
        var hitSet = new HashSet<Enemy> { first };
        for (int i = 0; i < jumps && from != null; i++)
        {
            Enemy next = null;
            float bestSq = 7f * 7f;
            foreach (var enemy in GameManager.Instance.Enemies)
            {
                if (!GodotObject.IsInstanceValid(enemy) || hitSet.Contains(enemy)) continue;
                float dSq = enemy.GlobalPosition.DistanceSquaredTo(from.GlobalPosition);
                if (dSq <= bestSq) { bestSq = dSq; next = enemy; }
            }
            if (next == null) break;
            FxRibbon.Stroke(player, new List<Vector3>
            {
                from.GlobalPosition + Vector3.Up * 0.7f,
                next.GlobalPosition + Vector3.Up * 0.7f,
            }, 0.1f, tint, 0.2f);
            Hit(player, next, amount, type);
            hitSet.Add(next);
            from = next;
        }
    }

    /// Урон по линии от игрока сквозь цель (Рельсотрон, «Пробой»):
    /// все враги в узком коридоре за целью по направлению выстрела.
    private static void LineDamage(Player player, Vector3 through, float length,
        float halfWidth, float amount, DamageType type)
    {
        var dir = through - player.GlobalPosition;
        dir.Y = 0f;
        if (dir.LengthSquared() < 0.0001f) return;
        dir = dir.Normalized();

        foreach (var enemy in GameManager.Instance.Enemies)
        {
            if (!GodotObject.IsInstanceValid(enemy)) continue;
            var rel = enemy.GlobalPosition - player.GlobalPosition;
            rel.Y = 0f;
            float along = rel.Dot(dir);
            if (along < 0f || along > length) continue;
            var perp = rel - dir * along;
            if (perp.LengthSquared() > halfWidth * halfWidth) continue;
            Hit(player, enemy, amount, type);
        }
    }

    /// Залп ракет: отложенные удары по цели — читается как очередь взрывов.
    private static async void Salvo(Player player, Enemy target, int count,
        float amount, DamageType type, Color tint)
    {
        for (int i = 0; i < count; i++)
        {
            await player.ToSignal(player.GetTree().CreateTimer(0.15 * i),
                SceneTreeTimer.SignalName.Timeout);
            if (!GodotObject.IsInstanceValid(player) || !GodotObject.IsInstanceValid(target))
                return;
            Hit(player, target, amount, type);
            FxRibbon.Ring(player, target.GlobalPosition, 1.6f, 0.14f, tint, 0.22f);
        }
    }

    /// Временный бафф скорости атаки: мультипликативный модификатор со
    /// снятием по таймеру (урок StatModifier: снятие по источнику).
    private static async void BuffAttackSpeed(Player player, float mult, double durationSec)
    {
        const string source = "siege_mode";
        player.Stats.AddModifier(StatType.AttackSpeed, new StatModifier(source, multiplicative: mult));
        await player.ToSignal(player.GetTree().CreateTimer(durationSec),
            SceneTreeTimer.SignalName.Timeout);
        if (GodotObject.IsInstanceValid(player))
            player.Stats.RemoveModifiersFrom(source);
    }

    private static void Hit(Enemy enemy, float baseAmount, DamageType type)
        => Hit(GameManager.Instance.Player, enemy, baseAmount, type);

    private static void Hit(Player player, Enemy enemy, float baseAmount, DamageType type)
    {
        if (enemy == null || !GodotObject.IsInstanceValid(enemy) || player == null) return;
        // M8.2: % урона героя — аддитивный (×(1 + v)), не множитель.
        float amount = baseAmount * (1f + player.Stats.Final(StatType.Damage));
        var result = enemy.TakeDamages(DamageInfo.Ability("combo_effect", amount, type));
        player.ApplyLifesteal(result.ActualHpRemoved);
    }

    private static void Announce(AbilityConfig cfg, Player player, Color tint)
    {
        string name = cfg.DisplayName.Length > 0 ? cfg.DisplayName : cfg.EffectId;
        GameEvents.RaiseComboTriggered(name.ToUpperInvariant(), player.GlobalPosition);
    }
}
