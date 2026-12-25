using Godot;
using System.Collections.Generic;
using SuperheroSurvivors.Combat;
using SuperheroSurvivors.Core;

/// Авто-оружие (M6, «Кувалда»): граната по навесной траектории в
/// ближайшую цель, взрыв по площади в точке прилёта. Снаряд — не
/// RigidBody, а кинематическая точка: оружие само ведёт параболу в
/// OnTick (физика тут — только визуал, попадание гарантировано кулдауном
/// атаки). Взрыв: урон всех в AreaRadius × AreaScale, отброс от точки
/// взрыва, статусы уровня (Slowed) — через обычный DealDamage.
public partial class GrenadeLauncher : AutoWeapon
{
    private class Grenade
    {
        public Node3D Node;
        public Vector3 From;
        public Vector3 To;
        public float FlightSec;
        public float Elapsed;
        public float PeakY;
    }

    /// Огненная зона (грейд-эффект Кувалды, 4в): тикает, пока живёт.
    private class FireZone
    {
        public MeshInstance3D Node;
        public Vector3 Pos;
        public double Until;
        public float TickLeft;
    }

    /// Тик зоны: раз в 2 с, урон тика — 50 % урона уровня (калибровка
    /// оружие-v2: «50 % урона каждые 2 с»; было 0,5 с / 30 % — занижено).
    private const float FireZoneTickSec = 2.0f;
    private const float FireZoneTickDamage = 0.5f;

    private readonly List<Grenade> _grenades = new();
    private readonly List<FireZone> _zones = new();
    private MeshInstance3D _grenadeVisual;
    private MeshInstance3D _zoneVisual;

    protected override void OnTick(double delta)
    {
        for (int i = _grenades.Count - 1; i >= 0; i--)
        {
            var grenade = _grenades[i];
            grenade.Elapsed += (float)delta;
            float t = grenade.Elapsed / grenade.FlightSec;

            if (t >= 1f)
            {
                Explode(grenade.To);
                ProjectilePool.Release(grenade.Node);
                _grenades.RemoveAt(i);
                continue;
            }

            // Парабола: линейно по XZ, синусоида по Y с пиком PeakY.
            Vector3 pos = grenade.From.Lerp(grenade.To, t);
            pos.Y += Mathf.Sin(t * Mathf.Pi) * grenade.PeakY;
            grenade.Node.GlobalPosition = pos;
        }

        TickFireZones(delta);
    }

    /// Зоны в точке взрыва (грейд-эффект Кувалды/Плазмагана — огонь,
    /// ЭМИ-мортира — замедление): тик урона + статус, пока не истекла
    /// длительность (Param1 фиолетовый / Param2 оранжевый, с).
    private void TickFireZones(double delta)
    {
        if (_zones.Count == 0) return;
        var level = Current;
        double now = GameManager.Instance.GameTime;

        for (int i = _zones.Count - 1; i >= 0; i--)
        {
            var zone = _zones[i];
            if (now >= zone.Until)
            {
                ProjectilePool.Release(zone.Node);
                _zones.RemoveAt(i);
                continue;
            }

            zone.TickLeft -= (float)delta;
            if (zone.TickLeft > 0f) continue;
            zone.TickLeft += FireZoneTickSec;

            float radius = Mathf.Max(level.AreaRadius * 0.5f * AreaScale(), 0.1f);
            float radiusSq = radius * radius;
            float zoneLeft = (float)(zone.Until - now);
            // ЭМИ-поле (ЭМИ-мортира): тикает замедление вместо поджога.
            var zoneStatus = HasGradeEffect(WeaponGradeEffect.EmiZone)
                ? new StatusApplication(StatusType.Slowed, zoneLeft, 2)
                : new StatusApplication(StatusType.Burning, zoneLeft, 1);
            foreach (var enemy in GameManager.Instance.Enemies)
            {
                if (!GodotObject.IsInstanceValid(enemy)) continue;
                Vector3 to = enemy.GlobalPosition - zone.Pos;
                to.Y = 0;
                if (to.LengthSquared() > radiusSq) continue;
                // Отброс тикает только взрыв; зона — урон + статус без толчка.
                DealDamage(enemy, level.Damage * FireZoneTickDamage, suppressKnockback: true);
                enemy.ApplyStatus(zoneStatus);
            }
        }
    }

    protected override void OnAttackReady()
    {
        var target = FindTarget();
        if (target == null) return;

        var level = Current;
        float speed = Mathf.Max(level.ProjectileSpeed, 1f);
        float distance = GlobalPosition.DistanceTo(target.GlobalPosition);
        float flight = Mathf.Clamp(distance / speed, 0.35f, 1.2f);

        _grenadeVisual ??= CreateGrenadeVisual();
        // Пулинг (этап C): ключ пула — шаблонная нода визуала (GetTemplate),
        // освобождение — Release по истечении полёта в OnTick.
        var node = ProjectilePool.GetTemplate(GetTree(), _grenadeVisual, GetTree().CurrentScene);
        node.GlobalPosition = MuzzleWorldPosition();
        Fx.Flash(this, node.GlobalPosition, Config.Tint, 0.8f, 0.1f);

        _grenades.Add(new Grenade
        {
            Node = node,
            From = node.GlobalPosition,
            // Упреждение кайтеров: граната летит туда, где враг будет
            // (полёт 0.35–1.2 с — без упреждения отступающие уходят).
            To = Targeting.LeadPosition(node.GlobalPosition, target, speed),
            FlightSec = flight,
            Elapsed = 0f,
            PeakY = 2.2f + distance * 0.12f, // дальше цель — выше дуга
        });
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

            DealDamage(enemy, level.Damage, suppressKnockback: true);

            // Отброс от эпицентра взрыва (оружие-v2): DealDamage толкает
            // от героя — для гранаты отброс должен идти от точки взрыва,
            // поэтому здесь вручную; метры смещения → импульс через ScalingMath.
            if (level.Knockback > 0f && to.LengthSquared() > 0.0001f)
                enemy.ApplyKnockback(to.Normalized() * ScalingMath.KnockbackImpulseForMeters(level.Knockback));
        }

        Fx.Explosion(this, blastPos, radius, Config.Tint, withLight: true);

        // Грейд-эффект (4в): огненная зона в точке взрыва.
        if (HasGradeEffect(WeaponGradeEffect.FireZone))
        {
            float duration = GradeEffectEnhanced
                ? Config.GradeEffectParam2
                : Config.GradeEffectParam1;
            _zoneVisual ??= CreateZoneVisual();
            var node = ProjectilePool.GetTemplate(GetTree(), _zoneVisual, GetTree().CurrentScene);
            node.GlobalPosition = blastPos;
            _zones.Add(new FireZone
            {
                Node = node,
                Pos = blastPos,
                Until = GameManager.Instance.GameTime + duration,
                TickLeft = 0f,
            });
        }
    }

    private MeshInstance3D CreateZoneVisual()
    {
        var level = Current;
        float radius = Mathf.Max(level.AreaRadius * 0.5f * AreaScale(), 0.1f);
        return new MeshInstance3D
        {
            Mesh = new CylinderMesh
            {
                TopRadius = radius,
                BottomRadius = radius,
                Height = 0.12f,
            },
            MaterialOverride = new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                AlbedoColor = new Color(Config.Tint, 0.35f),
                EmissionEnabled = true,
                Emission = Config.Tint,
            },
        };
    }

    private MeshInstance3D CreateGrenadeVisual()
    {
        var root = new MeshInstance3D
        {
            Mesh = new SphereMesh { Radius = 0.16f, Height = 0.32f },
            MaterialOverride = new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                AlbedoColor = Config.Tint,
                EmissionEnabled = true,
                Emission = Config.Tint,
            },
        };
        // ореол вокруг гранаты — читается на фоне тёмного асфальта
        var halo = new MeshInstance3D
        {
            Mesh = new SphereMesh { Radius = 0.24f, Height = 0.48f, RadialSegments = 10, Rings = 8 },
            MaterialOverride = new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                AlbedoColor = new Color(Config.Tint, 0.3f),
                EmissionEnabled = true,
                Emission = Config.Tint,
                BlendMode = BaseMaterial3D.BlendModeEnum.Add,
                CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            },
        };
        root.AddChild(halo);
        return root;
    }
}
