using Godot;
using SuperheroSurvivors.Core;

namespace SuperheroSurvivors.Combat;

/// Конфигурация типа оружия — один .tres на тип. Экземпляры оружия
/// создаются из конфига; числа живут здесь, не в сценах и не в коде.
/// Задел под магазин M4: продажа/реролл/комбайн оперируют конфигами.
[GlobalClass]
public partial class WeaponConfig : Resource
{
    /// Версия заполнения ДАННЫХ, а не переключатель игровых правил.
    /// База 0 + 10 улучшений — общая схема всех героев; ресурсы других героев
    /// постепенно получат отдельную BaseLevel и авторские улучшения.
    [Export] public int SchemaVersion { get; set; } = 1;
    [Export] public string WeaponId = "";
    [Export] public string DisplayName = "";
    [Export] public string Description = "";
    /// Условный значок карточки (UI магазина/инвентаря). Арт потом —
    /// сейчас читаемый символ из системного шрифта.
    [Export] public string Symbol { get; set; } = "✦";
    /// Слот снаряжения (M5): руки/плечи/спина. Одинаковый у всех уровней
    /// и у эволюции (занимает тот же слот, что и базовое оружие).
    [Export] public WeaponSlot Slot { get; set; } = WeaponSlot.Hand;
    /// Цена в магазине между уровнями (золото). 0 = стартовое/не продаётся.
    [Export] public int Price { get; set; } = 0;
    /// Акцентный цвет единицы: VFX-заглушки (дуги, кольца, разряды) и
    /// задел под иконки. Без нового визуала (M6) читаемость — через цвет.
    [Export] public Color Tint { get; set; } = new(1f, 1f, 1f);
    /// Комбо-ветка оружия (M6.2): из неё строятся «мостики» комбо-ряда.
    [Export] public ComboBranch Branch { get; set; } = ComboBranch.Arsenal;
    /// Путь к конфигу активной способности этого оружия (M6.2) — строкой,
    /// как WeaponScenePath: PackedScene-ссылка дала бы цикл ресурсов.
    /// Оружие само спавнит способность в _Ready и садит её на свой слот.
    [Export] public string AbilityConfigPath { get; set; } = "";
    [Export] public DamageType DamageType { get; set; } = DamageType.Kinetic;
    [Export] public AttackStyle Style { get; set; } = AttackStyle.Ranged;
    /// Шкала урона (M8.1): по какой характеристике героя растёт флэт-бонус
    /// (ближний/дальний/стихийный/командование). Ортогональна Style
    /// (дистанции): стихийный крио-клинок — ближняя дистанция + эта шкала.
    [Export] public DamageScale DamageScale { get; set; } = DamageScale.Melee;
    /// Путь к сцене оружия — строкой, не ссылкой: PackedScene здесь
    /// дал бы цикл «сцена → конфиг → сцена» (ResourceLoader отказывается).
    /// Грузится при создании экземпляра оружия из конфига.
    [Export] public string WeaponScenePath { get; set; } = "";
    /// Путь к 3D-модели экипируемого модуля (GLB, папка weapon/).
    /// Пусто — оружие без постоянной модели (внутренние/энергетические
    /// модули вроде Эгиды: визуал дают эффекты). Читает WeaponVisuals.
    [Export] public string ModelPath { get; set; } = "";
    /// Путь к 3D-модели снаряда (GLB). Пусто — снаряд строится кодом
    /// (капсула/цилиндр-заглушка). Читают HomingRockets, ChainDiscs.
    [Export] public string ProjectileModelPath { get; set; } = "";
    /// Параметры трассера снаряда (24.11, Fx-слой): длина/толщина светящегося
    /// тела и хвост. Длина/радиус ≤ 0 — дефолты TracerFx (0.7 м / 0.055 м).
    /// Дата-ориентированно: пули огнестрела — длинные и тонкие, энерго-
    /// сгустки (крио/рельсотрон/репульсоры) — короткие и толстые.
    /// TracerTrail запрашивает GPU-хвост спецснаряда; обычные пули по VFX-01
    /// используют только mesh/ribbon, поэтому по умолчанию хвост выключен.
    [Export] public float TracerLength { get; set; } = -1f;
    [Export] public float TracerRadius { get; set; } = -1f;
    [Export] public bool TracerTrail { get; set; } = false;
    /// Мили-визуал «луч» (24.11, Резак): вместо дуговой ленты — короткий
    /// энерго-луч из героя в точку удара по направлению на цель.
    [Export] public bool MeleeBeam { get; set; } = false;
    /// Доп. эффект с фиолетового грейда (дизайн v2.1, раздел 4в) — какой;
    /// оранжевый усиливает. Интерпретация параметров — в классе оружия.
    [Export] public WeaponGradeEffect GradeEffect { get; set; } = WeaponGradeEffect.None;
    /// Значение эффекта на фиолетовом грейде.
    [Export] public float GradeEffectParam1 { get; set; }
    /// Значение эффекта на оранжевом грейде (усиление).
    [Export] public float GradeEffectParam2 { get; set; }
    /// Коэффициенты влияния модификаторов героя (оружие-v2, колонки
    /// «Влияние модификаторов»): какая ДОЛЯ бонусов героя применяется
    /// к этому оружию. 1 = оружие берёт всё, 0.5 = половину. Собственные
    /// лвл-апы оружия и GradeEffect коэффициенты не затрагивают.
    [Export] public float ModDamage { get; set; } = 1f;
    [Export] public float ModAttackSpeed { get; set; } = 1f;
    [Export] public float ModRange { get; set; } = 1f;
    /// Индивидуальные цены покупки грейдов из XLSX. Значения по умолчанию —
    /// fallback для старых конфигов других героев.
    [Export] public int Grade1Price { get; set; } = WeaponProgressionSchema.FirstGradePrice;
    [Export] public int Grade2Price { get; set; } = WeaponProgressionSchema.MasteryPrice;
    /// Исходные описания эффектов, не смешанные с описаниями обычных уровней.
    [Export] public string Grade1Description { get; set; } = "";
    [Export] public string Grade2Description { get; set; } = "";
    /// Боеспособное стартовое состояние любого героя. Не дублируется в Levels.
    [Export] public WeaponLevelData BaseLevel { get; set; }
    /// Десять снапшотов ПОСЛЕ обычных улучшений 1…10, БЕЗ эффектов грейдов.
    [Export] public Godot.Collections.Array<WeaponLevelData> Levels { get; set; } = new();
    /// Состояния уровней 5…10 после покупки первого грейда.
    [Export] public Godot.Collections.Array<WeaponLevelData> Grade1Levels { get; set; } = new();
    /// Состояние уровня 10 после последовательной покупки обоих грейдов.
    [Export] public WeaponLevelData Grade2Level { get; set; }

    public int NextGradePrice(int currentGrade) => currentGrade switch
    {
        1 => Grade1Price,
        2 => Grade2Price,
        _ => 0,
    };

    /// 0 → BaseLevel; обычные уровни не зависят от грейдов. Снапшоты грейдов
    /// выбираются ТОЛЬКО по купленному grade. Старые ресурсы без новых массивов
    /// безопасно продолжают читать обычные Levels.
    public WeaponLevelData GetLevel(int level, int grade = 1)
    {
        if (level < WeaponProgressionSchema.BaseLevel || level > WeaponProgressionSchema.MaxLevel)
            throw new System.ArgumentOutOfRangeException(nameof(level));
        if (level == WeaponProgressionSchema.BaseLevel)
        {
            if (BaseLevel != null) return BaseLevel;
            if (Levels.Count > 0 && Levels[0] != null) return Levels[0];
            throw new System.InvalidOperationException($"{WeaponId}: не заполнена боеспособная база 0");
        }
        if (level > Levels.Count)
            throw new System.InvalidOperationException($"{WeaponId}: улучшение {level} ещё не заполнено; доступно {Levels.Count}");

        if (grade >= 3 && level == WeaponProgressionSchema.MaxLevel && Grade2Level != null)
            return Grade2Level;
        if (grade >= 2 && level >= WeaponProgressionSchema.FirstGradeGate)
        {
            int index = level - WeaponProgressionSchema.FirstGradeGate;
            if (index < Grade1Levels.Count && Grade1Levels[index] != null)
                return Grade1Levels[index];
        }
        return Levels[level - 1] ?? throw new System.InvalidOperationException($"{WeaponId}: пустое улучшение {level}");
    }
}
