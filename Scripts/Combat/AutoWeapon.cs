using Godot;
using System;
using System.Collections.Generic;
using SuperheroSurvivors.Combat;
using SuperheroSurvivors.Core;
using SuperheroSurvivors.Enemies;
using SuperheroSurvivors.Players;

/// Базовый класс авто-оружия. Цикл атаки — строго на _PhysicsProcess
/// (тик 60 Гц, фундамент честных таймингов из дизайн-документа): база
/// считает кулдаун из конфига текущего уровня и зовёт OnAttackReady().
/// Урон проходит через StatBlock героя: глобальный урон, тег мили/рендж,
/// крит (база героя + модификаторы оружия), вампиризм, отброс, статусы.
/// Новые оружия — наследники; числа — в WeaponConfig (.tres), не в коде.
public abstract partial class AutoWeapon : Node3D
{
    [Export]
    public WeaponConfig Config { get; set; }

    /// База 0 и десять улучшений — общие правила всех героев. Ограничение
    /// по Levels.Count лишь защищает временно незаполненные старые данные.
    public int Level { get; private set; } = 0;
    public bool IsAwakened => Config != null;
    public int MaxLevel => Config == null ? 0 : Math.Min(Config.Levels.Count, WeaponProgressionSchema.MaxLevel);
    public WeaponLevelData Current => Config.GetLevel(Level, Grade);
    public string WeaponId => Config != null ? Config.WeaponId : GetType().Name;

    private static int _instanceCounter;
    /// Стабильный ID конкретного экземпляра, сохраняется между уровнями.
    public string InstanceId { get; private set; } = "";
    internal void SetInstanceId(string instanceId)
    {
        if (!string.IsNullOrEmpty(instanceId)) InstanceId = instanceId;
    }

    /// Грейд оружия: 1 зелёный (база, ур. 1–5) … 3 фиолетовый (тир-ап на
    /// 10-м, «мастерство»). Множит характеристики уровня; фиолетовый
    /// открывает доп. эффект. Флаг переживает уровень через RunState.
    /// Значение 4 (оранжевый) встречается только в legacy-сейвах.
    public int Grade { get; private set; } = 1;
    /// Коэффициенты влияния модификаторов героя (оружие-v2): доля бонусов
    /// героя, применяемых к этому оружию. Умножают ТОЛЬКО геройские статы
    /// (урон/скорость/дальность из предметов и апгрейдов) — собственные
    /// лвл-апы оружия и GradeEffect их не затрагивают.
    protected float DamageMod => Config != null ? Config.ModDamage : 1f;
    protected float AttackSpeedMod => Config != null ? Config.ModAttackSpeed : 1f;
    protected float RangeMod => Config != null ? Config.ModRange : 1f;
    /// Старый гейт оставлен только для чтения legacy-данных; покупки уровней
    /// его больше не используют. Грейд — самостоятельная необязательная покупка.
    public bool NeedsTierUp => WeaponGrade.NeedsTierUp(Level, Grade);
    public bool GradeUpAvailable => Config != null && WeaponGrade.CanGradeUp(Level, Grade);
    public int GradeUpPrice => GradeUpAvailable ? Config.NextGradePrice(Grade) : 0;

    /// Всего вложено золота в экземпляр (шаг 2-8): покупка + лвл-апы +
    /// грейд-апы. Магазин инкрементирует при каждой покупке; продажа —
    /// ShopMath.SellPrice(InvestedGold). Переживает уровень через RunState
    /// (WeaponBuild.InvestedGold). Стартовое оружие героя — 0 (не продаётся).
    public int InvestedGold { get; set; }

    protected new Player Owner => GameManager.Instance?.Player;

    /// Упорядоченный pre-damage pipeline: применяются все фильтры по priority,
    /// а не только результат последнего подписчика multicast delegate.
    private static readonly DamageFilterPipeline<AutoWeapon, Enemy> DamagePipeline = new();
    public static IDisposable RegisterDamageFilter(
        Func<AutoWeapon, Enemy, DamageInfo, DamageInfo> filter, int priority = 0)
        => DamagePipeline.Register(filter, priority);
    public static void ResetDamageFilters() => DamagePipeline.Clear();

    private float _cooldownLeft;

    public override void _Ready()
    {
        if (InstanceId.Length == 0) InstanceId = $"{WeaponId}#{++_instanceCounter}";
        ComputeSlotIndex();
        // Парные способности создаёт ComboLoadout после формирования порядка.
    }

    /// Порядковый номер экземпляра внутри своего слота (1-based).
    /// Индекс — число оружий этого же слота, добавленных в родителя раньше
    /// (порядок нод в Player — порядок покупок/восстановления).
    public int SlotInstance { get; private set; } = 1;

    /// Человекочитаемая метка экземпляра для UI (M8.4): «рука 1», «плечо 2».
    /// При дублях в одном слоте различает экземпляры с раздельной прокачкой.
    public string SlotLabel => Config?.Slot switch
    {
        WeaponSlot.Hand => $"рука {SlotInstance}",
        WeaponSlot.Shoulder => $"плечо {SlotInstance}",
        WeaponSlot.Back => "спина",
        _ => "—",
    };

    private void ComputeSlotIndex()
    {
        int index = 0;
        var parent = GetParent();
        if (parent != null && Config != null)
        {
            foreach (var node in parent.GetChildren())
            {
                if (node == this) break;
                if (node is AutoWeapon other && other.Config != null
                    && other.Config.Slot == Config.Slot)
                    index++;
            }
        }
        SlotInstance = index + 1;
    }

    public override void _PhysicsProcess(double delta)
    {
        if (Owner == null || Config == null || !IsAwakened) return;

        OnTick(delta);

        _cooldownLeft -= (float)delta;
        if (_cooldownLeft > 0f) return;
        _cooldownLeft = CurrentCooldown();
        OnAttackReady();
    }

    /// Свободный тик наследника (вращение сфер и т.п.).
    protected virtual void OnTick(double delta) { }

    /// Кулдаун истёк — оружие атакует. Цели ищутся в пределах AttackRange.
    protected abstract void OnAttackReady();

    /// Масштаб зоны текущего уровня. Null-безопасно: _Ready детей (оружие)
    /// идёт ДО _Ready игрока, GameManager.Instance.Player ещё null
    /// (латентный NRE с M1: SpiritWater/FloatingSphere валились в _Ready).
    protected float AreaScale() => Owner != null ? Owner.Stats.Final(StatType.AreaScale) : 1f;

    /// Позиция вылета снаряда: «дульный срез» визуальной модели оружия
    /// (край её AABB по направлению от героя наружу) — снаряд стартует
    /// с конца ствола, а не из центра персонажа. Фолбэк без модели —
    /// прежняя точка «на груди» (центр + 0.5 вверх).
    protected Vector3 MuzzleWorldPosition()
    {
        var wv = Owner?.GetNodeOrNull<WeaponVisuals>("WeaponVisuals");
        Vector3? muzzle = wv != null ? wv.MuzzleWorldPosition(this) : null;
        return muzzle ?? GlobalPosition + new Vector3(0, 0.5f, 0);
    }

    /// Дальность для активного удара способности (M6.2) — та же
    /// эффективная дальность, что и у автоатаки оружия.
    public float AbilityRange => EffectiveRange();

    /// Эффективная дальность поражения: радиус атаки уровня + флэт-бонус
    /// героя (коэффициент по шкале урона, M8.2), урезанный дальностью
    /// полёта снаряда (скорость × время жизни). Снарядные оружия стреляют
    /// только по целям внутри неё — иначе пуля умирает в пути (плейтест
    /// 12.10). Мгновенное оружие (скорость 0) — полный радиус атаки.
    /// GradeMult из формулы убран (22.12, оружие-v2): численный рост —
    /// только из таблицы уровней, грейд даёт цвет и GradeEffect.
    protected float EffectiveRange()
    {
        var level = Current;
        if (level.ProjectileSpeed <= 0f) return UncappedAttackRange();
        // Кап полёта — по ВЫЧИСЛЯЕМОМУ времени жизни (FlightLifetime):
        // фиксированный Lifetime из данных съедал апнутую дальность
        // (Рельсотрон: 45 м/с × 0,5 с = 22,5 м при заявленных 100 м).
        return Mathf.Min(UncappedAttackRange(), level.ProjectileSpeed * FlightLifetime(level));
    }

    /// Дальность атаки БЕЗ капа полёта снаряда — то, какую дистанцию
    /// оружие «заявляет» данными. Из неё же считается вычисляемое время
    /// жизни снаряда (FlightLifetime), чтобы ап дальности не съедался
    /// капом скорость × Lifetime из данных (22.12).
    protected float UncappedAttackRange()
    {
        var level = Current;
        // Флэт-бонус дальности: мили получает ×0,5, призванные ×0,75
        // (HeroMath.RangeCoeff); доля бонуса — коэффициент влияния оружия.
        float attackRange = level.AttackRange
            + Owner.Stats.Final(StatType.RangeBonus) * HeroMath.RangeCoeff(Config.DamageScale) * RangeMod;
        // % дальности (предметы/апгрейды): множит и радиус атаки, и кап
        // полёта снаряда. Кламп 20 % в HeroMath.RangePercentMult — стопка
        // штрафов не выключает оружие (баг плейтеста 18.10: флэт-метры
        // уводили дальность в ноль, и оружие «молчало»).
        float rangeMult = HeroMath.RangePercentMult(Owner.Stats.Final(StatType.RangePercent) * RangeMod);
        return Mathf.Max(attackRange, 0.001f) * rangeMult;
    }

    /// Вычисляемое время жизни снаряда (оружие-v2): пуля живёт ровно
    /// столько, чтобы пролететь заявленную дальность + 2 м запаса —
    /// фиксированный Lifetime из данных больше не ограничивает апнутую
    /// дальность. Мгновенное оружие (скорость 0) — Lifetime из данных.
    protected float FlightLifetime(WeaponLevelData level)
    {
        if (level.ProjectileSpeed <= 0f) return Mathf.Max(level.Lifetime, 0.1f);
        return (UncappedAttackRange() + 2f) / Mathf.Max(level.ProjectileSpeed, 0.1f);
    }

    /// Ближайший враг в пределах эффективной дальности поражения.
    protected Enemy FindTarget()
    {
        var enemy = GameManager.Instance.NearestEnemy(GlobalPosition);
        if (enemy == null) return null;
        float range = EffectiveRange();
        return enemy.GlobalPosition.DistanceSquaredTo(GlobalPosition) <= range * range ? enemy : null;
    }

    /// M8.2: отскоки снаряда = база уровня + бонус героя (Ricochet,
    /// Электросабли). Наследники читают это вместо level.Bounces.
    protected int TotalBounces
        => Current.Bounces + (int)Owner.Stats.Final(StatType.BounceBonus);

    /// M8.2: пробиваемые цели = база уровня + бонус героя (Ricochet,
    /// Shooting). Бонус одновременно — бронебойность (карточка героя).
    protected int TotalPierce
        => Current.Pierce + (int)Owner.Stats.Final(StatType.PierceBonus);

    /// M8.2: взрывное ли оружие (DamageType Fire) — на него действуют
    /// % взрывного урона/радиуса из статы героя.
    protected bool IsExplosiveWeapon => HeroMath.IsExplosive(Config.DamageType);

    /// M8.2: множитель радиуса взрыва (1 + % радиуса взрыва героя).
    /// Не-взрывное оружие — всегда 1 (их площади бонус не касается).
    protected float ExplosionRadiusMult()
        => IsExplosiveWeapon ? 1f + Owner.Stats.Final(StatType.ExplosionRadius) : 1f;

    /// Хук боевой анимации визуала героя (взмах/бросок/каст). Контроллер —
    /// нода Visual или её ребёнок (паттерн MeleeSweep/TarBack); у OMA ноды
    /// с интерфейсом нет — вызов просто пропускается. Добавлено 15.12 для
    /// кастов Элементалиста (Magic_Attack/Summon/2H), чтобы не копипастить
    /// поиск контроллера в каждом новом оружии.
    protected void PlayHeroFx(Action<IHeroCombatFx> invoke)
    {
        if (Owner?.GetNodeOrNull("Visual") is not Node3D visualNode) return;
        if (visualNode is IHeroCombatFx fx) { invoke(fx); return; }
        foreach (var child in visualNode.GetChildren())
            if (child is IHeroCombatFx fxc) { invoke(fxc); return; }
    }

    /// Полный путь урона: статы героя × модификаторы оружия, крит,
    /// заявки на статусы, вампиризм, отталкивание. Вызывать только
    /// из _PhysicsProcess (тайминги и RNG — игровые, не рендерные).
    /// M8.2: флэт-шкала → % урона → % взрывного → крит (конвейер HeroMath).
    /// 22.12 (оружие-v2): GradeMult убран, флэт-коэффициент по скорости
    /// заменён коэффициентами влияния ModDamage; отталкивание в данных —
    /// метры смещения (перевод в импульс — ScalingMath). suppressKnockback —
    /// для взрывов с собственным отбросом от эпицентра (Кувалда): урон
    /// обычный, толчок от героя не добавляем.
    protected void DealDamage(Enemy enemy, float baseAmount, bool suppressKnockback = false)
    {
        var info = PrepareDamage(enemy, baseAmount, asAbility: false, castId: "");
        if (info != null) ApplyPreparedDamage(enemy, info, suppressKnockback);
    }

    /// Общий offensive pipeline автоатаки и парной способности. Каждое оружие
    /// получает собственные статы, крит, статусы, фильтры и execute intent.
    internal DamageInfo PrepareDamage(Enemy enemy, float baseAmount, bool asAbility, string castId)
    {
        if (enemy == null || !GodotObject.IsInstanceValid(enemy) || enemy.IsDead
            || Owner == null || Config == null) return null;

        var stats = Owner.Stats;
        var level = Current;
        float flat = HeroMath.FlatBonusFor(Config.DamageScale,
            stats.Final(StatType.MeleeDamage), stats.Final(StatType.RangedDamage),
            stats.Final(StatType.ElementalDamage), stats.Final(StatType.CommandDamage));
        flat *= DamageMod;
        float amount = HeroMath.AttackDamage(baseAmount, flat,
            stats.Final(StatType.Damage) * DamageMod,
            stats.Final(StatType.ExplosionDamage) * DamageMod, IsExplosiveWeapon);

        string sourceId = WeaponId;
        if (asAbility && !string.IsNullOrEmpty(Config.AbilityConfigPath))
        {
            var ability = GD.Load<AbilityConfig>(Config.AbilityConfigPath);
            if (ability != null && !string.IsNullOrEmpty(ability.AbilityId)) sourceId = ability.AbilityId;
        }
        var info = (asAbility
                ? DamageInfo.Ability(sourceId, amount, Config.DamageType, castId)
                : DamageInfo.Auto(sourceId, amount, Config.DamageType))
            .WithInstance(InstanceId);

        if (GD.Randf() < stats.Final(StatType.CritChance) + level.CritChanceBonus)
        {
            // Итоговый крит = множитель оружия × итоговый множитель героя.
            float critMult = HeroMath.CritMultiplier(level.CritMultiplier,
                stats.Final(StatType.CritMultiplier));
            info = info.WithAmount(amount * critMult).AsCrit();
        }

        if (level.StatusApplications.Count > 0)
        {
            float durationPct = stats.Final(StatType.DurationPercent);
            var applied = new List<StatusApplication>();
            foreach (var spec in level.StatusApplications)
            {
                if (GD.Randf() < spec.Chance)
                    applied.Add(new StatusApplication(spec.Type,
                        HeroMath.StatusDuration(spec.DurationSec, durationPct), spec.Stacks));
            }
            if (applied.Count > 0) info = info.WithStatuses(applied);
        }

        info = DamagePipeline.Apply(this, enemy, info);
        float selfImp = stats.Final(StatType.SelfImprovement);
        if (selfImp > 0f && enemy.Class != EnemyClass.Boss && enemy.MaxLifepoints > 0
            && enemy.Lifepoints <= enemy.MaxLifepoints * HeroMath.ExecuteThresholdPercent(selfImp))
            info = info.AsExecute();
        return info;
    }

    internal DamageResult ApplyPreparedDamage(Enemy enemy, DamageInfo info, bool suppressKnockback)
    {
        if (enemy == null || !GodotObject.IsInstanceValid(enemy) || Owner == null || info == null)
            return null;
        var result = enemy.TakeDamages(info);
        if (result.Ignored) return result;

        var level = Current;
        if (level.LifestealPercent > 0f)
            Owner.Heal(result.ActualHpRemoved * level.LifestealPercent);
        Owner.ApplyLifesteal(result.ActualHpRemoved);

        float knockbackMeters = level.Knockback
            + Owner.Stats.Final(StatType.KnockbackBonus) * DamageMod;
        if (!suppressKnockback && knockbackMeters > 0f)
        {
            var dir = enemy.GlobalPosition - GlobalPosition;
            dir.Y = 0f;
            if (dir.LengthSquared() > 0.0001f)
                enemy.ApplyKnockback(dir.Normalized() * ScalingMath.KnockbackImpulseForMeters(knockbackMeters));
        }
        return result;
    }

    /// Поднять обычный уровень. Уровни 1–10 не требуют покупки грейдов,
    /// а купленный грейд сохраняется при дальнейших улучшениях.
    public void Upgrade()
    {
        if (Level >= MaxLevel) return;
        Level++;
        OnLeveledUp();
    }

    /// Покупка грейда не поднимает уровень. Current сразу переключается на
    /// соответствующий снапшот; зависимые объекты перестраиваются тем же хуком.
    public bool BuyGradeUp()
    {
        if (!GradeUpAvailable) return false;
        Grade++;
        if (IsInsideTree()) OnLeveledUp();
        return true;
    }

    /// Для старых конфигов сохраняются прежние GradeEffect. В схеме 3 старые
    /// поведенческие ID отключены: числа приходят из снапшотов, а новые
    /// механики подключаются по этапам без двойного применения бонусов.
    protected bool GradeEffectActive => Config != null && Config.SchemaVersion < 3
        && Grade >= 3;
    protected bool GradeEffectEnhanced => Config != null && Config.SchemaVersion < 3
        && Grade >= 4;
    protected bool HasGradeEffect(WeaponGradeEffect effect)
        => Config != null && Config.GradeEffect == effect && GradeEffectActive;

    internal void SetLevel(int level)
    {
        int oldLevel = Level;
        Level = Mathf.Clamp(level, WeaponProgressionSchema.BaseLevel, MaxLevel);
        // Программная смена уровня после _Ready должна перестраивать орбиты,
        // зоны и прочие зависимые объекты так же, как обычное улучшение.
        if (oldLevel != Level && IsInsideTree()) OnLeveledUp();
    }

    internal void SetGrade(int grade)
    {
        int oldGrade = Grade;
        Grade = Mathf.Clamp(grade, 0, WeaponGrade.MaxGrade);
        if (oldGrade != Grade && IsInsideTree()) OnLeveledUp();
    }

    /// Хук наследника: перестроить сферы, пересчитать радиус зоны и т.п.
    protected virtual void OnLeveledUp() { }

    /// Итоговый кулдаун в секундах: база конфига, ускоряется AttackSpeed
    /// героя с учётом коэффициента влияния оружия (оружие-v2): эффективная
    /// скорость = 1 + (стата − 1) × ModAttackSpeed — «+10 % скорости» у
    /// оружия с коэффициентом 0.5 даёт +5 % к темпу. GradeMult из формулы
    /// убран (22.12): кулдаун растёт только данными уровней.
    /// Нижний предел — один физический тик: без деления на ноль
    /// и без нескольких атак внутри одного тика. virtual: «Циклон»
    /// перекрывает множителем спин-апа.
    protected virtual float CurrentCooldown()
    {
        float attackSpeed = 1f + (Owner.Stats.Final(StatType.AttackSpeed) - 1f) * AttackSpeedMod;
        return Mathf.Max(1f / 60f, Current.CooldownSec / Mathf.Max(0.05f, attackSpeed));
    }
}
