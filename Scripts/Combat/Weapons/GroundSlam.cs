using Godot;
using SuperheroSurvivors.Combat;
using SuperheroSurvivors.Core;

/// Авто-оружие (M6, «Толчок»): периодическая новая вокруг героя — урон
/// всем врагам в AreaRadius × AreaScale, отброс от героя (из конфига),
/// статусы уровня (Slowed) через обычный DealDamage. Визуал — кольцо
/// FxRibbon по радиусу удара, цвет Tint конфига.
public partial class GroundSlam : AutoWeapon
{
    private const float RingSec = 0.3f;

    protected override void OnAttackReady()
    {
        var level = Current;
        float radius = Mathf.Max(level.AreaRadius * AreaScale(), 0.1f);
        float radiusSq = radius * radius;
        Vector3 origin = GlobalPosition;

        foreach (var enemy in GameManager.Instance.Enemies)
        {
            if (!GodotObject.IsInstanceValid(enemy)) continue;
            Vector3 to = enemy.GlobalPosition - origin;
            to.Y = 0;
            if (to.LengthSquared() > radiusSq) continue;
            DealDamage(enemy, level.Damage); // отброс из конфига — от героя, для новы это правильно

            // Грейд-эффект (4в): оглушение на Param1 с; с оранжевого
            // дополнительный импульс отброса Param2 (владелец пометил
            // риском имбы — калибруется плейтестом).
            if (HasGradeEffect(WeaponGradeEffect.SlamStun))
            {
                enemy.ApplyStatus(new StatusApplication(
                    StatusType.Stunned, Config.GradeEffectParam1, 1));
                if (GradeEffectEnhanced && to.LengthSquared() > 0.0001f)
                    enemy.ApplyKnockback(to.Normalized() * Config.GradeEffectParam2);
            }
        }

        // Шоквейв (24.11): расширяющаяся волна с пылью по краю — не кружок,
        // а именно ударная волна.
        Fx.Shockwave(this, origin, radius, Config.Tint, RingSec + 0.1f);
    }
}
