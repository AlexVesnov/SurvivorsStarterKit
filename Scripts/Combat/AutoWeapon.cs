using Godot;
using System.Collections.Generic;
using SuperheroSurvivors.Combat;
using SuperheroSurvivors.Core;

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
    public bool CanEvolve => Level >= MaxLevel && !string.IsNullOrEmpty(Current.EvolvesTo);

    /// M6.4: переход 4 → 5 — только тир-ап за золото в магазине (раздел 6
    /// дизайн-документа, решение владельца 14.10). Levels 1–4 берутся на
    /// левел-апах, 5-й — покупкой. Флаг переживает уровень через RunState.
    public const int TierGate = 4;
    public bool TieredUp { get; private set; }
    public bool NeedsTierUp => Level >= TierGate && Level < MaxLevel && !TieredUp;

    protected new Player Owner => GameManager.Instance?.Player;

    private float _cooldownLeft;

    /// Активный удар этого оружия (M6.2) — способность, спавнится в _Ready
    /// ребёнком оружия: освобождение оружия (смерть/эволюция) забирает
    /// способность с собой. Читают UI кулдаунов и правило Пробела.
    public ComboStrike ActiveAbility { get; private set; }

    private const string ComboStrikeScenePath = "res://Prefabs/Powerups/combo_strike.tscn";

    public override void _Ready()
    {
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

    /// Кнопка слота по индексу экземпляра: рука1/рука2/плечо1/плечо2/спина.
    /// Индекс — число оружий этого же слота, добавленных в родителя раньше
    /// (порядок нод в Player — порядок покупок/восстановления).
    private string SlotActionName()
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
        return Config.Slot switch
        {
            WeaponSlot.Hand => index == 0 ? "ability_hand1" : "ability_hand2",
            WeaponSlot.Shoulder => index == 0 ? "ability_shoulder1" : "ability_shoulder2",
            // Спина без своей кнопки: удар исполняет Dash (CastAsBackDash).
            // Пустое ActionName — базовый класс не поллит ввод (Ability).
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

    /// Дальность для активного удара способности (M6.2) — та же
    /// эффективная дальность, что и у автоатаки оружия.
    public float AbilityRange => EffectiveRange();

    /// Эффективная дальность поражения: радиус атаки уровня, урезанный
    /// дальностью полёта снаряда (скорость × время жизни). Снарядные
    /// оружия стреляют только по целям внутри неё — иначе пуля умирает
    /// в пути (плейтест 12.10). Мгновенное оружие (скорость 0) — полный
    /// радиус атаки.
    protected float EffectiveRange()
    {
        var level = Current;
        float projectileRange = level.ProjectileSpeed > 0f
            ? level.ProjectileSpeed * level.Lifetime
            : float.MaxValue;
        return Mathf.Min(Mathf.Max(level.AttackRange, 0.001f), projectileRange);
    }

    /// Ближайший враг в пределах эффективной дальности поражения.
    protected Enemy FindTarget()
    {
        var enemy = GameManager.Instance.NearestEnemy(GlobalPosition);
        if (enemy == null) return null;
        float range = EffectiveRange();
        return enemy.GlobalPosition.DistanceSquaredTo(GlobalPosition) <= range * range ? enemy : null;
    }

    /// Полный путь урона: статы героя × модификаторы оружия, крит,
    /// заявки на статусы, вампиризм, отталкивание. Вызывать только
    /// из _PhysicsProcess (тайминги и RNG — игровые, не рендерные).
    protected void DealDamage(Enemy enemy, float baseAmount)
    {
        if (enemy == null || !GodotObject.IsInstanceValid(enemy) || Owner == null) return;

        var stats = Owner.Stats;
        var level = Current;

        float styleMult = stats.Final(Config.Style == AttackStyle.Melee ? StatType.MeleeDamage : StatType.RangedDamage);
        float amount = baseAmount * stats.Final(StatType.Damage) * styleMult;
        var info = DamageInfo.Auto(WeaponId, amount, Config.DamageType);

        if (GD.Randf() < stats.Final(StatType.CritChance) + level.CritChanceBonus)
        {
            float critMult = stats.Final(StatType.CritMultiplier) * Mathf.Max(level.CritMultiplier, 0.01f);
            info = info.WithAmount(amount * critMult).AsCrit();
        }

        if (level.StatusApplications.Count > 0)
        {
            var applied = new List<StatusApplication>();
            foreach (var spec in level.StatusApplications)
            {
                if (GD.Randf() < spec.Chance)
                    applied.Add(spec.ToCore());
            }
            if (applied.Count > 0) info = info.WithStatuses(applied);
        }

        enemy.TakeDamages(info);

        if (level.LifestealPercent > 0f)
            Owner.Heal(info.Amount * level.LifestealPercent);

        if (level.Knockback > 0f)
        {
            var dir = enemy.GlobalPosition - GlobalPosition;
            dir.Y = 0f;
            if (dir.LengthSquared() > 0.0001f)
                enemy.ApplyKnockback(dir.Normalized() * level.Knockback);
        }
    }

    /// Поднять уровень (выбор в витрине левел-апа). На максимуме с
    /// заполненным EvolvesTo — эволюция меняет оружие на новый конфиг.
    /// M6.4: на TierGate-м без купленного тир-апа не апает — переход
    /// на максимум возможен только после SetTieredUp (магазин/восстановление).
    public void Upgrade()
    {
        if (Level >= MaxLevel || NeedsTierUp) return;
        Level++;
        OnLeveledUp();
        if (CanEvolve) EvolutionSystem.Evolve(this);
    }

    internal void SetLevel(int level) => Level = Mathf.Clamp(level, 1, MaxLevel);

    /// Отметить купленный тир-ап. Сам по себе уровень НЕ поднимает —
    /// магазин зовёт Upgrade() следом (4 → 5). RunState ставит флаг до
    /// цикла восстановления, чтобы повтор Upgrade() дошёл до 5-го.
    internal void SetTieredUp(bool value) => TieredUp = value;

    /// Хук наследника: перестроить сферы, пересчитать радиус зоны и т.п.
    protected virtual void OnLeveledUp() { }

    /// Итоговый кулдаун в секундах: база конфига, ускоряется AttackSpeed
    /// героя. Нижний предел — один физический тик: без деления на ноль
    /// и без нескольких атак внутри одного тика. virtual: «Циклон»
    /// перекрывает множителем спин-апа.
    protected virtual float CurrentCooldown()
        => Mathf.Max(1f / 60f, Current.CooldownSec / Mathf.Max(0.05f, Owner.Stats.Final(StatType.AttackSpeed)));
}
