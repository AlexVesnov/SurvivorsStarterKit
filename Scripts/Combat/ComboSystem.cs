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

    public static void Initialize(IEnumerable<ComboDefinition> definitions)
    {
        Definitions.Clear();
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

    private static void OnEnemyDamaged(Enemy enemy, DamageInfo info)
    {
        if (!info.IsAbility) return;                       // только способности
        if (info.SourceId == ExecuteSourceId) return;      // казнь не триггерит казнь
        if (!GodotObject.IsInstanceValid(enemy)) return;

        foreach (var def in Definitions)
        {
            if (!def.ExecuteTarget || !def.Matches(info.SourceId)) continue;
            if (!enemy.HasStatus(def.RequiredStatus)) continue;

            // Казнь: полное HP как урон. Против элиты/боссов в M3 заменим
            // на долю макс. HP — здесь пока только обычные враги.
            enemy.TakeDamages(DamageInfo.Auto(ExecuteSourceId, 1_000_000f, DamageType.Kinetic));
            GameEvents.RaiseComboTriggered(def.DisplayName, enemy.GlobalPosition);
            return; // одна казнь на попадание
        }
    }
}
