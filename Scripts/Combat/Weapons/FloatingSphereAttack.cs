using Godot;
using System.Collections.Generic;
using System.Linq;
using SuperheroSurvivors.Combat;

/// Авто-оружие: сферы, вращающиеся вокруг героя. Активны постоянно
/// (кулдаун не используется), урон по касанию. Amount — число сфер,
/// OrbitSpeed и AreaRadius (дистанция орбиты) — из конфига уровня.
public partial class FloatingSphereAttack : AutoWeapon
{
    [Export]
    public PackedScene SpherePrefab;

    private readonly List<Area3D> _spheres = new();

    public override void _Ready()
    {
        base._Ready();
        for (int i = 0; i < Current.Amount; i++)
            AddSphere();
    }

    protected override void OnTick(double delta)
    {
        RotateY((float)delta * Current.OrbitSpeed);
    }

    protected override void OnAttackReady() { } // постоянный эффект, кулдауна нет

    protected override void OnLeveledUp()
    {
        while (_spheres.Count < Current.Amount)
            AddSphere();
        RepositionSpheres();
    }

    private void AddSphere()
    {
        Area3D area = SpherePrefab.Instantiate<Area3D>();
        area.BodyEntered += OnBodyEntered;
        AddChild(area);
        _spheres.Add(area);
        RepositionSpheres();
    }

    private void OnBodyEntered(Node body)
    {
        if (body is Enemy enemy) DealDamage(enemy, Current.Damage);
    }

    private void RepositionSpheres()
    {
        if (_spheres.Count == 0) return;
        float distance = Mathf.Max(Current.AreaRadius * AreaScale(), 0.1f);
        Vector3 basePosition = new(distance, 0.3f, 0);
        for (int i = 0; i < _spheres.Count; i++)
        {
            float axis = Mathf.Lerp(0, 360, (float)i / _spheres.Count);
            Basis basis = new(new Vector3(0, 1, 0), Mathf.DegToRad(axis));
            _spheres[i].Position = basis * basePosition;
        }
    }
}
