using Godot;
using System.Collections.Generic;
using SuperheroSurvivors.Combat;
using SuperheroSurvivors.Core;
using SuperheroSurvivors.Players;

/// Авто-оружие (M9.1в-2, «Цепные диски» — бывшие цепные мечи): магнитные
/// диски выпускаются в сторону врага, пролетают сквозь всех на
/// эффективную дальность и возвращаются к герою, нанося урон в обе
/// стороны (каждый враг может получить два попадания: туда и обратно).
/// Грейд-эффект DiscReturn: +Param1 диск назад. Постоянная орбита —
/// самостоятельный эффект десятого улучшения, не отдельный грейд.
/// Диски строятся из кода (меш + хитбокс-Area3D), префаб не нужен.
public partial class ChainDiscs : AutoWeapon
{
    /// Брошенный диск: летит от героя сквозь врагов, возвращается.
    /// Снаряд — отдельный узел; висящий на оружии диск на время
    /// полёта скрывается (UpdateHangingDisc) и появляется при возврате.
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

    /// Радиус поражения диска (хитбокс-цилиндр) — из AreaRadius уровня
    /// (оружие-v2): ширина поражения диска в полёте, растёт апами.
    private float DiscHitRadius => Mathf.Max(Current.AreaRadius * AreaScale(), 0.1f);
    /// Высота полёта диска.
    private const float DiscHeight = 0.6f;
    /// На этом расстоянии до героя вернувшийся диск поглощается.
    private const float CatchDistance = 0.8f;

    private readonly List<ThrownDisc> _thrown = new();
    private readonly List<Node3D> _orbit = new();
    private bool _orbitMode;
    /// Диск, висящий на модели оружия: скрыт, пока наш снаряд в полёте.
    private Node3D _hangingDisc;

    protected override void OnTick(double delta)
    {
        // Переключение режима орбит — при покупке мастер-апа оружие
        // пересоздаётся на следующем уровне, но проверка дешёвая и
        // закрывает и случай смены грейда без пересоздания.
        // Орбита — эффект 10-го улучшения из оружие-v2, а не удалённого
        // оранжевого грейда. Грейд DiscReturn отдельно добавляет диск назад.
        bool wantOrbit = Level >= WeaponProgressionSchema.MaxLevel;
        if (wantOrbit && !_orbitMode) EnterOrbitMode();
        else if (!wantOrbit && _orbitMode) ExitOrbitMode();

        // Висящий диск виден, только когда наши снаряды не в полёте
        // (в орбит-режиме диски постоянно летают вокруг — тоже скрыт).
        UpdateHangingDisc(!_orbitMode && _thrown.Count == 0);

        if (_orbitMode)
        {
            RotateY((float)delta * Current.OrbitSpeed);
            return;
        }

        TickThrown(delta);
    }

    /// Лениво находим диск на модели оружия и держим его видимость
    /// в соответствии с состоянием полёта снарядов.
    private void UpdateHangingDisc(bool visible)
    {
        if (_hangingDisc == null || !GodotObject.IsInstanceValid(_hangingDisc))
        {
            var wv = Owner?.GetNodeOrNull<WeaponVisuals>("WeaponVisuals");
            _hangingDisc = wv?.FindDisc(Side());
            if (_hangingDisc == null) return;
        }
        _hangingDisc.Visible = visible;
    }

    private string Side() => SlotInstance == 1 ? "L" : "R";

    protected override void OnAttackReady()
    {
        if (_orbitMode) return; // орбиты — постоянный эффект, кулдаун не нужен

        var target = FindTarget();
        if (target == null) return;

        Vector3 dir = target.GlobalPosition - GlobalPosition;
        dir.Y = 0;
        dir = dir.LengthSquared() > 0.0001f ? dir.Normalized() : Vector3.Forward;

        // Amount — боевое число дисков веером; у орбиты оно задаёт число
        // постоянных дисков. Небольшой симметричный разворот не даёт всем
        // снарядам занять одну линию и независимо повторить одни попадания.
        for (int i = 0; i < Current.Amount; i++)
        {
            float offset = (i - (Current.Amount - 1) * 0.5f) * 10f;
            LaunchDisc(dir.Rotated(Vector3.Up, Mathf.DegToRad(offset)));
        }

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
        // Кап жизни: диск летит туда-обратно (2 × дальность) + запас —
        // вычисляемый FlightLifetime ×2, фиксированный Lifetime из данных
        // раньше обрезал возврат (оружие-v2).
        float lifeCap = Mathf.Max(FlightLifetime(level) * 2f, 0.1f);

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
            // Вращение вокруг МИРОВОЙ вертикали: плоскость диска (она
            // горизонтальна) при этом не наклоняется, диск просто крутится
            // как фрисби. Локальный RotateY наклонял бы его вместе с осью.
            disc.Node.GlobalRotate(Vector3.Up, (float)delta * 12f);
        }
    }

    private void LaunchDisc(Vector3 dir)
    {
        var node = CreateDiscNode();
        GetTree().CurrentScene.AddChild(node);
        // Старт — с дульного среза модуля; высота полёта — прежняя.
        Vector3 start = MuzzleWorldPosition();
        start.Y = DiscHeight;
        node.GlobalPosition = start;
        _thrown.Add(new ThrownDisc { Node = node, Dir = dir });
    }

    /// Хитбокс-цилиндр диска (общий для брошенных и орбитальных).
    private Area3D CreateHitBox()
    {
        var hitBox = new Area3D
        {
            Name = "HitBox",
            CollisionLayer = 4,  // снаряды
            CollisionMask = 2,   // враги
        };
        hitBox.AddChild(new CollisionShape3D
        {
            Shape = new CylinderShape3D
            {
                Radius = DiscHitRadius,
                Height = 1.0f,
            },
        });
        return hitBox;
    }

    private Node3D CreateDiscNode()
    {
        var root = new Node3D();
        // Визуал: модель из конфига (wpn_chain_blades_disc.glb), фолбэк —
        // цилиндр. Висящий на оружии диск — отдельный узел: он скрывается
        // на время полёта снаряда (UpdateHangingDisc), но сам не летит.
        PackedScene modelScene = null;
        if (Config != null && !string.IsNullOrEmpty(Config.ProjectileModelPath))
            modelScene = VfxResourceCache.PackedScene(Config.ProjectileModelPath);
        if (modelScene != null)
        {
            var inst = modelScene.Instantiate<Node3D>();
            // Диск ложим горизонтально: локальная ось Z модели — ось
            // вращения, она должна смотреть вверх (поворот −90° по X).
            // В полёте узел крутится вокруг мировой вертикали (TickThrown).
            inst.RotationDegrees = new Vector3(-90f, 0f, 0f);
            root.AddChild(inst);
        }
        else
        {
            root.AddChild(new MeshInstance3D
            {
                Mesh = new CylinderMesh
                {
                    TopRadius = DiscHitRadius,
                    BottomRadius = DiscHitRadius,
                    Height = 0.08f,
                },
                MaterialOverride = new StandardMaterial3D
                {
                    ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                    AlbedoColor = Config != null ? Config.Tint : new Color(0.8f, 0.8f, 0.85f),
                    EmissionEnabled = true,
                    Emission = Config != null ? Config.Tint : new Color(0.8f, 0.8f, 0.85f),
                },
            });
        }

        var hitBox = CreateHitBox();
        root.AddChild(hitBox);
        hitBox.BodyEntered += body => OnDiscHit(root, body);
        return root;
    }

    private void OnDiscHit(Node3D node, Node body)
    {
        if (body is not Enemy enemy) return;
        var disc = FindDisc(node);
        if (disc == null) return;

        // Урон в каждую сторону — разовый на врага: туда (HitOut),
        // обратно (HitBack).
        var phaseSet = disc.Returning ? disc.HitBack : disc.HitOut;
        // Pierce — максимум дополнительных целей на каждом направлении.
        // Диск по-прежнему визуально пролетает сквозь всех, но урон получают
        // только первые Pierce + 1 уникальных врагов на фазу полёта.
        if (phaseSet.Count >= TotalPierce + 1 || !phaseSet.Add(enemy)) return;
        DealDamage(enemy, Current.Damage);
    }

    private ThrownDisc FindDisc(Node3D node)
    {
        foreach (var disc in _thrown)
            if (disc.Node == node) return disc;
        return null;
    }

    // --- Режим орбит (десятое улучшение) ---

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
        // Орбита: диски крутятся на дальности атаки
        // оружия (оружие-v2) — раньше радиус брался из AreaRadius, который
        // теперь ширина поражения диска.
        float distance = Mathf.Max(EffectiveRange(), 0.1f);
        Vector3 basePosition = new(distance, DiscHeight, 0);
        for (int i = 0; i < _orbit.Count; i++)
        {
            float axis = Mathf.Lerp(0, 360, (float)i / _orbit.Count);
            Basis basis = new(new Vector3(0, 1, 0), Mathf.DegToRad(axis));
            _orbit[i].Position = basis * basePosition;
        }
    }
}
