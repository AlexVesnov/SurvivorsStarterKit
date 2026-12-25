namespace SuperheroSurvivors.Core;

/// Чистая математика опыта: порог относится к ТЕКУЩЕМУ уровню,
/// а неизрасходованный опыт переносится на следующий.
public static class XpMath
{
    public static float Threshold(int level)
    {
        float l = System.Math.Max(level, 1);
        return 5f + 10f * l + 3f * l * l;
    }

    /// Снимает ровно один порог. Вызывающая сторона сначала показывает выбор,
    /// затем фиксирует новый уровень и только после этого проверяет следующий.
    public static float ConsumeThreshold(float xp, int level)
        => System.Math.Max(0f, xp - Threshold(level));

    /// Детерминированный расчёт цепочки для тестов и валидаторов данных.
    /// Возвращает уровень, остаток и число необходимых последовательных выборов.
    public static (int Level, float RemainingXp, int Choices) ResolveChain(
        int startingLevel, float xp, int maxChoices = 1000)
    {
        int level = System.Math.Max(1, startingLevel);
        float remaining = System.Math.Max(0f, xp);
        int choices = 0;
        while (choices < System.Math.Max(0, maxChoices) && remaining >= Threshold(level))
        {
            remaining = ConsumeThreshold(remaining, level);
            level++;
            choices++;
        }
        return (level, remaining, choices);
    }
}
