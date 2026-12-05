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
        RigidBody3D bullet = null;
        bullet = _shots.Spawn(startPos,
            speed * (target.GlobalPosition - startPos).Normalized(), Handler, level.Lifetime);
        // Трассер (24.11): параметры из конфига — пули длинные/тонкие,
        // энерго-сгустки короткие/толстые (TracerLength/Radius ≤ 0 — дефолт).
        // При пулинге трассер переиспользуется (AttachOrConfigure).
        float trLen = Config.TracerLength > 0f ? Config.TracerLength : 0.55f;
        float trRad = Config.TracerRadius > 0f ? Config.TracerRadius : 0.032f;
        TracerFx.AttachOrConfigure(bullet, Config.Tint, trLen, trRad, Config.TracerTrail);
        // Дульный огонь (05.12, замечание владельца): короткий и мелкий —
        // читается как огонёк выстрела, а не как круглая пуля на старте.
        Fx.Flash(this, startPos, Config.Tint, 0.3f, 0.05f);

        // Попадания ловит HitBox (Area3D): у пули collision_mask = 0,
        // физического столкновения нет — пробивание летит сквозь врага.
        void Handler(Node3D body)
        {
            if (body is not Enemy enemy || hit.Contains(enemy)) return;
            hit.Add(enemy);
            DealDamage(enemy, level.Damage);
            Fx.Flash(bullet, bullet.GlobalPosition, Config.Tint, 0.7f, 0.12f);
            if (HasGradeEffect(WeaponGradeEffect.ExplosiveRounds))
                ExplodeRound(enemy);
            if (pierceLeft > 0) { pierceLeft--; return; }
            _shots.Return(bullet);
        }
    }

    /// Дальнобой (разрывные пули, грейд 3/4): попадание — взрыв доли
    /// урона уровня в малом радиусе вокруг цели (фиолетовый — Param1,
    /// оранжевый — Param2; сама цель уже получила прямой урон).
    private void ExplodeRound(Enemy directTarget)
    {
        var level = Current;
        float fraction = GradeEffectEnhanced
            ? Config.GradeEffectParam2
            : Config.GradeEffectParam1;
        float radiusSq = ExplosiveRoundsRadius * ExplosiveRoundsRadius;

        foreach (var enemy in GameManager.Instance.Enemies)
        {
            if (!GodotObject.IsInstanceValid(enemy) || enemy == directTarget) continue;
            Vector3 to = enemy.GlobalPosition - directTarget.GlobalPosition;
            to.Y = 0;
            if (to.LengthSquared() > radiusSq) continue;
            DealDamage(enemy, level.Damage * fraction);
        }

        Fx.Explosion(this, directTarget.GlobalPosition, ExplosiveRoundsRadius,
            Config.Tint, life: 0.3f, withLight: false);
    }
}
