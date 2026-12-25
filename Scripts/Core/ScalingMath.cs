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

    /// Первые 30 с уровня HP от времени НЕ растёт (решение владельца
    /// 20.12): на старте герой ещё слабый, а ранний прирост съедал порог
    /// «одно попадание = один труп» уже на 7-й секунде. Компенсация —
    /// чуть более частый ранний спавн (GameManager, ×0.85 до 30 с).
    public const float EarlyGrowthDelaySec = 30.0f;

    /// HP орды: линейный рост по времени (позиция владельца: внутри уровня —
    /// обе кривые растут), плюс ступень энрейджа. До 30-й секунды множитель
    /// времени = 1 (мёртвая зона), рост идёт только от уровня героя.
    public static float HordeHpMultiplier(double levelTimeSec, float hordeHpPerMinute, int enrageStage, float enrageHpBonusPerStage)
        => 1f + hordeHpPerMinute * (float)System.Math.Max(0.0, levelTimeSec - EarlyGrowthDelaySec) / 60f + enrageStage * enrageHpBonusPerStage;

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

    /// Затухание скорости отброса, м/с² (Enemy гасит _knockback этой
    /// величиной каждый физтик). Вынесено в константу, чтобы перевод
    /// «метры смещения → импульс» (KnockbackImpulseForMeters) опирался
    /// на то же затухание, что и сам отброс (22.12, оружие-v2: отталкивание
    /// в данных оружия — метры, не м/с).
    public const float KnockbackDecayPerSec = 10f;

    /// Импульс (м/с) для желаемого смещения в метрах: при равнозамедленном
    /// затухании KnockbackDecayPerSec путь s = v²/(2a) → v = √(2as).
    /// Knockback=4 м → импульс ≈ 8,944 м/с, смещение (до резиста) ровно 4 м.
    public static float KnockbackImpulseForMeters(float meters)
        => System.MathF.Sqrt(2f * KnockbackDecayPerSec * System.MathF.Max(meters, 0f));

    /// Импульс после резиста класса (доля 0..0.95). Резист задан в МЕТРАХ
    /// смещения: путь ∝ v², поэтому скорость умножается на √(1 − резист),
    /// а не на (1 − резист). Иначе 60 % резиста удар 4 м превращали в 0,64 м
    /// вместо заявленных 1,6 м. Кап 95 % сохраняет минимальное смещение босса.
    public static float ResistedKnockback(float impulse, float resist)
        => impulse * System.MathF.Sqrt(1f - System.Math.Clamp(resist, 0f, 0.95f));

    /// Кап суммарного импульса защищает от накопления дробью, но одиночный
    /// тяжёлый удар не обрезается ниже своего заявленного смещения.
    public static float KnockbackAccumulationCap(float resistedImpulse, float baseCap)
        => System.MathF.Max(System.MathF.Max(0f, baseCap), System.MathF.Max(0f, resistedImpulse));

    /// Множитель скорости конкретного врага: цель в м/с = fraction × текущая
    /// stats-based скорость героя (без SlowFactor), дальше пересчёт в множитель
    /// СОБСТВЕННОЙ базы врага — медленные типы остаются относительно медленными.
    /// fraction ≤ 0 — без изменений (множитель 1), см. EnrageSpeedFraction.
    public static float EnrageSpeedMultiplier(float fraction, float heroCurrentSpeed, float enemyBaseSpeed)
    {
        if (fraction <= 0f) return 1f;
        return enemyBaseSpeed <= 0.01f ? 1f : fraction * heroCurrentSpeed / enemyBaseSpeed;
    }

    /// Повторное наложение эффекта «сильнейший wins»: старая сила участвует,
    /// только пока эффект активен. После истечения новая слабая версия начинается
    /// с нового значения, а не наследует прежние 60 %; сроки берутся по максимуму.
    public static float MergeStrongestTimedEffect(float currentStrength, double currentUntil,
        float newStrength, double newDurationSec, double now, out double mergedUntil)
    {
        bool active = currentUntil > now;
        mergedUntil = System.Math.Max(active ? currentUntil : 0.0,
            now + System.Math.Max(0.0, newDurationSec));
        return active ? System.MathF.Max(currentStrength, newStrength) : newStrength;
    }

    /// Детерминированная позиция призыва в кольце вокруг владельца.
    /// Углы равномерно распределяют стаю; золотое сечение разносит радиусы,
    /// чтобы миньоны не появлялись в одной точке. Godot здесь не нужен.
    public static (float X, float Z) SummonOffset(int index, int total, float minRadius, float maxRadius)
    {
        int i = System.Math.Max(0, index);
        float angle = 2f * System.MathF.PI * i / System.Math.Max(1, total);
        float min = System.MathF.Max(0f, minRadius);
        float max = System.MathF.Max(min, maxRadius);
        float radialT = (i * 0.61803398875f) % 1f;
        float radius = min + (max - min) * radialT;
        return (System.MathF.Cos(angle) * radius, System.MathF.Sin(angle) * radius);
    }

    /// Призыв не может оказаться за невидимой стеной арены; высоту берём
    /// у владельца, а не у игрока (общая плоскость пола фиксируется в Enemy).
    public static (float X, float Y, float Z) ClampSummonPosition(
        float x, float y, float z, float arenaHalfExtent)
    {
        float limit = System.MathF.Max(0f, arenaHalfExtent);
        return (System.Math.Clamp(x, -limit, limit), y, System.Math.Clamp(z, -limit, limit));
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

    /// Собирает новые фазы босса за тик. HP-пороги идут последовательно,
    /// но timer-only записи их не блокируют. Таймеры проверяются отдельно
    /// и независимо от HP. triggered хранит индексы уже показанных фаз:
    /// повторного события не будет даже у записи с двумя условиями.
    /// dueIndices — переиспользуемый вызывающим список, очищается здесь.
    public static void CollectDueBossPhases(float hpFraction, double fightSec,
        IReadOnlyList<(float HpFraction, float AfterSec)> phases,
        ISet<int> triggered, List<int> dueIndices)
    {
        dueIndices.Clear();
        if (phases == null || phases.Count == 0) return;

        // Большой урон может пройти несколько HP-порогов за один тик.
        // Уже сработавшая смешанная фаза тоже считается пройденной ступенью.
        for (int i = 0; i < phases.Count; i++)
        {
            var (hpAt, _) = phases[i];
            if (triggered.Contains(i)) continue;
            if (hpAt <= 0f) continue; // timer-only не участвует в HP-цепочке
            if (hpFraction > hpAt) break;
            triggered.Add(i);
            dueIndices.Add(i);
        }

        // Независимые однократные события: порядок записи в ресурсе и HP
        // босса не могут ни отменить, ни отложить наступивший таймер.
        for (int i = 0; i < phases.Count; i++)
        {
            var (_, secAt) = phases[i];
            if (secAt <= 0f || fightSec < secAt || !triggered.Add(i)) continue;
            dueIndices.Add(i);
        }
        dueIndices.Sort(); // телеграфы и призывы сохраняют порядок ресурса
    }

    /// HP-фазы задают текущий HP-множитель, независимые таймерные события
    /// умножаются поверх него. Например, Охота 1,8 × Возмездие 1,6 = 2,88.
    public static float BossOutgoingDamage(float hpPhaseMultiplier, float timerMultiplier)
        => System.MathF.Max(0f, hpPhaseMultiplier) * System.MathF.Max(0f, timerMultiplier);

    /// Казнь (M3): против элиты/мини-босса/босса — доля макс. HP, не смерть.
    /// fraction — доля от MaxLifepoints (данные ComboDefinition).
    public static float ExecuteDamage(float maxLifepoints, bool isExecuteResist, float fraction)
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
