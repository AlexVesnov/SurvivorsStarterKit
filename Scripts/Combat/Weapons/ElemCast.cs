using Godot;
using System.Collections.Generic;
using SuperheroSurvivors.Combat;
using SuperheroSurvivors.Core;
using SuperheroSurvivors.Diagnostics;
using SuperheroSurvivors.Players;

/// «Единение» Элементалиста — двуручные касты стихий (15.12), один класс,
/// режим по WeaponId:
/// — elem_fireball «Огненный шар»: навесной бросок (парабола) в цель,
///   взрыв по площади при приземлении; поджог — статус из конфига уровня
///   (наложится через DealDamage всем в радиусе). Каст 2H «fire»;
/// — elem_fire_orb «Огненная сфера»: летит по прямой сквозь врагов,
///   каждого ранит один раз; каст 2H «fire»;
/// — elem_ball_lightning «Шаровая молния»: летит по прямой и каждый
///   ZapTickSec бьёт молниями всех врагов в радиусе поражения
///   (AreaRadius × AreaScale). Каст 2H «air».
/// Модель снаряда — Config.ProjectileModelPath (GLB); фолбэк — светящаяся
/// сфера в цвете Tint.
public partial class ElemCast : AutoWeapon
{
    /// Ритм разрядов шаровой молнии (если TickInterval в данных 0).
    private const float ZapTickSec = 0.25f;
    /// Дистанция касания огненной сферы от врага (полурадиус капсулы).
    private const float OrbTouchDist = 0.9f;
    /// Вершина параболы огненного шара (как у паутинной бомбы).
    private const float ArcHeight = 2.0f;

    private class Proj
    {
        public Node3D Node;
        public Vector3 From;
        public Vector3 To;      // fireball: точка приземления
        public Vector3 Dir;     // прямолётные (orb / ball)
        public float LifeLeft;
        public float Elapsed;
        public float FlightSec; // fireball: длительность параболы
        public float ZapLeft;
        public readonly HashSet<Enemy> Hit = new();
    }

    private readonly List<Proj> _projs = new();

    protected override void OnAttackReady()
    {
        var target = FindTarget();
        if (target == null) return;
        switch (WeaponId)
        {
            case "elem_fireball":
                LaunchArc(target);
                PlayHeroFx(fx => fx.PlayTwoHand("fire"));
                break;
            case "elem_fire_orb":
                LaunchStraight(target, zaps: false);
                PlayHeroFx(fx => fx.PlayTwoHand("fire"));
                break;
            case "elem_ball_lightning":
                LaunchStraight(target, zaps: true);
                PlayHeroFx(fx => fx.PlayTwoHand("air"));
                break;
        }
    }

    private void LaunchArc(Enemy target)
    {
        var level = Current;
        float speed = Mathf.Max(level.ProjectileSpeed, 1f);
        float distance = GlobalPosition.DistanceTo(target.GlobalPosition);
        float flight = Mathf.Clamp(distance / speed, 0.3f, 1.2f);

        var node = SpawnProjectileVisual();
        node.GlobalPosition = MuzzleWorldPosition();
        Fx.Flash(this, node.GlobalPosition, Config.Tint, 0.8f, 0.1f);

        _projs.Add(new Proj
        {
            Node = node,
            From = node.GlobalPosition,
            To = Targeting.LeadPosition(node.GlobalPosition, target, speed),
            FlightSec = flight,
            Elapsed = 0f,
        });
    }

    private void LaunchStraight(Enemy target, bool zaps)
    {
        var level = Current;
        var node = SpawnProjectileVisual();
        node.GlobalPosition = MuzzleWorldPosition();
        Vector3 dir = (target.GlobalPosition - node.GlobalPosition);
        dir.Y = 0f;
        dir = dir.Normalized();
        _projs.Add(new Proj
        {
            Node = node,
            Dir = dir,
            LifeLeft = Mathf.Max(level.Lifetime, 0.1f),
        });
    }

    private Node3D SpawnProjectileVisual()
    {
        Node3D node;
        if (!string.IsNullOrEmpty(Config.ProjectileModelPath))
        {
            var scene = VfxResourceCache.PackedScene(Config.ProjectileModelPath);
            if (scene != null)
            {
                node = scene.Instantiate<Node3D>();
                GetTree().CurrentScene.AddChild(node);
                TrackDiagnosticProjectile(node);
                return node;
            }
        }
        node = new MeshInstance3D
        {
            Mesh = new SphereMesh { Radius = 0.22f, Height = 0.44f },
            MaterialOverride = new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                AlbedoColor = Config.Tint,
                EmissionEnabled = true,
                Emission = Config.Tint,
            },
        };
        GetTree().CurrentScene.AddChild(node);
        TrackDiagnosticProjectile(node);
        return node;
    }

    private static void TrackDiagnosticProjectile(Node3D node)
    {
        if (!PerfCounters.Enabled) return;
        PerfCounters.ElemProjectilesCreated++;
        PerfCounters.ElemProjectilesActive++;
        node.TreeExiting += () =>
        {
            PerfCounters.ElemProjectilesActive = Mathf.Max(0, PerfCounters.ElemProjectilesActive - 1);
            if (PerfCounters.Enabled) PerfCounters.ElemProjectilesFreed++;
        };
    }

    protected override void OnTick(double delta)
    {
        var level = Current;
        for (int i = _projs.Count - 1; i >= 0; i--)
        {
            var p = _projs[i];
            bool done;
            if (WeaponId == "elem_fireball")
                done = TickArc(p, delta);
            else
                done = TickStraight(p, delta, level);
            if (!done) continue;
            p.Node.QueueFree();
            _projs.RemoveAt(i);
        }
    }

    /// Парабола огненного шара; true — приземлился и взорвался.
    private bool TickArc(Proj p, double delta)
    {
        p.Elapsed += (float)delta;
        float t = p.Elapsed / p.FlightSec;
        if (t >= 1f)
        {
            Explode(p.To);
            return true;
        }
        Vector3 pos = p.From.Lerp(p.To, t);
        pos.Y += Mathf.Sin(t * Mathf.Pi) * ArcHeight;
        p.Node.GlobalPosition = pos;
        return false;
    }

    /// Прямолётные сферы; true — время жизни вышло.
    private bool TickStraight(Proj p, double delta, WeaponLevelData level)
    {
        p.LifeLeft -= (float)delta;
        float step = Mathf.Max(level.ProjectileSpeed, 0.1f) * (float)delta;
        p.Node.GlobalPosition += p.Dir * step;

        if (WeaponId == "elem_fire_orb")
        {
            foreach (var enemy in GameManager.Instance.Enemies)
            {
                if (!GodotObject.IsInstanceValid(enemy) || enemy.IsDead) continue;
                if (p.Hit.Contains(enemy)) continue;
                if (enemy.GlobalPosition.DistanceSquaredTo(p.Node.GlobalPosition)
                    > OrbTouchDist * OrbTouchDist) continue;
                p.Hit.Add(enemy);
                DealDamage(enemy, level.Damage);
                Fx.Flash(this, enemy.GlobalPosition, Config.Tint, 0.5f, 0.1f);
            }
        }
        else // ball lightning: периодические разряды вокруг шара
        {
            p.ZapLeft -= (float)delta;
            if (p.ZapLeft <= 0f)
            {
                p.ZapLeft = level.TickInterval > 0f ? level.TickInterval : ZapTickSec;
                float zapRadius = Mathf.Max(level.AreaRadius * AreaScale(), 0.5f);
                float rSq = zapRadius * zapRadius;
                bool any = false;
                foreach (var enemy in GameManager.Instance.Enemies)
                {
                    if (!GodotObject.IsInstanceValid(enemy) || enemy.IsDead) continue;
                    if (enemy.GlobalPosition.DistanceSquaredTo(p.Node.GlobalPosition) > rSq) continue;
                    any = true;
                    DealDamage(enemy, level.Damage);
                }
                if (any)
                    Fx.Flash(this, p.Node.GlobalPosition,
                        new Color(0.7f, 0.85f, 1f), 1.2f, 0.15f);
            }
        }
        return p.LifeLeft <= 0f;
    }

    /// Взрыв огненного шара: урон всем в радиусе (поджог — из конфига
    /// уровня, вешается через DealDamage).
    private void Explode(Vector3 pos)
    {
        var level = Current;
        float radius = Mathf.Max(level.AreaRadius * AreaScale() * ExplosionRadiusMult(), 0.5f);
        float rSq = radius * radius;
        foreach (var enemy in GameManager.Instance.Enemies)
        {
            if (!GodotObject.IsInstanceValid(enemy) || enemy.IsDead) continue;
            Vector3 to = enemy.GlobalPosition - pos;
            to.Y = 0f;
            if (to.LengthSquared() > rSq) continue;
            DealDamage(enemy, level.Damage);
        }
        Fx.Explosion(this, pos, radius, Config.Tint, life: 0.35f, withLight: false);
    }
}
