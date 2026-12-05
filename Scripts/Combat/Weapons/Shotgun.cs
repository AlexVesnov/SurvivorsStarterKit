using Godot;
using System.Collections.Generic;
using SuperheroSurvivors.Combat;
using SuperheroSurvivors.Core;

/// Авто-оружие (M6, «Мясорубка»): конус дроби в ближайшую цель. Amount
/// дробин летит веером (ArcAngle уровня) вокруг направления на цель,
/// по умолчанию каждая бьёт одного врага и умирает. Силён вплотную:
/// дальность мала, полёт короткий — EffectiveRange держит выстрел по
/// целям внутри конуса. M6.4: Pierce уровня даёт пробитие (тир-ап ур. 5).
public partial class Shotgun : AutoWeapon
{
    [Export]
    public PackedScene BulletPrefab;

    /// Жизненный цикл пуль (этап C, пулинг): дробина переиспользуется.
    private PooledShot _shots;

    protected override void OnAttackReady()
    {
        var target = FindTarget();
        if (target == null) return;

        var level = Current;
        float speed = Mathf.Max(level.ProjectileSpeed, 0.1f);
        float halfArc = Mathf.DegToRad(level.ArcAngle) * 0.5f;

        Vector3 startPos = MuzzleWorldPosition();
        Vector3 baseDir = target.GlobalPosition - startPos;
        baseDir.Y = 0;
        baseDir = baseDir.Normalized();

        // Дробовик (24.11): дульная вспышка + облако дробин-трассеров
        // (короткие, без следов — их много, хвосты дешевле не рисовать).
        Fx.Flash(this, startPos, Config.Tint, 1.1f, 0.1f);

        _shots ??= new PooledShot(this, BulletPrefab);
        for (int i = 0; i < level.Amount; i++)
        {
            // Разброс в горизонтальной плоскости вокруг направления на цель.
            float deviation = (float)GD.RandRange(-halfArc, halfArc);
            Vector3 dir = baseDir.Rotated(Vector3.Up, deviation);

            // M8.2 + грейд-эффект (4в): пробивание = уровень + герой + бонус
            // грейда (фиолетовый Param1, оранжевый Param2); попадания
            // замедляют врагов на 20% (2 стака × 10%) на 2 с.
            int pierceLeft = TotalPierce;
            bool slowOnHit = false;
            if (HasGradeEffect(WeaponGradeEffect.PierceSlow))
            {
                pierceLeft += (int)Config.GradeEffectParam1;
                if (GradeEffectEnhanced) pierceLeft += (int)Config.GradeEffectParam2;
                slowOnHit = true;
            }
            var hit = new HashSet<Enemy>();

            // null-инициализация: Handler (ниже) захватывает bullet — компилятор
            // требует определённого присваивания на момент передачи делегата.
            RigidBody3D bullet = null;
            bullet = _shots.Spawn(startPos, speed * dir, Handler, level.Lifetime);
            TracerFx.AttachOrConfigure(bullet, Config.Tint,
                length: 0.22f, radius: 0.022f, trail: false);

            void Handler(Node3D body)
            {
                if (body is not Enemy enemy || hit.Contains(enemy)) return;
                hit.Add(enemy);
                DealDamage(enemy, level.Damage);
                if (slowOnHit)
                    enemy.ApplyStatus(new StatusApplication(StatusType.Slowed, 2f, 2));
                if (pierceLeft > 0) { pierceLeft--; return; }
                _shots.Return(bullet);
            }
        }
    }
}
