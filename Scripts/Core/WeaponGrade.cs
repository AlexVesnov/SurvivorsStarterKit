using System;

namespace SuperheroSurvivors.Core;

/// Общие грейды оружия всех героев — чистые функции, тестируются.
/// База 0 + 10 улучшений вместо 20 уровней, два
/// грейд-апа — после 5-го и 10-го уровней. Три цвета: зелёный → синий
/// после первой покупки → фиолетовый после второй. Уровни 6–10 не меняют
/// цвет сами и не требуют первого грейда. Оранжевый для оружия выведен —
/// оранжевый остаётся рангом предметов магазина и механик сундука.
/// Уровни оружия НЕ привязаны к уровням блоков: качаются покупками в
/// витрине магазина и сундуками; грейды — отдельные необязательные покупки.
public static class WeaponGrade
{
    public const int MaxGrade = 3;   // 1 зелёный … 3 фиолетовый (4 — legacy)
    public const int LevelsPerGrade = 5;
    public const int MaxLevel = 10;

    /// Legacy-соответствие уровня и грейда для старой NeedsTierUp.
    /// В схеме 3 фактический грейд хранится отдельно и из уровня не выводится.
    public static int GradeForLevel(int level)
        => Math.Clamp((Math.Clamp(level, 1, MaxLevel) - 1) / LevelsPerGrade + 1, 1, 2);

    /// Множитель характеристик грейда (урон/дальность/отброс ×,
    /// кулдаун ÷). Перекалибровано под 3 грейда (19.12): базовый зелёный
    /// ×1.0, синий ×1.35, фиолетовый ×1.75 (усиление вместо выведенного
    /// оранжевого). Множители — на калибровку баланса.
    public static float Mult(int grade) => grade switch
    {
        1 => 1.00f,
        2 => 1.35f,
        3 => 1.75f,
        4 => 2.00f,   // legacy-сейвы с оранжевым — не ломаем
        _ => 1.00f,
    };

    /// Точки апа: на 5-м открывает синий диапазон уровней, на 10-м —
    /// фиолетовое «мастерство».
    public static bool IsTierGate(int level) => level is 5 or 10;

    /// Цена апа на уровне (золото). 10-й — «мастерство» до фиолетового
    /// (дорого: финальный грейд без следующих уровней).
    public static int TierUpCost(int level) => level switch
    {
        5 => 100,
        10 => 350,
        _ => 0,
    };

    /// Только legacy-совместимость. В схеме 3 обычные уровни не блокируются;
    /// доступность отдельной покупки грейда определяет CanGradeUp.
    public static bool NeedsTierUp(int level, int grade)
        => IsTierGate(level) && grade <= GradeForLevel(level);

    /// Грейд 1 можно купить после уровня 5; грейд 2 — только после уровня 10
    /// и уже купленного грейда 1. Обычные уровни этой функцией НЕ блокируются.
    public static bool CanGradeUp(int level, int grade)
        => (level >= LevelsPerGrade && grade == 1)
            || (level >= MaxLevel && grade == 2);

    /// Старое название точки покупки второго грейда оставлено для вызовов
    /// старых сцен; новая логика использует CanGradeUp.
    public static bool CanMasterUp(int level, int grade) => CanGradeUp(level, grade) && grade == 2;

    /// В новой схеме первый купленный грейд включает эффект, второй усиливает.
    /// Для старых конфигов AutoWeapon сохраняет прежний порог отдельно.
    public static bool EffectActive(int grade) => grade >= 2;
    public static bool EffectEnhanced(int grade) => grade >= 3;

    public static string Name(int grade) => grade switch
    {
        1 => "зелёный",
        2 => "синий",
        3 => "фиолетовый",
        4 => "оранжевый",   // legacy
        _ => "серый",       // legacy-сейвы
    };
}
