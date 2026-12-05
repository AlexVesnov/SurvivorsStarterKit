using Godot;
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

    public int Level { get; private set; } = 1;
    public int MaxLevel => Config.Levels.Count;
    public WeaponLevelData Current => Config.Levels[Mathf.Clamp(Level, 1, MaxLevel) - 1];
    public string WeaponId => Config != null ? Config.WeaponId : GetType().Name;

    /// Грейд оружия (дизайн v2.1, раздел 4в): 0 серый … 4 оранжевый.
    /// Множит характеристики уровня; фиолетовый открывает доп. эффект,
    /// оранжевый усиливает. Флаг переживает уровень через RunState.
    public int Grade { get; private set; }
    public float GradeMult => WeaponGrade.Mult(Grade);
    public bool NeedsTierUp => WeaponGrade.NeedsTierUp(Level, Grade);

    /// Всего вложено золота в экземпляр (шаг 2-8): покупка + лвл-апы +
    /// грейд-апы. Магазин инкрементирует при каждой покупке; продажа —
    /// ShopMath.SellPrice(InvestedGold). Переживает уровень через RunState
    /// (WeaponBuild.InvestedGold). Стартовое оружие героя — 0 (не продаётся).
    public int InvestedGold { get; set; }

    protected new Player Owner => GameManager.Instance?.Player;

    private float _cooldownLeft;

    /// Активный удар этого оружия (M6.2) — способность, спавнится в _Ready
    /// ребёнком оружия: освобождение оружия (смерть/эволюция) забирает
    /// способность с собой. Читают UI кулдаунов и правило Пробела.
    public ComboStrike ActiveAbility { get; private set; }

    private const string ComboStrikeScenePath = "res://Prefabs/Powerups/combo_strike.tscn";

    public override void _Ready()
    {
        // M8.4 (дубли оружия): номер экземпляра внутри своего слота —
        // считаем ДО спавна способности: та садится на кнопку по нему.
        // Две мясорубки в руках — экземпляры 1 и 2 со своими кнопками,
        // уровнями и тир-апами.
        ComputeSlotIndex();

        // Спавн до первого тика: способность должна жить, пока оружие живо.
        // Config ставится до AddChild (сцена героя/магазин/RunState), но
        // на всякий случай пересоздадим и при смене конфига (эволюция
        // создаёт новую ноду оружия — её _Ready уже с новым конфигом).
        SpawnAbility();
    }

    private void SpawnAbility()
    {
        if (Config == null || string.IsNullOrEmpty(Config.AbilityConfigPath)) return;
        var abilityConfig = GD.Load<AbilityConfig>(Config.AbilityConfigPath);
        if (abilityConfig == null)
        {
            GD.PushWarning($"{WeaponId}: конфиг способности '{Config.AbilityConfigPath}' не найден");
            return;
        }
        var scene = GD.Load<PackedScene>(ComboStrikeScenePath);
        if (scene == null) return;

        var ability = scene.Instantiate<ComboStrike>();
        ability.Config = abilityConfig;
        ability.Weapon = this;
        ability.ActionName = SlotActionName();
        ability.Name = $"Strike_{Config.WeaponId}";
        AddChild(ability);
        ActiveAbility = ability;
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

    /// Кнопка слота по индексу экземпляра: рука1/рука2/плечо1/плечо2/спина.
    /// Спина без своей кнопки: удар исполняет Dash (CastAsBackDash).
    /// Пустое ActionName — базовый класс не поллит ввод (Ability).
    private string SlotActionName()
    {
        return Config.Slot switch
        {
            WeaponSlot.Hand => SlotInstance == 1 ? "ability_hand1" : "ability_hand2",
            WeaponSlot.Shoulder => SlotInstance == 1 ? "ability_shoulder1" : "ability_shoulder2",
            _ => "",
        };
    }


    public override void _PhysicsProcess(double delta)
    {
        if (Owner == null || Config == null) return;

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
    protected float EffectiveRange()
    {
        var level = Current;
        float projectileRange = level.ProjectileSpeed > 0f
            ? level.ProjectileSpeed * level.Lifetime
            : float.MaxValue;
        // Флэт-бонус дальности: мили получает ×0,5, призванные ×0,75
        // (HeroMath.RangeCoeff) — решение владельца 16.10. Грейд оружия
        // множит итог (дизайн v2.1, раздел 4в).
        float attackRange = (level.AttackRange
            + Owner.Stats.Final(StatType.RangeBonus) * HeroMath.RangeCoeff(Config.DamageScale))
            * GradeMult;
        // % дальности (предметы/апгрейды): множит и радиус атаки, и кап
        // полёта снаряда. Кламп 20 % в HeroMath.RangePercentMult — стопка
        // штрафов не выключает оружие (баг плейтеста 18.10: флэт-метры
        // уводили дальность в ноль, и оружие «молчало»).
        float rangeMult = HeroMath.RangePercentMult(Owner.Stats.Final(StatType.RangePercent));
        return Mathf.Min(Mathf.Max(attackRange, 0.001f), projectileRange) * rangeMult;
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

    /// Полный путь урона: статы героя × модификаторы оружия, крит,
    /// заявки на статусы, вампиризм, отталкивание. Вызывать только
    /// из _PhysicsProcess (тайминги и RNG — игровые, не рендерные).
    /// M8.2: флэт-шкала → % урона → % взрывного → крит (конвейер HeroMath).
    protected void DealDamage(Enemy enemy, float baseAmount)
    {
        if (enemy == null || !GodotObject.IsInstanceValid(enemy) || Owner == null) return;

        var stats = Owner.Stats;
        var level = Current;

        float flat = HeroMath.FlatBonusFor(Config.DamageScale,
            stats.Final(StatType.MeleeDamage), stats.Final(StatType.RangedDamage),
            stats.Final(StatType.ElementalDamage), stats.Final(StatType.CommandDamage));
        // 1г: флэт уважает скорость оружия — sqrt(кулдаун), кламп 0,4–1,0.
        flat *= HeroMath.FlatDamageSpeedCoeff(level.CooldownSec);
        float amount = HeroMath.AttackDamage(baseAmount * GradeMult, flat,
            stats.Final(StatType.Damage), stats.Final(StatType.ExplosionDamage),
            IsExplosiveWeapon);
        var info = DamageInfo.Auto(WeaponId, amount, Config.DamageType);

        if (GD.Randf() < stats.Final(StatType.CritChance) + level.CritChanceBonus)
        {
            float critMult = stats.Final(StatType.CritMultiplier) * Mathf.Max(level.CritMultiplier, 0.01f);
            info = info.WithAmount(amount * critMult).AsCrit();
        }

        // 1д: добивание «Самосовершенствованием» (дизайн 4б) — враг с ОЗ
        // ниже порога (% от базовых ОЗ = стату, кап 20 %) погибает от любого
        // попадания. Детерминированно; действует на орду, элиту и
        // мини-боссов, супербоссы иммунны (решение владельца). Срабатывает
        // после крита: добивание доводит урон ровно до остатка ОЗ —
        // kill-once и лут не ломаются.
        float selfImp = stats.Final(StatType.SelfImprovement);
        if (selfImp > 0f && enemy.Class != EnemyClass.Boss && enemy.MaxLifepoints > 0)
        {
            float thresholdHp = enemy.MaxLifepoints * HeroMath.ExecuteThresholdPercent(selfImp);
            if (enemy.Lifepoints <= thresholdHp)
                info = info.WithAmount(Mathf.Max(info.Amount, enemy.Lifepoints));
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

        float hpBefore = enemy.Lifepoints;
        enemy.TakeDamages(info);

        // M8.2: кража жизни — оружейный % (данные уровня) + общая стата
        // героя, считается по ФАКТИЧЕСКИ снятому HP (перебор не лечит).
        float dealt = Mathf.Min(info.Amount, Mathf.Max(0f, hpBefore));
        if (level.LifestealPercent > 0f)
            Owner.Heal(dealt * level.LifestealPercent);
        Owner.ApplyLifesteal(dealt);

        // Грейд оружия множит и отброс (дизайн v2.1, раздел 4в).
        float knockback = (level.Knockback + stats.Final(StatType.KnockbackBonus)) * GradeMult;
        if (knockback > 0f)
        {
            var dir = enemy.GlobalPosition - GlobalPosition;
            dir.Y = 0f;
            if (dir.LengthSquared() > 0.0001f)
                enemy.ApplyKnockback(dir.Normalized() * knockback);
        }
    }

    /// Поднять уровень (выбор в витрине левел-апа). На границах 5/10/15
    /// без купленного апгрейда грейда не апает (дизайн v2.1: апы в магазине
    /// за 100/200/350; на 20-м — «мастерство» до оранжевого за 550).
    public void Upgrade()
    {
        if (Level >= MaxLevel || NeedsTierUp) return;
        Level++;
        Grade = Mathf.Max(Grade, WeaponGrade.GradeForLevel(Level));
        OnLeveledUp();
    }

    /// Покупка апгрейда грейда (магазин): на 5/10/15 открывает дальнейшую
    /// прокачку, на 20-м — оранжевый грейд. Уровень сам НЕ поднимает —
    /// за гейтами магазин зовёт Upgrade() следом. RunState ставит грейд
    /// до цикла восстановления, чтобы повтор Upgrade() дошёл дальше.
    public bool BuyGradeUp()
    {
        if (NeedsTierUp) { Grade++; return true; }
        if (WeaponGrade.CanMasterUp(Level, Grade)) { Grade++; return true; }
        return false;
    }

    /// Доп. эффект грейда (дизайн v2.1, раздел 4в): активен с фиолетового,
    /// оранжевый усиливает. Конфиг оружия задаёт тип и параметры.
    protected bool GradeEffectActive => WeaponGrade.EffectActive(Grade);
    protected bool GradeEffectEnhanced => WeaponGrade.EffectEnhanced(Grade);
    protected bool HasGradeEffect(WeaponGradeEffect effect)
        => Config != null && Config.GradeEffect == effect && GradeEffectActive;

    internal void SetLevel(int level)
    {
        Level = Mathf.Clamp(level, 1, MaxLevel);
        Grade = Mathf.Max(Grade, WeaponGrade.GradeForLevel(Level));
    }

    internal void SetGrade(int grade) => Grade = Mathf.Clamp(grade, 0, WeaponGrade.MaxGrade);

    /// Хук наследника: перестроить сферы, пересчитать радиус зоны и т.п.
    protected virtual void OnLeveledUp() { }

    /// Итоговый кулдаун в секундах: база конфига, ускоряется AttackSpeed
    /// героя и грейдом оружия (дизайн v2.1: кулдаун ÷ множитель грейда).
    /// Нижний предел — один физический тик: без деления на ноль
    /// и без нескольких атак внутри одного тика. virtual: «Циклон»
    /// перекрывает множителем спин-апа.
    protected virtual float CurrentCooldown()
        => Mathf.Max(1f / 60f, Current.CooldownSec / GradeMult / Mathf.Max(0.05f, Owner.Stats.Final(StatType.AttackSpeed)));
}
