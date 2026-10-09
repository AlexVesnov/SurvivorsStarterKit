using System;

namespace SuperheroSurvivors.Core;

/// Математика окон тайминг-бонусов комбо. Чистая логика вне Godot —
/// тестируется юнит-тестами. Окна измеряются в физических тиках 60 Гц,
/// как всё тайминговое в проекте (дизайн-документ).
public static class ComboMath
{
    public const int TicksPerSecond = 60;

    /// Секунды окна → тики. Окно 0 и меньше = «без окна».
    public static int WindowTicks(double windowSec)
        => windowSec <= 0 ? 0 : (int)Math.Round(windowSec * TicksPerSecond);

    /// Статус «свежий», если прошло не больше windowTicks с appliedAt.
    /// appliedAt <= 0 означает «статуса не было» (время поджога не писалось).
    public static bool IsFresh(double appliedAt, double now, int windowTicks)
        => windowTicks > 0 && appliedAt > 0 && (now - appliedAt) * TicksPerSecond <= windowTicks;
}
