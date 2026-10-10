namespace SuperheroSurvivors.Core;

/// Математика канала времени в зоне (M4, решения владельца 10.10):
/// внутри зоны можно ДВИГАТЬСЯ — прогресс идёт, пока герой в радиусе;
/// урон канал НЕ прерывает; вышел из зоны — прогресс МЕДЛЕННО ТАЕТ
/// (доля полной шкалы в секунду, не наказание-мгновенный сброс).
/// Чистая логика без Godot — юнит-тестируется.
public static class ChannelMath
{
    /// Один тик канала. progressSec — накопленный прогресс, inside — герой
    /// в зоне, durationSec — полная длительность, decayFractionPerSec —
    /// какая доля ПОЛНОЙ шкалы тает за секунду вне зоны (0.1 = 10 с на полный
    /// спад). Возвращает новый прогресс в секундах, [0, durationSec].
    public static float Tick(float progressSec, bool inside, double delta,
        float durationSec, float decayFractionPerSec)
    {
        if (durationSec <= 0f) return 0f;
        float next = inside
            ? progressSec + (float)delta
            : progressSec - durationSec * decayFractionPerSec * (float)delta;
        return System.Math.Clamp(next, 0f, durationSec);
    }

    /// Канал завершён: прогресс набран полностью.
    public static bool IsComplete(float progressSec, float durationSec)
        => durationSec > 0f && progressSec >= durationSec;
}
