using System;

namespace SuperheroSurvivors.Core;

/// Ранг редкости апгрейдов (дизайн v2.1): стандарт жанра, легко считывается.
/// Цвет = ТОЛЬКО редкость (ветка оружия — иконкой, решение 17.10).
public enum RarityRank
{
    Green = 0,   // зелёный   — слабый
    Blue = 1,    // синий     — нормальный
    Purple = 2,  // фиолетовый — сильный
    Orange = 3,  // оранжевый — легендарный
}

/// Редкость левел-апа (M9.1а, дизайн v2.1) — чистые функции, тестируются.
/// Ось — УРОВЕНЬ ЗАБЕГА 1–20 (блок × 5 + уровень в блоке): монотонна весь
/// забег. Таблица 20×4 — адаптация шансов Teamfight Tactics (владелец
/// смягчил ввод высоких рангов: v2). Добавки к эффективному уровню:
/// 5-я ступень сложности (+1 — решение владельца 17.10, сдвиг для прочих
/// ступеней отменён) и стат «Самосовершенствование» (целая единица = +1
/// уровень, эффект редкости статуса, раздел 4б).
public static class RarityMath
{
    public const int MaxRunLevel = 20;

    /// [уровень − 1, ранг] = шанс в процентах. Сумма строки всегда 100
    /// (проверяется тестами). Гейтинг: фиолетовый с 5-го (тизер блока 2),
    /// оранжевый с 14-го, зелёный уходит после 15-го.
    private static readonly float[,] Table =
    {
        { 100, 0, 0, 0 },   // 1
        { 100, 0, 0, 0 },   // 2
        { 80, 20, 0, 0 },   // 3
        { 65, 35, 0, 0 },   // 4
        { 50, 40, 10, 0 },  // 5
        { 42, 43, 15, 0 },  // 6
        { 40, 40, 20, 0 },  // 7
        { 35, 40, 25, 0 },  // 8
        { 30, 40, 30, 0 },  // 9
        { 25, 40, 35, 0 },  // 10
        { 20, 42, 38, 0 },  // 11
        { 12, 43, 45, 0 },  // 12
        { 10, 40, 50, 0 },  // 13
        { 8, 34, 48, 10 },  // 14
        { 6, 33, 48, 13 },  // 15
        { 0, 30, 47, 23 },  // 16
        { 0, 25, 46, 29 },  // 17
        { 0, 18, 48, 34 },  // 18
        { 0, 15, 48, 37 },  // 19
        { 0, 10, 50, 40 },  // 20
    };

    /// Эффективный уровень для таблицы: сдвиг только для 5-й ступени
    /// сложности (+1) — решение владельца 17.10: ступень сложности это
    /// выбор игрока, таблицу сдвигать не нужно (был DifficultyIndex − 1,
    /// отменён). «Самосовершенствование» — +1 за целую единицу,
    /// кламп 1…20 (кап: последняя строка таблицы).
    public static int EffectiveRunLevel(int runLevel, int difficultyIndex, float selfImprovement)
    {
        int shift = (difficultyIndex >= 4 ? 1 : 0) + (int)MathF.Max(0f, selfImprovement);
        return Math.Clamp(runLevel + shift, 1, MaxRunLevel);
    }

    /// Максимально доступный ранг на уровне (для правила жалости).
    public static RarityRank MaxRankAt(int effectiveLevel)
    {
        int row = Math.Clamp(effectiveLevel, 1, MaxRunLevel) - 1;
        for (int rank = 3; rank >= 0; rank--)
            if (Table[row, rank] > 0f) return (RarityRank)rank;
        return RarityRank.Green;
    }

    /// Один ролл ранга. rng — источник [0, 1) (GD.Randf в проде,
    /// константы в тестах).
    public static RarityRank RollRank(int effectiveLevel, Func<float> rng)
    {
        int row = Math.Clamp(effectiveLevel, 1, MaxRunLevel) - 1;
        float roll = rng() * 100f;
        float acc = 0f;
        for (int rank = 0; rank < 4; rank++)
        {
            acc += Table[row, rank];
            if (roll < acc) return (RarityRank)rank;
        }
        return RarityRank.Green; // rng = 1.0 ровно — защита от края
    }

    /// Набор рангов для витрины (count опций) с правилом жалости:
    /// минимум одна опция максимально доступного ранга (решение 17.10 —
    /// защита от «4 зелёных на 15-м уровне»).
    public static RarityRank[] RollRanks(int effectiveLevel, int count, Func<float> rng)
    {
        var ranks = new RarityRank[Math.Max(count, 0)];
        for (int i = 0; i < ranks.Length; i++)
            ranks[i] = RollRank(effectiveLevel, rng);

        var maxRank = MaxRankAt(effectiveLevel);
        bool hasMax = false;
        foreach (var r in ranks) hasMax |= r == maxRank;
        if (ranks.Length > 0 && !hasMax)
            ranks[0] = maxRank;
        return ranks;
    }

    /// Значение шкалы по рангу: values[0] — зелёный. Шкалы короче 4
    /// значений (броня без оранжевого) клампятся к последнему элементу.
    public static float RankValue(float[] values, RarityRank rank)
    {
        if (values == null || values.Length == 0) return 0f;
        return values[Math.Min((int)rank, values.Length - 1)];
    }

    /// Ранг награды сундука (M9.1е, дизайн 4а) — взвешенный ролл внутри
    /// диапазона блока забега, НЕ ниже синего: блок 1 — синий; блок 2 —
    /// синий/фиолетовый; блок 3 — все три; блок 4 — фиолетовый/оранжевый
    /// приоритетно, синий редко. rng — [0, 1).
    public static RarityRank RollChestRank(int runLevel, float rng)
    {
        int block = Math.Clamp((runLevel - 1) / 5, 0, 3);
        var (blue, purple, orange) = block switch
        {
            0 => (100f, 0f, 0f),
            1 => (60f, 40f, 0f),
            2 => (40f, 35f, 25f),
            _ => (10f, 45f, 45f),
        };
        float roll = rng * (blue + purple + orange);
        if (roll < blue) return RarityRank.Blue;
        if (roll < blue + purple) return RarityRank.Purple;
        return RarityRank.Orange;
    }

    /// Отладка/телеметрия: шанс ранга на уровне, %.
    public static float ChancePercent(int effectiveLevel, RarityRank rank)
    {
        int row = Math.Clamp(effectiveLevel, 1, MaxRunLevel) - 1;
        return Table[row, (int)rank];
    }

    /// Веса рангов на уровне — строка таблицы, индекс = (int)RarityRank.
    /// Шаг 2-5: взвешенный пул предметов магазина — карточки предметов
    /// падают с этими весами (по эффективному уровню забега), оружейные
    /// карточки весов не используют.
    public static float[] RankWeights(int effectiveLevel)
    {
        int row = Math.Clamp(effectiveLevel, 1, MaxRunLevel) - 1;
        var weights = new float[4];
        for (int rank = 0; rank < 4; rank++)
            weights[rank] = Table[row, rank];
        return weights;
    }
}
