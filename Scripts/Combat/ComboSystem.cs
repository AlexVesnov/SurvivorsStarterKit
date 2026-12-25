using Godot;
using System.Collections.Generic;
using SuperheroSurvivors.Core;

namespace SuperheroSurvivors.Combat;

/// Комбо-детектор (M2). Две стороны работы:
///
/// 1. Запросы ДО удара (способность спрашивает множитель/бонус окна у
///    конкретной цели — урон ещё не нанесён, модифицировать надо сейчас).
/// 2. Подписка на GameEvents.EnemyDamaged ПОСЛЕ удара — казни оглушённых
///    и всплывающие имена комбо.
///
/// Определения — данные (ComboDefinition из ComboCatalog), не свитчи.
/// Система статическая: живёт на Autoload GameManager и переживает
/// перезапуск сцены; подписывается на событие один раз.
public static class ComboSystem
{
    public const string ExecuteSourceId = "combo_execute";

    private static readonly List<ComboDefinition> Definitions = new();
    private static bool _initialized;

    /// Остаток казнённых на каст: CastId → сколько ещё можно. Лимит
    /// MaxTargets из определения работает на весь каст способности, а
    /// не на каждое попадание. Просроченные ключи выметаем при росте.
    private static readonly Dictionary<string, int> _executeBudget = new();
    private static readonly Dictionary<string, double> _executeBudgetAt = new();
    private const int ExecuteBudgetPruneCount = 128;
    private const double ExecuteBudgetTtlSec = 10.0;

    private static bool TrySpendExecuteBudget(ComboDefinition def, string castId)
    {
        if (def.MaxTargets <= 0 || castId.Length == 0) return true; // без лимита
        PruneExecuteBudget();

        if (!_executeBudget.TryGetValue(castId, out int left))
        {
            left = def.MaxTargets;
            _executeBudgetAt[castId] = GameManager.Instance.GameTime;
        }
        if (left <= 0) return false;

        left--;
        if (left <= 0)
        {
            _executeBudget.Remove(castId);
            _executeBudgetAt.Remove(castId);
        }
        else _executeBudget[castId] = left;
        return true;
    }

    private static void PruneExecuteBudget()
    {
        if (_executeBudget.Count < ExecuteBudgetPruneCount) return;
        double now = GameManager.Instance.GameTime;
        var stale = new List<string>();
        foreach (var pair in _executeBudgetAt)
            if (now - pair.Value > ExecuteBudgetTtlSec) stale.Add(pair.Key);
        foreach (var key in stale)
        {
            _executeBudget.Remove(key);
            _executeBudgetAt.Remove(key);
        }
    }

    public static void Initialize(IEnumerable<ComboDefinition> definitions)
    {
        Definitions.Clear();
        ResetTransient();
        if (definitions != null) Definitions.AddRange(definitions);

        if (_initialized) return;
        _initialized = true;
        // Хендлер статический — переживает ReloadCurrentScene без отписки
        // (урок дня 2 касался ИНСТАНС-подписчиков, здесь инстанса нет).
        GameEvents.EnemyDamaged += OnEnemyDamaged;
    }

    /// Множитель урона способности по конкретной цели: первое определение,
    /// где совпали способность, статус на враге и задан множитель.
    public static ComboDefinition MatchMultiplier(Enemy enemy, string abilityId)
    {
        if (!GodotObject.IsInstanceValid(enemy)) return null;
        foreach (var def in Definitions)
        {
            if (!def.HasMultiplier || !def.Matches(abilityId)) continue;
            if (enemy.HasStatus(def.RequiredStatus)) return def;
        }
        return null;
    }

    /// Есть ли в радиусе хоть один враг со «свежим» статусом (в окне
    /// WindowSec с момента наложения)? Решает, получает ли способность
    /// тайминг-бонус площади. Принимает секунды, сравнивает в тиках.
    public static bool AnyFreshInRadius(Vector3 center, float radius, StatusType status, double windowSec)
    {
        int windowTicks = ComboMath.WindowTicks(windowSec);
        if (windowTicks <= 0) return false;
        double now = GameManager.Instance.GameTime;

        float radiusSq = radius * radius;
        foreach (var enemy in GameManager.Instance.Enemies)
        {
            if (!GodotObject.IsInstanceValid(enemy)) continue;
            if (enemy.GlobalPosition.DistanceSquaredTo(center) > radiusSq) continue;
            if (ComboMath.IsFresh(enemy.StatusAppliedAt(status), now, windowTicks))
                return true;
        }
        return false;
    }

    /// Поиск определения с бонусом окна для способности (для всплывашки
    /// тайминг-бонуса и для расчёта радиуса в момент каста).
    public static ComboDefinition FindWindowBonusDef(string abilityId, StatusType onStatus)
    {
        foreach (var def in Definitions)
        {
            if (def.HasWindowBonus && def.Matches(abilityId) && def.RequiredStatus == onStatus)
                return def;
        }
        return null;
    }

    public static void ResetTransient()
    {
        _executeBudget.Clear();
        _executeBudgetAt.Clear();
    }

    private static void OnEnemyDamaged(Enemy enemy, DamageResult result)
    {
        var info = result.Info;
        if (!info.IsAbility) return;                       // только способности
        if (info.SourceId == ExecuteSourceId) return;      // казнь не триггерит казнь
        if (!GodotObject.IsInstanceValid(enemy)) return;

        foreach (var def in Definitions)
        {
            if (!def.ExecuteTarget || !def.Matches(info.SourceId)) continue;
            if (!enemy.HasStatus(def.RequiredStatus)) continue;
            if (!TrySpendExecuteBudget(def, info.CastId)) continue; // лимит за каст исчерпан

            // Казнь (M3): орда умирает на месте; элита/мини-босс/босс —
            // доля макс. HP (ComboDefinition.ExecuteEliteFraction), чтобы
            // стан + комбо не убивали босса мгновенно (решение дня 5).
            float executeDamage = ScalingMath.ExecuteDamage(
                enemy.MaxLifepoints,
                enemy.ComboPriority >= Enemy.ExecuteResistPriority,
                def.ExecuteEliteFraction);
            enemy.TakeDamages(DamageInfo.Auto(ExecuteSourceId, executeDamage, DamageType.Kinetic));
            GameEvents.RaiseComboTriggered(def.DisplayName, enemy.GlobalPosition);
            return; // одна казнь на попадание
        }
    }
}
