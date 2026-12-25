using Godot;
using System.Collections.Generic;
using SuperheroSurvivors.Combat;
using SuperheroSurvivors.Core;

/// Авто-оружие: пули в ближайших врагов. Amount пуль летит в разные
/// цели, пробитие (Pierce) — из конфига уровня. Пули живут Lifetime
/// секунд (в ките жили вечно при промахе — исправлено ещё в 0.5).
/// Два конфига на этом классе:
/// — Дальнобой: грейд-эффект ExplosiveRounds (разрывные пули, 4в);
/// — Гром: грейд-эффект ExtraProjectile (+1/+1 снаряд с фиол/оранж).
public partial class Shooting : AutoWeapon
{
    [Export]
    public PackedScene BulletPrefab;

    /// Жизненный цикл пуль (этап C, пулинг): пули переиспользуются.
    private PooledShot _shots;

    /// Радиус взрыва разрывных пуль (Дальнобой, грейд 3/4).
    private const float ExplosiveRoundsRadius = 2.0f;

    protected override void OnAttackReady()
    {
        var level = Current;
        int amount = level.Amount;

        // Гром (грейд-эффект 4в): +1 снаряд с фиолетового, ещё +1 с оранжевого.
        if (HasGradeEffect(WeaponGradeEffect.ExtraProjectile))
        {
            amount += (int)Config.GradeEffectParam1;
            if (GradeEffectEnhanced) amount += (int)Config.GradeEffectParam2;
        }

        var exclude = new HashSet<Enemy>();
        for (int i = 0; i < amount; i++)
        {
            var target = i == 0
                ? FindTarget()
                : Targeting.NextTarget(GlobalPosition, exclude, EffectiveRange());
            if (target == null) break;
            exclude.Add(target);
            FireBullet(target);
        }
    }

    private void FireBullet(Enemy target)
    {
        var level = Current;
        float speed = Mathf.Max(level.ProjectileSpeed, 0.1f);

        _shots ??= new PooledShot(this, BulletPrefab);
        var startPos = MuzzleWorldPosition();
        int pierceLeft = TotalPierce;
        var hit = new HashSet<Enemy>();
        // null-инициализация: Handler (ниже) захватывает bullet — компилятор
        // требует определённого присваивания на момент передачи делегата.
        bool isGrom = Config.WeaponId == "grom";
        RigidBody3D bullet = null;
        Vector3 shotDir = (Targeting.LeadPosition(startPos, target, speed) - startPos).Normalized();
        bullet = _shots.Spawn(startPos, speed * shotDir, Handler, FlightLifetime(level));
        // Толщина луча/снаряда (оружие-v2): AreaRadius уровня — радиус
        // поражения в полёте (Рельсотрон — толщина луча, Репульсоры —
        // радиус энерго-сгустка). Хитбокс пули — сфера с масштабом ноды
        // 0.2: новый Shape каждый выстрел, чтобы радиус не протекал
        // между переиспользуемыми пулами и другими оружиями на той же сцене.
        if (level.AreaRadius > 0f && bullet.GetNodeOrNull("HitBox/CollisionShape3D") is CollisionShape3D hitShape)
        {
            float nodeScale = Mathf.Max(Mathf.Abs(hitShape.Scale.X), 0.01f);
            hitShape.Shape = new SphereShape3D { Radius = level.AreaRadius * AreaScale() / nodeScale };
        }
        // Трассер (24.11): параметры из конфига — пули длинные/тонкие,
        // энерго-сгустки короткие/толстые (TracerLength/Radius ≤ 0 — дефолт).
        // При пулинге трассер переиспользуется (AttachOrConfigure).
        float trLen = Config.TracerLength > 0f ? Config.TracerLength : 0.55f;
        float trRad = Config.TracerRadius > 0f ? Config.TracerRadius : 0.032f;
        TracerFx.AttachOrConfigure(bullet, Config.Tint, trLen, trRad, Config.TracerTrail,
            isGrom ? TracerVisualStyle.GromKinetic : TracerVisualStyle.Generic);
        if (isGrom) Fx.GromRelease(this, startPos, Config.Tint, shotDir, 0.95f);
        else Fx.MuzzleFlash(this, startPos, Config.Tint, 0.95f, shotDir);

        // Попадания ловит HitBox (Area3D): у пули collision_mask = 0,
        // физического столкновения нет — пробивание летит сквозь врага.
        void Handler(Node3D body)
        {
            if (body is not Enemy enemy || hit.Contains(enemy)) return;
            hit.Add(enemy);
            DealDamage(enemy, level.Damage);
            // Родитель — оружие, не пуля: с пулингом вспышка, посаженная
            // на пулю, поехала бы в пул вместе с ней.
            if (isGrom) Fx.GromImpact(this, bullet.GlobalPosition, Config.Tint, shotDir);
            else Fx.Flash(this, bullet.GlobalPosition, Config.Tint, 0.5f, 0.1f);
            // АоЕ по площади: разрывные пули (грейд-эффект) — взрыв доли
            // урона; иначе, если у уровня задан AreaRadius — сплэш 50 %
            // урона по соседям прямой цели (Репульсоры, Рельсотрон).
            if (HasGradeEffect(WeaponGradeEffect.ExplosiveRounds))
                ExplodeRound(enemy);
            else if (level.AreaRadius > 0f)
                Splash(enemy, level);
            if (pierceLeft > 0) { pierceLeft--; return; }
            _shots.Return(bullet);
        }
    }

    /// Сплэш по площади (оружие-v2): соседи прямой цели в радиусе AreaRadius
    /// получают 50 % урона уровня. Прямая цель уже получила полный урон;
    /// пробивание пули не тратится на сплэш.
    private void Splash(Enemy directTarget, WeaponLevelData level)
    {
        float radius = Mathf.Max(level.AreaRadius * AreaScale(), 0.05f);
        float radiusSq = radius * radius;
        foreach (var enemy in GameManager.Instance.Enemies)
        {
            if (!GodotObject.IsInstanceValid(enemy) || enemy == directTarget) continue;
            Vector3 to = enemy.GlobalPosition - directTarget.GlobalPosition;
            to.Y = 0;
            if (to.LengthSquared() > radiusSq) continue;
            DealDamage(enemy, level.Damage * 0.5f);
        }
    }

    /// Дальнобой (разрывные пули, грейд 3/4): попадание — взрыв доли
    /// урона уровня в малом радиусе вокруг цели (фиолетовый — Param1,
    /// оранжевый — Param2; сама цель уже получила прямой урон). Радиус —
    /// базовый + AreaRadius уровня: ап радиуса из таблицы растит и взрыв
    /// (оружие-v2).
    private void ExplodeRound(Enemy directTarget)
    {
        var level = Current;
        float fraction = GradeEffectEnhanced
            ? Config.GradeEffectParam2
            : Config.GradeEffectParam1;
        float radius = ExplosiveRoundsRadius + level.AreaRadius * AreaScale();
        float radiusSq = radius * radius;

        foreach (var enemy in GameManager.Instance.Enemies)
        {
            if (!GodotObject.IsInstanceValid(enemy) || enemy == directTarget) continue;
            Vector3 to = enemy.GlobalPosition - directTarget.GlobalPosition;
            to.Y = 0;
            if (to.LengthSquared() > radiusSq) continue;
            DealDamage(enemy, level.Damage * fraction);
        }

        Fx.Explosion(this, directTarget.GlobalPosition, radius,
            Config.Tint, life: 0.3f, withLight: false);
    }
}
