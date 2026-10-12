using Godot;
using System.Collections.Generic;
using SuperheroSurvivors.Combat;

/// Авто-оружие: пули в ближайших врагов. Amount пуль летит в разные
/// цели, пробитие (Pierce) — из конфига уровня. Пули живут Lifetime
/// секунд (в ките жили вечно при промахе — исправлено ещё в 0.5).
public partial class Shooting : AutoWeapon
{
    [Export]
    public PackedScene BulletPrefab;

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

        var bullet = BulletPrefab.Instantiate<RigidBody3D>();
        var startPos = GlobalPosition + new Vector3(0, 0.5f, 0);
        GetTree().CurrentScene.AddChild(bullet);
        bullet.GlobalPosition = startPos;
        bullet.LinearVelocity = speed * (target.GlobalPosition - startPos).Normalized();

        int pierceLeft = level.Pierce;
        var hit = new HashSet<Enemy>();
        // Попадания ловит HitBox (Area3D): у пули collision_mask = 0,
        // физического столкновения нет — пробивание летит сквозь врага.
        bullet.GetNode<Area3D>("HitBox").BodyEntered += body =>
        {
            if (body is not Enemy enemy || hit.Contains(enemy)) return;
            hit.Add(enemy);
            DealDamage(enemy, level.Damage);
            if (pierceLeft > 0) { pierceLeft--; return; }
            bullet.QueueFree();
        };

        DespawnAfter(bullet, level.Lifetime);
    }

    private async void DespawnAfter(RigidBody3D bullet, float seconds)
    {
        await ToSignal(GetTree().CreateTimer(seconds), SceneTreeTimer.SignalName.Timeout);
        if (GodotObject.IsInstanceValid(bullet)) bullet.QueueFree();
    }
}
