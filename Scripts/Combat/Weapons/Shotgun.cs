using Godot;
using System.Collections.Generic;
using SuperheroSurvivors.Combat;
using SuperheroSurvivors.Core;

/// Авто-оружие (M6, «Мясорубка»): конус дроби в ближайшую цель. Amount
/// дробин летит веером (ArcAngle уровня) вокруг направления на цель,
/// по умолчанию каждая бьёт одного врага и умирает. Силён вплотную:
/// дальность мала, полёт короткий — EffectiveRange держит выстрел по
/// целям внутри конуса. Pierce задаёт глубину полного урона, дальние цели
/// получают долю урона через PierceDamageFalloff.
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
        // Ось залпа = направление взгляда героя: от центра героя к цели
        // (упреждение кайтеров). НЕ от дула: с нашей камеры дуло не видно,
        // а его боковой сдвиг давал параллакс «враг в веере, урон мимо»
        // (решение владельца 09.12). Визуал дроби стартует с дула,
        // но летит вдоль той же оси.
        Vector3 heroPos = Owner.GlobalPosition;
        Vector3 baseDir = Targeting.LeadPosition(heroPos, target, speed) - heroPos;
        baseDir.Y = 0;
        baseDir = baseDir.Normalized();

        // Дробовик (FX-2): звезда-залп крупнее одиночного выстрела.
        Fx.MuzzleFlash(this, startPos, Config.Tint, 1.7f, baseDir);

        // Конусный урон остаётся hitscan: декоративные дробины не наносят
        // урон. Pierce задаёт глубину ПОЛНОГО урона по ближайшим целям;
        // более дальние враги в конусе получают урон с PierceDamageFalloff.
        bool slowOnHit = HasGradeEffect(WeaponGradeEffect.PierceSlow);
        float range = EffectiveRange();
        float rangeSq = range * range;
        float cosHalf = Mathf.Cos(halfArc);
        // «В упор бьёт всегда» (фикс 08.12): вплотную конус физически узкий,
        // а наведение по упреждению цели может смещать ось залпа — на дистанции
        // вытянутой руки угол не проверяем: кто прижался к герою, тот получил.
        float closeSq = 1.5f * 1.5f;
        // Конус и дистанция считаются от центра героя — та же точка, что и
        // ось baseDir: никакого параллакса на мили-дистанциях.
        Vector3 coneOrigin = heroPos;
        coneOrigin.Y = 0f;
        var hits = new List<(Enemy Enemy, float DistanceSq)>();
        foreach (var enemy in GameManager.Instance.Enemies)
        {
            if (!GodotObject.IsInstanceValid(enemy) || enemy.IsDead) continue;
            Vector3 to = enemy.GlobalPosition - coneOrigin;
            to.Y = 0f;
            float distSq = to.LengthSquared();
            if (distSq > rangeSq) continue;
            if (distSq > closeSq && to.Normalized().Dot(baseDir) < cosHalf) continue;
            hits.Add((enemy, distSq));
        }
        hits.Sort((a, b) => a.DistanceSq.CompareTo(b.DistanceSq));
        for (int i = 0; i < hits.Count; i++)
        {
            var enemy = hits[i].Enemy;
            float damage = EnemyAbilityMath.ShotgunDamageAtDepth(
                level.Damage, i, TotalPierce, level.PierceDamageFalloff);
            DealDamage(enemy, damage);
            // Hit-вспышка (06.12, заход по FX): как у Грома, мелкая и короткая.
            Fx.Flash(this, enemy.GlobalPosition + new Vector3(0, 0.6f, 0), Config.Tint, 0.5f, 0.1f);
            if (slowOnHit)
                enemy.ApplyStatus(new StatusApplication(StatusType.Slowed, 2f, 2));
        }

        // Визуал дроби: пули летят по вееру, урон НЕ наносят (no-op
        // обработчик; таймер жизни возвращает их в пул сам). Старт чуть
        // ниже дульного среза, чтобы веер читался на уровне врагов, а
        // не в ~2 м над их головами (модель дула держит рука высоко).
        _shots ??= new PooledShot(this, BulletPrefab);
        Vector3 fxPos = startPos;
        fxPos.Y = Mathf.Min(fxPos.Y, 1.1f);
        for (int i = 0; i < level.Amount; i++)
        {
            // Разброс в горизонтальной плоскости вокруг направления на цель.
            float deviation = (float)GD.RandRange(-halfArc, halfArc);
            Vector3 dir = baseDir.Rotated(Vector3.Up, deviation);
            var bullet = _shots.Spawn(fxPos, speed * dir, _ => { }, FlightLifetime(level));
            TracerFx.AttachOrConfigure(bullet, Config.Tint,
                length: 0.22f, radius: 0.022f, trail: false);
        }
    }
}
