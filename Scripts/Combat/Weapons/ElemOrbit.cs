using Godot;
using System.Collections.Generic;
using SuperheroSurvivors.Combat;
using SuperheroSurvivors.Core;

/// Орбитальные «Единения» Элементалиста (15.12) — модули, вращающиеся
/// вокруг героя (по образцу FloatingSphereAttack). Один класс, режим по
/// WeaponId:
/// — elem_ice_blades «Ледяные клинки» (спина): Amount клинков (AreaRadius
///   = дистанция орбиты) крутятся вокруг героя и ранят по касанию
///   (Area3D на каждом клинке);
/// — elem_stone_fist «Каменный кулак» (плечо): один кулак на орбите;
///   раз в кулдаун бьёт ближайшего к кулаку врага (малый AoE вокруг
///   цели — AreaRadius × 0.5).
/// Модель — Config.ModelPath (GLB); фолбэк — светящаяся сфера/кулак
/// в цвете Tint. Посадку модели (поворот/масштаб) подгоняет владелец
/// в калибровочной сцене — числа переносятся в OrbitModelCalib.
public partial class ElemOrbit : AutoWeapon
{
    /// Высота орбиты ледяных клинков.
    private const float BladesHeight = 0.8f;
    /// Высота орбиты каменного кулака.
    private const float FistHeight = 1.0f;
    /// Радиус касания клинка (физическая область).
    private const float BladeTouchRadius = 0.7f;
    /// Дистанция захвата цели кулаком от самого кулака.
    private const float FistReach = 3.0f;
    /// Дефолтная дистанция орбиты, если AreaRadius в данных 0.
    private const float DefaultOrbitRadius = 2.3f;

    /// Подгонка модели на орбите (как WeaponVisuals.Calibration):
    /// ключ — WeaponId, пусто — тождественный трансформ. Источник истины —
    /// калибровочная сцена Элементалиста (гизмо).
    private static readonly Dictionary<string, Transform3D> OrbitModelCalib = new()
    {
        // ["elem_stone_fist"] = new Transform3D(Basis.Identity, Vector3.Zero),
        // ["elem_ice_blades"] = new Transform3D(Basis.Identity, Vector3.Zero),
    };

    private readonly List<Area3D> _orbitals = new();
    private float _angle;

    public override void _Ready()
    {
        base._Ready();
        int want = WeaponId == "elem_stone_fist" ? 1 : Current.Amount;
        for (int i = 0; i < want; i++)
            AddOrbital();
    }

    public override void _ExitTree()
    {
        foreach (var o in _orbitals)
            o.QueueFree();
        _orbitals.Clear();
    }

    protected override void OnLeveledUp()
    {
        if (WeaponId == "elem_stone_fist") return;
        while (_orbitals.Count < Current.Amount)
            AddOrbital();
        Reposition();
    }

    /// Постоянный эффект: клинки ранят по касанию без кулдауна; кулак
    /// бьёт по своему кулдауну.
    protected override void OnAttackReady()
    {
        if (WeaponId != "elem_stone_fist") return;

        // Ближайший к кулаку враг в пределах досягаемости.
        Area3D fist = _orbitals.Count > 0 ? _orbitals[0] : null;
        if (fist == null) return;
        Enemy best = null;
        float bestSq = FistReach * FistReach;
        foreach (var enemy in GameManager.Instance.Enemies)
        {
            if (!GodotObject.IsInstanceValid(enemy) || enemy.IsDead) continue;
            float dSq = enemy.GlobalPosition.DistanceSquaredTo(fist.GlobalPosition);
            if (dSq > bestSq) continue;
            bestSq = dSq;
            best = enemy;
        }
        if (best == null) return;

        DealDamage(best, Current.Damage);
        float splash = Mathf.Max(Current.AreaRadius * 0.5f * AreaScale(), 0.3f);
        float rSq = splash * splash;
        Vector3 pos = best.GlobalPosition;
        foreach (var enemy in GameManager.Instance.Enemies)
        {
            if (!GodotObject.IsInstanceValid(enemy) || enemy.IsDead || enemy == best) continue;
            Vector3 to = enemy.GlobalPosition - pos;
            to.Y = 0f;
            if (to.LengthSquared() > rSq) continue;
            DealDamage(enemy, Current.Damage * 0.6f);
        }
        Fx.Explosion(this, pos, splash, Config.Tint, life: 0.25f, withLight: false);
    }

    protected override void OnTick(double delta)
    {
        // Орбита: родитель (оружие) — ребёнок игрока, вращаем его локально
        // вокруг своей оси Y — дети-орбитали крутятся вокруг героя.
        float speed = Current.OrbitSpeed > 0f ? Current.OrbitSpeed : 120f;
        _angle += speed * (float)delta;
        Rotation = new Vector3(0f, Mathf.DegToRad(_angle), 0f);
    }

    private void AddOrbital()
    {
        var area = new Area3D { Name = $"Orbital{_orbitals.Count + 1}" };
        var shape = new CollisionShape3D
        {
            Shape = new SphereShape3D { Radius = WeaponId == "elem_stone_fist" ? 0.9f : BladeTouchRadius },
        };
        area.AddChild(shape);
        area.BodyEntered += body =>
        {
            if (WeaponId == "elem_stone_fist") return; // кулак бьёт по кулдауну
            if (body is Enemy enemy) DealDamage(enemy, Current.Damage);
        };
        AddChild(area);

        Node3D model = SpawnModel();
        if (model != null) area.AddChild(model);

        _orbitals.Add(area);
        Reposition();
    }

    private Node3D SpawnModel()
    {
        Node3D model = null;
        if (!string.IsNullOrEmpty(Config.ModelPath))
        {
            var scene = GD.Load<PackedScene>(Config.ModelPath);
            if (scene != null)
                model = scene.Instantiate<Node3D>();
        }
        if (model == null)
        {
            model = new MeshInstance3D
            {
                Mesh = new SphereMesh { Radius = 0.25f, Height = 0.5f },
                MaterialOverride = new StandardMaterial3D
                {
                    ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                    AlbedoColor = Config.Tint,
                    EmissionEnabled = true,
                    Emission = Config.Tint,
                },
            };
        }
        if (OrbitModelCalib.TryGetValue(WeaponId, out var calib))
            model.Transform = calib;
        return model;
    }

    private void Reposition()
    {
        if (_orbitals.Count == 0) return;
        float radius = Mathf.Max(
            (Current.AreaRadius > 0f ? Current.AreaRadius : DefaultOrbitRadius) * AreaScale(), 0.2f);
        float height = WeaponId == "elem_stone_fist" ? FistHeight : BladesHeight;
        for (int i = 0; i < _orbitals.Count; i++)
        {
            float axis = Mathf.Lerp(0f, 360f, (float)i / _orbitals.Count);
            var basis = new Basis(Vector3.Up, Mathf.DegToRad(axis));
            _orbitals[i].Position = basis * new Vector3(radius, height, 0f);
        }
    }
}
