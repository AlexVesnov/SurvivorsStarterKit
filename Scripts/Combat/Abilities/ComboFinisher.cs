using System.Linq;
using Godot;
using SuperheroSurvivors.Core;

namespace SuperheroSurvivors.Combat;

/// Исполнитель закрытой связки комбо-ряда (M6.2). Вызывается из ComboStrike
/// при регистрации удара, закрывшего связку, и из GameManager по тику окна.
///
/// Эффекты (согласованы с владельцем 14.10):
///  • длина 1 (одиночный каст) — компенсация 0.5×база по текущим целям
///    (малый удар 0.5×база уже нанесён кастом — итого 1.0×база);
///  • длина 2–3 — эффект: «Уязвимость» на важных целях (ComboPriority
///    >= порога) в радиусе финишера; сила ×множитель мостиков;
///  • длина 4–5 — один удар 3×база ×множитель мостиков по врагам в радиусе.
/// Уникальные эффекты 12 способностей — M6.3, здесь заглушка.
public static class ComboFinisher
{
    public static void Execute(ComboChainResolution resolution)
    {
        var gm = GameManager.Instance;
        var player = gm?.Player;
        if (gm == null || player == null || resolution == null) return;
        var tuning = gm.ComboTuning;
        if (tuning == null) return;

        var weapon = player.GetChildren().OfType<AutoWeapon>()
            .FirstOrDefault(w => w.WeaponId == resolution.LastWeaponId);
        float baseDamage = weapon?.Current.Damage ?? 0f;
        if (baseDamage <= 0f) return;
        var damageType = weapon?.Config.DamageType ?? DamageType.Kinetic;

        switch (resolution.Length)
        {
            case 1:
            {
                // Одиночный каст: добиваем до полной базы по целям в радиусе способности.
                foreach (var enemy in EnemiesInRadius(player, tuning.FinisherRadius))
                    Hit(enemy, baseDamage * (float)tuning.SingleComp, damageType, player);
                break;
            }
            case 2:
            case 3:
            {
                // «Уязвимость»: важные цели получают +% урона. Множитель
                // мостиков усиливает/ослабляет эффект, но не ниже 0.3 —
                // красная связка всё равно даёт что-то.
                float mult = (float)resolution.Multiplier;
                float pct = (float)(tuning.VulnerablePct * Mathf.Max(mult, 0.3));
                int affected = 0;
                foreach (var enemy in EnemiesInRadius(player, tuning.FinisherRadius))
                {
                    if (enemy.ComboPriority < gm.VulnerablePriorityThreshold) continue;
                    enemy.ApplyVulnerable(pct, tuning.VulnerableSec);
                    affected++;
                }
                if (affected > 0)
                {
                    FxRibbon.Ring(player, player.GlobalPosition, 3f, 0.16f,
                        new Color(0.9f, 0.45f, 0.95f), 0.3f);
                    GameEvents.RaiseComboTriggered(
                        $"УЯЗВИМОСТЬ +{Mathf.RoundToInt(pct * 100)}%", player.GlobalPosition);
                }
                break;
            }
            default:
            {
                // Длинная связка: один мощный удар по площади.
                float amount = baseDamage * (float)tuning.FinisherMult * (float)resolution.Multiplier;
                foreach (var enemy in EnemiesInRadius(player, tuning.FinisherRadius))
                    Hit(enemy, amount, damageType, player);
                FxRibbon.Ring(player, player.GlobalPosition, 4f, 0.22f,
                    new Color(1f, 0.85f, 0.3f), 0.3f);
                GameEvents.RaiseComboTriggered(
                    $"ФИНИШЕР ×{resolution.Multiplier:0.00}", player.GlobalPosition);
                break;
            }
        }
    }

    private static System.Collections.Generic.List<Enemy> EnemiesInRadius(Player player, double radius)
    {
        var result = new System.Collections.Generic.List<Enemy>();
        float rSq = (float)(radius * radius);
        foreach (var enemy in GameManager.Instance.Enemies)
        {
            if (!GodotObject.IsInstanceValid(enemy)) continue;
            if (enemy.GlobalPosition.DistanceSquaredTo(player.GlobalPosition) <= rSq)
                result.Add(enemy);
        }
        return result;
    }

    /// Полный путь урона способности: база × урон героя. Без крита
    /// (как у Ability.DealDamage), без статусов — финишер чистый.
    private static void Hit(Enemy enemy, float baseAmount, DamageType type, Player player)
    {
        if (enemy == null || !GodotObject.IsInstanceValid(enemy)) return;
        float amount = baseAmount * player.Stats.Final(StatType.Damage);
        enemy.TakeDamages(DamageInfo.Ability("combo_finisher", amount, type));
    }
}
