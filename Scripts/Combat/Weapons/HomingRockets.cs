using Godot;
using System.Collections.Generic;
using SuperheroSurvivors.Combat;
using SuperheroSurvivors.Core;

/// Авто-оружие (M6, «Залп»): пачка самонаводящихся ракет, каждая — в
/// свою цель. Оружие ведёт ракеты в OnTick: разворот к цели с ограничением
/// TurnRate рад/с (воронка по кривой, не телепорт курса), по дистанции
/// близко к цели — взрыв по площади. Цель может умереть в полёте: ракета
/// доворачивает к последней точке и сгорает без взрыва по таймеру жизни.
public partial class HomingRockets : AutoWeapon
{
    private class Rocket
    {
        public Node3D Node;
        public Enemy Target;
        public Vector3 Dir;
        public float LifeLeft;
    }

    /// Максимальный разворот курса, рад/с.
    private const float TurnRate = 5.5f;
    private const float BlastRadius = 0.8f; // дистанция срабатывания у цели

    private readonly List<Rocket> _rockets = new();
    private MeshInstance3D _rocketVisual;

    protected override void OnTick(double delta)
    {
        var level = Current;
        float step = Mathf.Max(level.ProjectileSpeed, 1f) * (float)delta;

        for (int i = _rockets.Count - 1; i >= 0; i--)
        {
            var rocket = _rockets[i];
            rocket.LifeLeft -= (float)delta;

            // Доводка курса: к живой цели — к её позиции, иначе — прямо.
            if (rocket.Target != null && GodotObject.IsInstanceValid(rocket.Target))
            {
                Vector3 desired = rocket.Target.GlobalPosition + Vector3.Up * 0.5f - rocket.Node.GlobalPosition;
                desired = desired.Normalized();
                float angle = rocket.Dir.AngleTo(desired);
                if (angle > 0.0001f)
                {
                    Vector3 axis = rocket.Dir.Cross(desired);
                    rocket.Dir = axis.LengthSquared() < 1e-8f
                        ? desired // вектора сонаправлены/противоположны — разворот напрямую
                        : rocket.Dir.Rotated(axis.Normalized(), Mathf.Min(angle, TurnRate * (float)delta));
                }
            }

            rocket.Node.GlobalPosition += rocket.Dir * step;
            rocket.Node.LookAt(rocket.Node.GlobalPosition + rocket.Dir, Vector3.Up);

            bool hitTarget = rocket.Target != null && GodotObject.IsInstanceValid(rocket.Target)
                && rocket.Node.GlobalPosition.DistanceSquaredTo(rocket.Target.GlobalPosition + Vector3.Up * 0.5f)
                   <= BlastRadius * BlastRadius;

            if (hitTarget)
            {
                Explode(rocket.Node.GlobalPosition);
                rocket.Node.QueueFree();
                _rockets.RemoveAt(i);
            }
            else if (rocket.LifeLeft <= 0f)
            {
                rocket.Node.QueueFree();
                _rockets.RemoveAt(i);
            }
        }
    }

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

            _rocketVisual ??= CreateRocketVisual();
            var node = (Node3D)_rocketVisual.Duplicate();
            GetTree().CurrentScene.AddChild(node);
            node.GlobalPosition = GlobalPosition + new Vector3(0, 0.6f, 0);

            Vector3 dir = target.GlobalPosition - node.GlobalPosition;
            dir.Y = 0;
            dir = dir.LengthSquared() > 0.0001f ? dir.Normalized() : -Vector3.Forward;

            _rockets.Add(new Rocket { Node = node, Target = target, Dir = dir, LifeLeft = level.Lifetime });
        }
    }

    private void Explode(Vector3 blastPos)
    {
        var level = Current;
        // M8.2: радиус взрыва = база × масштаб зон × (1 + % радиуса взрыва).
        float radius = Mathf.Max(level.AreaRadius * AreaScale() * ExplosionRadiusMult(), 0.1f);
        float radiusSq = radius * radius;

        foreach (var enemy in GameManager.Instance.Enemies)
        {
            if (!GodotObject.IsInstanceValid(enemy)) continue;
            Vector3 to = enemy.GlobalPosition - blastPos;
            to.Y = 0;
            if (to.LengthSquared() > radiusSq) continue;

            DealDamage(enemy, level.Damage);

            if (level.Knockback > 0f && to.LengthSquared() > 0.0001f)
                enemy.ApplyKnockback(to.Normalized() * level.Knockback);
        }

        FxRibbon.Ring(this, blastPos, radius, 0.25f, Config.Tint, 0.2f);

        // Грейд-эффект (4в): осколки взрыва — Param ближайших врагов
        // (фиол Param1, оранж Param2) в удвоенном радиусе получают
        // половину урона уровня.
        if (HasGradeEffect(WeaponGradeEffect.ExtraShrapnel))
        {
            int count = (int)(GradeEffectEnhanced
                ? Config.GradeEffectParam2
                : Config.GradeEffectParam1);
            var exclude = new HashSet<Enemy>();
            for (int i = 0; i < count; i++)
            {
                var shardTarget = Targeting.NextTarget(blastPos, exclude, radius * 2f);
                if (shardTarget == null) break;
                exclude.Add(shardTarget);
                DealDamage(shardTarget, level.Damage * ShrapnelDamage);
            }
            FxRibbon.Ring(this, blastPos, radius * 2f, 0.15f, Config.Tint, 0.15f);
        }
    }

    /// Доля урона уровня за осколок взрыва (калибровка первичная).
    private const float ShrapnelDamage = 0.5f;

    private MeshInstance3D CreateRocketVisual()
    {
        return new MeshInstance3D
        {
            Mesh = new CapsuleMesh { Radius = 0.08f, Height = 0.4f },
            MaterialOverride = new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                AlbedoColor = Config.Tint,
                EmissionEnabled = true,
                Emission = Config.Tint,
            },
        };
    }
}
