using System.Collections.Generic;
using Godot;
using SuperheroSurvivors.Core;

/// Система проков предметов (шаг 2-7, дизайн-предметы 7.5): статический
/// подписчик на шину GameEvents. Каждый прок (триггер→эффект из ItemProc)
/// проверяется отдельно; копии ОДНОГО предмета стекаются по PAP через
/// ItemMath.ProcChanceCombined. Условие HealthBelow и лимит OncePerLevel
/// применяются до броска. Реентерабельность закрыта флагом _executing:
/// урон/лечение от прока не запускают другие проки (цепные взрывы — нет).
public static class ItemProcs
{
    private static bool _subscribed;
    private static bool _executing;
    /// Проки OncePerLevel, уже сработавшие на текущем уровне (ключ —
    /// ItemId#индекс прока). Сброс по LevelStarted.
    private static readonly HashSet<string> _onceUsed = new();

    public static void Initialize()
    {
        if (_subscribed) return; // шина статическая: двойная подписка после перезагрузки сцены смертельна
        _subscribed = true;

        GameEvents.PlayerDodged += _ => Fire(ItemProcTrigger.OnDodge);
        GameEvents.EnemyDied += (enemy, info) =>
        {
            if (info.IsCrit) Fire(ItemProcTrigger.OnCritKill);
            Fire(ItemProcTrigger.OnKill);
        };
        GameEvents.CoinPicked += () => Fire(ItemProcTrigger.OnCoinPickup);
        GameEvents.LevelStarted += (index, name) =>
        {
            _onceUsed.Clear();
            Fire(ItemProcTrigger.OnLevelStart);
        };
        GameEvents.PlayerDamaged += amount =>
        {
            if (amount > 0f) Fire(ItemProcTrigger.OnPlayerDamaged);
        };
    }

    public static void ResetForNewRun()
    {
        _onceUsed.Clear();
        _executing = false;
    }

    /// Все проки с триггером T из купленных предметов: по броску на каждый
    /// уникальный прок, копии объединены по PAP.
    private static void Fire(ItemProcTrigger trigger)
    {
        if (_executing) return;
        var player = GameManager.Instance?.Player;
        if (player == null || !GodotObject.IsInstanceValid(player)) return;

        var catalog = GameManager.Instance.Shop?.ItemCatalog;
        if (catalog == null || RunState.ItemCopies.Count == 0) return;

        foreach (var config in catalog)
        {
            if (!RunState.ItemCopies.TryGetValue(config.ItemId, out int copies) || copies <= 0) continue;
            for (int i = 0; i < config.Procs.Count; i++)
            {
                var proc = config.Procs[i];
                if (proc.Trigger != trigger) continue;
                string key = config.ItemId + "#" + i;
                if (proc.OncePerLevel && !_onceUsed.Add(key)) continue;
                if (!ConditionMet(proc, player)) continue;

                float p = ItemMath.ProcChanceCombined(ItemMath.ProcChances(proc.Chance, copies));
                if (GD.Randf() >= p) continue;

                _executing = true;
                try { Execute(proc, player); }
                finally { _executing = false; }
            }
        }
    }

    private static bool ConditionMet(ItemProc proc, Player player)
    {
        if (proc.HealthBelow <= 0f) return true;
        float max = player.Stats.Final(StatType.MaxHealth);
        return max > 0f && player.CurrentHealth / max < proc.HealthBelow;
    }

    private static void Execute(ItemProc proc, Player player)
    {
        switch (proc.Effect)
        {
            case ItemProcEffect.HealSelf:
                player.Heal(proc.Param1); // уважает «Железную волю»
                break;
            case ItemProcEffect.Explosion:
                var enemies = GameManager.Instance.EnemyManagerRef.Enemies;
                for (int k = enemies.Count - 1; k >= 0; k--)
                {
                    var enemy = enemies[k];
                    if (!GodotObject.IsInstanceValid(enemy)) continue;
                    float dist = (enemy.GlobalPosition - player.GlobalPosition).Length();
                    if (dist > proc.Param2) continue;
                    enemy.TakeDamages(DamageInfo.Auto("item_proc", proc.Param1, DamageType.Fire));
                }
                break;
        }
    }
}
