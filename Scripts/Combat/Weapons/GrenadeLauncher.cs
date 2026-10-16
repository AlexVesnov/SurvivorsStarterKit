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

    private const float BlastRingSec = 0.25f;

    private readonly List<Grenade> _grenades = new();
    private MeshInstance3D _grenadeVisual;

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
                grenade.Node.QueueFree();
                _grenades.RemoveAt(i);
                continue;
            }

            // Парабола: линейно по XZ, синусоида по Y с пиком PeakY.
            Vector3 pos = grenade.From.Lerp(grenade.To, t);
            pos.Y += Mathf.Sin(t * Mathf.Pi) * grenade.PeakY;
            grenade.Node.GlobalPosition = pos;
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
        var node = (Node3D)_grenadeVisual.Duplicate();
        GetTree().CurrentScene.AddChild(node);
        node.GlobalPosition = GlobalPosition + new Vector3(0, 0.5f, 0);

        _grenades.Add(new Grenade
        {
            Node = node,
            From = node.GlobalPosition,
            To = target.GlobalPosition,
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

            DealDamage(enemy, level.Damage);

            // Отброс от эпицентра (DealDamage толкает от героя — для гранаты
            // правильнее от взрыва, поэтому здесь вручную и Knockback=0 в данных).
            if (level.Knockback > 0f && to.LengthSquared() > 0.0001f)
                enemy.ApplyKnockback(to.Normalized() * level.Knockback);
        }

        FxRibbon.Ring(this, blastPos, radius, 0.3f, Config.Tint, BlastRingSec);
    }

    private MeshInstance3D CreateGrenadeVisual()
    {
        var mesh = new MeshInstance3D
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
        return mesh;
    }
}
