using Godot;
using SuperheroSurvivors.Core;

namespace SuperheroSurvivors.Enemies;

/// Остаточная зона Blaze: при входе герой получает горение на 3 с.
/// Плоский круг — технический gameplay-телеграф, не финальный VFX.
public partial class BurningVoidZone : Node3D
{
    private float _lifeLeft;
    private float _dps;
    private float _burnDurationSec;
    private Enemy _source;

    public static void Spawn(Node parent, Vector3 center, float radius, float lifetimeSec,
        float dps, float burnDurationSec, Enemy source)
    {
        var zone = new BurningVoidZone
        {
            _lifeLeft = Mathf.Max(0.1f, lifetimeSec),
            _dps = Mathf.Max(0f, dps),
            _burnDurationSec = Mathf.Max(0.1f, burnDurationSec),
            _source = source,
        };
        parent.AddChild(zone);
        zone.GlobalPosition = new Vector3(center.X, 0f, center.Z);

        var area = new Area3D { CollisionLayer = 0, CollisionMask = 1, Monitoring = true };
        var shape = new CollisionShape3D
        {
            Shape = new SphereShape3D { Radius = Mathf.Max(0.1f, radius) },
            Position = new Vector3(0f, 0.7f, 0f),
        };
        area.AddChild(shape);
        zone.AddChild(area);
        area.BodyEntered += zone.OnBodyEntered;
        EnemyTelegraph.Disk(zone, zone.GlobalPosition, radius, zone._lifeLeft,
            new Color(0.65f, 0.12f, 0.85f, 0.3f));
    }

    private void OnBodyEntered(Node body)
    {
        if (body is Player player) player.ApplyBurning(_dps, _burnDurationSec, _source);
    }

    public override void _PhysicsProcess(double delta)
    {
        _lifeLeft -= (float)delta;
        if (_lifeLeft <= 0f) QueueFree();
    }
}
