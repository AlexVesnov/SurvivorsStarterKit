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

    /// Упреждение движущейся цели: точка, куда целиться, чтобы снаряд
    /// попал во врага с его текущей скоростью. Без упреждения снаряд
    /// летит туда, где враг был в момент выстрела — отступающие (кайтеры)
    /// выходят из траектории и не получают урон (баг плейтеста 06.12:
    /// «враги, держащие дистанцию, не получают урон»). Время упреждения
    /// клампим: при медленном снаряде/большой дистанции прицел не уходит
    /// за горизонт, на местном враге упреждение нулевое.
    ///
    /// ВЫСОТА ПРИЦЕЛА — центр хитбокса (+0.8), НЕ ноги (баг плейтеста
    /// 09.12: 5–10 % «визуальных попаданий без урона» у Грома/Дальнобоя).
    /// Хитбокс врага — сфера r≈0.77 с центром на +0.75; прицел в ноги —
    /// это нижняя кромка сферы: траектория снаряда скользит по касательной
    /// к нижней кромке, и любая ошибка упреждения/смещения врага уводит
    /// снаряд МИМО, хотя с виду сверху трассер проходит «по врагу».
    /// Центр сферы даёт большой запас по высоте; у всех пулевиков
    /// (Гром/Дальнобой/Электросабля/Миниган) и гранатомёта точка прицела
    /// общая — правка здесь чинит всё сразу.
    public static Vector3 LeadPosition(Vector3 from, Enemy target, float projectileSpeed)
    {
        float dist = (target.GlobalPosition - from).Length();
        float leadSec = Mathf.Clamp(dist / Mathf.Max(projectileSpeed, 0.1f), 0f, 1.5f);
        return target.GlobalPosition + target.Velocity * leadSec + new Vector3(0f, 0.8f, 0f);
    }
}
