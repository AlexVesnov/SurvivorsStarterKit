using Godot;
using System;
using System.Collections.Generic;
using SuperheroSurvivors.Combat;
using SuperheroSurvivors.Core;

/// «Паучье чутьё» Тарантула (15.12) — 8 пассивных приёмов (средние слоты).
/// Один класс на все восемь, эффект выбирается по WeaponId (tar_sense_*).
/// По образцу RicUpgrade: наследник AutoWeapon (слоты экипировки,
/// магазин, грейды, перенос билда через RunState), стат-эффекты висят
/// модификаторами StatBlock со стабильным SourceId "tarsense_<id>".
///
/// Линки «чутья» — жёлтые со всеми ветками (решение владельца): пассивы
/// НЕ гейтятся под ветку оружия в руках, работают всегда.
public partial class TarSense : AutoWeapon
{
    /// Контрудар «Контрукуса», ед. урона.
    private const float CounterDamage = 10f;
    /// Внутренний кулдаун контрудара (антиспам при пачке промахов).
    private const float CounterCdSec = 0.4f;
    /// Радиус «Ядовитого фонтана».
    private const float FountainRadius = 3f;
    /// Радиус подсчёта ядовитых для «Ядовитого допинга».
    private const float DopingRadius = 8f;
    /// Реген за каждого ядовитого врага рядом («Ядовитый допинг»).
    private const float DopingRegenPerEnemy = 1f;
    /// Длительность бонуса скорости атаки «Ярости уклонения».
    private const float FurySec = 2f;
    /// Бонус скорости атаки «Ярости уклонения» (+35%).
    private const float FuryAttackSpeed = 0.35f;
    /// Бонус радиуса сбора «Умных помощников» (+2 м).
    private const float HelpersPickupBonus = 2f;

    /// «Арахнофобия»: вооружён после уворота, следующий урон героя ×2.
    private bool _phobiaArmed;
    private IDisposable _damageFilterRegistration;

    private float _counterCd;
    private float _furyLeft;
    private float _helpersTimer;
    private bool _helpersOn;

    public override void _Ready()
    {
        base._Ready();
        GameEvents.PlayerDodged += OnPlayerDodged;
        _damageFilterRegistration = AutoWeapon.RegisterDamageFilter(FilterDamage, priority: 100);
    }

    public override void _ExitTree()
    {
        GameEvents.PlayerDodged -= OnPlayerDodged;
        _damageFilterRegistration?.Dispose();
        _damageFilterRegistration = null;
        Owner?.Stats.RemoveModifiersFrom(ModSource);
    }

    /// Пассивы не атакуют — кулдаун уходит в никуда.
    protected override void OnAttackReady() { }

    private string ModSource => $"tarsense_{WeaponId}";

    protected override void OnTick(double delta)
    {
        float dt = (float)delta;
        _counterCd -= dt;

        // «Ярость уклонения»: бонус скорости атаки на FurySec после уворота.
        if (_furyLeft > 0f)
        {
            _furyLeft -= dt;
            if (_furyLeft <= 0f)
                Owner?.Stats.RemoveModifiersFrom(ModSource);
        }

        // «Умные помощники»: +радиус сбора держим ленивым модификатором
        // (Owner в _Ready ещё null). Тоггл раз в 0,5 с — AddModifier
        // накапливает дубликаты, поэтому кладём строго по флагу.
        if (WeaponId == "tar_sense_helpers" && Owner != null)
        {
            _helpersTimer -= dt;
            if (_helpersTimer <= 0f)
            {
                _helpersTimer = 0.5f;
                if (!_helpersOn)
                {
                    _helpersOn = true;
                    Owner.Stats.AddModifier(StatType.PickupRadius,
                        new StatModifier(ModSource, HelpersPickupBonus, 1f));
                }
            }
        }

        // «Ядовитый допинг»: реген = 1 за каждого ядовитого врага рядом.
        // Пересчёт раз в 0,5 с (тот же ритм, что гейт ветки у RicUpgrade).
        if (WeaponId == "tar_sense_doping")
        {
            _dopingTimer -= dt;
            if (_dopingTimer <= 0f)
            {
                _dopingTimer = 0.5f;
                RefreshDoping();
            }
        }
    }

    private float _dopingTimer;

    private void RefreshDoping()
    {
        var stats = Owner?.Stats;
        if (stats == null) return;
        stats.RemoveModifiersFrom(ModSource);
        int poisoned = 0;
        float rSq = DopingRadius * DopingRadius;
        foreach (var enemy in GameManager.Instance.Enemies)
        {
            if (!GodotObject.IsInstanceValid(enemy) || enemy.IsDead) continue;
            if (!enemy.HasStatus(StatusType.Poisoned)) continue;
            if (enemy.GlobalPosition.DistanceSquaredTo(GlobalPosition) > rSq) continue;
            poisoned++;
        }
        if (poisoned > 0)
            stats.AddModifier(StatType.HealthRegen,
                new StatModifier(ModSource, poisoned * DopingRegenPerEnemy, 1f));
    }

    private void OnPlayerDodged(Enemy attacker)
    {
        switch (WeaponId)
        {
            case "tar_sense_counter":
                if (_counterCd <= 0f && attacker != null
                    && GodotObject.IsInstanceValid(attacker) && !attacker.IsDead)
                {
                    _counterCd = CounterCdSec;
                    DealDamage(attacker, CounterDamage);
                    Fx.Flash(this, attacker.GlobalPosition, Config.Tint, 0.7f, 0.12f);
                }
                break;
            case "tar_sense_tangle":
                if (attacker != null && GodotObject.IsInstanceValid(attacker) && !attacker.IsDead)
                    attacker.ApplyStatus(new StatusApplication(StatusType.Slowed, 2f, 1));
                break;
            case "tar_sense_fury":
                Owner?.Stats.RemoveModifiersFrom(ModSource);
                Owner?.Stats.AddModifier(StatType.AttackSpeed,
                    new StatModifier(ModSource, FuryAttackSpeed, 1f));
                _furyLeft = FurySec;
                break;
            case "tar_sense_phobia":
                _phobiaArmed = true;
                break;
            case "tar_sense_fountain":
                Fountain();
                break;
            case "tar_sense_sync":
                TarSwarm.RequestSyncVolley();
                break;
        }
    }

    /// «Ядовитый фонтан»: при увороте мини-всплеск яда вокруг героя.
    private void Fountain()
    {
        float rSq = FountainRadius * FountainRadius;
        foreach (var enemy in GameManager.Instance.Enemies)
        {
            if (!GodotObject.IsInstanceValid(enemy) || enemy.IsDead) continue;
            if (enemy.GlobalPosition.DistanceSquaredTo(GlobalPosition) > rSq) continue;
            enemy.ApplyStatus(new StatusApplication(StatusType.Poisoned, 3f, 1));
        }
        Fx.Explosion(this, GlobalPosition, FountainRadius, Config.Tint, life: 0.35f, withLight: false);
    }

    /// «Арахнофобия»: следующий урон любого оружия героя ×2 после уворота.
    private DamageInfo FilterDamage(AutoWeapon weapon, Enemy enemy, DamageInfo info)
    {
        if (!_phobiaArmed) return info;
        _phobiaArmed = false;
        return info.WithAmount(info.Amount * 2f);
    }
}
