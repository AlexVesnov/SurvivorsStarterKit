using Godot;
using System.Collections.Generic;
using SuperheroSurvivors.Combat;

/// Авто-оружие: снаряд, отскакивающий между врагами. После попадания
/// ищет следующую цель в SeekRadius (не бьёт одного врага дважды) и
/// разворачивается к ней; когда отскоки кончились — ищет пробитие
/// (Pierce), иначе пуля умирает. Поведение одного снаряда общее
/// с молнией через Targeting.NextTarget.
public partial class Ricochet : AutoWeapon
{
    [Export]
    public PackedScene BulletPrefab;

    /// Жизненный цикл пуль (этап C, пулинг): пули переиспользуются.
    private PooledShot _shots;

    protected override void OnAttackReady()
    {
        var level = Current;
        var exclude = new HashSet<Enemy>();
        for (int i = 0; i < level.Amount; i++)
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
        float seekRadius = Mathf.Max(level.SeekRadius * AreaScale(), 0.01f);

        _shots ??= new PooledShot(this, BulletPrefab);
        var startPos = MuzzleWorldPosition();
        int bouncesLeft = TotalBounces;
        int pierceLeft = TotalPierce;
        var hit = new HashSet<Enemy>();

        // null-инициализация: Handler (ниже) захватывает bullet — компилятор
        // требует определённого присваивания на момент передачи делегата.
        RigidBody3D bullet = null;
        bullet = _shots.Spawn(startPos,
            speed * (target.GlobalPosition - startPos).Normalized(), Handler, level.Lifetime);
        float trLen = Config.TracerLength > 0f ? Config.TracerLength : 0.55f;
        float trRad = Config.TracerRadius > 0f ? Config.TracerRadius : 0.032f;
        TracerFx.AttachOrConfigure(bullet, Config.Tint, trLen, trRad, Config.TracerTrail);
        // Дульный огонь (05.12): короткий и мелкий — не круглая пуля.
        Fx.Flash(this, startPos, Config.Tint, 0.3f, 0.05f);

        // Попадания ловит HitBox (Area3D): у пули collision_mask = 0,
        // физического столкновения нет — отскок/пробивание без отталкивания.
        void Handler(Node3D body)
        {
            if (body is not Enemy enemy || hit.Contains(enemy)) return;
            hit.Add(enemy);
            DealDamage(enemy, level.Damage);

            // Сначала отскок к новой цели, затем пробитие, затем смерть.
            if (bouncesLeft > 0)
            {
                var next = Targeting.NextTarget(enemy.GlobalPosition, hit, seekRadius);
                if (next != null)
                {
                    bouncesLeft--;
                    bullet.LinearVelocity = speed * (next.GlobalPosition - bullet.GlobalPosition).Normalized();
                    return;
                }
            }
            if (pierceLeft > 0) { pierceLeft--; return; }
            _shots.Return(bullet);
        }
    }
}
