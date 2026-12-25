using Godot;
using System.Collections.Generic;
using SuperheroSurvivors.Combat;

/// Авто-оружие: зона (кислота/яд), появляющаяся в случайной точке
/// вокруг героя. Постановка — по кулдауну базы, урон тикает раз в
/// TickInterval, зона живёт Lifetime секунд. Радиус зоны — AreaRadius
/// конфига (базовый префаб — 3 м), дальность постановки — AttackRange.
public partial class SpiritWater : AutoWeapon
{
    /// Базовый радиус зоны в префабе: шейп 1.0 × масштаб корня 3.
    private const float BaseZoneRadius = 3f;

    [Export]
    public PackedScene ZonePrefab;

    private readonly List<Enemy> _enemiesInZone = new();
    private Timer _damageCooldown;
    private float _zoneScale = 1f;

    public override void _Ready()
    {
        base._Ready();
        _damageCooldown = GetNode<Timer>("DamageCooldown");
        _damageCooldown.Timeout += OnDamageTick;
        _damageCooldown.Start();
        ApplyLevelParams();
    }

    protected override void OnAttackReady()
    {
        _enemiesInZone.Clear();
        var zone = ZonePrefab.Instantiate<Area3D>();
        zone.BodyEntered += OnBodyEntered;
        zone.BodyExited += OnBodyExited;
        GetTree().CurrentScene.AddChild(zone);
        zone.GlobalPosition = GameManager.Instance.GetRandomPosAroundPlayer(Current.AttackRange)
                              + new Vector3(0, 0.1f, 0);
        zone.Scale = Vector3.One * _zoneScale;
        DespawnAfter(zone, Current.Lifetime);
    }

    protected override void OnLeveledUp() => ApplyLevelParams();

    private void ApplyLevelParams()
    {
        _zoneScale = Mathf.Max(Current.AreaRadius * AreaScale(), 0.01f) / BaseZoneRadius;
        if (_damageCooldown != null)
            _damageCooldown.WaitTime = Mathf.Max(Current.TickInterval, 0.05f);
    }

    private void OnDamageTick()
    {
        for (int i = _enemiesInZone.Count - 1; i >= 0; i--)
        {
            if (!GodotObject.IsInstanceValid(_enemiesInZone[i]))
            {
                _enemiesInZone.RemoveAt(i);
                continue;
            }
            DealDamage(_enemiesInZone[i], Current.Damage);
        }
    }

    private void OnBodyEntered(Node3D body)
    {
        if (body is Enemy enemy && !_enemiesInZone.Contains(enemy))
            _enemiesInZone.Add(enemy);
    }

    private void OnBodyExited(Node3D body)
    {
        if (body is Enemy enemy)
            _enemiesInZone.Remove(enemy);
    }

    private async void DespawnAfter(Area3D zone, float seconds)
    {
        await ToSignal(GetTree().CreateTimer(seconds), SceneTreeTimer.SignalName.Timeout);
        if (GodotObject.IsInstanceValid(zone)) zone.QueueFree();
    }
}
