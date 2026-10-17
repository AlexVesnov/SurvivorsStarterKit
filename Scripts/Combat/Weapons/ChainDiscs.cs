using Godot;
using System.Collections.Generic;
using SuperheroSurvivors.Combat;
using SuperheroSurvivors.Core;

/// Авто-оружие (M9.1в-2, «Цепные диски» — бывшие цепные мечи): магнитные
/// диски выпускаются в сторону врага, пролетают сквозь всех на
/// эффективную дальность и возвращаются к герою, нанося урон в обе
/// стороны (каждый враг может получить два попадания: туда и обратно).
/// Грейд-эффект DiscReturn (4в): фиолетовый — +Param1 диск назад,
/// оранжевый — диски постоянно летают вокруг героя (контактный урон).
/// Диски строятся из кода (меш + хитбокс-Area3D), префаб не нужен.
public partial class ChainDiscs : AutoWeapon
{
    /// Брошенный диск: летит от героя сквозь врагов, возвращается.
    private class ThrownDisc
    {
        public Node3D Node;
        public Vector3 Dir;
        public float Traveled;   // путь «туда» — для разворота на дальности
        public float Age;        // суммарное время жизни — кап из Lifetime
        public bool Returning;
        public readonly HashSet<Enemy> HitOut = new();
        public readonly HashSet<Enemy> HitBack = new();
    }

    /// Радиус поражения диска (хитбокс-цилиндр).
    private const float DiscRadius = 0.6f;
    /// Высота полёта диска.
    private const float DiscHeight = 0.6f;
    /// На этом расстоянии до героя вернувшийся диск поглощается.
    private const float CatchDistance = 0.8f;

    private readonly List<ThrownDisc> _thrown = new();
    private readonly List<Node3D> _orbit = new();
    private bool _orbitMode;

    protected override void OnTick(double delta)
    {
        // Переключение режима орбит — при покупке мастер-апа оружие
        // пересоздаётся на следующем уровне, но проверка дешёвая и
        // закрывает и случай смены грейда без пересоздания.
        bool wantOrbit = HasGradeEffect(WeaponGradeEffect.DiscReturn) && GradeEffectEnhanced;
        if (wantOrbit && !_orbitMode) EnterOrbitMode();
        else if (!wantOrbit && _orbitMode) ExitOrbitMode();

        if (_orbitMode)
        {
            RotateY((float)delta * Current.OrbitSpeed);
            return;
        }

        TickThrown(delta);
    }

    protected override void OnAttackReady()
    {
        if (_orbitMode) return; // орбиты — постоянный эффект, кулдаун не нужен

        var target = FindTarget();
        if (target == null) return;

        Vector3 dir = target.GlobalPosition - GlobalPosition;
        dir.Y = 0;
        dir = dir.LengthSquared() > 0.0001f ? dir.Normalized() : Vector3.Forward;

        LaunchDisc(dir);

        // Фиолетовый грейд: доп. диск — назад, сквозь тех, кто за спиной.
        if (HasGradeEffect(WeaponGradeEffect.DiscReturn))
        {
            int extra = (int)Config.GradeEffectParam1;
            for (int i = 0; i < extra; i++)
                LaunchDisc(-dir);
        }
    }

    private void TickThrown(double delta)
    {
        var level = Current;
        float speed = Mathf.Max(level.ProjectileSpeed, 0.1f);
        float range = EffectiveRange();
        float lifeCap = Mathf.Max(level.Lifetime, 0.1f);

        for (int i = _thrown.Count - 1; i >= 0; i--)
        {
            var disc = _thrown[i];
            disc.Age += (float)delta;
            float step = speed * (float)delta;

            if (disc.Age >= lifeCap)
            {
                disc.Node.QueueFree();
                _thrown.RemoveAt(i);
                continue;
            }

            if (!disc.Returning)
            {
                disc.Traveled += step;
                if (disc.Traveled >= range) disc.Returning = true;
            }
            else
            {
                // Возврат: курс — на героя, поглощение вблизи.
                Vector3 toOwner = GlobalPosition - disc.Node.GlobalPosition;
                toOwner.Y = 0;
                if (toOwner.Length() <= CatchDistance)
                {
                    disc.Node.QueueFree();
                    _thrown.RemoveAt(i);
                    continue;
                }
                disc.Dir = toOwner.Normalized();
            }

            disc.Node.GlobalPosition += disc.Dir * step;
            disc.Node.RotateY((float)delta * 12f);
        }
    }

    private void LaunchDisc(Vector3 dir)
    {
        var node = CreateDiscNode();
        GetTree().CurrentScene.AddChild(node);
        node.GlobalPosition = GlobalPosition + new Vector3(0, DiscHeight, 0);
        _thrown.Add(new ThrownDisc { Node = node, Dir = dir });
    }

    private Node3D CreateDiscNode()
    {
        var root = new Node3D();
        var mesh = new MeshInstance3D
        {
            Mesh = new CylinderMesh
            {
                TopRadius = DiscRadius,
                BottomRadius = DiscRadius,
                Height = 0.08f,
            },
            MaterialOverride = new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                AlbedoColor = Config != null ? Config.Tint : new Color(0.8f, 0.8f, 0.85f),
                EmissionEnabled = true,
                Emission = Config != null ? Config.Tint : new Color(0.8f, 0.8f, 0.85f),
            },
        };
        root.AddChild(mesh);

        var hitBox = new Area3D
        {
            Name = "HitBox",
            CollisionLayer = 4,  // снаряды
            CollisionMask = 2,   // враги
        };
        var shape = new CollisionShape3D
        {
            Shape = new CylinderShape3D
            {
                Radius = DiscRadius,
                Height = 1.0f,
            },
        };
        hitBox.AddChild(shape);
        root.AddChild(hitBox);
        hitBox.BodyEntered += body => OnDiscHit(root, body);
        return root;
    }    private void OnDiscHit(Node3D node, Node body)
    {
        if (body is not Enemy enemy) return;
        var disc = FindDisc(node);
        if (disc == null) return;

        // Урон в каждую сторону — разовый на врага: туда (HitOut),
        // обратно (HitBack).
        var phaseSet = disc.Returning ? disc.HitBack : disc.HitOut;
        if (!phaseSet.Add(enemy)) return;
        DealDamage(enemy, Current.Damage);
    }

    private ThrownDisc FindDisc(Node3D node)
    {
        foreach (var disc in _thrown)
            if (disc.Node == node) return disc;
        return null;
    }

    // --- Режим орбит (оранжевый грейд) ---

    private void EnterOrbitMode()
    {
        _orbitMode = true;
        foreach (var disc in _thrown) disc.Node.QueueFree();
        _thrown.Clear();
        RebuildOrbit();
    }

    private void ExitOrbitMode()
    {
        _orbitMode = false;
        foreach (var node in _orbit) node.QueueFree();
        _orbit.Clear();
    }

    protected override void OnLeveledUp()
    {
        if (_orbitMode) RebuildOrbit();
    }

    private void RebuildOrbit()
    {
        while (_orbit.Count < Current.Amount)
        {
            var node = CreateDiscNode();
            node.GetNode<Area3D>("HitBox").BodyEntered += body =>
            {
                if (body is Enemy enemy) DealDamage(enemy, Current.Damage);
            };
            AddChild(node);
            _orbit.Add(node);
        }
        while (_orbit.Count > Current.Amount)
        {
            _orbit[_orbit.Count - 1].QueueFree();
            _orbit.RemoveAt(_orbit.Count - 1);
        }
        RepositionOrbit();
    }

    private void RepositionOrbit()
    {
        if (_orbit.Count == 0) return;
        float distance = Mathf.Max(Current.AreaRadius * AreaScale(), 0.1f);
        Vector3 basePosition = new(distance, DiscHeight, 0);
        for (int i = 0; i < _orbit.Count; i++)
        {
            float axis = Mathf.Lerp(0, 360, (float)i / _orbit.Count);
            Basis basis = new(new Vector3(0, 1, 0), Mathf.DegToRad(axis));
            _orbit[i].Position = basis * basePosition;
        }
    }
}
