using System.Collections.Generic;

namespace SuperheroSurvivors.Core;

/// Математика прогрессии M3 — чистые функции, тестируются без Godot.
/// Источник форм: docs/исследование-скейлинга.md (датамайн Brotato/VS/DRG:S/RoR2)
/// + решения владельца из заметок дня 6. Вся калибровка — данные ScalingModel.
public static class ScalingMath
{
    /// Ступень enrage: 0 до порога, дальше целое число полных ступеней.
    /// Ровно на пороге enrage уже активен (ступень 1).
    /// levelTimeSec — время внутри текущего уровня.
    public static int EnrageStage(double levelTimeSec, double enrageStartSec, double stageSec)
    {
        if (levelTimeSec < enrageStartSec || stageSec <= 0) return 0;
        return (int)((levelTimeSec - enrageStartSec) / stageSec) + 1;
    }

    /// HP орды: линейный рост по времени (позиция владельца: внутри уровня —
    /// линейно и ощутимо, Brotato-стиль по волне) + ускорение от enrage.
    /// hordeHpPerMinute = +доля базового HP за минуту.
    public static float HordeHpMultiplier(double levelTimeSec, float hordeHpPerMinute, int enrageStage, float enrageHpBonusPerStage)
        => 1f + hordeHpPerMinute * (float)levelTimeSec / 60f + enrageStage * enrageHpBonusPerStage;

    /// Урон орды: линейно, медленнее HP (датамайн Brotato: ~0.6 от прироста HP).
    public static float HordeDamageMultiplier(double levelTimeSec, float hordeDamagePerMinute, int enrageStage, float enrageDamageBonusPerStage)
        => 1f + hordeDamagePerMinute * (float)levelTimeSec / 60f + enrageStage * enrageDamageBonusPerStage;

    /// Интервал спавна: гиперболическое снижение к минимуму, на ступень enrage
    /// множится на коэффициент (<1 = чаще). Темп спавна — здесь; скорость
    /// врагов в enrage — отдельно, EnrageSpeedFraction/Multiplier ниже
    /// (решение владельца 10.10 отменяет «скорость не скейлится никогда»
    /// из дня 6 — кайт энрейджа должен заканчиваться).
    public static float SpawnInterval(double levelTimeSec, float start, float min, float halvingSec, int enrageStage, float enrageIntervalFactor)
    {
        float baseInterval = halvingSec > 0
            ? System.Math.Max(min, start / (1f + (float)levelTimeSec / halvingSec))
            : start;
        return System.Math.Max(min * 0.5f, baseInterval * (float)System.Math.Pow(enrageIntervalFactor, enrageStage));
    }

    /// Сколько врагов за тик спавна: +perMinute за каждую минуту, потолок
    /// задан моделью. perMinute float (0.5 — плотность растёт каждые 2 мин).
    public static int SpawnBatch(double levelTimeSec, float perMinute, int max)
        => System.Math.Clamp(1 + (int)(levelTimeSec / 60.0 * perMinute), 1, max);

    /// Доля базовой скорости героя для текущего счётчика разносчиков enrage.
    /// Индекс за пределами массива — последний элемент (потолок эскалации).
    /// Дробь ≤ 0 — служебное значение «без изменений» (скорость не трогаем);
    /// введено после плейтеста 12.10: значение 1.0 читалось как «скорость
    /// врага = 100% базы героя» и мгновенно разгоняло орду на старте enrage.
    public static float EnrageSpeedFraction(int enrageMiniBossCount, IReadOnlyList<float> fractions)
    {
        if (fractions == null || fractions.Count == 0) return 1f;
        int i = System.Math.Clamp(enrageMiniBossCount, 0, fractions.Count - 1);
        return fractions[i];
    }

    /// Импульс отброса после резиста класса (доля 0..0.95, кап — даже
    /// супербосс смещается от тяжёлого удара чуть-чуть: полная неподвижность
    /// читалась бы как «иммунитет» и ломала бы контр-пики отбросом).
    /// Плейтест 16.10: без резиста дробь Мясорубки копила импульс
    /// по 3 м/с за пеллету и уносила босса за полэкрана.
    public static float ResistedKnockback(float impulse, float resist)
        => impulse * (1f - System.Math.Clamp(resist, 0f, 0.95f));

    /// Множитель скорости конкретного врага: цель в м/с = fraction × база
    /// героя, дальше пересчёт в множитель его СОБСТВЕННОЙ базы — медленные
    /// типы (босс 2.0) остаются относительно медленными, догоняет орда.
    /// fraction ≤ 0 — без изменений (множитель 1), см. EnrageSpeedFraction.
    public static float EnrageSpeedMultiplier(float fraction, float heroBaseSpeed, float enemyBaseSpeed)
    {
        if (fraction <= 0f) return 1f;
        return enemyBaseSpeed <= 0.01f ? 1f : fraction * heroBaseSpeed / enemyBaseSpeed;
    }

    /// Элита: HP × уровень игрока на момент спавна (VS-автобаланс,
    /// исследование 3.4). baseHp — уже с аффиксом и базовым множителем модели.
    public static int EliteHp(float baseHp, int playerLevel, float hpPerPlayerLevel)
        => CeilingToInt(baseHp + playerLevel * hpPerPlayerLevel);

    /// Мини-босс: k × уровень игрока (решение владельца день 6).
    public static int MiniBossHp(int playerLevel, float hpPerPlayerLevel)
        => CeilingToInt(playerLevel * hpPerPlayerLevel);

    /// Супербосс: k × уровень игрока + собственный множитель модели.
    public static int BossHp(int playerLevel, float hpPerPlayerLevel, float bossHpMultiplier)
        => CeilingToInt(playerLevel * hpPerPlayerLevel * bossHpMultiplier);

    /// Фаза босса: индекс последнего порога, который достигнут. Пороги —
    /// (доля HP > 0, секунд боя > 0): срабатывает, если hpFraction <= HpFraction
    /// ИЛИ прошло AfterSec с начала боя. hpFraction = текущий HP / макс. HP.
    /// Возвращает 0..phases.Count (0 = исходная фаза, мутаций нет).
    public static int CurrentPhase(float hpFraction, double fightSec, IReadOnlyList<(float HpFraction, float AfterSec)> phases)
    {
        int reached = 0;
        for (int i = 0; i < phases.Count; i++)
        {
            var (hpAt, secAt) = phases[i];
            bool byHp = hpAt > 0f && hpFraction <= hpAt;
            bool byTime = secAt > 0f && fightSec >= secAt;
            if (byHp || byTime) reached = i + 1;
            else break; // пороги проверяются по порядку
        }
        return reached;
    }

    /// Казнь (M3): против элиты/мини-босса/босса — доля макс. HP, не смерть.
    /// fraction — доля от MaxLifepoints (данные ComboDefinition).
    public static float ExecuteDamage(int maxLifepoints, bool isExecuteResist, float fraction)
        => isExecuteResist ? maxLifepoints * fraction : 1_000_000f;

    /// Баланс 15.10: потолок живых рендж-врагов = база + за блок забега
    /// (5 уровней). Первый блок — только база; дальше стрелков больше.
    public static int RangedAliveCap(int blockIndex, int baseCap, int perBlock)
        => System.Math.Max(0, baseCap + System.Math.Max(0, blockIndex) * perBlock);

    /// Баланс 16.10 (плейтест): значение массива «по уровню в блоке».
    /// Индекс за пределами массива — крайний элемент; пустой массив —
    /// запасное значение fallback.
    public static T LevelAt<T>(IReadOnlyList<T> values, int levelInBlock, T fallback)
    {
        if (values == null || values.Count == 0) return fallback;
        return values[System.Math.Clamp(levelInBlock, 0, values.Count - 1)];
    }

    /// Баланс 16.10 (плейтест, решение владельца): старт enrage с учётом
    /// УРОВНЯ СЛОЖНОСТИ (выбирается перед забегом, диздок 6.1): 0 в массиве =
    /// «эскалации на этой сложности нет» (double.MaxValue — ступень никогда
    /// не наступит). Пустой массив — fallback «полного контакта».
    public static double EnrageStartForLevel(IReadOnlyList<float> starts, int levelInBlock, double fallback)
    {
        float v = LevelAt(starts, levelInBlock, (float)fallback);
        return v <= 0f ? double.MaxValue : v;
    }

    private static int CeilingToInt(float v) => (int)System.Math.Ceiling(v);
}
