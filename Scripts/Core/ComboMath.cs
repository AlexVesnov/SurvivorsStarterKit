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

    // ── Мостики комбо-ряда (M6.2) ─────────────────────────────────────────

    /// Антиподы — две фиксированные пары (дизайн-документ, раздел 5.1):
    /// Оружейная↔Мили и Технологичная↔Роботизированная.
    public static bool IsAntipode(ComboBranch a, ComboBranch b)
        => (a == ComboBranch.Arsenal && b == ComboBranch.Melee)
        || (a == ComboBranch.Melee && b == ComboBranch.Arsenal)
        || (a == ComboBranch.Tech && b == ComboBranch.Robo)
        || (a == ComboBranch.Robo && b == ComboBranch.Tech);

    /// Класс мостика между соседними ударами двух веток.
    public enum BridgeKind { SameBranch, Antipode, Neutral }

    public static BridgeKind ClassifyBridge(ComboBranch a, ComboBranch b)
    {
        if (a == b) return BridgeKind.SameBranch;
        if (IsAntipode(a, b)) return BridgeKind.Antipode;
        return BridgeKind.Neutral;
    }

    /// Множитель связки = 1 + Σ вкладов мостиков.
    /// Зелёный (та же ветка) +green, жёлтый (разные, не антиподы) +yellow,
    /// красный (антиподы) +red. Итог ограничен снизу 0.1 — связка не
    /// уходит в ноль/минус, но сильно страдает от красных мостиков.
    public static double BridgeMultiplier(int green, int yellow, int red,
        double greenBonus = 0.075, double yellowBonus = 0.0, double redBonus = -0.075)
    {
        double m = 1.0 + green * greenBonus + yellow * yellowBonus + red * redBonus;
        return m < 0.1 ? 0.1 : m;
    }
}
