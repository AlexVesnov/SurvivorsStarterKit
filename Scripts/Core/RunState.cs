using System.Collections.Generic;
using SuperheroSurvivors.Core;

/// Состояние забега между уровнями цепочки (M4). Статик — переживает
/// ReloadCurrentScene (как ComboSystem/RunTelemetry). GameManager снимает
/// состояние с героя при выходе через портал (CaptureFromPlayer) и
/// применяет к свежему герою в ResolveHud (ApplyToPlayer).
/// Смерть и победа — Reset(): новый забег с 1-го уровня.
public static class RunState
{
    /// Апгрейд оружия: имя ноды (Shooting и т.д.) + конфиг ПОСЛЕ эволюции
    /// (ResourcePath) + уровень. Восстанавливаем повтором Upgrade(), чтобы
    /// пережить и эволюцию, и пересборку визуала уровня.
    public class WeaponBuild
    {
        public string NodeName;
        public string ConfigPath; // ожидаемый WeaponId после восстановления
        public int Level;
    }

    public class StatBuild
    {
        public StatType Stat;
        public float Additive;
        public float Multiplicative;
    }

    public static int LevelIndex { get; set; }        // 0-based индекс в цепочке
    public static int Gold { get; set; }
    public static float Health { get; set; }
    public static int PlayerLevel { get; set; } = 1;
    public static float Xp { get; set; }
    public static bool HasState { get; private set; }  // false = свежий забег

    public static readonly List<WeaponBuild> Weapons = new();
    public static readonly List<StatBuild> Stats = new();

    public static void MarkCaptured()
    {
        HasState = true;
    }

    public static void Reset()
    {
        HasState = false;
        LevelIndex = 0;
        Gold = 0;
        Health = 0f;
        PlayerLevel = 1;
        Xp = 0f;
        Weapons.Clear();
        Stats.Clear();
    }
}
