using Godot;
using System;
using System.Collections.Generic;
using SuperheroSurvivors.Combat;
using SuperheroSurvivors.Core;

/// Апгрейды Рикошета (14.12): «плечи» (модификаторы оружия в руках) и
/// «спина» (пассивы). Один класс на все 18 единиц — эффект выбирается
/// по WeaponId конфига (ricup_* — плечи, ricback_* — спина). Наследник
/// AutoWeapon сознательно: переиспользуем слоты экипировки, магазин,
/// грейды, перенос билда через RunState и подвеску модели на кости.
/// Стат-эффекты висят модификаторами StatBlock со стабильным
/// SourceId "ricmod_<id>": GameManager.CaptureRunState их пропускает —
/// нода восстанавливается из RunState.Weapons и кладёт модификаторы сама
/// (иначе двойное применение между уровнями).
///
/// Чужая ветка (решение владельца 06.12): апгрейд НЕ запрещается — он
/// просто не работает, пока в руках нет оружия своей ветки ("мёртвый"
/// слот как вызов). Стат-эффекты плеча проверяют ветку каждые 0,5 с.
public partial class RicUpgrade : AutoWeapon
{
    private static readonly string[] RangeIds = { "ric_pistol", "ric_smg", "ric_revolver", "ric_rifle" };
    private static readonly string[] MeleeIds = { "ric_sword", "ric_knife", "ric_knuckles", "ric_tomahawk" };
    private static readonly string[] NinjaIds = { "ric_tanto", "ric_shuriken", "ric_katana", "ric_kusarigama" };

    private const float BranchRecheckSec = 0.5f;
    private const float ExplosiveRadius = 2.0f;
    private const float SmokeRadius = 4.0f;
    private const float SmokeChance = 0.3f;
    private const float CorridorLength = 8f;
    private const float CorridorHalfAngleDeg = 20f;

    /// «Теневой шаг»: вооружён после уворота, расходуется следующей
    /// атакой оружия ниндзя-ветки (×2).
    private bool _shadowStepArmed;
    private IDisposable _damageFilterRegistration;

    private float _branchTimer;
    private bool _statsOn;
    private int _statsLevel = -1;

    public override void _Ready()
    {
        base._Ready();
        GameEvents.EnemyDamaged += OnEnemyDamaged;
        GameEvents.PlayerDodged += OnPlayerDodged;
        _damageFilterRegistration = AutoWeapon.RegisterDamageFilter(FilterDamage, priority: 100);
    }

    public override void _ExitTree()
    {
        GameEvents.EnemyDamaged -= OnEnemyDamaged;
        GameEvents.PlayerDodged -= OnPlayerDodged;
        _damageFilterRegistration?.Dispose();
        _damageFilterRegistration = null;
        SetStats(false);
    }

    // ---- Стат-эффекты (пассивы спины и часть плеч) ----

    private string ModSource => $"ricmod_{WeaponId}";

    /// Ветка апгрейда для гейтинга: плечи работают только с «своим»
    /// оружием в руках; спина применяется всегда.
    private string BranchGate => WeaponId switch
    {
        "ricup_explosive" or "ricup_pierce" or "ricup_underslung" or "ricup_bounce_ammo" => "range",
        "ricup_wide" or "ricup_magnet" or "ricup_poison" or "ricup_bleed" => "melee",
        "ricup_shadow" or "ricup_smoke" or "ricup_shuriken" or "ricup_crit" => "ninja",
        _ => "", // ricback_* — без гейта
    };

    private bool HasBranchWeapon(string branch)
    {
        var ids = branch switch
        {
            "range" => RangeIds,
            "melee" => MeleeIds,
            "ninja" => NinjaIds,
            _ => null,
        };
        if (ids == null || Owner == null) return true;
        foreach (var child in Owner.GetChildren())
        {
            if (child is AutoWeapon w && Array.IndexOf(ids, w.WeaponId) >= 0)
                return true;
        }
        return false;
    }

    protected override void OnTick(double delta)
    {
        // Стат-эффекты кладём лениво: в _Ready Owner ещё null (дети
        // инициализируются раньше Player). Гейт ветки перепроверяем.
        _branchTimer -= (float)delta;
        if (_branchTimer > 0f) return;
        _branchTimer = BranchRecheckSec;

        bool want = Owner != null
                    && (BranchGate.Length == 0 || HasBranchWeapon(BranchGate));
        if (want != _statsOn || (want && _statsLevel != Level))
            SetStats(want);
    }

    protected override void OnLeveledUp()
    {
        if (_statsOn) SetStats(true);
    }

    /// Базовый процент из описания масштабируется относительным ростом Damage
    /// текущего уровня. Так старые ресурсы 1,00 → 1,999 дают реальный рост
    /// пассива без выдумывания второй, независимой таблицы процентов.
    private float ScaledBonus(float baseBonus)
    {
        float baseDamage = Config?.GetLevel(WeaponProgressionSchema.BaseLevel)?.Damage ?? 1f;
        return baseBonus * Current.Damage / Mathf.Max(baseDamage, 0.0001f);
    }

    private void SetStats(bool on)
    {
        var stats = Owner?.Stats;
        if (stats == null) return;

        // Повторное применение уровня сначала снимает прежнее значение.
        stats.RemoveModifiersFrom(ModSource);
        _statsOn = on;
        _statsLevel = on ? Level : -1;
        if (!on) return;

        void Add(StatType stat, float add = 0f, float mul = 1f)
            => stats.AddModifier(stat, new StatModifier(ModSource, add, mul));

        switch (WeaponId)
        {
            case "ricup_pierce": Add(StatType.PierceBonus, 2f); break;
            case "ricup_bounce_ammo": Add(StatType.BounceBonus, 1f); break;
            case "ricup_wide": Add(StatType.AreaScale, 0.25f); break;
            case "ricup_shuriken": Add(StatType.BounceBonus, 1f); break;
            case "ricup_crit": Add(StatType.CritChance, ScaledBonus(0.15f)); break;
            case "ricback_regen": Add(StatType.HealthRegen, ScaledBonus(5f)); break;
            case "ricback_park": Add(StatType.SpeedPercent, ScaledBonus(0.10f)); break;
            case "ricback_spine": Add(StatType.AttackSpeed, ScaledBonus(0.50f)); break;
            case "ricback_dodge": Add(StatType.Dodge, ScaledBonus(0.30f)); break;
            case "ricback_killer": Add(StatType.Damage, ScaledBonus(0.20f)); break;
            // ricup_explosive / ricup_underslung / ricup_magnet /
            // ricup_poison / ricup_bleed / ricup_shadow / ricup_smoke /
            // ricback_accord — событийные, статов не добавляют.
        }
    }

    // ---- Атакующие плечи (подствольник, магнитные рукояти) ----

    protected override void OnAttackReady()
    {
        switch (WeaponId)
        {
            case "ricup_underslung": Underslung(); break;
            case "ricup_magnet": MagnetThrow(); break;
        }
    }

    /// Подствольный гранатомёт: раз в кулдаун выстрел гранатой по
    /// ближней цели (взрыв по области). Без автомата в руках молчит.
    private void Underslung()
    {
        if (!HasBranchWeapon("range")) return;
        var target = FindTarget();
        if (target == null) return;

        float radius = Current.AreaRadius > 0f ? Current.AreaRadius : 2.5f;
        foreach (var enemy in GameManager.Instance.Enemies)
        {
            if (!GodotObject.IsInstanceValid(enemy) || enemy == target) continue;
            Vector3 to = enemy.GlobalPosition - target.GlobalPosition;
            to.Y = 0f;
            if (to.LengthSquared() > radius * radius) continue;
            DealDamage(enemy, Current.Damage);
        }
        DealDamage(target, Current.Damage);
        Fx.Explosion(this, target.GlobalPosition, radius, Config.Tint, life: 0.35f, withLight: false);
    }

    /// Магнитные рукояти: метание оружия вперёд — пробитие по коридору
    /// в направлении цели. Урон — по текущему уровню экипированного
    /// мили-оружия (без него молчит).
    private void MagnetThrow()
    {
        var weapon = FirstEquipped(MeleeIds) ?? FirstEquipped(NinjaIds);
        if (weapon == null) return;
        var target = FindTarget();
        if (target == null) return;

        Vector3 origin = GlobalPosition;
        Vector3 facing = target.GlobalPosition - origin;
        facing.Y = 0f;
        facing = facing.Normalized();
        float halfAngle = Mathf.DegToRad(CorridorHalfAngleDeg);

        foreach (var enemy in GameManager.Instance.Enemies)
        {
            if (!GodotObject.IsInstanceValid(enemy)) continue;
            Vector3 to = enemy.GlobalPosition - origin;
            to.Y = 0f;
            float dist = to.Length();
            if (dist > CorridorLength) continue;
            if (dist > 0.01f && facing.AngleTo(to / dist) > halfAngle) continue;
            DealDamage(enemy, weapon.Current.Damage);
        }

        var a = origin + Vector3.Up * 0.6f;
        FxRibbon.Stroke(this, new List<Vector3> { a, a + facing * CorridorLength },
            0.35f, new Color(Config.Tint, 0.6f), 0.18f);
    }

    private AutoWeapon FirstEquipped(string[] ids)
    {
        if (Owner == null) return null;
        foreach (var child in Owner.GetChildren())
        {
            if (child is AutoWeapon w && Array.IndexOf(ids, w.WeaponId) >= 0)
                return w;
        }
        return null;
    }

    // ---- Событийные эффекты ----

    private void OnEnemyDamaged(Enemy enemy, DamageResult result)
    {
        var info = result.Info;
        switch (WeaponId)
        {
            case "ricup_explosive":
                ExplosiveRound(enemy, result);
                break;
            case "ricup_poison":
                if (InSet(info.SourceId, MeleeIds) && GodotObject.IsInstanceValid(enemy))
                    enemy.ApplyStatus(new StatusApplication(StatusType.Poisoned, 3f, 2));
                break;
            case "ricup_bleed":
                if (InSet(info.SourceId, MeleeIds) && GodotObject.IsInstanceValid(enemy))
                    enemy.ApplyStatus(new StatusApplication(StatusType.Bleeding, 4f, 2));
                break;
        }
    }

    /// Разрывные патроны: попадание огнестрела Рикошета — взрыв 50%
    /// фактического урона в малом радиусе вокруг цели. Источник
    /// взрыва — id апгрейда, рекурсии нет.
    private void ExplosiveRound(Enemy directTarget, DamageResult result)
    {
        if (!InSet(result.SourceId, RangeIds) || !GodotObject.IsInstanceValid(directTarget)) return;
        float radiusSq = ExplosiveRadius * ExplosiveRadius;
        foreach (var enemy in GameManager.Instance.Enemies)
        {
            if (!GodotObject.IsInstanceValid(enemy) || enemy == directTarget) continue;
            Vector3 to = enemy.GlobalPosition - directTarget.GlobalPosition;
            to.Y = 0f;
            if (to.LengthSquared() > radiusSq) continue;
            DealDamage(enemy, result.ActualHpRemoved * 0.5f);
        }
        Fx.Explosion(this, directTarget.GlobalPosition, ExplosiveRadius,
            Config.Tint, life: 0.3f, withLight: false);
    }

    private void OnPlayerDodged(Enemy attacker)
    {
        switch (WeaponId)
        {
            case "ricup_shadow":
                _shadowStepArmed = true;
                break;
            case "ricup_smoke":
                if (GD.Randf() < SmokeChance)
                    SmokeCloud();
                break;
        }
    }

    /// Дымовая завеса: враги вокруг героя замедлены.
    private void SmokeCloud()
    {
        float radiusSq = SmokeRadius * SmokeRadius;
        foreach (var enemy in GameManager.Instance.Enemies)
        {
            if (!GodotObject.IsInstanceValid(enemy)) continue;
            if (enemy.GlobalPosition.DistanceSquaredTo(GlobalPosition) > radiusSq) continue;
            enemy.ApplyStatus(new StatusApplication(StatusType.Slowed, 3f, 3));
        }
        Fx.Explosion(this, GlobalPosition, SmokeRadius, Config.Tint, life: 0.5f, withLight: false);
    }

    /// Пред-уроновый фильтр (хук AutoWeapon.DamageFilter): «Теневой шаг»
    /// (следующая атака ниндзя ×2 после уворота) и «Предсмертный аккорд»
    /// (+30% ко всему урону при ОЗ < 50%).
    private DamageInfo FilterDamage(AutoWeapon weapon, Enemy enemy, DamageInfo info)
    {
        float mult = 1f;
        if (_shadowStepArmed && InSet(weapon.WeaponId, NinjaIds))
        {
            _shadowStepArmed = false;
            mult *= 2f;
        }
        if (WeaponId == "ricback_accord" && Owner != null)
        {
            float maxHp = Owner.Stats.Final(StatType.MaxHealth);
            if (maxHp > 0f && Owner.CurrentHealth < maxHp * 0.5f)
                mult *= 1.3f;
        }
        return mult > 1f ? info.WithAmount(info.Amount * mult) : info;
    }

    private static bool InSet(string id, string[] set) => Array.IndexOf(set, id) >= 0;
}
