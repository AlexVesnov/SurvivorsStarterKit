using System;
using System.Collections.Generic;
using SuperheroSurvivors.Core;

namespace SuperheroSurvivors.Tests;

/// Мини-раннер: Check бросает при несовпадении, в конце — итог и код выхода.
/// Намеренно без xUnit/NUnit: проект должен собираться и запускаться офлайн,
/// без обращений к NuGet. Команда: dotnet run --project Tests
internal static class Program
{
    private static int _passed;
    private static int _failed;

    private static bool Eq(float a, float b) => Math.Abs(a - b) < 1e-4f;

    private static void Check(string name, bool condition)
    {
        if (condition) { _passed++; Console.WriteLine($"  ok   {name}"); }
        else { _failed++; Console.WriteLine($"  FAIL {name}"); }
    }

    private static void Main()
    {
        Console.WriteLine("StatBlock:");
        TestStatBlock();

        Console.WriteLine("DamageInfo:");
        TestDamageInfo();

        Console.WriteLine("DamageInfo + статусы:");
        TestStatuses();

        Console.WriteLine("TargetingMath:");
        TestTargetingMath();

        Console.WriteLine("ComboMath (окна тайминг-бонусов):");
        TestComboMath();

        Console.WriteLine();
        Console.WriteLine($"Итого: {_passed} ок, {_failed} не ок");
        Environment.ExitCode = _failed == 0 ? 0 : 1;
    }

    private static void TestStatuses()
    {
        var burn = new StatusApplication(StatusType.Burning, durationSec: 3f, stacks: 2);
        var info = DamageInfo.Auto("spirit_water", 5f, DamageType.Fire)
            .WithStatuses(new List<StatusApplication> { burn });

        Check("WithStatuses: заявка доехала", info.Statuses.Count == 1 && info.Statuses[0].Type == StatusType.Burning);
        Check("WithStatuses: стаки и длительность", info.Statuses[0].Stacks == 2 && Eq(info.Statuses[0].DurationSec, 3f));
        Check("WithStatuses: сумма/источник не тронуты", Eq(info.Amount, 5f) && info.SourceId == "spirit_water");

        var auto = DamageInfo.Auto("x", 1f, DamageType.Kinetic);
        Check("без статусов: пустой список, не null", auto.Statuses != null && auto.Statuses.Count == 0);

        var crit = info.AsCrit();
        Check("статусы переживают AsCrit", crit.Statuses.Count == 1 && crit.IsCrit);
    }

    private static void TestTargetingMath()
    {
        // Падение урона: 0.9 за прыжок, пол 0.5
        Check("falloff: прыжок 0 = полный урон", Eq(TargetingMath.ChainMultiplier(0.9f, 0.5f, 0), 1f));
        Check("falloff: прыжок 1 = 0.9", Eq(TargetingMath.ChainMultiplier(0.9f, 0.5f, 1), 0.9f));
        Check("falloff: 7-й прыжок упёрся в пол", Eq(TargetingMath.ChainMultiplier(0.9f, 0.5f, 7), 0.5f));
        Check("falloff = 1: урон фиксированный", Eq(TargetingMath.ChainMultiplier(1f, 0.5f, 5), 1f));

        // Три врага: ближайший в радиусе выбирается, дальний за пределами — нет
        var points = new List<(float X, float Z)>
        {
            (10f, 0f),   // 0: в 10 м — вне радиуса
            (2f, 0f),    // 1: ближайший
            (3f, 0f),    // 2: чуть дальше
        };
        Check("PickNext: ближайший в радиусе", TargetingMath.PickNext(0f, 0f, points, new HashSet<int>(), 5f) == 1);
        Check("PickNext: исключённые пропускаются",
            TargetingMath.PickNext(0f, 0f, points, new HashSet<int> { 1 }, 5f) == 2);
        Check("PickNext: никого в радиусе = -1",
            TargetingMath.PickNext(0f, 0f, points, new HashSet<int>(), 1f) == -1);
        Check("PickNext: все исключены = -1",
            TargetingMath.PickNext(0f, 0f, points, new HashSet<int> { 0, 1, 2 }, 5f) == -1);

        // Приоритеты комбо: босс впереди орды, внутри одного приоритета — ближние
        var horde = new List<(int Priority, float DistSq)>
        {
            (0, 1f),    // 0: миньон вплотную
            (100, 25f), // 1: босс далеко
            (0, 4f),    // 2: миньон подальше
            (100, 9f),  // 3: второй босс ближе
        };
        var order = TargetingMath.OrderComboTargets(horde);
        Check("OrderComboTargets: боссы первыми, ближний босс из боссов",
            order[0] == 3 && order[1] == 1);
        Check("OrderComboTargets: орда после боссов, ближний миньон первым",
            order[2] == 0 && order[3] == 2);
        Check("OrderComboTargets: один элемент — сам себе",
            TargetingMath.OrderComboTargets(new List<(int, float)> { (5, 3f) })[0] == 0);
    }

    private static void TestComboMath()
    {
        // Окна в физических тиках 60 Гц (дизайн-документ)
        Check("WindowTicks: 1.5 с = 90 тиков", ComboMath.WindowTicks(1.5) == 90);
        Check("WindowTicks: 0 и меньше = без окна", ComboMath.WindowTicks(0) == 0 && ComboMath.WindowTicks(-1) == 0);

        // Свежесть статуса: подожгли 1.0 с назад, окно 1.5 с — свежо
        Check("IsFresh: 60 тиков назад в окне 90 — свежо",
            ComboMath.IsFresh(appliedAt: 1.0, now: 2.0, windowTicks: 90));
        // Граница окна включается
        Check("IsFresh: ровно на границе окна — свежо",
            ComboMath.IsFresh(appliedAt: 0.5, now: 2.0, windowTicks: 90));
        // Старый поджог не даёт бонус
        Check("IsFresh: 2 с назад в окне 1.5 — не свежо",
            !ComboMath.IsFresh(appliedAt: 0.0, now: 2.0, windowTicks: 90));
        // «Статуса не было» (appliedAt <= 0) — никогда свежо
        Check("IsFresh: appliedAt = 0 — не свежо",
            !ComboMath.IsFresh(appliedAt: 0.0, now: 10.0, windowTicks: 90));
        // Окна нет — бонуса нет, даже по свежему
        Check("IsFresh: окно 0 тиков — никогда не свежо",
            !ComboMath.IsFresh(appliedAt: 9.9, now: 10.0, windowTicks: 0));
    }

    private static void TestStatBlock()
    {
        // Формула: итог = (база + Σ аддитивных) × Π мультипликативных

        var s = new StatBlock();
        s.SetBase(StatType.Damage, 100f);
        Check("итог без модификаторов = база", s.Final(StatType.Damage) == 100f);

        s.AddModifier(StatType.Damage, new StatModifier("sword", additive: 10f));
        s.AddModifier(StatType.Damage, new StatModifier("buff", additive: 5f));
        Check("аддитивные суммируются: 100+10+5=115", s.Final(StatType.Damage) == 115f);

        s.AddModifier(StatType.Damage, new StatModifier("rage", multiplicative: 1.2f));
        s.AddModifier(StatType.Damage, new StatModifier("focus", multiplicative: 1.5f));
        Check("комбинация: (100+10+5)×1.2×1.5=207", Eq(s.Final(StatType.Damage), 115f * 1.2f * 1.5f));

        // Только мультипликаторы
        var m = new StatBlock();
        m.SetBase(StatType.AttackSpeed, 2f);
        m.AddModifier(StatType.AttackSpeed, new StatModifier("a", multiplicative: 1.25f));
        m.AddModifier(StatType.AttackSpeed, new StatModifier("b", multiplicative: 2f));
        Check("мультипликативные перемножаются: 2×1.25×2=5", m.Final(StatType.AttackSpeed) == 5f);

        // Снятие по источнику
        s.RemoveModifiersFrom("rage");
        Check("RemoveModifiersFrom снимает только свой источник", s.Final(StatType.Damage) == 115f * 1.5f);

        s.RemoveModifiersFrom("buff");
        Check("снятие аддитива из другого источника", s.Final(StatType.Damage) == 110f * 1.5f);

        // Модификаторы одного стата не трогают другой
        Check("модификаторы Damage не влияют на MaxHealth", s.Final(StatType.MaxHealth) == 0f);

        // Порядок не важен: аддитив всегда до мультипликатив
        var p = new StatBlock();
        p.SetBase(StatType.MoveSpeed, 10f);
        p.AddModifier(StatType.MoveSpeed, new StatModifier("boots", multiplicative: 1.5f));
        p.AddModifier(StatType.MoveSpeed, new StatModifier("haste", additive: 10f));
        Check("порядок добавления не влияет: (10+10)×1.5=30", p.Final(StatType.MoveSpeed) == 30f);
    }

    private static void TestDamageInfo()
    {
        var auto = DamageInfo.Auto("blaster", 12f, DamageType.Kinetic);
        Check("Auto: сумма и тип", auto.Amount == 12f && auto.Type == DamageType.Kinetic);
        Check("Auto: не способность, не крит", !auto.IsAbility && !auto.IsCrit);
        Check("Auto: источник сохранён", auto.SourceId == "blaster");

        var ability = DamageInfo.Ability("nova", 40f, DamageType.Fire);
        Check("Ability: флаг способности", ability.IsAbility && !ability.IsCrit);

        var crit = auto.AsCrit();
        Check("AsCrit: сумма не меняется, флаг крита", crit.Amount == 12f && crit.IsCrit);
        Check("AsCrit: исходный объект не мутирован", !auto.IsCrit);

        var scaled = ability.WithAmount(100f);
        Check("WithAmount: меняет сумму", scaled.Amount == 100f);
        Check("WithAmount: сохраняет источник/тип/флаги",
            scaled.SourceId == "nova" && scaled.Type == DamageType.Fire && scaled.IsAbility);
    }
}
