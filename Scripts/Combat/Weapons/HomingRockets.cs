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
    private Node3D _rocketVisual;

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
                ProjectilePool.Release(rocket.Node);
                _rockets.RemoveAt(i);
            }
            else if (rocket.LifeLeft <= 0f)
            {
                ProjectilePool.Release(rocket.Node);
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
            // Пулинг (этап C): визуал ракеты собирается в коде, шаблон —
            // ключ пула (GetTemplate), взрыв/сгорание — Release в OnTick.
            var node = ProjectilePool.GetTemplate(GetTree(), _rocketVisual, GetTree().CurrentScene);
            node.GlobalPosition = MuzzleWorldPosition();

            Vector3 dir = target.GlobalPosition - node.GlobalPosition;
            dir.Y = 0;
            dir = dir.LengthSquared() > 0.0001f ? dir.Normalized() : -Vector3.Forward;

            // Дальность первична, как у обычных снарядов: Lifetime — только
            // данные для мгновенных/особых режимов, не независимый кап полёта.
            _rockets.Add(new Rocket { Node = node, Target = target, Dir = dir, LifeLeft = FlightLifetime(level) });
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
                enemy.ApplyKnockback(to.Normalized() * ScalingMath.KnockbackImpulseForMeters(level.Knockback));
        }

        Fx.Explosion(this, blastPos, radius, Config.Tint, life: 0.4f, withLight: true);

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
            Fx.Flash(this, blastPos, Config.Tint, radius * 1.6f, 0.2f);
        }
    }

    /// Доля урона уровня за осколок взрыва (калибровка первичная).
    private const float ShrapnelDamage = 0.5f;

    /// Визуал ракеты: 3D-модель из конфига (wpn_zalp_rocket.glb), фолбэк —
    /// светящаяся капсула-заглушка (дата-ориентированно: любое оружие с
    /// ProjectileModelPath получает свою модель снаряда).
    private Node3D CreateRocketVisual()
    {
        var root = new Node3D();
        if (Config != null && !string.IsNullOrEmpty(Config.ProjectileModelPath))
        {
            var scene = VfxResourceCache.PackedScene(Config.ProjectileModelPath);
            if (scene != null) root.AddChild(scene.Instantiate<Node3D>());
        }
        if (root.GetChildCount() == 0)
        {
            root.AddChild(new MeshInstance3D
            {
                Mesh = new CapsuleMesh { Radius = 0.08f, Height = 0.4f },
                MaterialOverride = new StandardMaterial3D
                {
                    ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                    AlbedoColor = Config.Tint,
                    EmissionEnabled = true,
                    Emission = Config.Tint,
                },
            });
        }
        // Дымный след — спецснаряд: High полный, Medium реже, Low выключен.
        if (VfxBudget.AllowsSpecialGpuTrail(true))
        {
            int count = VfxBudget.ScaleParticleCount(30, VfxPriority.Standard);
            var curve = new Curve();
            curve.AddPoint(new Vector2(0, 1));
            curve.AddPoint(new Vector2(1, 0));
            root.AddChild(new GpuParticles3D
            {
                Amount = count,
                Lifetime = 0.5f,
                ProcessMaterial = new ParticleProcessMaterial
                {
                    Direction = new Vector3(0, 0, 1),
                    Spread = 25f,
                    InitialVelocityMin = 0.3f,
                    InitialVelocityMax = 1.0f,
                    Gravity = new Vector3(0, 0.6f, 0),
                    ScaleCurve = new CurveTexture { Curve = curve },
                },
                LocalCoords = false,
                DrawPass1 = new SphereMesh { Radius = 0.06f, Height = 0.12f, RadialSegments = 6, Rings = 4 },
                MaterialOverride = new StandardMaterial3D
                {
                    ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                    Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                    AlbedoColor = new Color(0.75f, 0.75f, 0.78f, 0.4f),
                },
            });
        }
        return root;
    }
}
