using Godot;
using SuperheroSurvivors.Combat;
using SuperheroSurvivors.Core;
using SuperheroSurvivors.Diagnostics;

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
    /// 3D-модель снаряда (18.12, граната demolition): нода "Model" с GLB.
    /// Если есть — шар-заглушка прячется, материал НЕ перекрашивается
    /// (текстуры модели), модель кувыркается в полёте. Хвост частиц — как был.
    private Node3D _model;

    /// Граната (Подрывник, матрица 20.12): FuseSec > 0 — снаряд взрывается
    /// по фитилю (не по касанию), нанося урон в радиусе ExplosionRadiusMeters
    /// (попадание в героя тоже подрывает). 0/0 = классический снаряд,
    /// урон при контакте.
    [Export] public float FuseSec { get; set; } = 0f;
    [Export] public float ExplosionRadiusMeters { get; set; } = 0f;
    private float _fuseLeft;
    private EnemyTelegraph _impactTelegraph;

    public override void _Ready()
    {
        _mesh = GetNode<MeshInstance3D>("MeshInstance3D");
        _trail = GetNode<GpuParticles3D>("GPUParticles3D");
        _model = GetNodeOrNull<Node3D>("Model");
        if (_model != null)
            _mesh.Visible = false;
        BodyEntered += OnBodyEntered;
    }

    /// Задаёт направление/урон/цвет. Отдельным методом, а не [Export] —
    /// параметры известны только в момент выстрела (урон врага со скейлом).
    public void Launch(Vector3 velocity, float damage, Color color)
    {
        ClearImpactTelegraph();
        _velocity = velocity;
        _damage = damage;
        _lifeLeft = 4f; // полёт ~44 м при 11 м/с — с запасом за зону стрельбы
        _fuseLeft = FuseSec;
        // Сброс состояния прошлой жизни (пул): рейкаст блока объектов
        // не должен стартовать от точки гашения предыдущего выпуска.
        _prevPos = default;
        _hasPrev = false;

        if (_model == null)
        {
            var material = new StandardMaterial3D
            {
                AlbedoColor = color,
                EmissionEnabled = true,
                Emission = color,
                EmissionEnergyMultiplier = 2.6f, // явная светимость даже на яркой арене
            };
            _mesh.SetSurfaceOverrideMaterial(0, material);
        }
        // Хвост: GpuParticles3D (Node3D) не имеет Modulate — тоним копией
        // материала draw-pass (дублируем и меш — sub-resource общий).
        var trailMesh = (SphereMesh)_trail.DrawPass1.Duplicate();
        var trailMaterial = (StandardMaterial3D)trailMesh.Material.Duplicate();
        trailMaterial.AlbedoColor = color;
        trailMaterial.Emission = color;
        trailMesh.Material = trailMaterial;
        _trail.DrawPass1 = trailMesh;

        if (FuseSec > 0f && ExplosionRadiusMeters > 0f)
        {
            // Граната летит прямо с постоянной скоростью: зона взрыва заранее
            // показывает фактическую точку сгорания фитиля, а не старую позицию героя.
            Vector3 impact = GlobalPosition + velocity * FuseSec;
            _impactTelegraph = EnemyTelegraph.Disk(GetTree().CurrentScene ?? (Node)GetTree().Root,
                impact, ExplosionRadiusMeters, FuseSec, new Color(color.R, color.G, color.B, 0.28f));
        }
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
            if (PerfCounters.Enabled) PerfCounters.Raycasts++;
            var hit = GetWorld3D().DirectSpaceState.IntersectRay(query);
            if (hit.Count > 0)
            {
                ReleaseProjectile();
                return;
            }
        }
        GlobalPosition = newPos;
        _prevPos = newPos;
        _hasPrev = true;
        _model?.RotateObjectLocal(Vector3.Right, -9f * (float)delta); // кувырок гранаты в полёте
        _lifeLeft -= (float)delta;
        if (_fuseLeft > 0f)
        {
            _fuseLeft -= (float)delta;
            if (_fuseLeft <= 0f) { Explode(); return; }
        }
        var p = GlobalPosition;
        if (_lifeLeft <= 0f || Mathf.Abs(p.X) > 95f || Mathf.Abs(p.Z) > 95f)
            ReleaseProjectile();
    }

    /// Взрыв гранаты: урон в радиусе (герой в радиусе — получает урон).
    /// Визуал взрыва — отдельным этапом (пока читается по урону/звуку позже).
    private void Explode()
    {
        if (ExplosionRadiusMeters > 0f)
        {
            var gm = GetNodeOrNull<GameManager>("/root/GameManager");
            var player = gm?.Player;
            if (player != null && GodotObject.IsInstanceValid(player))
            {
                float d = (player.GlobalPosition - GlobalPosition).Length();
                if (d <= ExplosionRadiusMeters + 0.5f) // +радиус тела героя
                    player.TakeDamages(DamageInfo.Auto("enemy_grenade", _damage, DamageType.Fire));
            }
        }
        ReleaseProjectile();
    }

    private void OnBodyEntered(Node body)
    {
        if (body is not Player player) return;
        if (FuseSec > 0f || ExplosionRadiusMeters > 0f) { Explode(); return; }
        player.TakeDamages(DamageInfo.Auto("enemy_projectile", _damage, DamageType.Kinetic));
        ReleaseProjectile();
    }

    private void ReleaseProjectile()
    {
        // Ранний подрыв/стена обязаны убрать круг: иначе после исчезновения
        // гранаты на полу остаётся ложное обещание взрыва.
        ClearImpactTelegraph();
        ProjectilePool.Release(this);
    }

    private void ClearImpactTelegraph()
    {
        if (GodotObject.IsInstanceValid(_impactTelegraph)) _impactTelegraph.QueueFree();
        _impactTelegraph = null;
    }
}
