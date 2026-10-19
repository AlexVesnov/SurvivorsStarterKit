using Godot;
using System.Collections.Generic;

/// Godot-обёртка над TargetingMath: ближайшая цель в радиусе,
/// исключая уже поражённых (цепь молнии, отскок). Линейный проход O(n),
/// сортировка кита не повторяется.
public static class Targeting
{
    public static Enemy NextTarget(Vector3 from, ISet<Enemy> exclude, float radius)
    {
        float radiusSq = radius * radius;
        Enemy best = null;
        float bestSq = float.MaxValue;
        foreach (var enemy in GameManager.Instance.Enemies)
        {
            if (!GodotObject.IsInstanceValid(enemy) || exclude.Contains(enemy)) continue;
            if (enemy.IsDead) continue; // труп в анимации смерти — не цель
            float distSq = (enemy.GlobalPosition - from).LengthSquared();
            if (distSq > radiusSq || distSq >= bestSq) continue;
            bestSq = distSq;
            best = enemy;
        }
        return best;
    }
}
