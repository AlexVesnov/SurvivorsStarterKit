using Godot;
using SuperheroSurvivors.Combat;
using SuperheroSurvivors.Core;

namespace SuperheroSurvivors.Enemies;

/// Снаряд лучника/мага — ответ на «невидимый урон» плейтеста 12.10.
/// Яркий светящийся шар с хвостом частиц, крупнее пуль героя: полёт
/// снаряда читается за метры. Скорость задаёт стрелок (ниже бега героя
/// 9 м/с) — уклонение бегом честное. Полёт по коду (Area3D, физики нет),
/// смерть: попадание в героя / конец жизни / вылет за арену.
/// Пулинг (этап C): переиспользуется через ProjectilePool, смерть —
/// возврат в пул, а не QueueFree (снаряд снимается с дерева и «замирает»).
public partial class EnemyProjectile : Area3D
{
    private Vector3 _velocity;
    private float _damage;
    private float _lifeLeft;
    private MeshInstance3D _mesh;
    private GpuParticles3D _trail;
    private Vector3 _prevPos;
    private bool _hasPrev;

    public override void _Ready()
    {
        _mesh = GetNode<MeshInstance3D>("MeshInstance3D");
        _trail = GetNode<GpuParticles3D>("GPUParticles3D");
        BodyEntered += OnBodyEntered;
    }

    /// Задаёт направление/урон/цвет. Отдельным методом, а не [Export] —
    /// параметры известны только в момент выстрела (урон врага со скейлом).
    public void Launch(Vector3 velocity, float damage, Color color)
    {
        _velocity = velocity;
        _damage = damage;
        _lifeLeft = 4f; // полёт ~44 м при 11 м/с — с запасом за зону стрельбы
        // Сброс состояния прошлой жизни (пул): рейкаст блока объектов
        // не должен стартовать от точки гашения предыдущего выпуска.
        _prevPos = default;
        _hasPrev = false;

        var material = new StandardMaterial3D
        {
            AlbedoColor = color,
            EmissionEnabled = true,
            Emission = color,
            EmissionEnergyMultiplier = 2.6f, // явная светимость даже на яркой арене
        };
        _mesh.SetSurfaceOverrideMaterial(0, material);
        // Хвост: GpuParticles3D (Node3D) не имеет Modulate — тоним копией
        // материала draw-pass (дублируем и меш — sub-resource общий).
        var trailMesh = (SphereMesh)_trail.DrawPass1.Duplicate();
        var trailMaterial = (StandardMaterial3D)trailMesh.Material.Duplicate();
        trailMaterial.AlbedoColor = color;
        trailMaterial.Emission = color;
        trailMesh.Material = trailMaterial;
        _trail.DrawPass1 = trailMesh;
    }

    public override void _PhysicsProcess(double delta)
    {
        var newPos = GlobalPosition + _velocity * (float)delta;
        // Блок высокими объектами (блок снарядов 22.11): тот же слой 5,
        // что и пули героя. Остановка и низкие объекты пробиваются.
        if (_hasPrev)
        {
            var query = PhysicsRayQueryParameters3D.Create(_prevPos, newPos, 16);
            query.CollideWithAreas = false;
            var hit = GetWorld3D().DirectSpaceState.IntersectRay(query);
            if (hit.Count > 0)
            {
                ProjectilePool.Release(this);
                return;
            }
        }
        GlobalPosition = newPos;
        _prevPos = newPos;
        _hasPrev = true;
        _lifeLeft -= (float)delta;
        var p = GlobalPosition;
        if (_lifeLeft <= 0f || Mathf.Abs(p.X) > 95f || Mathf.Abs(p.Z) > 95f)
            ProjectilePool.Release(this);
    }

    private void OnBodyEntered(Node body)
    {
        if (body is not Player player) return;
        player.TakeDamages(DamageInfo.Auto("enemy_projectile", _damage, DamageType.Kinetic));
        ProjectilePool.Release(this);
    }
}
