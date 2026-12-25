using System;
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
        /// Стабильный ID экземпляра: дубликаты одного WeaponId не схлопываются.
        public string InstanceId;
        public string ConfigPath; // ожидаемый WeaponId после восстановления
        public int Level;
        public int Grade; // дизайн v2.1: грейд ставим ДО цикла Upgrade() при восстановлении
        /// Всего вложено золота в экземпляр (шаг 2-8): покупка + лвл-апы +
        /// грейд-апы. Продажа — 50 % от этого (ShopMath.SellPrice).
        public int InvestedGold;
    }

    public class StatBuild
    {
        public StatType Stat;
        /// Стабильный источник обязателен: без него нельзя снять/заменить
        /// модификатор после перехода и гарантировать идемпотентность.
        public string SourceId;
        public float Additive;
        public float Multiplicative;
    }

    public static int LevelIndex { get; set; }        // 0-based индекс в цепочке
    public static int Gold { get; set; }
    public static float Health { get; set; }
    public static int PlayerLevel { get; set; } = 1;
    public static float Xp { get; set; }
    public static bool HasState { get; private set; }  // false = свежий забег

    /// Выбор героя и специализации на экране старта (26.11): индексы
    /// выбора, заданные ДО первого уровня. Специализация применяется к
    /// статам героя один раз при старте забега (HeroSpec.Apply).
    public static int HeroIndex { get; set; }
    public static int SpecializationIndex { get; set; }
    public static bool HeroPicked { get; set; }

    /// Выбор на экране «Сложность и стартовое оружие» (26.11) — сделан
    /// ДО загрузки арены, применяется GameManager в ResolveHud: индекс
    /// сложности — в ScalingModel, стартовое оружие — первой руке героя.
    /// Не сбрасываем в Reset (как HeroIndex) — повторный заход на экран
    /// покажет прошлый выбор.
    public static int DifficultyIndex { get; set; }
    public static string StartWeaponId { get; set; } = "";

    public static readonly List<WeaponBuild> Weapons = new();
    public static readonly List<StatBuild> Stats = new();

    /// В снимок попадают только постоянные выборы игрока. Runtime/производные
    /// модификаторы пересчитываются их владельцами после загрузки новой сцены.
    public static bool IsPersistentStatSource(string sourceId)
    {
        if (string.IsNullOrEmpty(sourceId)) return false;
        return !sourceId.StartsWith("itemdyn:", StringComparison.Ordinal)
            && !sourceId.StartsWith("ricmod_", StringComparison.Ordinal)
            && !sourceId.StartsWith("tarsense_", StringComparison.Ordinal)
            && !sourceId.StartsWith("elemunity_", StringComparison.Ordinal)
            && sourceId != "siege_mode";
    }

    /// Сброс нового забега: GameManager очищает static runtime-состояние.
    public static event Action Resetting;

    /// Комбо-план (M6.3, решение владельца 15.10): порядок оружий в связке,
    /// который игрок расставил в магазине. Чисто справочный — порядок
    /// показа в HUD/магазине; кнопки в бою по-прежнему свободные.
    public static readonly List<string> ComboOrder = new();

    /// Инвентарь предметов магазина (шаг 2-5): ItemId → число купленных
    /// копий. Источник для лимитов MaxCopies на витрине (ItemMath) и для
    /// динамических эффектов (ItemDynamics). Эффекты предметов сами
    /// переносятся между уровнями как обычные модификаторы StatBlock.
    public static readonly Dictionary<string, int> ItemCopies = new();

    /// Заблокированные карточки витрины (шаг 2-9, решение владельца
    /// 18.10): индекс слота витрины → ItemId. Не рероллится ни платным
    /// рероллом, ни при переходе на следующий уровень (живёт между
    /// магазинами в течение забега).
    public static readonly Dictionary<int, string> LockedShowcase = new();

    /// Привести план к экипировке: сохранить порядок уже стоящих,
    /// докинуть новые в конец, выкинуть снятые.
    public static void SyncComboOrder(IEnumerable<string> equippedIds)
    {
        var equipped = new HashSet<string>(equippedIds);
        ComboOrder.RemoveAll(id => !equipped.Contains(id));
        foreach (var id in equippedIds)
            if (!ComboOrder.Contains(id))
                ComboOrder.Add(id);
    }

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
        ComboOrder.Clear();
        ItemCopies.Clear();
        LockedShowcase.Clear();
        Resetting?.Invoke();
    }
}
