using System;
using System.Collections.Generic;

namespace SuperheroSurvivors.Core;

/// Чистая математика таргетинга: выбор следующей цели цепи/отскока
/// и падение урона по цепочке. Без Godot — тестируется юнит-тестами;
/// Godot-обёртка (Targeting) подставляет позиции врагов.
public static class TargetingMath
{
    /// Падение урона по глубине цепочки: множитель = falloff^jump,
    /// но не ниже floor. Falloff = 1 — урон фиксированный.
    public static float ChainMultiplier(float falloff, float floor, int jump)
        => Math.Max(floor, (float)Math.Pow(falloff, jump));

    /// Индекс ближайшей точки в пределах radius от (fromX, fromZ),
    /// исключая excluded. Нет кандидата — минус один.
    /// Координаты плоские (X, Z): бой происходит на земле.
    public static int PickNext(float fromX, float fromZ,
        IReadOnlyList<(float X, float Z)> points, ISet<int> excluded, float radius)
    {
        float radiusSq = radius * radius;
        int best = -1;
        float bestSq = float.MaxValue;
        for (int i = 0; i < points.Count; i++)
        {
            if (excluded.Contains(i)) continue;
            float dx = points[i].X - fromX;
            float dz = points[i].Z - fromZ;
            float distSq = dx * dx + dz * dz;
            if (distSq > radiusSq || distSq >= bestSq) continue;
            bestSq = distSq;
            best = i;
        }
        return best;
    }

    /// Порядок целей для комбо с лимитом (OrderComboTargets в Ability):
    /// приоритет по убыванию (боссы/элиты первыми), внутри приоритета —
    /// дистанция по возрастанию (ближние первыми). Возвращает перестановку
    /// индексов входного списка. Чистая функция — тестируется.
    public static int[] OrderComboTargets(IReadOnlyList<(int Priority, float DistSq)> targets)
    {
        var order = new int[targets.Count];
        for (int i = 0; i < order.Length; i++) order[i] = i;
        Array.Sort(order, (a, b) =>
        {
            int byPriority = targets[b].Priority.CompareTo(targets[a].Priority);
            return byPriority != 0 ? byPriority : targets[a].DistSq.CompareTo(targets[b].DistSq);
        });
        return order;
    }
}
