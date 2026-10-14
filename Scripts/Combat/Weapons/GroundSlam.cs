using Godot;
using SuperheroSurvivors.Combat;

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
        }

        FxRibbon.Ring(this, origin, radius, 0.35f, Config.Tint, RingSec);
    }
}
