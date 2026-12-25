using Godot;
using System.Collections.Generic;
using SuperheroSurvivors.Combat;
using SuperheroSurvivors.Core;

/// Аура Элементалиста — спинные предметы (15.12): большая постоянная аура
/// одной стихии вокруг героя (дизайн-документ, раздел 3). Радиус —
/// AttackRange × AreaScale героя, ритм — CooldownSec уровня. Один класс,
/// эффект по WeaponId:
/// — elem_blaze «Пожарище»: всем в радиусе Burning;
/// — elem_heat «Зной»: всем в радиусе Weaken (−15 % к наносимому урону);
/// — elem_eternal_frost «Вечная мерзлота»: всем в радиусе сильное
///   замедление (2 стака);
/// — elem_earthquake «Землетрясение»: толчок — малый урон всем в радиусе,
///   короткий стан и отброс (статусы/отброс — из конфига уровня);
/// — elem_crystals «Кристаллы»: всем в радиусе Vulnerable (+10 % к
///   получаемому урону — работает и на урон призванных); визуал —
///   кристаллы у ног героя;
/// — elem_sky_wrath «Небесная кара»: мощный разряд по ближайшему врагу
///   в радиусе ауры + сплеш по его соседям (AreaRadius);
/// — elem_hurricane «Ураган»: периодический отброс всех в радиусе от героя
///   (с малым уроном).
public partial class ElemAura : AutoWeapon
{
    /// Длительности накладываемых статусов.
    private const float BurningSec = 2.0f;
    private const float WeakenSec = 1.5f;
    private const float SlowSec = 1.2f;
    private const float VulnerableSec = 1.5f;
    /// Сила ослабления «Зноя» (−% к наносимому врагом урону).
    private const float WeakenPercent = 0.15f;
    /// Бонус урона по метке «Кристаллов».
    private const float VulnerablePercent = 0.10f;
    /// Доля урона сплеша «Небесной кары» по соседям цели.
    private const float SplashFraction = 0.6f;

    private Node3D _crystalsVisual;

    public override void _ExitTree()
    {
        _crystalsVisual?.QueueFree();
        _crystalsVisual = null;
    }

    protected override void OnAttackReady()
    {
        float radius = Mathf.Max(Current.AttackRange * AreaScale(), 0.1f);
        switch (WeaponId)
        {
            case "elem_blaze": Aura(radius, e =>
                e.ApplyStatus(new StatusApplication(StatusType.Burning, BurningSec, 1))); break;
            case "elem_heat": Aura(radius, e =>
                e.ApplyWeaken(WeakenPercent, WeakenSec)); break;
            case "elem_eternal_frost": Aura(radius, e =>
                e.ApplyStatus(new StatusApplication(StatusType.Slowed, SlowSec, 2))); break;
            case "elem_earthquake": Quake(radius); break;
            case "elem_crystals": Aura(radius, e =>
                e.ApplyVulnerable(VulnerablePercent, VulnerableSec));
                EnsureCrystalsVisual(); break;
            case "elem_sky_wrath": SkyWrath(radius); break;
            case "elem_hurricane": Hurricane(radius); break;
        }
    }

    private void Aura(float radius, System.Action<Enemy> effect)
    {
        float rSq = radius * radius;
        foreach (var enemy in GameManager.Instance.Enemies)
        {
            if (!GodotObject.IsInstanceValid(enemy) || enemy.IsDead) continue;
            if (enemy.GlobalPosition.DistanceSquaredTo(GlobalPosition) > rSq) continue;
            effect(enemy);
        }
    }

    /// Землетрясение: урон всем в радиусе (стан и отброс — из конфига).
    private void Quake(float radius)
    {
        Aura(radius, e => DealDamage(e, Current.Damage));
        Fx.Shockwave(this, GlobalPosition, radius, Config.Tint, 0.4f);
    }

    /// Небесная кара: разряд по ближайшему врагу в радиусе ауры,
    /// сплеш по соседям точки удара.
    private void SkyWrath(float radius)
    {
        var target = FindTarget();
        if (target == null) return;

        DealDamage(target, Current.Damage);

        float splashRadius = Mathf.Max(Current.AreaRadius * AreaScale(), 0.5f);
        float rSq = splashRadius * splashRadius;
        Vector3 pos = target.GlobalPosition;
        foreach (var enemy in GameManager.Instance.Enemies)
        {
            if (!GodotObject.IsInstanceValid(enemy) || enemy.IsDead || enemy == target) continue;
            Vector3 to = enemy.GlobalPosition - pos;
            to.Y = 0f;
            if (to.LengthSquared() > rSq) continue;
            DealDamage(enemy, Current.Damage * SplashFraction);
        }

        Fx.Flash(this, pos + Vector3.Up * 0.5f, new Color(0.75f, 0.85f, 1f), 1.6f, 0.2f);
        Fx.Explosion(this, pos, splashRadius, Config.Tint, life: 0.25f, withLight: false);
    }

    /// Ураган: отброс всех в радиусе от героя + малый урон.
    private void Hurricane(float radius)
    {
        var level = Current;
        // Отталкивание в данных — метры смещения (оружие-v2) → импульс.
        float impulse = ScalingMath.KnockbackImpulseForMeters(Mathf.Max(level.Knockback, 4f));
        float rSq = radius * radius;
        Vector3 origin = GlobalPosition;
        foreach (var enemy in GameManager.Instance.Enemies)
        {
            if (!GodotObject.IsInstanceValid(enemy) || enemy.IsDead) continue;
            Vector3 to = enemy.GlobalPosition - origin;
            to.Y = 0f;
            if (to.LengthSquared() > rSq) continue;
            DealDamage(enemy, level.Damage);
            if (to.LengthSquared() > 0.0001f)
                enemy.ApplyKnockback(to.Normalized() * impulse);
        }
        Fx.Shockwave(this, origin, radius, Config.Tint, 0.35f);
    }

    /// Кристаллы у ног — постоянный визуал ауры (модуль экипировки).
    private void EnsureCrystalsVisual()
    {
        if (_crystalsVisual != null && GodotObject.IsInstanceValid(_crystalsVisual)) return;
        if (string.IsNullOrEmpty(Config.ModelPath)) return;
        var scene = GD.Load<PackedScene>(Config.ModelPath);
        if (scene == null) return;
        _crystalsVisual = scene.Instantiate<Node3D>();
        AddChild(_crystalsVisual);
        float s = Current.AttackRange / 6f;
        _crystalsVisual.Scale = new Vector3(s, 1f, s);
    }
}
