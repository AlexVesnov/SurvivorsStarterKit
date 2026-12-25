using System;
using Godot;
using SuperheroSurvivors.Core;

/// Центральная шина событий (C# events, не Godot-сигналы).
/// Сюда подписываются UI, комбо-детектор (M2), аналитика.
/// Все события поднимаются с физического тика — время игры, не рендера.
public static class GameEvents
{
    // Бой
    public static event Action<Enemy, DamageResult> EnemyDamaged;
    public static event Action<Enemy, DamageResult> EnemyDied;  // последний удар (M3/2-7: контекст для проков)
    public static event Action<Enemy> EnemySpawned;        // M3: телеметрия TTK
    public static event Action<Enemy> PlayerDodged;        // 2-7: проки на уклонении; Enemy — атаковавший (null — выжигание/выстрел)
    public static event Action<float> PlayerDamaged;   // фактический урон после брони
    public static event Action<float> PlayerHealed;
    public static event Action PlayerDied;                 // M3: телеметрия минуты смерти

    // Прогрессия
    public static event Action<float, float> XpChanged;     // (текущий, нужно для уровня)
    public static event Action<int> LevelChanged;           // новый уровень
    public static event Action<int> GoldChanged;            // всего золота (M4: экономика подбора)
    public static event Action<string> WeaponEvolved;       // id конфига нового оружия
    public static event Action CoinPicked;                  // 2-7: проки на подборе монеты

    // M4: структура забега — задача этажа, портал, цепочка уровней, победа
    public static event Action<int, string> LevelStarted;               // (индекс в цепочке, имя)
    public static event Action<string, double> ObjectiveCompleted;      // (тип задачи, длительность до выполнения, сек уровня)
    public static event Action PortalOpened;
    public static event Action PortalUsed;                              // уход с уровня через портал
    public static event Action Victory;                                 // финальный супербосс убит

    // M4: сундуки и гемблинг enrage — телеметрия калибровки
    public static event Action<string> ChestDropped;                    // источник: Horde/Elite/MiniBoss/EnrageMiniBoss
    public static event Action<string> ChestOpened;                     // что выбрали (Title карты)
    public static event Action<string[], string> LevelUpChoice;         // (предложено, выбрано) — телеметрия витрины

    // Комбо (M2): сработало определение комбо — UI показывает имя всплывашкой
    public static event Action<string, Vector3> ComboTriggered; // (имя комбо, позиция)

    // M3: вход босса/мини-босса в фазу — телеграф (текст/звук позже) + призыв
    public static event Action<Enemy, string, Vector3, int> EnemyPhaseChanged; // (источник, имя фазы, позиция, сколько призвать)

    // M3: enrage перешёл на новую ступень (0 = ступеней нет) — телеграф эскалации
    public static event Action<int> EnrageStageChanged;

    public static void RaiseEnemyDamaged(Enemy enemy, DamageResult result) => EnemyDamaged?.Invoke(enemy, result);
    public static void RaiseEnemyDied(Enemy enemy, DamageResult result) => EnemyDied?.Invoke(enemy, result);
    public static void RaiseEnemySpawned(Enemy enemy) => EnemySpawned?.Invoke(enemy);
    public static void RaisePlayerDamaged(float amount) => PlayerDamaged?.Invoke(amount);
    public static void RaisePlayerDodged(Enemy attacker) => PlayerDodged?.Invoke(attacker);
    public static void RaisePlayerHealed(float amount) => PlayerHealed?.Invoke(amount);
    public static void RaisePlayerDied() => PlayerDied?.Invoke();
    public static void RaiseXpChanged(float current, float needed) => XpChanged?.Invoke(current, needed);
    public static void RaiseLevelChanged(int level) => LevelChanged?.Invoke(level);
    public static void RaiseGoldChanged(int gold) => GoldChanged?.Invoke(gold);
    public static void RaiseCoinPicked() => CoinPicked?.Invoke();
    public static void RaiseWeaponEvolved(string weaponId) => WeaponEvolved?.Invoke(weaponId);
    public static void RaiseLevelStarted(int levelIndex, string levelName) => LevelStarted?.Invoke(levelIndex, levelName);
    public static void RaiseObjectiveCompleted(string objectiveType, double levelTimeSec) => ObjectiveCompleted?.Invoke(objectiveType, levelTimeSec);
    public static void RaisePortalOpened() => PortalOpened?.Invoke();
    public static void RaisePortalUsed() => PortalUsed?.Invoke();
    public static void RaiseVictory() => Victory?.Invoke();
    public static void RaiseChestDropped(string source) => ChestDropped?.Invoke(source);
    public static void RaiseChestOpened(string pickedTitle) => ChestOpened?.Invoke(pickedTitle);
    public static void RaiseLevelUpChoice(string[] offered, string picked) => LevelUpChoice?.Invoke(offered, picked);
    public static void RaiseComboTriggered(string comboName, Vector3 position) => ComboTriggered?.Invoke(comboName, position);
    public static void RaiseEnemyPhaseChanged(Enemy source, string phaseName, Vector3 position, int summonCount) => EnemyPhaseChanged?.Invoke(source, phaseName, position, summonCount);
    public static void RaiseEnrageStageChanged(int stage) => EnrageStageChanged?.Invoke(stage);
}
