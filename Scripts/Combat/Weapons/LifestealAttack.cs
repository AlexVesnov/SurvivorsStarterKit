using Godot;
using SuperheroSurvivors.Combat;

/// Авто-оружие: раз в кулдаун бьёт всех врагов в зоне вокруг героя.
/// Лечение — через базовый LifestealPercent конфига (у этого оружия 1.0,
/// то есть лечит на весь нанесённый урон). Радиус зоны — AreaRadius
/// конфига, масштабируется AreaScale героя.
public partial class LifestealAttack : AutoWeapon
{
    private Area3D _area;
    private CollisionShape3D _shape;

    public override void _Ready()
    {
        base._Ready();
        _area = GetNode<Area3D>("Area3D");
        _shape = GetNode<CollisionShape3D>("Area3D/CollisionShape3D");
        // GlobalScale корректен только внутри дерева — откладываем.
        Callable.From(ApplyRadius).CallDeferred();
    }

    protected override void OnAttackReady()
    {
        if (!_area.HasOverlappingBodies()) return;
        foreach (var body in _area.GetOverlappingBodies())
        {
            if (body is Enemy enemy)
                DealDamage(enemy, Current.Damage);
        }
    }

    protected override void OnLeveledUp() => ApplyRadius();

    private void ApplyRadius()
    {
        if (_shape.Shape is not SphereShape3D sphere) return;
        float target = Mathf.Max(Current.AreaRadius * AreaScale(), 0.01f);
        float currentWorld = sphere.Radius * _shape.GlobalTransform.Basis.Scale.X;
        _shape.Scale *= target / Mathf.Max(currentWorld, 0.001f);
    }
}
