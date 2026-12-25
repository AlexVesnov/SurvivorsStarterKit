namespace SuperheroSurvivors.Core;

/// Чистые правила специальных атак врагов. Здесь нет Godot и SceneTree,
/// поэтому боевые договоры проверяются автономными тестами.
public static class EnemyAbilityMath
{
    public const float DefaultRushOvershootMeters = 6f;

    public enum RushMovementIntent
    {
        Normal,
        Pursue,
        BeginWindup,
    }

    /// Готовый рывок не должен бесконечно ждать входа в trigger, пока герой
    /// движется. Сначала враг целенаправленно сокращает дистанцию, игнорируя
    /// своё обычное кольцо удержания; после предела ожидания замах начинается
    /// с фактической дистанции. Уже начавшийся замах этой функцией не отменяется.
    public static RushMovementIntent ResolveRushIntent(double now, double readyAt,
        float distanceToPlayer, float attackRange, float triggerMeters,
        float pursuitTimeoutSec)
    {
        float minimumDistance = System.Math.Max(0f, attackRange) * 0.5f;
        if (now < readyAt || distanceToPlayer <= minimumDistance)
            return RushMovementIntent.Normal;
        if (distanceToPlayer <= System.Math.Max(0f, triggerMeters)
            || now - readyAt >= System.Math.Max(0f, pursuitTimeoutSec))
            return RushMovementIntent.BeginWindup;
        return RushMovementIntent.Pursue;
    }

    /// Любой враг с включённым рывком: цель фиксирована на старте броска,
    /// дистанция включает настраиваемый запас за ней (по умолчанию 6 м).
    /// Стена может завершить движение раньше; старого общего cap нет.
    public static float RushDistance(float targetDistance)
        => RushDistance(targetDistance, DefaultRushOvershootMeters);

    public static float RushDistance(float targetDistance, float overshootMeters)
        => System.Math.Max(0f, targetDistance) + System.Math.Max(0f, overshootMeters);

    /// Рывок обрывает только встречная поверхность, а не любой контакт
    /// CharacterBody3D. Нормаль пола перпендикулярна планарному рывку (dot = 0);
    /// стена на пути направлена против него (dot < 0). Порог отсекает численный
    /// шум касательных контактов, но сохраняет остановку о наклонное препятствие.
    public static bool IsRushBlockingContact(float normalDotRushDirection)
        => normalDotRushDirection < -0.1f;

    /// Дробовик: Pierce + 1 ближайших целей получают полный урон, остальные
    /// в том же hitscan-конусе — ослабленный. Amount остаётся только визуалом.
    public static float ShotgunDamageAtDepth(float damage, int depthIndex,
        int pierce, float pierceFalloff)
    {
        if (depthIndex <= System.Math.Max(0, pierce)) return damage;
        return damage * (1f - System.Math.Clamp(pierceFalloff, 0f, 1f));
    }

    /// Равномерный веер: в отличие от случайного spread все N направлений
    /// воспроизводимы и центральный снаряд при нечётном N идёт точно в цель.
    public static float FanOffsetDegrees(int index, int count, float totalSpreadDegrees)
    {
        if (count <= 1) return 0f;
        float t = (float)System.Math.Clamp(index, 0, count - 1) / (count - 1);
        return (t - 0.5f) * totalSpreadDegrees;
    }

    public static bool InsideSector(float distance, float dotNormalized,
        float radius, float angleDegrees)
    {
        if (distance < 0f || distance > radius) return false;
        float halfRadians = System.Math.Clamp(angleDegrees, 0f, 360f) * System.MathF.PI / 360f;
        return dotNormalized >= System.MathF.Cos(halfRadians);
    }

    /// Суммарная HP-доля связанной пары. Пустая/некорректная пара не даёт
    /// отрицательную фазу или деление на ноль.
    public static float SharedHealthFraction(float currentHp, float maxHp)
        => maxHp > 0f ? System.Math.Clamp(currentHp / maxHp, 0f, 1f) : 1f;

    /// Аура — один flat-бонус до всех множителей, а не скрытое добавление
    /// после защиты цели. WeakenFactor уже ограничен боевыми статусами.
    public static float OutgoingDamage(float baseDamage, float auraBonus,
        float commonMultiplier, float specialMultiplier, float weakenFactor)
        => System.Math.Max(0f, baseDamage + auraBonus)
           * commonMultiplier * specialMultiplier * weakenFactor;

    public static int GoliathJumpCount(float healthFraction, float threshold = 0.66f)
        => healthFraction < threshold ? 2 : 1;

    public static float AttackInterval(float baseSec, float specialOverrideSec,
        float rateMultiplier, float attackSlowFactor)
    {
        float interval = specialOverrideSec >= 0f ? specialOverrideSec : baseSec;
        return System.Math.Max(0.05f, interval * attackSlowFactor
            / System.Math.Max(0.05f, rateMultiplier));
    }

    /// Прямоугольное сечение луча в плоскости арены. Along/perpendicular
    /// вычисляет вызывающий код из фактических мировых позиций.
    public static bool InsideBeam(float along, float perpendicular, float length, float width)
        => along >= 0f && along <= System.Math.Max(0f, length)
           && System.Math.Abs(perpendicular) <= System.Math.Max(0f, width) * 0.5f;

    /// Микростан не суммируется: новый эффект лишь поднимает срок до своего
    /// собственного конца; естественное истечение ничем не продлевается.
    public static double TimedEffectUntil(double now, double currentUntil, float durationSec)
        => System.Math.Max(currentUntil > now ? currentUntil : now,
            now + System.Math.Max(0f, durationSec));
}
