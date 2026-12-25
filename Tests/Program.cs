using System;
using System.Collections.Generic;
using System.Linq;
using SuperheroSurvivors.Combat;
using SuperheroSurvivors.Core;
using SuperheroSurvivors.Diagnostics;

namespace SuperheroSurvivors.Tests;

/// Мини-раннер: Check бросает при несовпадении, в конце — итог и код выхода.
/// Намеренно без xUnit/NUnit: проект должен собираться и запускаться офлайн,
/// без обращений к NuGet. Команда: dotnet run --project Tests
internal static class Program
{
    private static int _passed;
    private static int _failed;

    internal static bool Eq(float a, float b) => Math.Abs(a - b) < 1e-4f;

    internal static void Check(string name, bool condition)
    {
        if (condition) { _passed++; Console.WriteLine($"  ok   {name}"); }
        else { _failed++; Console.WriteLine($"  FAIL {name}"); }
    }

    private static void Main(string[] args)
    {
        bool legacy = args.Contains("--legacy");
        if (legacy)
        {
            Console.WriteLine("LEGACY: исторические проверки 20-уровневой модели, не текущий контракт.");
            LegacyWeaponProgression.Run();
            Console.WriteLine();
            Console.WriteLine($"Legacy итого: {_passed} ок, {_failed} не ок");
            Environment.ExitCode = _failed == 0 ? 0 : 1;
            return;
        }

        Console.WriteLine("StatBlock:");
        TestStatBlock();

        Console.WriteLine("DamageInfo:");
        TestDamageInfo();

        Console.WriteLine("DamageInfo + статусы:");
        TestStatuses();

        Console.WriteLine("DamageResult / DamageFilterPipeline:");
        TestDamageResolution();
        TestDamageFilterPipeline();

        Console.WriteLine("RunState (permanent/runtime и InstanceId):");
        TestRunState();

        Console.WriteLine("TargetingMath:");
        TestTargetingMath();

        Console.WriteLine("ComboMath (окна тайминг-бонусов):");
        TestComboMath();

        Console.WriteLine("ComboRow (комбо-ряд M6.2):");
        TestComboRow();

        Console.WriteLine("ScalingMath (матмодель прогрессии M3):");
        TestScalingMath();

        Console.WriteLine("XpMath / EnemyAbilityMath (пакеты F–H):");
        TestXpOverflow();
        TestEnemyAbilityMath();

        Console.WriteLine("ChannelMath (канал времени в зоне, M4):");
        TestChannelMath();

        Console.WriteLine("ShopMath (магазин между уровнями, M5):");
        TestShopMath();

        Console.WriteLine("ItemMath (предметы и смешанная витрина, шаг 2-4):");
        TestItemMath();

        Console.WriteLine("WeaponGrade/ProgressionSchema (база 0 + улучшения 1–10):");
        TestWeaponGrade();
        TestWeaponProgressionSchema();

        Console.WriteLine("GameFeelMath (hit-stop/тряска, M7):");
        TestGameFeelMath();

        Console.WriteLine("DefenseMath/HeroMath (карточки сущностей, M8.2):");
        TestHeroDefenseMath();

        Console.WriteLine("RarityMath (редкость левел-апа 4 ранга, M9.1а):");
        TestRarityMath();

        Console.WriteLine("M9.1г–ж: скорость флэт-урона, добивание, ранги сундуков:");
        TestGradeBlock();

        Console.WriteLine("PERF-01: сброс накопителей и активные gauges:");
        TestPerfCounters();

        Console.WriteLine("VFX-01: пресеты, приоритеты и бюджет коротких огней:");
        TestVfxBudget();

        Console.WriteLine("VFX-02/03: residual lifetime, поколения и ёмкость пулов:");
        TestVfxLifecycle();

        Console.WriteLine("VFX-04: вертикальный образец «Гром»:");
        TestGromVfx();

        Console.WriteLine("VFX-04: многофазный монтаж взрыва:");
        TestExplosionVfx();

        Console.WriteLine();
        Console.WriteLine($"Итого: {_passed} ок, {_failed} не ок");
        Environment.ExitCode = _failed == 0 ? 0 : 1;
    }

    private static void TestExplosionVfx()
    {
        Check("Взрыв: огненные языки High/Medium/Low = 4/3/2",
            ExplosionVfxMath.FireLobeCount(VfxQualityLevel.High) == 4
            && ExplosionVfxMath.FireLobeCount(VfxQualityLevel.Medium) == 3
            && ExplosionVfxMath.FireLobeCount(VfxQualityLevel.Low) == 2);
        Check("Взрыв: белая вспышка короче 0.09 с и завершается раньше ядра",
            Eq(ExplosionVfxMath.FlashLife(0.45f), 0.09f)
            && ExplosionVfxMath.FlashLife(0.25f) < 0.25f);
        Check("Взрыв: ударное кольцо затухает за 0.22 с, не дожидаясь residual",
            Eq(ExplosionVfxMath.RingLife(0.45f), 0.22f)
            && ExplosionVfxMath.RingLife(0.25f) < 0.25f);
        Check("Взрыв: новый монтаж сохраняет прежний smoke residual 1.485 с",
            Eq(VfxLifecycleMath.RootLifetime(0.35f,
                VfxLifecycleMath.ParticleResidual(0.55f, 0.9f),
                VfxLifecycleMath.ParticleResidual(0.32f, 0.8f),
                VfxLifecycleMath.ParticleResidual(0.9f, 0.35f)), 1.485f));
    }

    private static void TestGromVfx()
    {
        Check("Гром: release сохраняет 3/2/1 направленных штриха на High/Medium/Low",
            GromVfxMath.ReleaseStreakCount(VfxQualityLevel.High) == 3
            && GromVfxMath.ReleaseStreakCount(VfxQualityLevel.Medium) == 2
            && GromVfxMath.ReleaseStreakCount(VfxQualityLevel.Low) == 1);
        Check("Гром: impact сохраняет 4/3/2 контактных штриха без AoE-кольца",
            GromVfxMath.ImpactStreakCount(VfxQualityLevel.High) == 4
            && GromVfxMath.ImpactStreakCount(VfxQualityLevel.Medium) == 3
            && GromVfxMath.ImpactStreakCount(VfxQualityLevel.Low) == 2);
        Check("Гром: impact residual 0.24 с переживает контактную вспышку 0.07 с",
            Eq(VfxLifecycleMath.RootLifetime(GromVfxMath.ImpactCoreLife,
                GromVfxMath.ImpactResidualLife), 0.24f));
        Check("Гром: release остаётся компактной автоатакой длительностью 0.1 с",
            Eq(GromVfxMath.ReleaseLife, 0.1f));
    }

    private static void TestVfxLifecycle()
    {
        Check("VFX: smoke residual сохраняет emission + lifetime (1.485 с)",
            Eq(VfxLifecycleMath.ParticleResidual(0.9f, 0.35f), 1.485f));
        Check("VFX: sparks residual 0.605 с длиннее прежнего core 0.45 с",
            Eq(VfxLifecycleMath.ParticleResidual(0.55f, 0.9f), 0.605f));
        Check("VFX: root живёт до самого долгого residual, а не до исчезновения ядра",
            Eq(VfxLifecycleMath.RootLifetime(0.45f, 0.605f, 0.384f, 1.485f), 1.485f));
        Check("VFX: burst без частиц сохраняет core lifetime",
            Eq(VfxLifecycleMath.RootLifetime(0.16f), 0.16f));
        Check("VFX: generation token принимает только активное поколение сцены и узла",
            VfxLifecycleMath.IsCurrentGeneration(8, 8, 4, 4));
        Check("VFX: поздний release старого узла отклоняется",
            !VfxLifecycleMath.IsCurrentGeneration(9, 8, 4, 4));
        Check("VFX: callback прошлой сцены и нулевое поколение отклоняются",
            !VfxLifecycleMath.IsCurrentGeneration(8, 8, 5, 4)
            && !VfxLifecycleMath.IsCurrentGeneration(0, 0, 4, 4));
        Check("VFX: пул принимает узел только при свободной per-key и общей ёмкости",
            VfxLifecycleMath.CanStore(23, 95, 24, 96)
            && !VfxLifecycleMath.CanStore(24, 95, 24, 96)
            && !VfxLifecycleMath.CanStore(20, 96, 24, 96)
            && !VfxLifecycleMath.CanStore(-1, 0, 24, 96));
    }

    private static void TestVfxBudget()
    {
        var high = VfxBudget.For(VfxQualityLevel.High);
        var medium = VfxBudget.For(VfxQualityLevel.Medium);
        var low = VfxBudget.For(VfxQualityLevel.Low);
        Check("VFX: стартовый лимит коротких огней High/Medium/Low = 6/3/0",
            high.MaxShortLights == 6 && medium.MaxShortLights == 3 && low.MaxShortLights == 0);
        Check("VFX: Low запрещает distortion, вторичные спрайты и GPU-хвосты",
            !low.Distortion && !low.SecondarySprites && !low.ExtraGlow && !low.SpecialGpuTrails);
        Check("VFX: Medium сохраняет основу и избранные спецхвосты без extra glow",
            medium.SecondarySprites && medium.SpecialGpuTrails && !medium.ExtraGlow && !medium.Distortion);

        var savedQuality = VfxBudget.Current;
        bool savedEnabled = PerfCounters.Enabled;
        PerfCounters.Enabled = false;
        VfxBudget.Current = VfxQualityLevel.High;
        Check("VFX: Critical не зависит от пресета, High сохраняет исходную плотность",
            VfxBudget.ScaleParticleCount(22, VfxPriority.Critical) == 22
            && VfxBudget.ScaleParticleCount(22, VfxPriority.Decorative) == 22);
        VfxBudget.Current = VfxQualityLevel.Medium;
        Check("VFX: Medium уменьшает standard/decorative слои до 75/50 процентов",
            VfxBudget.ScaleParticleCount(22, VfxPriority.Standard) == 16
            && VfxBudget.ScaleParticleCount(22, VfxPriority.Decorative) == 11);
        VfxBudget.Current = VfxQualityLevel.Low;
        Check("VFX: Low оставляет standard и critical, но убирает decorative-слой",
            VfxBudget.ScaleParticleCount(22, VfxPriority.Standard) == 11
            && VfxBudget.ScaleParticleCount(22, VfxPriority.Decorative) == 0
            && VfxBudget.ScaleParticleCount(22, VfxPriority.Critical) == 22);
        Check("VFX: Standard не исчезает из-за округления малого слоя",
            VfxBudget.ScaleParticleCount(1, VfxPriority.Standard) == 1);
        Check("VFX: Low отклоняет запрошенный спецхвост, пустой запрос не считается спецснарядом",
            !VfxBudget.AllowsSpecialGpuTrail(true) && !VfxBudget.AllowsSpecialGpuTrail(false));

        while (VfxBudget.ActiveShortLights > 0) VfxBudget.ReleaseShortLight();
        VfxBudget.Current = VfxQualityLevel.High;
        bool firstSix = true;
        for (int i = 0; i < 6; i++) firstSix &= VfxBudget.TryAcquireShortLight();
        Check("VFX: High допускает ровно шесть одновременных аренд света",
            firstSix && VfxBudget.ActiveShortLights == 6 && !VfxBudget.TryAcquireShortLight());
        while (VfxBudget.ActiveShortLights > 0) VfxBudget.ReleaseShortLight();
        VfxBudget.Current = VfxQualityLevel.Medium;
        Check("VFX: Medium ограничивает новые огни тремя",
            VfxBudget.TryAcquireShortLight() && VfxBudget.TryAcquireShortLight()
            && VfxBudget.TryAcquireShortLight() && !VfxBudget.TryAcquireShortLight());
        while (VfxBudget.ActiveShortLights > 0) VfxBudget.ReleaseShortLight();
        VfxBudget.Current = VfxQualityLevel.Low;
        Check("VFX: Low не выдаёт короткий свет, Release не уводит gauge ниже нуля",
            !VfxBudget.TryAcquireShortLight() && VfxBudget.ActiveShortLights == 0);
        VfxBudget.ReleaseShortLight();
        Check("VFX: повторный Release без аренды безопасен", VfxBudget.ActiveShortLights == 0);

        VfxBudget.Current = savedQuality;
        PerfCounters.Enabled = savedEnabled;
    }

    private static void TestPerfCounters()
    {
        PerfCounters.Enabled = false;
        PerfCounters.SuppressDecorativeFx = true;
        PerfCounters.Hits = 7;
        PerfCounters.ElemProjectilesActive = 4;
        PerfCounters.ResetForScenario();
        Check("PERF: новый сценарий очищает totals/gauge/suppression, не включая production",
            !PerfCounters.Enabled && !PerfCounters.SuppressDecorativeFx
            && PerfCounters.Hits == 0 && PerfCounters.ElemProjectilesActive == 0);

        PerfCounters.Enabled = true;
        PerfCounters.SuppressDecorativeFx = true;
        PerfCounters.Hits = 11;
        PerfCounters.LabelsShown = 5;
        PerfCounters.ElemProjectilesActive = 3;
        PerfCounters.ResetTotals();
        Check("PERF: граница measurement сохраняет flags и активные снаряды",
            PerfCounters.Enabled && PerfCounters.SuppressDecorativeFx
            && PerfCounters.ElemProjectilesActive == 3);
        Check("PERF: граница measurement очищает только накопители",
            PerfCounters.Hits == 0 && PerfCounters.LabelsShown == 0);

        PerfCounters.Hits = 12;
        var snapshot = PerfCounters.Snapshot();
        Check("PERF: Snapshot содержит игровые и пулевые метрики",
            snapshot["hits"] == 12 && snapshot.ContainsKey("pool_acquires")
            && snapshot.ContainsKey("separation_pairs") && snapshot.ContainsKey("pooled_shot_timers")
            && snapshot.ContainsKey("vfx_light_rejected") && snapshot.ContainsKey("vfx_gpu_trails_skipped")
            && snapshot.ContainsKey("vfx_pool_generation_rejects") && snapshot.ContainsKey("vfx_pool_dropped"));
        PerfCounters.ResetForScenario();
        PerfCounters.Enabled = false;
    }

    private static void TestXpOverflow()
    {
        Check("XP: пороги 18/37/62/93", Eq(XpMath.Threshold(1), 18f)
            && Eq(XpMath.Threshold(2), 37f) && Eq(XpMath.Threshold(3), 62f)
            && Eq(XpMath.Threshold(4), 93f));
        var small = XpMath.ResolveChain(1, 20f);
        Check("XP: 20 при пороге 18 = уровень 2 и 2 XP",
            small.Level == 2 && Eq(small.RemainingXp, 2f) && small.Choices == 1);
        var chain = XpMath.ResolveChain(1, 200f);
        Check("XP: 200 = уровень 4, остаток 83, три выбора",
            chain.Level == 4 && Eq(chain.RemainingXp, 83f) && chain.Choices == 3);
        var exact = XpMath.ResolveChain(1, 18f);
        Check("XP: точный порог даёт один выбор без остатка",
            exact.Level == 2 && Eq(exact.RemainingXp, 0f) && exact.Choices == 1);
    }

    private static void TestEnemyAbilityMath()
    {
        Check("Рывок: 10 м до цели + 6 м = 16 м", Eq(EnemyAbilityMath.RushDistance(10f), 16f));
        Check("Рывок: +6 м не обрезается старым cap 16", Eq(EnemyAbilityMath.RushDistance(14f), 20f));
        Check("Рывок: настраиваемый запас общий для всех префабов",
            Eq(EnemyAbilityMath.RushDistance(10f, 6f), 16f)
            && Eq(EnemyAbilityMath.RushDistance(10f, 8f), 18f));
        Check("Рывок: отрицательные дистанция и запас не дают обратный ход",
            Eq(EnemyAbilityMath.RushDistance(-2f, -6f), 0f));
        Check("Рывок: контакт пола не обрывает бросок в кадре Windup→Dashing",
            !EnemyAbilityMath.IsRushBlockingContact(0f));
        Check("Рывок: встречная стена завершает бросок",
            EnemyAbilityMath.IsRushBlockingContact(-1f));
        Check("Рывок: наклонное встречное препятствие завершает бросок",
            EnemyAbilityMath.IsRushBlockingContact(-0.5f));
        Check("Рывок: касательный контакт и численный шум не обрывают бросок",
            !EnemyAbilityMath.IsRushBlockingContact(0f)
            && !EnemyAbilityMath.IsRushBlockingContact(-0.05f));
        Check("Рывок: поверхность по направлению движения не является встречной стеной",
            !EnemyAbilityMath.IsRushBlockingContact(1f));
        Check("Рывок: кулдаун оставляет обычное поведение",
            EnemyAbilityMath.ResolveRushIntent(9.9, 10.0, 18f, 2f, 20f, 2f)
            == EnemyAbilityMath.RushMovementIntent.Normal);
        Check("Рывок: внутри trigger замах начинается сразу по готовности",
            EnemyAbilityMath.ResolveRushIntent(10.0, 10.0, 18f, 2f, 20f, 2f)
            == EnemyAbilityMath.RushMovementIntent.BeginWindup);
        Check("Рывок: слишком близко сохраняется обычная атака/отход",
            EnemyAbilityMath.ResolveRushIntent(10.0, 10.0, 0.5f, 2f, 20f, 2f)
            == EnemyAbilityMath.RushMovementIntent.Normal);

        // Реальные trigger/attack range четырёх префабов. Дальняя цель сначала
        // даёт Pursue, но через 2 с замах обязателен даже если герой отошёл.
        var rushers = new[]
        {
            (Name: "Leaper", Attack: 2f, Trigger: 26f),
            (Name: "Ram", Attack: 2f, Trigger: 20f),
            (Name: "Bastion", Attack: 2f, Trigger: 20f),
            (Name: "Siege", Attack: 20f, Trigger: 20f),
        };
        foreach (var rusher in rushers)
        {
            float distant = rusher.Trigger + 10f;
            Check($"Рывок {rusher.Name}: готовый враг преследует вне trigger",
                EnemyAbilityMath.ResolveRushIntent(10.5, 10.0, distant,
                    rusher.Attack, rusher.Trigger, 2f)
                == EnemyAbilityMath.RushMovementIntent.Pursue);
            Check($"Рывок {rusher.Name}: отход героя не откладывает замах дольше timeout",
                EnemyAbilityMath.ResolveRushIntent(12.0, 10.0, distant,
                    rusher.Attack, rusher.Trigger, 2f)
                == EnemyAbilityMath.RushMovementIntent.BeginWindup);
        }
        Check("Рывок Siege: вблизи сохраняется дистанционное поведение",
            EnemyAbilityMath.ResolveRushIntent(10.0, 10.0, 5f, 20f, 20f, 2f)
            == EnemyAbilityMath.RushMovementIntent.Normal);
        Check("Рывок: нулевой timeout запускает замах немедленно",
            EnemyAbilityMath.ResolveRushIntent(10.0, 10.0, 40f, 2f, 12f, 0f)
            == EnemyAbilityMath.RushMovementIntent.BeginWindup);
        Check("Дробовик: первая цель полный урон", Eq(EnemyAbilityMath.ShotgunDamageAtDepth(10f, 0, 1, 0.75f), 10f));
        Check("Дробовик: Pierce 1 = две полные цели", Eq(EnemyAbilityMath.ShotgunDamageAtDepth(10f, 1, 1, 0.75f), 10f));
        Check("Дробовик: глубина сверх Pierce = 25% при falloff 75%", Eq(EnemyAbilityMath.ShotgunDamageAtDepth(10f, 2, 1, 0.75f), 2.5f));
        Check("Дробовик: рост Pierce реально расширяет полный урон", Eq(EnemyAbilityMath.ShotgunDamageAtDepth(10f, 2, 2, 0.75f), 10f));
        Check("Веер 5: углы симметричны, центр точно в цель",
            Eq(EnemyAbilityMath.FanOffsetDegrees(0, 5, 40f), -20f)
            && Eq(EnemyAbilityMath.FanOffsetDegrees(2, 5, 40f), 0f)
            && Eq(EnemyAbilityMath.FanOffsetDegrees(4, 5, 40f), 20f));
        Check("Сектор 120°: центр внутри, 80° снаружи",
            EnemyAbilityMath.InsideSector(6f, 1f, 6f, 120f)
            && !EnemyAbilityMath.InsideSector(6f, MathF.Cos(MathF.PI * 80f / 180f), 6f, 120f));
        double until = EnemyAbilityMath.TimedEffectUntil(10, 0, 0.25f);
        Check("Микростан: срок 0,25 с", Eq((float)until, 10.25f));
        Check("Микростан: слабый повтор не суммирует длительность",
            Eq((float)EnemyAbilityMath.TimedEffectUntil(10.1, until, 0.25f), 10.35f));
        Check("Микростан: после истечения начинается новый интервал",
            Eq((float)EnemyAbilityMath.TimedEffectUntil(11, until, 0.25f), 11.25f));
        Check("Близнецы: фаза считается от суммарных HP пары",
            Eq(EnemyAbilityMath.SharedHealthFraction(50f + 20f, 100f + 100f), 0.35f)
            && Eq(EnemyAbilityMath.SharedHealthFraction(0f, 0f), 1f));
        Check("Исходящий урон: flat-аура до общих множителей и ослабления",
            Eq(EnemyAbilityMath.OutgoingDamage(10f, 3f, 1.5f, 1.2f, 0.5f), 11.7f));
        Check("Голиаф: ниже 66% два прыжка, на пороге один",
            EnemyAbilityMath.GoliathJumpCount(0.659f) == 2
            && EnemyAbilityMath.GoliathJumpCount(0.66f) == 1);
        Check("Луч: дальность и ширина совпадают с геометрией попадания",
            EnemyAbilityMath.InsideBeam(9f, 0.39f, 18f, 0.8f)
            && !EnemyAbilityMath.InsideBeam(-1f, 0f, 18f, 0.8f)
            && !EnemyAbilityMath.InsideBeam(19f, 0f, 18f, 0.8f)
            && !EnemyAbilityMath.InsideBeam(9f, 0.41f, 18f, 0.8f));
        Check("Осадник: фаза задаёт интервал 1,8 с, Близнецы — темп ×1,3",
            Eq(EnemyAbilityMath.AttackInterval(7f, 1.8f, 1f, 1f), 1.8f)
            && Eq(EnemyAbilityMath.AttackInterval(2f, -1f, 1.3f, 1f), 2f / 1.3f));
        Check("Веер 7: центральный снаряд и симметричные края",
            Eq(EnemyAbilityMath.FanOffsetDegrees(3, 7, 65f), 0f)
            && Eq(EnemyAbilityMath.FanOffsetDegrees(0, 7, 65f), -32.5f)
            && Eq(EnemyAbilityMath.FanOffsetDegrees(6, 7, 65f), 32.5f));
    }

    private static void TestShopMath()
    {
        // Слоты: занят/свободен, остаток мест
        Check("CanAccept: 1 из 2 = ещё можно", ShopMath.CanAccept(1, 2));
        Check("CanAccept: 2 из 2 = полон", !ShopMath.CanAccept(2, 2));
        Check("FreeSlots: 1 из 2 = 1 место", ShopMath.FreeSlots(1, 2) == 1);
        Check("FreeSlots: переполнение = 0", ShopMath.FreeSlots(5, 2) == 0);

        // Каталог: 2 руки (cl, ls, fv), 1 плечо (fs), 1 спина (sw)
        var catalog = new List<ShopEntry>
        {
            new("cl", 0, 60), new("ls", 0, 50), new("fv", 0, 50),
            new("fs", 1, 50), new("sw", 2, 80),
        };
        int[] occ = { 1, 0, 0 }; // одна рука занята стартовым оружием
        int[] caps = { 2, 2, 1 };
        var none = new HashSet<string>();

        var eligible = ShopMath.EligibleIndices(catalog, none, occ, caps);
        Check("Eligible: все 5 доступны при свободных слотах", eligible.Count == 5);

        var owned = new HashSet<string> { "fs" };
        eligible = ShopMath.EligibleIndices(catalog, owned, occ, caps);
        Check("Eligible: купленное исключается", !eligible.Contains(3) && eligible.Count == 4);

        // M8.4: дубли оружия — купленное можно взять ещё раз в свободный
        // слот (раздельная прокачка экземпляров).
        eligible = ShopMath.EligibleIndices(catalog, owned, occ, caps, excludeOwned: false);
        Check("Дубли: купленное остаётся в витрине", eligible.Contains(3) && eligible.Count == 5);
        eligible = ShopMath.EligibleIndices(catalog, new HashSet<string> { "cl" }, new[] { 2, 0, 0 }, caps, excludeOwned: false);
        Check("Дубли: слот заполнен — дубль не предлагается", !eligible.Contains(0));
        var dupRoll = ShopMath.RollOfferIndices(catalog, new HashSet<string> { "cl" }, occ, caps, 5, new Random(3), excludeOwned: false);
        Check("Дубли: ролл отдаёт и купленное", dupRoll.Contains(0));

        occ[0] = 2; // руки заполнены
        eligible = ShopMath.EligibleIndices(catalog, none, occ, caps);
        Check("Eligible: тип слота заполнен — ручное оружие выпало", !eligible.Contains(0) && !eligible.Contains(1) && !eligible.Contains(2));
        Check("Eligible: плечи и спина на месте", eligible.Contains(3) && eligible.Contains(4));

        // Витрина: детерминированность, без возврата, потолок count
        occ[0] = 1;
        var r1 = new Random(42);
        var offers1 = ShopMath.RollOfferIndices(catalog, none, occ, caps, 3, r1);
        var r2 = new Random(42);
        var offers2 = ShopMath.RollOfferIndices(catalog, none, occ, caps, 3, r2);
        Check("Roll: seeded Random детерминирован", offers1.SequenceEqual(offers2));
        Check("Roll: не больше count", offers1.Count == 3);
        Check("Roll: без повторов", offers1.Distinct().Count() == offers1.Count);
        Check("Roll: только доступные", offers1.All(i => ShopMath.EligibleIndices(catalog, none, occ, caps).Contains(i)));

        var few = ShopMath.RollOfferIndices(catalog, new HashSet<string> { "cl", "ls", "fv", "fs" }, occ, caps, 5, new Random(1));
        Check("Roll: кандидат один — берём его, не падаем", few.Count == 1 && few[0] == 4);

        var empty = ShopMath.RollOfferIndices(new List<ShopEntry>(), none, occ, caps, 5, new Random(1));
        Check("Roll: пустой каталог = пустая витрина", empty.Count == 0);

        // Гейтинг слотов по прогрессу (плейтест M6.1): после 1-го уровня
        // открыты только руки; плечи — после 2 сданных; спина — после 5.
        var handsOnly = new HashSet<int> { 0 };
        eligible = ShopMath.EligibleIndices(catalog, none, new[] { 1, 0, 0 }, caps, handsOnly);
        Check("Гейтинг: после 1-го ур. — только ручное оружие", eligible.Count == 3 && eligible.All(i => catalog[i].Slot == 0));

        var withShoulders = new HashSet<int> { 0, 1 };
        eligible = ShopMath.EligibleIndices(catalog, none, new[] { 1, 0, 0 }, caps, withShoulders);
        Check("Гейтинг: плечи открыты — витрина с плечом", eligible.Contains(3) && !eligible.Contains(4));

        var allSlots = new HashSet<int> { 0, 1, 2 };
        var lockedRoll = ShopMath.RollOfferIndices(catalog, none, new[] { 1, 0, 0 }, caps, 5, new Random(7), handsOnly);
        Check("Гейтинг: ролл не выдаёт закрытые слоты", lockedRoll.All(i => catalog[i].Slot == 0));
        Check("Гейтинг: null = без гейтинга, всё как раньше",
            ShopMath.EligibleIndices(catalog, none, new[] { 1, 0, 0 }, caps, null).Count == 5);

        // Вторая рука (M6.4+): закрыта, пока не сдано unlockAfter уровней.
        Check("Рука: до порога — капс 1", ShopMath.HandCap(2, 0, 1) == 1);
        Check("Рука: после порога — капс 2", ShopMath.HandCap(2, 1, 1) == 2);
        Check("Рука: порог 0 — всегда полный капс", ShopMath.HandCap(2, 0, 0) == 2);

        // Схема 2: следующий уровень 1…10, база 0 покупается отдельно/бесплатно.
        Check("Цена улучшения: 0→1 = 25", ShopMath.WeaponLevelPrice(1) == 25);
        Check("Цена улучшения: 4→5 = 25", ShopMath.WeaponLevelPrice(5) == 25);
        Check("Цена улучшения: 5→6 = 50", ShopMath.WeaponLevelPrice(6) == 50);
        Check("Цена улучшения: 9→10 = 50", ShopMath.WeaponLevelPrice(10) == 50);
        Check("Цена улучшения: выше 10 недоступно", ShopMath.WeaponLevelPrice(11) == 0);
        Check("Цена улучшения: уровень 0 не продаётся как апгрейд", ShopMath.WeaponLevelPrice(0) == 0);
        Check("Цена улучшения: старые 4 сегмента читают первые два",
            ShopMath.WeaponLevelPrice(10, new[] { 10, 20, 40, 80 }) == 20);
        Check("Цена улучшения: свои сегменты 1/6",
            ShopMath.WeaponLevelPrice(1, new[] { 10, 20 }) == 10
            && ShopMath.WeaponLevelPrice(6, new[] { 10, 20 }) == 20);

        // Витрина уровней: слот 0 с шансом оружия, остальное — пул
        var el = new List<int> { 0, 1, 2, 3, 4 }; // 5 экипированных оружий
        var c1 = ShopMath.RollLevelCards(el, 5, 0.75f, new Random(42));
        var c2 = ShopMath.RollLevelCards(el, 5, 0.75f, new Random(42));
        Check("Витрина: seeded Random детерминирован", c1.SequenceEqual(c2));
        Check("Витрина: ровно count карточек", c1.Count == 5);
        Check("Витрина: все значения — индексы пула или −1",
            c1.All(v => v == -1 || el.Contains(v)));
        var filled1 = c1.Where(v => v >= 0).ToList();
        Check("Витрина: без повторов", filled1.Distinct().Count() == filled1.Count);

        var alwaysFirst = ShopMath.RollLevelCards(el, 5, 1.0f, new Random(7));
        Check("Витрина: шанс 1.0 — слот 0 всегда карточка", alwaysFirst[0] >= 0);
        var neverFirst = ShopMath.RollLevelCards(el, 5, 0.0f, new Random(7));
        Check("Витрина: шанс 0.0 — слот 0 пустой", neverFirst[0] == -1);

        var emptyCards = ShopMath.RollLevelCards(new List<int>(), 5, 0.75f, new Random(1));
        Check("Витрина: пустой пул = все слоты пустые",
            emptyCards.Count == 5 && emptyCards.All(v => v == -1));

        var starved = ShopMath.RollLevelCards(new List<int> { 3 }, 5, 1.0f, new Random(1));
        Check("Витрина: пул из 1 — один заполненный слот, хвост −1",
            starved[0] == 3 && starved.Skip(1).All(v => v == -1));

        var countZero = ShopMath.RollLevelCards(el, 0, 1.0f, new Random(1));
        Check("Витрина: count 0 = пустой результат", countZero.Count == 0);
    }

    private static void TestItemMath()
    {
        // Доступность предмета: гейтинг MinRunLevel и лимиты копий.
        var item = new ItemEntry("a", 0, 20, maxCopies: 0, minRunLevel: 3);
        Check("Предмет: до MinRunLevel — недоступен", !item.IsAvailable(2, null));
        Check("Предмет: на MinRunLevel — доступен", item.IsAvailable(3, null));
        Check("Предмет: без лимита — всегда доступен", item.IsAvailable(15, null));

        var limited = new ItemEntry("b", 1, 50, maxCopies: 2, minRunLevel: 1);
        var owned = new Dictionary<string, int> { { "b", 1 } };
        Check("Предмет: копий меньше лимита — доступен", limited.IsAvailable(1, owned));
        owned["b"] = 2;
        Check("Предмет: лимит копий исчерпан — недоступен", !limited.IsAvailable(1, owned));
        Check("Предмет: копий нет в словаре — доступен", limited.IsAvailable(1, new Dictionary<string, int>()));

        // Каталог для витрины: два всегда доступных, один с гейтом 6,
        // один с лимитом 2 копий (одна уже куплена).
        var catalog = new List<ItemEntry>
        {
            new("g1", 0, 20),
            new("g2", 0, 25),
            new("late", 2, 90, minRunLevel: 6),
            new("cap", 1, 55, maxCopies: 2),
        };
        var ownedCopies = new Dictionary<string, int> { { "cap", 1 } };
        // Равные веса рангов для базовых проверок (веса по уровню — ниже).
        float[] WEQ = { 25f, 25f, 25f, 25f };

        // Витрина: детерминированность, размер, валидность ссылок.
        var weapons = new List<int> { 7, 8 }; // индексы экипированного оружия
        var s1 = ItemMath.RollShowcase(weapons, catalog, ownedCopies, 3, WEQ, 5, 0.75f, new Random(42));
        var s2 = ItemMath.RollShowcase(weapons, catalog, ownedCopies, 3, WEQ, 5, 0.75f, new Random(42));
        Check("Showcase: seeded Random детерминирован",
            s1.Select(c => (c.WeaponIndex, c.ItemIndex)).SequenceEqual(s2.Select(c => (c.WeaponIndex, c.ItemIndex))));
        Check("Showcase: ровно count карточек", s1.Count == 5);
        Check("Showcase: ссылки валидны (оружие)",
            s1.All(c => !c.IsWeapon || (c.WeaponIndex >= 0 && c.WeaponIndex < weapons.Count)));
        Check("Showcase: только доступные предметы (гейт/копии)",
            s1.All(c => !c.IsItem || catalog[c.ItemIndex].IsAvailable(3, ownedCopies)));
        Check("Showcase: карточка одного типа",
            s1.All(c => c.IsEmpty || c.IsWeapon || c.IsItem));

        // Без возврата: дубликатов предметов и оружия внутри одной витрины нет.
        var itemsDrawn = s1.Where(c => c.IsItem).Select(c => c.ItemIndex).ToList();
        Check("Showcase: предметы без повторов", itemsDrawn.Distinct().Count() == itemsDrawn.Count);
        var weaponsDrawn = s1.Where(c => c.IsWeapon).Select(c => c.WeaponIndex).ToList();
        Check("Showcase: оружие без повторов", weaponsDrawn.Distinct().Count() == weaponsDrawn.Count);

        // Слот 0: шанс 1.0 — всегда карточка уровня оружия.
        var alwaysW = ItemMath.RollShowcase(weapons, catalog, ownedCopies, 3, WEQ, 5, 1.0f, new Random(7));
        Check("Showcase: шанс 1.0 — слот 0 оружие", alwaysW[0].IsWeapon);

        // Шанс 0.0 без предметов: слот 0 всё равно может взять оружие
        // из общего пула (промах слота 0 = обычный розыгрыш).
        var noItems = ItemMath.RollShowcase(weapons, new List<ItemEntry>(), null, 3, WEQ, 5, 0.0f, new Random(7));
        Check("Showcase: без предметов — только оружие/пусто",
            noItems.All(c => c.IsEmpty || c.IsWeapon) && noItems[0].IsWeapon);

        // Без оружия: шанс слота 0 ни на что не влияет — только предметы.
        var noWeapons = ItemMath.RollShowcase(new List<int>(), catalog, ownedCopies, 3, WEQ, 5, 1.0f, new Random(7));
        Check("Showcase: без оружия — ни одной карточки уровня",
            noWeapons.All(c => c.IsEmpty || c.IsItem));

        // Истощение пула: на 3-м уровне доступны g1, g2, cap (1 из 2 копий),
        // «late» под гейтом — ровно 3 непустые карточки, хвост пустой.
        var starved = ItemMath.RollShowcase(new List<int>(), catalog, ownedCopies, 3, WEQ, 5, 0.75f, new Random(9));
        Check("Showcase: истощение пула = пустые хвосты",
            starved.Count(c => !c.IsEmpty) == 3 && starved.Count == 5);

        // Гейтинг по уровню забега: на 1-м уровне «late» (с 6-го) не падает.
        var early = ItemMath.RollShowcase(new List<int>(), catalog, null, 1, WEQ, 5, 0.75f, new Random(11));
        Check("Showcase: MinRunLevel отсекает ранние предметы",
            early.All(c => !c.IsItem || catalog[c.ItemIndex].ItemId != "late"));
        var late = ItemMath.RollShowcase(new List<int>(), catalog, null, 6, WEQ, 5, 0.75f, new Random(11));
        Check("Showcase: на уровне гейта предмет доступен", late.Any(c => c.IsItem && catalog[c.ItemIndex].ItemId == "late"));

        // Полностью пустые пулы и count 0.
        var allEmpty = ItemMath.RollShowcase(new List<int>(), new List<ItemEntry>(), null, 1, WEQ, 5, 0.75f, new Random(1));
        Check("Showcase: пустые пулы = все слоты пустые", allEmpty.All(c => c.IsEmpty));
        var zero = ItemMath.RollShowcase(weapons, catalog, ownedCopies, 3, WEQ, 0, 0.75f, new Random(1));
        Check("Showcase: count 0 = пустой результат", zero.Count == 0);

        // ── Веса рангов по уровню забега (решение владельца 18.10) ─────
        // Нулевой вес ранг не выпадает вовсе: синий cap отсекаем.
        float[] wNoBlue = { 25f, 0f, 25f, 25f };
        var noBlue = ItemMath.RollShowcase(new List<int>(), catalog, null, 3, wNoBlue, 5, 0.75f, new Random(5));
        Check("Веса: нулевой вес ранга — предмет ранга не падает",
            noBlue.All(c => !c.IsItem || catalog[c.ItemIndex].Rank != 1));
        // Ранг со 100 % весом забирает все слоты (здесь — только зелёные).
        float[] wGreenOnly = { 100f, 0f, 0f, 0f };
        var greenOnly = ItemMath.RollShowcase(new List<int>(), catalog, null, 3, wGreenOnly, 5, 0.75f, new Random(5));
        Check("Веса: 100 % на зелёный — только зелёные",
            greenOnly.All(c => !c.IsItem || catalog[c.ItemIndex].Rank == 0));
        // RarityMath.RankWeights отдаёт строку таблицы 20×4.
        var wRow1 = RarityMath.RankWeights(1);
        Check("Веса: уровень 1 — 100/0/0/0",
            wRow1[0] == 100f && wRow1[1] == 0f && wRow1[2] == 0f && wRow1[3] == 0f);
        var wRow14 = RarityMath.RankWeights(14);
        Check("Веса: уровень 14 — оранжевый появился (10 %)",
            Eq(wRow14[3], 10f) && Eq(wRow14[0] + wRow14[1] + wRow14[2] + wRow14[3], 100f));

        // Карточка уровня оружия в слотах 2–5 удвоена (решение владельца
        // 18.10): вес 2 на ствол против суммы весов предметов. Статистика
        // по 10 000 розыгрышей: 1 ствол (вес 2) против 60 предметов
        // (сумма весов 60) — доля оружия ≈ 2/62 ≈ 3,2 %.
        Check("Веса: WeaponCardWeight = 2 (удвоение)", Eq(ItemMath.WeaponCardWeight, 2f));
        var statCatalog = new List<ItemEntry>();
        for (int i = 0; i < 60; i++) statCatalog.Add(new ItemEntry($"s{i}", 0, 20));
        var statWeights = new[] { 1f, 0f, 0f, 0f }; // 60 предметов суммарным весом 60
        int weaponHits = 0, draws = 10000;
        var statRng = new Random(2026);
        for (int d = 0; d < draws; d++)
        {
            // Каждый розыгрыш — свежий пул (без возврата не влияет на одну карточку).
            var one = ItemMath.RollShowcase(new List<int> { 0 }, statCatalog, null,
                1, statWeights, 1, 0.0f, statRng);
            if (one[0].IsWeapon) weaponHits++;
        }
        float frac = weaponHits / (float)draws;
        Check($"Веса: доля карточек уровня ≈ 3,2 % (факт {frac * 100f:0.0} %)",
            frac > 0.026f && frac < 0.040f);

        // PAP-стек шансов проков: 1 − Π(1−pᵢ).
        Check("PAP: пустой список = 0", Eq(ItemMath.ProcChanceCombined(new List<float>()), 0f));
        Check("PAP: один шанс = он сам", Eq(ItemMath.ProcChanceCombined(new List<float> { 0.25f }), 0.25f));
        Check("PAP: 4×25 % ≈ 68 % (не 100 %)",
            Eq(ItemMath.ProcChanceCombined(new List<float> { 0.25f, 0.25f, 0.25f, 0.25f }), 0.68359375f));
        Check("PAP: гарантированный прок поглощает остальные",
            Eq(ItemMath.ProcChanceCombined(new List<float> { 1.0f, 0.5f }), 1.0f));
        Check("PAP: шансы клампятся в [0,1]",
            Eq(ItemMath.ProcChanceCombined(new List<float> { 1.5f, -0.5f }), 1.0f));

        // 2-7: развёртка копий прока → PAP. 3 копии по 25 % ≈ 57,8 %.
        var copies3 = ItemMath.ProcChances(0.25f, 3);
        Check("Проки: развёртка 3 копий по 25 %", copies3.Count == 3 && copies3.TrueForAll(c => Eq(c, 0.25f)));
        Check("Проки: 3×25 % комбинированно ≈ 57,8 %",
            Eq(ItemMath.ProcChanceCombined(copies3), 0.578125f));
        Check("Проки: 0 копий — пустой список", ItemMath.ProcChances(0.5f, 0).Count == 0);

        // 2-8: продажа — 50 % от всех вложений, вниз.
        Check("Продажа: 50 % от 25 = 12", ShopMath.SellPrice(25) == 12);
        Check("Продажа: 50 % от вложений 275 = 137",
            ShopMath.SellPrice(25 + 25 + 50 + 100 + 75) == 137);
        Check("Продажа: 0 вложений — не продаётся", ShopMath.SellPrice(0) == 0);

        // 2-9: заблокированные слоты (preset) встают как есть, из пула
        // исключены (excludeItems), свободные слоты роллятся.
        var lockCatalog = new List<ItemEntry>
        {
            new("locked_item", 0, 20), new("a", 0, 20), new("b", 0, 20), new("c", 0, 20),
        };
        var preset = new List<ShowcaseCard>
        {
            ShowcaseCard.Item(0), ShowcaseCard.Empty(), ShowcaseCard.Empty(),
        };
        var exclude = new HashSet<int> { 0 };
        for (int t = 0; t < 200; t++)
        {
            var rolled = ItemMath.RollShowcase(
                new List<int>(), lockCatalog, null, 1,
                new[] { 1f, 0f, 0f, 0f }, 3, 0.0f, new Random(t), preset, exclude);
            if (!rolled[0].IsItem || rolled[0].ItemIndex != 0
                || rolled.Select((c, i) => (c, i)).Any(x => x.i > 0 && x.c.IsItem && x.c.ItemIndex == 0))
            {
                Check("Блокировка: preset на месте + нет дубля в свободных", false);
                break;
            }
            if (t == 199) Check("Блокировка: preset на месте + нет дубля в свободных", true);
        }
        Check("Блокировка: без preset поведение прежнее",
            ItemMath.RollShowcase(new List<int>(), lockCatalog, null, 1,
                new[] { 1f, 0f, 0f, 0f }, 3, 0.0f, new Random(1))[0].IsItem);
    }

    private static void TestWeaponGrade()
    {
        Check("Grade: до ур.5 первый недоступен", !WeaponGrade.CanGradeUp(4, 1));
        Check("Grade: после ур.5 первый доступен", WeaponGrade.CanGradeUp(5, 1));
        Check("Grade: первый доступен и на ур.6 без него", WeaponGrade.CanGradeUp(6, 1));
        Check("Grade: повторная покупка первого запрещена", !WeaponGrade.CanGradeUp(5, 2));
        Check("Grade: на ур.10 без грейдов доступен именно первый", WeaponGrade.CanGradeUp(10, 1)
            && !WeaponGrade.EffectEnhanced(1));
        Check("Grade: второй до ур.10 запрещён", !WeaponGrade.CanGradeUp(9, 2));
        Check("Grade: второй после ур.10 и первого доступен", WeaponGrade.CanGradeUp(10, 2));
        Check("Grade: повторная покупка второго запрещена", !WeaponGrade.CanGradeUp(10, 3));
        Check("Mult: зелёный = 1.0", Eq(WeaponGrade.Mult(1), 1.00f));
        Check("Mult: синий = 1.35", Eq(WeaponGrade.Mult(2), 1.35f));
        Check("Mult: фиолетовый = 1.75", Eq(WeaponGrade.Mult(3), 1.75f));
        Check("Mult: оранжевый legacy = 2.0", Eq(WeaponGrade.Mult(4), 2.00f));
        Check("Эффект: зелёный — нет", !WeaponGrade.EffectActive(1));
        Check("Эффект: синий — есть", WeaponGrade.EffectActive(2));
        Check("Эффект: синий — не усилен", !WeaponGrade.EffectEnhanced(2));
        Check("Эффект: фиолетовый — усилен", WeaponGrade.EffectEnhanced(3));
    }

    private static void TestWeaponProgressionSchema()
    {
        Check("Schema: текущая версия 3", WeaponProgressionSchema.CurrentVersion == 3);
        Check("Schema: база 0", WeaponProgressionSchema.BaseLevel == 0);
        Check("Schema: десять улучшений", WeaponProgressionSchema.UpgradeCount == 10);
        Check("Schema: 0→1 стоит 25", WeaponProgressionSchema.UpgradePrice(0) == 25);
        Check("Schema: 4→5 стоит 25", WeaponProgressionSchema.UpgradePrice(4) == 25);
        Check("Schema: 5→6 стоит 50", WeaponProgressionSchema.UpgradePrice(5) == 50);
        Check("Schema: 9→10 стоит 50", WeaponProgressionSchema.UpgradePrice(9) == 50);
        Check("Schema: грейд после 5 = 100", WeaponProgressionSchema.GradePrice(5) == 100);
        Check("Schema: мастерство после 10 = 350", WeaponProgressionSchema.GradePrice(10) == 350);
        Check("Schema: после обычного уровня грейд не покупается", WeaponProgressionSchema.GradePrice(4) == 0);
        Check("Schema: полное вложение в бесплатное = 825",
            WeaponProgressionSchema.FullProgressionInvestment() == WeaponProgressionSchema.FreeWeaponFullInvestment
            && WeaponProgressionSchema.FullInvestment(0) == 825);
        Check("Schema: индивидуальные цены 180/550 учитываются",
            WeaponProgressionSchema.GradePrice(5, 180, 550) == 180
            && WeaponProgressionSchema.GradePrice(10, 180, 550) == 550
            && WeaponProgressionSchema.FullProgressionInvestment(180, 550) == 1105);
        bool invalidLevelRejected = false;
        try { WeaponProgressionSchema.UpgradePrice(10); }
        catch (ArgumentOutOfRangeException) { invalidLevelRejected = true; }
        Check("Schema: улучшение выше 10 отклоняется", invalidLevelRejected);
    }

    private static void TestChannelMath()
    {
        // Внутри зоны: прогресс растёт, кап на длительности
        Check("Tick: в зоне +1 с", Eq(ChannelMath.Tick(0f, true, 1.0, 10f, 0.1f), 1f));
        Check("Tick: в зоне не выше длительности", Eq(ChannelMath.Tick(9.5f, true, 1.0, 10f, 0.1f), 10f));

        // Вне зоны: медленное таяние — доля ПОЛНОЙ шкалы в секунду
        // (0.1 от 10 с = −1 с прогресса за секунду отсутствия)
        Check("Tick: вне зоны тает −10% шкалы/с", Eq(ChannelMath.Tick(5f, false, 1.0, 10f, 0.1f), 4f));
        Check("Tick: таяние не уходит ниже нуля", Eq(ChannelMath.Tick(0.5f, false, 1.0, 10f, 0.1f), 0f));

        // Пошёл — вышел — вернулся: потерял часть, не всё
        float p = ChannelMath.Tick(0f, true, 4.0, 10f, 0.1f);   // 4 с в зоне
        p = ChannelMath.Tick(p, false, 2.0, 10f, 0.1f);         // 2 с мимо: −2
        Check("Tick: 4 с в зоне + 2 с мимо = 2", Eq(p, 2f));

        // Завершение
        Check("IsComplete: полная шкала = готово", ChannelMath.IsComplete(10f, 10f));
        Check("IsComplete: 99% = не готово", !ChannelMath.IsComplete(9.9f, 10f));
        Check("IsComplete: длительность 0 = никогда", !ChannelMath.IsComplete(1f, 0f));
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

    private static void TestScalingMath()
    {
        // Enrage: до порога — ступень 0; ступень 1 = [порог, порог+30), ступень 2 = дальше
        Check("EnrageStage: до порога = 0", ScalingMath.EnrageStage(239, 240, 30) == 0);
        Check("EnrageStage: ровно порог = 1", ScalingMath.EnrageStage(240, 240, 30) == 1);
        Check("EnrageStage: +29 с = 1", ScalingMath.EnrageStage(269, 240, 30) == 1);
        Check("EnrageStage: +30 с = 2", ScalingMath.EnrageStage(270, 240, 30) == 2);

        // HP орды: первые 30 с роста времени нет, затем линейный рост + enrage.
        Check("HordeHp: старт = 1", Eq(ScalingMath.HordeHpMultiplier(0, 1f, 0, 1f), 1f));
        Check("HordeHp: до 30 с = 1", Eq(ScalingMath.HordeHpMultiplier(30, 1f, 0, 1f), 1f));
        Check("HordeHp: 1 минута = ×1.5 после задержки", Eq(ScalingMath.HordeHpMultiplier(60, 1f, 0, 1f), 1.5f));
        Check("HordeHp: 3 минуты = ×3.5 после задержки", Eq(ScalingMath.HordeHpMultiplier(180, 1f, 0, 1f), 3.5f));
        Check("HordeHp: enrage +1 ступень = +1 к множителю", Eq(ScalingMath.HordeHpMultiplier(60, 1f, 1, 1f), 2.5f));

        // Урон орды растёт медленнее HP
        Check("HordeDamage: 0.25/мин, 2 минуты = ×1.5", Eq(ScalingMath.HordeDamageMultiplier(120, 0.25f, 0, 0.2f), 1.5f));

        // Интервал спавна: гипербола к минимуму, enrage учащает, ниже половины минимума не падаем
        Check("SpawnInterval: старт = 1.0", Eq(ScalingMath.SpawnInterval(0, 1f, 0.22f, 45f, 0, 0.85f), 1f));
        Check("SpawnInterval: к 10 минутам не ниже минимума", ScalingMath.SpawnInterval(600, 1f, 0.22f, 45f, 0, 0.85f) >= 0.22f);
        Check("SpawnInterval: enrage учащает", ScalingMath.SpawnInterval(0, 1f, 0.22f, 45f, 1, 0.85f) < 1f);

        // Батч: +1 в минуту, потолок
        Check("SpawnBatch: старт = 1", ScalingMath.SpawnBatch(0, 1, 4) == 1);
        Check("SpawnBatch: 2 минуты = 3", ScalingMath.SpawnBatch(120, 1, 4) == 3);
        Check("SpawnBatch: потолок 4", ScalingMath.SpawnBatch(600, 1, 4) == 4);
        Check("SpawnBatch: 0.5/мин — старт одиночный", ScalingMath.SpawnBatch(0, 0.5f, 2) == 1);
        Check("SpawnBatch: 0.5/мин — вторая пачка со 2-й минуты", ScalingMath.SpawnBatch(120, 0.5f, 2) == 2);

        // M4.1: разгон скорости в enrage (индекс = число разносчиков).
        // Дробь ≤ 0 = «без изменений» (плейтест 12.10: 1.0 разгонял орду
        // до 100% базы героя мгновенно на старте enrage).
        var fractions = new List<float> { -1f, -1f, 0.9f, 1.1f };
        Check("EnrageSpeedFraction: пустой список = 1", Eq(ScalingMath.EnrageSpeedFraction(3, new List<float>()), 1f));
        Check("EnrageSpeedFraction: 0 разносчиков = -1 (без изменений)", Eq(ScalingMath.EnrageSpeedFraction(0, fractions), -1f));
        Check("EnrageSpeedFraction: 1 разносчик = -1 (без изменений)", Eq(ScalingMath.EnrageSpeedFraction(1, fractions), -1f));
        Check("EnrageSpeedFraction: 2 разносчика = 0.9", Eq(ScalingMath.EnrageSpeedFraction(2, fractions), 0.9f));
        Check("EnrageSpeedFraction: 3 разносчика = 1.1", Eq(ScalingMath.EnrageSpeedFraction(3, fractions), 1.1f));
        Check("EnrageSpeedFraction: потолок — последний элемент", Eq(ScalingMath.EnrageSpeedFraction(10, fractions), 1.1f));
        Check("EnrageSpeedMultiplier: дробь ≤ 0 = без изменений (1)", Eq(ScalingMath.EnrageSpeedMultiplier(-1f, 5f, 4f), 1f));
        Check("EnrageSpeedMultiplier: 0.9×5/4 = 1.125", Eq(ScalingMath.EnrageSpeedMultiplier(0.9f, 5f, 4f), 1.125f));
        Check("EnrageSpeedMultiplier: 1.1×5/4 = 1.375 (орда догоняет)", Eq(ScalingMath.EnrageSpeedMultiplier(1.1f, 5f, 4f), 1.375f));
        Check("EnrageSpeedMultiplier: медленный тип догоняет пропорционально", Eq(ScalingMath.EnrageSpeedMultiplier(1.1f, 5f, 2f), 2.75f));
        Check("EnrageSpeedMultiplier: нулевая база = защита 1", Eq(ScalingMath.EnrageSpeedMultiplier(1.1f, 5f, 0f), 1f));
        Check("EnrageSpeedMultiplier: текущая скорость 5,5 после buff учитывается",
            Eq(ScalingMath.EnrageSpeedMultiplier(0.9f, 5.5f, 4f), 1.2375f));
        Check("EnrageSpeedMultiplier: после снятия buff цель возвращается к 5",
            Eq(ScalingMath.EnrageSpeedMultiplier(0.9f, 5f, 4f), 1.125f));

        // Замедление: активное берёт максимум, истёкшее не оставляет старую силу.
        float slow = ScalingMath.MergeStrongestTimedEffect(0.6f, 10.0, 0.1f, 2.0, 5.0, out double slowUntil);
        Check("Slow: активные 60% не заменяются слабыми 10%", Eq(slow, 0.6f) && Eq((float)slowUntil, 10f));
        slow = ScalingMath.MergeStrongestTimedEffect(slow, slowUntil, 0.1f, 3.0, 12.0, out slowUntil);
        Check("Slow: после истечения 60% новое замедление ровно 10%", Eq(slow, 0.1f) && Eq((float)slowUntil, 15f));
        slow = ScalingMath.MergeStrongestTimedEffect(0.2f, 10.0, 0.1f, 8.0, 5.0, out slowUntil);
        Check("Slow: слабое обновление продлевает срок, не снижая силу", Eq(slow, 0.2f) && Eq((float)slowUntil, 13f));

        // Автобаланс от уровня игрока (VS)
        Check("EliteHp: база + k×уровень", ScalingMath.EliteHp(20f, 10, 12f) == 140);
        Check("MiniBossHp: k×уровень", ScalingMath.MiniBossHp(10, 45f) == 450);
        Check("BossHp: k×уровень×множитель", ScalingMath.BossHp(10, 120f, 1.5f) == 1800);

        // Фазы босса: HP-пороги последовательны, timer-only независим.
        var phases = new List<(float HpFraction, float AfterSec)>
        {
            (0.66f, 0f),   // 0: на 66% HP
            (0.33f, 0f),   // 1: на 33% HP
            (0f, 25f),     // 2: через 25 с боя при ЛЮБОМ HP
        };
        var triggered = new HashSet<int>();
        var due = new List<int>();
        ScalingMath.CollectDueBossPhases(1f, 0, phases, triggered, due);
        Check("Phase: полное HP, бой 0 с = событий нет", due.Count == 0);
        ScalingMath.CollectDueBossPhases(0.6f, 0, phases, triggered, due);
        Check("Phase: 60% HP = только первая HP-фаза", due.SequenceEqual(new[] { 0 }));
        ScalingMath.CollectDueBossPhases(0.3f, 0, phases, triggered, due);
        Check("Phase: 30% HP = вторая HP-фаза", due.SequenceEqual(new[] { 1 }));
        ScalingMath.CollectDueBossPhases(0.3f, 25, phases, triggered, due);
        Check("Phase: таймер срабатывает после HP-фаз", due.SequenceEqual(new[] { 2 }));
        ScalingMath.CollectDueBossPhases(0.3f, 30, phases, triggered, due);
        Check("Phase: повторный тик не повторяет события", due.Count == 0 && triggered.Count == 3);

        triggered.Clear();
        ScalingMath.CollectDueBossPhases(1f, 25, phases, triggered, due);
        Check("Phase: таймер срабатывает при полном HP без HP-фаз", due.SequenceEqual(new[] { 2 }));
        ScalingMath.CollectDueBossPhases(0.2f, 26, phases, triggered, due);
        Check("Phase: поздний большой урон проходит обе HP-фазы, таймер не повторяется",
            due.SequenceEqual(new[] { 0, 1 }));

        triggered.Clear();
        ScalingMath.CollectDueBossPhases(0.2f, 25, phases, triggered, due);
        Check("Phase: большой скачок HP и таймер за один тик = три однократных события",
            due.SequenceEqual(new[] { 0, 1, 2 }) && triggered.Count == 3);
        ScalingMath.CollectDueBossPhases(0.1f, 999, phases, triggered, due);
        Check("Phase: ни HP, ни время не реактивируют старые фазы", due.Count == 0);
        ScalingMath.CollectDueBossPhases(0.1f, 999, new List<(float, float)>(), triggered, due);
        Check("Phase: пустой список = событий нет", due.Count == 0);

        var mixed = new List<(float HpFraction, float AfterSec)> { (0.5f, 10f), (0f, 20f), (0.25f, 0f) };
        triggered.Clear();
        ScalingMath.CollectDueBossPhases(1f, 10, mixed, triggered, due);
        Check("Phase: смешанная запись срабатывает по первому условию", due.SequenceEqual(new[] { 0 }));
        ScalingMath.CollectDueBossPhases(0.2f, 20, mixed, triggered, due);
        Check("Phase: смешанная запись не повторяется по HP; остальные независимы",
            due.SequenceEqual(new[] { 1, 2 }));
        Check("Phase: HP-множитель × таймер = 1,8 × 1,6 = 2,88",
            Eq(ScalingMath.BossOutgoingDamage(1.8f, 1.6f), 2.88f));

        // Казнь: орда — смерть, элита+ — доля макс. HP
        Check("Execute: орда = 1 000 000", Eq(ScalingMath.ExecuteDamage(100, false, 0.15f), 1_000_000f));
        Check("Execute: элита = 15% макс. HP", Eq(ScalingMath.ExecuteDamage(1000, true, 0.15f), 150f));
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

    private static void TestComboRow()
    {
        Check("мостик: та же ветка", ComboMath.ClassifyBridge(ComboBranch.Arsenal, ComboBranch.Arsenal) == ComboMath.BridgeKind.SameBranch);
        Check("мостик: антипод Оружейная↔Мили", ComboMath.ClassifyBridge(ComboBranch.Arsenal, ComboBranch.Melee) == ComboMath.BridgeKind.Antipode);
        Check("мостик: Техно↔Робо", ComboMath.ClassifyBridge(ComboBranch.Tech, ComboBranch.Robo) == ComboMath.BridgeKind.Antipode);

        var p = ComboTuningParams.Default;
        var row = new ComboRow(p);
        Check("одиночный каст не закрывает ряд", !row.TryRegisterHit(0, ComboBranch.Arsenal, "b#1", 'Б', 10.0, out _));
        Check("одиночный каст по таймеру без финишера", !row.Tick(12.0, out var res) && res == null && !row.IsOpen);

        row.TryRegisterHit(0, ComboBranch.Arsenal, "b#1", 'Б', 20.0, out _);
        row.TryRegisterHit(1, ComboBranch.Melee, "c#1", 'Ц', 20.1, out _);
        Check("две возрастающие пары финишируют по окну", row.Tick(22.0, out res)
            && res.Length == 2 && res.LastWeaponInstanceId == "c#1" && res.LastSymbol == 'Ц');

        row = new ComboRow(p);
        row.TryRegisterHit(0, ComboBranch.Arsenal, "b#1", 'Б', 30.0, out _);
        Check("повтор не выдаёт финишер", !row.TryRegisterHit(0, ComboBranch.Arsenal, "b#1", 'Б', 30.1, out res)
            && res == null && row.OpenLength == 1 && row.ExpectedPairIndex == 1);
        Check("нарушение порядка сбрасывает без финишера", !row.TryRegisterHit(2, ComboBranch.Tech, "d#1", 'Г', 30.2, out res)
            && res == null && row.OpenLength == 1 && row.ExpectedPairIndex == 3);

        row = new ComboRow(p);
        row.TryRegisterHit(0, ComboBranch.Arsenal, "b#1", 'Б', 40.0, out _);
        row.TryRegisterHit(1, ComboBranch.Melee, "c#1", 'Ц', 40.1, out _);
        row.TryRegisterHit(2, ComboBranch.Tech, "d#1", 'Д', 40.2, out _);
        bool full = row.TryRegisterHit(3, ComboBranch.Robo, "e#1", 'Е', 40.3, out res);
        Check("строгая цепь четырёх пар закрывается сразу", full && res.Length == 4
            && res.LastWeaponInstanceId == "e#1" && !row.IsOpen);

        row = new ComboRow(p);
        row.TryRegisterHit(1, ComboBranch.Arsenal, "c#1", 'Ц', 50.0, out _);
        row.TryRegisterHit(2, ComboBranch.Arsenal, "d#1", 'Д', 50.1, out _);
        Check("последняя доступная пара закрывает короткую цепь", row.TryRegisterHit(3, ComboBranch.Arsenal, "e#1", 'Е', 50.2, out res)
            && res.Length == 3);

        row = new ComboRow(p);
        row.TryRegisterHit(0, ComboBranch.Arsenal, "a#1", 'А', 60.0, out _);
        Check("дубликаты остаются разными InstanceId", row.OpenWeaponInstanceIds[0] == "a#1");
        row.TryRegisterHit(1, ComboBranch.Arsenal, "a#2", 'А', 60.1, out _);
        row.TryRegisterHit(2, ComboBranch.Arsenal, "b#1", 'Б', 60.2, out _);
        Check("A+A+B сохраняет оба экземпляра", row.OpenWeaponInstanceIds.SequenceEqual(new[] { "a#1", "a#2", "b#1" }));
        row.Reset();
        Check("Reset сбрасывает ряд", !row.IsOpen && row.OpenLength == 0);
    }

    private static void TestGameFeelMath()
    {
        // Hit-stop: только способности/криты выше порога урона
        Check("стоп: способность выше порога", GameFeelMath.ShouldHitStop(20f, true, false, 12f));
        Check("стоп: крит авто-оружия тоже стоп", GameFeelMath.ShouldHitStop(15f, false, true, 12f));
        Check("стоп: слабая способность — без стопа", !GameFeelMath.ShouldHitStop(5f, true, false, 12f));
        Check("стоп: обычный выстрел — без стопа", !GameFeelMath.ShouldHitStop(50f, false, false, 12f));
        Check("стоп: порог включительно", GameFeelMath.ShouldHitStop(12f, true, false, 12f));

        // Слияние запросов: сильнейший wins, слабый игнорируется, равный продлевает
        var m1 = GameFeelMath.MergeRequest(1f, 0f, 0.25f, 0.05f);
        Check("слияние: неактивен → принимает запрос", Eq(m1.Scale, 0.25f) && Eq(m1.Duration, 0.05f));
        var m2 = GameFeelMath.MergeRequest(0.25f, 0.04f, 0.35f, 0.3f);
        Check("слияние: слабый (0.35) во время сильного игнорируется",
            Eq(m2.Scale, 0.25f) && Eq(m2.Duration, 0.04f));
        var m3 = GameFeelMath.MergeRequest(0.35f, 0.1f, 0.25f, 0.05f);
        Check("слияние: более сильный вытесняет", Eq(m3.Scale, 0.25f) && Eq(m3.Duration, 0.05f));
        var m4 = GameFeelMath.MergeRequest(0.25f, 0.03f, 0.25f, 0.08f);
        Check("слияние: равный продлевает", Eq(m4.Scale, 0.25f) && Eq(m4.Duration, 0.08f));

        // Затухание: линейное, не ниже нуля
        Check("тряска: затухание", Eq(GameFeelMath.Decay(0.2f, 5f, 0.03f), 0.05f));
        Check("тряска: не уходит ниже нуля", Eq(GameFeelMath.Decay(0.1f, 5f, 1f), 0f));

        // Кап живых рендж-врагов: база +1 за блок, не ниже нуля
        Check("рендж-кап: блок 1 = база", ScalingMath.RangedAliveCap(0, 4, 1) == 4);
        Check("рендж-кап: блок 2 = база+1", ScalingMath.RangedAliveCap(1, 4, 1) == 5);
        Check("рендж-кап: блок 3 = база+2", ScalingMath.RangedAliveCap(2, 4, 1) == 6);
        Check("рендж-кап: отрицательный блок не ломает", ScalingMath.RangedAliveCap(-3, 4, 1) == 4);

        // Баланс 16.10: кривая по уровням в блоке + гейтинг enrage
        Check("уровневая кривая: значение по индексу",
            Eq(ScalingMath.LevelAt(new List<float> { 0.5f, 0.65f, 1f }, 1, 1f), 0.65f));
        Check("уровневая кривая: за пределами — крайний элемент",
            Eq(ScalingMath.LevelAt(new List<float> { 0.5f, 0.65f }, 9, 1f), 0.65f));
        Check("уровневая кривая: пустой массив — fallback",
            Eq(ScalingMath.LevelAt(null, 0, 1f), 1f));
        Check("уровневая кривая: работает для int",
            ScalingMath.LevelAt(new List<int> { 2, 3 }, 0, 8) == 2);
        var starts = new List<float> { 0f, 0f, 210f, 150f, 150f };
        Check("enrage по уровням: 0 в массиве = без эскалации",
            ScalingMath.EnrageStartForLevel(starts, 0, 150.0) == double.MaxValue);
        Check("enrage по уровням: уровень 3 стартует позже",
            ScalingMath.EnrageStartForLevel(starts, 2, 150.0) == 210.0);
        Check("enrage по уровням: уровень 4 — полный темп",
            ScalingMath.EnrageStartForLevel(starts, 3, 150.0) == 150.0);
        Check("enrage по уровням: за пределами массива — fallback",
            ScalingMath.EnrageStartForLevel(starts, 7, 150.0) == 150.0);
        Check("enrage по уровням: пустой массив — fallback",
            ScalingMath.EnrageStartForLevel(null, 0, 150.0) == 150.0);

        // Резист отброса (плейтест 16.10): элита/боссы не улетают от дроби.
        Check("отброс: без резиста — импульс как есть",
            Eq(ScalingMath.ResistedKnockback(3f, 0f), 3f));
        Check("отброс: резист 0.6 оставляет √40 % скорости = 40 % дистанции",
            Eq(ScalingMath.ResistedKnockback(3f, 0.6f), 3f * MathF.Sqrt(0.4f)));
        Check("отброс: резист 0.9 оставляет √10 % скорости = 10 % дистанции",
            Eq(ScalingMath.ResistedKnockback(3f, 0.9f), 3f * MathF.Sqrt(0.1f)));
        Check("отброс: резист капается на 95 % — не ноль",
            Eq(ScalingMath.ResistedKnockback(3f, 1.5f), 3f * MathF.Sqrt(0.05f)));

        // Номинальные 4 м: v²/(2a) после резиста; кап не режет одиночный удар.
        float knock4 = ScalingMath.KnockbackImpulseForMeters(4f);
        Check("отброс: 4 м = импульс √80 ≈ 8,944", Eq(knock4, 8.944272f));
        Check("отброс: кап одиночных 4 м не ниже импульса",
            ScalingMath.KnockbackAccumulationCap(knock4, 8f) >= knock4);
        Check("отброс: малые импульсы по-прежнему ограничены капом 8",
            Eq(ScalingMath.KnockbackAccumulationCap(3f, 8f), 8f));
        float[] knockResists = { 0f, 0.6f, 0.8f, 0.9f };
        float[] knockMeters = { 4f, 1.6f, 0.8f, 0.4f };
        for (int i = 0; i < knockResists.Length; i++)
        {
            float resisted = ScalingMath.ResistedKnockback(knock4, knockResists[i]);
            float distance = resisted * resisted / (2f * ScalingMath.KnockbackDecayPerSec);
            Check($"отброс: 4 м при резисте {knockResists[i]:0.0} = {knockMeters[i]:0.0} м",
                Eq(distance, knockMeters[i]));
        }

        // Призыв: стабильное кольцо 2–4 м и кламп X/Z внутри арены.
        var summon0 = ScalingMath.SummonOffset(0, 6, 2f, 4f);
        var summon1 = ScalingMath.SummonOffset(1, 6, 2f, 4f);
        float summonRadius = MathF.Sqrt(summon1.X * summon1.X + summon1.Z * summon1.Z);
        Check("призыв: offset детерминирован", Eq(summon0.X, 2f) && Eq(summon0.Z, 0f));
        Check("призыв: радиус в пределах 2–4 м", summonRadius >= 2f && summonRadius <= 4f);
        Check("призыв: соседние миньоны не совпадают",
            Math.Abs(summon0.X - summon1.X) > 0.01f || Math.Abs(summon0.Z - summon1.Z) > 0.01f);
        var clamped = ScalingMath.ClampSummonPosition(65f, 0.7f, -63f, 60f);
        Check("призыв: позиция зажата в арену, Y владельца сохранён",
            Eq(clamped.X, 60f) && Eq(clamped.Y, 0.7f) && Eq(clamped.Z, -60f));

        // Смещение: амплитуда не превышает заявленную (|sin| ≤ 1, Y занижен)
        var o = GameFeelMath.ShakeOffset(0.2f, 3.7);
        Check("тряска: |x| ≤ амплитуды", Math.Abs(o.X) <= 0.2f + 1e-5);
        Check("тряска: |y| ≤ 0.6 амплитуды", Math.Abs(o.Y) <= 0.12f + 1e-5);
        Check("тряска: |z| ≤ амплитуды", Math.Abs(o.Z) <= 0.2f + 1e-5);
        var o2 = GameFeelMath.ShakeOffset(0.2f, 9.1);
        Check("тряска: разное время — разное смещение",
            Math.Abs(o.X - o2.X) > 1e-6 || Math.Abs(o.Z - o2.Z) > 1e-6);
    }

    private static void TestHeroDefenseMath()
    {
        // Броня: обратная прогрессия, кап 50 % (решение владельца 16.10).
        // Шаги: 8, 6, 4, 4, 4, 3, 3, 3, 3, далее 2.
        Check("броня: 0 единиц = без снижения", Eq(DefenseMath.ArmorReduction(0), 0f));
        Check("броня: 1 единица = −8 %", Eq(DefenseMath.ArmorReduction(1), 0.08f));
        Check("броня: 2 единицы = −14 %", Eq(DefenseMath.ArmorReduction(2), 0.14f));
        Check("броня: 5 единиц = −26 %", Eq(DefenseMath.ArmorReduction(5), 0.26f));
        Check("броня: 9 единиц = −38 %", Eq(DefenseMath.ArmorReduction(9), 0.38f));
        Check("броня: 15 единиц = кап −50 %", Eq(DefenseMath.ArmorReduction(15), 0.50f));
        Check("броня: 30 единиц — кап держится", Eq(DefenseMath.ArmorReduction(30), 0.50f));
        Check("броня: отрицательные единицы = 0", Eq(DefenseMath.ArmorReduction(-5), 0f));

        // Уклонение: кап 80 %, отрицательное — 0.
        Check("уклонение: кап 80 %", Eq(DefenseMath.EffectiveDodge(0.95f), 0.8f));
        Check("уклонение: отрицательное = 0", Eq(DefenseMath.EffectiveDodge(-0.1f), 0f));
        Check("уклонение: 30 % проходит", Eq(DefenseMath.EffectiveDodge(0.3f), 0.3f));

        // Митигация: снижение в долях, минимум 1 за удар.
        Check("урон после брони: 100 × (1 − 0.14) = 86",
            Eq(DefenseMath.Mitigate(100f, 0.14f), 86f));
        Check("урон после брони: нулевое снижение — полная сумма",
            Eq(DefenseMath.Mitigate(50f, 0f), 50f));
        Check("урон после брони: минимум 1 даже при полном снижении",
            Eq(DefenseMath.Mitigate(0.5f, 0.95f), 1f));

        // Флэт-шкалы урона: выбор по шкале оружия (DamageScale).
        Check("флэт: мили-шкала берёт MeleeDamage",
            Eq(HeroMath.FlatBonusFor(DamageScale.Melee, 3f, 5f, 7f, 9f), 3f));
        Check("флэт: дальняя шкала берёт RangedDamage",
            Eq(HeroMath.FlatBonusFor(DamageScale.Ranged, 3f, 5f, 7f, 9f), 5f));
        Check("флэт: стихийная шкала берёт ElementalDamage",
            Eq(HeroMath.FlatBonusFor(DamageScale.Elemental, 3f, 5f, 7f, 9f), 7f));
        Check("флэт: командование берёт CommandDamage",
            Eq(HeroMath.FlatBonusFor(DamageScale.Command, 3f, 5f, 7f, 9f), 9f));

        // Конвейер: (база + флэт) × (1 + % урона), взрыв × (1 + % взрыва).
        Check("урон: (10 + 2) × 1.10 = 13.2",
            Eq(HeroMath.AttackDamage(10f, 2f, 0.10f, 0f, false), 13.2f));
        Check("урон: без бонусов — база как есть",
            Eq(HeroMath.AttackDamage(10f, 0f, 0f, 0f, false), 10f));
        Check("урон: взрывной × (1 + % взрыва)",
            Eq(HeroMath.AttackDamage(10f, 0f, 0.10f, 0.20f, true), 13.2f));
        Check("урон: % взрыва не трогает не-взрывное",
            Eq(HeroMath.AttackDamage(10f, 0f, 0f, 0.50f, false), 10f));
        Check("урон: отрицательный % урона не уводит ниже базы+флэта",
            Eq(HeroMath.AttackDamage(10f, 0f, -0.5f, 0f, false), 10f));

        // Продолжительность эффектов и коэффициенты дальности.
        Check("длительность: 4 с × 1.25 = 5 с",
            Eq(HeroMath.StatusDuration(4f, 0.25f), 5f));
        Check("длительность: без бонусов — база",
            Eq(HeroMath.StatusDuration(4f, 0f), 4f));
        Check("дальность: мили ×0.5", Eq(HeroMath.RangeCoeff(DamageScale.Melee), 0.5f));
        Check("дальность: командование ×0.75", Eq(HeroMath.RangeCoeff(DamageScale.Command), 0.75f));
        Check("дальность: дальняя ×1.0", Eq(HeroMath.RangeCoeff(DamageScale.Ranged), 1f));
        Check("дальность: стихийная ×1.0", Eq(HeroMath.RangeCoeff(DamageScale.Elemental), 1f));

        // Взрывное оружие — носитель DamageType Fire (Кувалда, Залп).
        Check("взрыв: Fire — взрывной", HeroMath.IsExplosive(DamageType.Fire));
        Check("взрыв: Kinetic — не взрывной", !HeroMath.IsExplosive(DamageType.Kinetic));

        // Входящий урон врага (EnemyMath, M8.3): порядок Vulnerable/Marked
        // → броня → резист к автоатакам; срезания мультипликативны.
        Check("враг: без бонусов и брони — сумма как есть",
            Eq(EnemyMath.IncomingDamage(10f, 0f, 0f, 0, 0f, false), 10f));
        Check("враг: Vulnerable 50 % раздувает до брони: 10 × 1,5 × (1 − 0,14) = 12,9",
            Eq(EnemyMath.IncomingDamage(10f, 0.5f, 0f, 2, 0f, false), 12.9f));
        Check("враг: Vulnerable и Marked суммируются: 10 × 1,8 = 18",
            Eq(EnemyMath.IncomingDamage(10f, 0.5f, 0.3f, 0, 0f, false), 18f));
        Check("враг: резист автоатак режет только автоатаки: 10 × 0,75 = 7,5",
            Eq(EnemyMath.IncomingDamage(10f, 0f, 0f, 0, 0.25f, false), 7.5f));
        Check("враг: способность игнорирует резист автоаток",
            Eq(EnemyMath.IncomingDamage(10f, 0f, 0f, 0, 0.25f, true), 10f));
        Check("враг: броня + резист перемножаются: 10 × 0,92 × 0,6 = 5,52",
            Eq(EnemyMath.IncomingDamage(10f, 0f, 0f, 1, 0.4f, false), 5.52f));
        Check("враг: отрицательный Vulnerable не уводит урон ниже нуля",
            Eq(EnemyMath.IncomingDamage(10f, -0.5f, 0f, 0, 0f, false), 10f));
        Check("враг: кап резиста автоаток 95 %",
            Eq(EnemyMath.IncomingDamage(100f, 0f, 0f, 0, 0.99f, false), 5f));
    }

    private static void TestGradeBlock()
    {
        // Старый FlatDamageSpeedCoeff выведен из формулы 22.12; его проверки
        // удалены вместо возврата отменённой механики ради совместимости тестов.

        // 1д: порог добивания — 1 ед. стата = 1 %, кап 20 %.
        Check("добивание: 0 статов = 0 %", Eq(HeroMath.ExecuteThresholdPercent(0f), 0f));
        Check("добивание: 5 статов = 5 %", Eq(HeroMath.ExecuteThresholdPercent(5f), 0.05f));
        Check("добивание: 20 статов = 20 % (кап)", Eq(HeroMath.ExecuteThresholdPercent(20f), 0.20f));
        Check("добивание: 50 статов = 20 % (кап держит)", Eq(HeroMath.ExecuteThresholdPercent(50f), 0.20f));

        // 18.10: % дальности предметов — кламп 20 %: стопка штрафов не
        // выключает оружие (флэт-метры уводили дальность в ноль).
        Check("дальность %: без статов = 1.0", Eq(HeroMath.RangePercentMult(0f), 1f));
        Check("дальность %: +25 % = 1.25", Eq(HeroMath.RangePercentMult(0.25f), 1.25f));
        Check("дальность %: −45 % = 0.55", Eq(HeroMath.RangePercentMult(-0.45f), 0.55f));
        Check("дальность %: −100 % = 0.2 (нижний кламп)",
            Eq(HeroMath.RangePercentMult(-1f), 0.2f));
        Check("дальность %: −300 % = 0.2 (кап держит)",
            Eq(HeroMath.RangePercentMult(-3f), 0.2f));

        // 1е: ранг сундука по блоку — не ниже синего.
        Check("сундук: блок 1 — всегда синий",
            RarityMath.RollChestRank(1, 0.99f) == RarityRank.Blue);
        Check("сундук: блок 1 (ур.5) — всё ещё синий",
            RarityMath.RollChestRank(5, 0.99f) == RarityRank.Blue);
        Check("сундук: блок 2 — низ ролла синий",
            RarityMath.RollChestRank(6, 0.01f) == RarityRank.Blue);
        Check("сундук: блок 2 — верх ролла фиолетовый (оранжевого нет)",
            RarityMath.RollChestRank(7, 0.99f) == RarityRank.Purple);
        Check("сундук: блок 3 — верх ролла оранжевый",
            RarityMath.RollChestRank(12, 0.99f) == RarityRank.Orange);
        Check("сундук: блок 4 — низ ролла редкий синий",
            RarityMath.RollChestRank(16, 0.01f) == RarityRank.Blue);
        Check("сундук: блок 4 — середина фиолетовый",
            RarityMath.RollChestRank(20, 0.3f) == RarityRank.Purple);
    }

    private static void TestRarityMath()
    {
        // Таблица 20×4 (дизайн v2.1): каждая строка — ровно 100 %.
        for (int level = 1; level <= RarityMath.MaxRunLevel; level++)
        {
            float sum = 0f;
            for (int rank = 0; rank < 4; rank++)
                sum += RarityMath.ChancePercent(level, (RarityRank)rank);
            Check($"таблица: уровень {level} — сумма 100 %", Eq(sum, 100f));
        }

        // Эффективный уровень: сдвиг только 5-й сложности и Самосовершенствования, кламп.
        Check("эфф. уровень: база без сдвигов", RarityMath.EffectiveRunLevel(5, 0, 0f) == 5);
        Check("эфф. уровень: 3-я сложность без сдвига", RarityMath.EffectiveRunLevel(3, 2, 0f) == 3);
        Check("эфф. уровень: 4-я сложность без сдвига", RarityMath.EffectiveRunLevel(5, 3, 0f) == 5);
        Check("эфф. уровень: 5-я сложность даёт +1", RarityMath.EffectiveRunLevel(5, 4, 0f) == 6);
        Check("эфф. уровень: 3 ур. 3-й сложности — без фиолетового",
            RarityMath.MaxRankAt(RarityMath.EffectiveRunLevel(3, 2, 0f)) == RarityRank.Blue);
        Check("эфф. уровень: самосовершенствование +2", RarityMath.EffectiveRunLevel(5, 0, 2.9f) == 7);
        Check("эфф. уровень: кап 20", RarityMath.EffectiveRunLevel(19, 4, 5f) == 20);
        Check("эфф. уровень: 1-й — не ниже 1", RarityMath.EffectiveRunLevel(1, 0, 0f) == 1);

        // Максимально доступный ранг (для правила жалости).
        Check("макс. ранг: 1 уровень — зелёный", RarityMath.MaxRankAt(1) == RarityRank.Green);
        Check("макс. ранг: 5 уровень — фиолетовый (тизер)", RarityMath.MaxRankAt(5) == RarityRank.Purple);
        Check("макс. ранг: 13 уровень — фиолетовый", RarityMath.MaxRankAt(13) == RarityRank.Purple);
        Check("макс. ранг: 14 уровень — оранжевый", RarityMath.MaxRankAt(14) == RarityRank.Orange);
        Check("макс. ранг: 20 уровень — оранжевый", RarityMath.MaxRankAt(20) == RarityRank.Orange);

        // Ролл ранга (rng инжектируется): уровень 5 = 50/40/10/0.
        Check("ролл: 5 ур., rng 0.4 — зелёный", RarityMath.RollRank(5, () => 0.4f) == RarityRank.Green);
        Check("ролл: 5 ур., rng 0.6 — синий", RarityMath.RollRank(5, () => 0.6f) == RarityRank.Blue);
        Check("ролл: 5 ур., rng 0.95 — фиолетовый", RarityMath.RollRank(5, () => 0.95f) == RarityRank.Purple);
        Check("ролл: 1 ур. — всегда зелёный", RarityMath.RollRank(1, () => 0.999f) == RarityRank.Green);
        // Уровень 20 = 0/10/50/40.
        Check("ролл: 20 ур., rng 0.05 — синий", RarityMath.RollRank(20, () => 0.05f) == RarityRank.Blue);
        Check("ролл: 20 ур., rng 0.5 — фиолетовый", RarityMath.RollRank(20, () => 0.5f) == RarityRank.Purple);
        Check("ролл: 20 ур., rng 0.9 — оранжевый", RarityMath.RollRank(20, () => 0.9f) == RarityRank.Orange);

        // Правило жалости: всегда минимум одна опция максимального ранга.
        var allGreen = RarityMath.RollRanks(5, 4, () => 0.0f);
        Check("жалость: все-зелёный ролл на 5 ур. — первая опция фиолетовая",
            allGreen[0] == RarityRank.Purple);
        var mixed = RarityMath.RollRanks(20, 4, () => 0.95f);
        bool hasOrange = false;
        foreach (var r in mixed) hasOrange |= r == RarityRank.Orange;
        Check("жалость: ролл на 20 ур. содержит оранжевый", hasOrange);

        // Значение шкалы по рангу: броня (3 значения) клампится с оранжевого.
        float[] armor = { 1f, 2f, 3f };
        Check("ранг-значение: зелёный = первый", Eq(RarityMath.RankValue(armor, RarityRank.Green), 1f));
        Check("ранг-значение: фиолетовый = третий", Eq(RarityMath.RankValue(armor, RarityRank.Purple), 3f));
        Check("ранг-значение: оранжевый кламп к фиолетовому", Eq(RarityMath.RankValue(armor, RarityRank.Orange), 3f));
        Check("ранг-значение: пустая шкала = 0", Eq(RarityMath.RankValue(null, RarityRank.Green), 0f));
    }

    private static void TestDamageResolution()
    {
        var dot = EnemyDamageMath.Resolve(DamageInfo.Auto("burn", 0.25f, DamageType.Fire).AsPeriodic(),
            hpBefore: 5f, vulnerablePct: 0f, markedPct: 0f, armorUnits: 0);
        Check("DoT сохраняет дробный урон", Eq(dot.ActualHpRemoved, 0.25f) && !dot.Killed);

        var direct = EnemyDamageMath.Resolve(DamageInfo.Auto("hit", 0.25f, DamageType.Kinetic),
            5f, 0f, 0f, 0);
        Check("прямой положительный удар имеет минимум 1", Eq(direct.ActualHpRemoved, 1f));

        var kill = EnemyDamageMath.Resolve(DamageInfo.Auto("hit", 10f, DamageType.Kinetic),
            4f, 0f, 0f, 0);
        Check("actual отделён от overkill", Eq(kill.ActualHpRemoved, 4f) && Eq(kill.Overkill, 6f) && kill.Killed);
        Check("отображение: смертельный удар 10 по 4 HP сохраняет полную сумму 10",
            Eq(kill.AfterMitigation, 10f) && !Eq(kill.AfterMitigation, kill.ActualHpRemoved));

        var execute = EnemyDamageMath.Resolve(DamageInfo.Auto("execute", 1f, DamageType.Kinetic).AsExecute(),
            7f, 0f, 0f, 1000);
        Check("typed execute снимает HP независимо от брони", Eq(execute.ActualHpRemoved, 7f) && execute.Killed);

        var ignored = EnemyDamageMath.Resolve(DamageInfo.Auto("hit", 10f, DamageType.Kinetic),
            0f, 0f, 0f, 0);
        Check("повтор по нулю HP возвращает ignored/zero", ignored.Ignored && ignored.ActualHpRemoved == 0f && !ignored.Killed);

        var scaled = DamageInfo.Auto("weapon", 12f, DamageType.Kinetic)
            .WithInstance("weapon#7").WithAmount(30f).AsCrit();
        var result = EnemyDamageMath.Resolve(scaled, 100f, 0f, 0f, 0);
        Check("результат хранит requested/offensive/actual", Eq(result.RequestedAmount, 12f)
            && Eq(result.OffensiveAmount, 30f) && Eq(result.ActualHpRemoved, 30f));
        Check("криты перемножаются: 1,75 × 1,1 = 1,925", Eq(HeroMath.CritMultiplier(1.75f, 1.1f), 1.925f));
    }

    private static void TestDamageFilterPipeline()
    {
        var pipeline = new DamageFilterPipeline<string, string>();
        pipeline.Register((w, t, i) => i.WithAmount(i.Amount * 2f), priority: 20);
        var registration = pipeline.Register((w, t, i) => i.WithAmount(i.Amount + 3f), priority: 10);
        var result = pipeline.Apply("w", "e", DamageInfo.Auto("x", 1f, DamageType.Kinetic));
        Check("pipeline: priority и все фильтры, (1+3)×2=8", Eq(result.Amount, 8f));
        registration.Dispose();
        result = pipeline.Apply("w", "e", DamageInfo.Auto("x", 1f, DamageType.Kinetic));
        Check("pipeline: удалённая регистрация больше не действует", Eq(result.Amount, 2f));

        int calls = 0;
        IDisposable once = null;
        once = pipeline.Register((w, t, i) => { calls++; once.Dispose(); return i; });
        pipeline.Apply("w", "e", DamageInfo.Auto("x", 1f, DamageType.Kinetic));
        pipeline.Apply("w", "e", DamageInfo.Auto("x", 1f, DamageType.Kinetic));
        Check("pipeline: одноразовый фильтр расходуется один раз", calls == 1);
    }

    private static void TestRunState()
    {
        RunState.Reset();
        RunState.SyncComboOrder(new[] { "a#1", "a#2", "b#1" });
        Check("RunState: дубликаты WeaponId не схлопываются по InstanceId", RunState.ComboOrder.Count == 3);
        RunState.SyncComboOrder(new[] { "a#2", "b#1" });
        Check("RunState: проданный экземпляр удаляется отдельно",
            RunState.ComboOrder.SequenceEqual(new[] { "a#2", "b#1" }));

        Check("RunState: постоянные источники сохраняются",
            RunState.IsPersistentStatSource("item:armor:0") && RunState.IsPersistentStatSource("hero_spec")
            && RunState.IsPersistentStatSource("ab12cd34"));
        Check("RunState: runtime источники не сериализуются",
            !RunState.IsPersistentStatSource("itemdyn:center") && !RunState.IsPersistentStatSource("ricmod_x")
            && !RunState.IsPersistentStatSource("tarsense_x") && !RunState.IsPersistentStatSource("elemunity_x")
            && !RunState.IsPersistentStatSource("siege_mode") && !RunState.IsPersistentStatSource(""));

        RunState.HeroPicked = true;
        RunState.HeroIndex = 2;
        RunState.SpecializationIndex = 1;
        RunState.DifficultyIndex = 3;
        RunState.StartWeaponId = "elem_fire";
        RunState.Reset();
        Check("RunState.Reset очищает билд, сохраняя выбор стартового UI",
            RunState.ComboOrder.Count == 0 && RunState.Weapons.Count == 0 && RunState.Stats.Count == 0
            && RunState.HeroPicked && RunState.HeroIndex == 2 && RunState.SpecializationIndex == 1
            && RunState.DifficultyIndex == 3 && RunState.StartWeaponId == "elem_fire");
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
