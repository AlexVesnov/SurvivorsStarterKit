using Godot;
using System.Collections.Generic;
using SuperheroSurvivors.Combat;
using SuperheroSurvivors.Core;

namespace SuperheroSurvivors.Players;

/// Визуал экипировки героя — 3D-модули оружия на костях скелета (23.11).
/// Сокет — BoneAttachment3D (дочерний узел Skeleton3D): движок ведёт его
/// за костью после разводки рук (дельта из HeroAnimationController._Process).
/// Раньше сокет копировал позу кости вручную из физ-тика — такое чтение
/// не видит правок позы, сделанных в idle-шаге, и оружие «висело в воздухе»
/// посередине между разведёнными кистями.
/// Калибровка «модель в кости» — локальный трансформ дочерней модели,
/// ключ "id:сторона" (сторона: L/R/B — левая/правая/спина; у рук и плеч
/// стороны калибруются РАЗДЕЛЬНО — анимации несимметричны, зеркала
/// между руками НЕТ).
///
/// ПОДГОНКА ВЖИВУЮ (как с врагами): запустить игру из редактора (F5),
/// купить оружие, в Scene-доке переключиться на «Remote», найти
/// Player → Visual → Armature → Skeleton3D → Socket_<кость> → ScaleComp →
/// модель оружия и править ей Transform/Scale в инспекторе — изменения
/// применяются к запущенной игре сразу (можно ставить игру на паузу).
/// По выходе из игры или по F9 текущие трансформы сбрасываются в
/// res://weapon_calib_dump.json — их переносим в таблицу Calibration ниже.
public partial class WeaponVisuals : Node3D
{
    private struct Calib
    {
        public Vector3 Pos;
        public Vector3 RotDeg;
        public Vector3 Scale;

        public Calib(Vector3 pos, Vector3 rotDeg, Vector3 scale)
        {
            Pos = pos;
            RotDeg = rotDeg;
            Scale = scale;
        }
    }

    /// Калибровка «модель в кости» по ключу "id:сторона". Пусто —
    /// используется DefaultFor(). Источник истины — Tools/calib_loadout.tscn
    /// (подгонка гизмо), переносится 1:1.
    private static readonly Dictionary<string, Calib> Calibration = new()
    {
        // ── Руки (подгонено гизмо 23.11; БАЗОВАЯ ПОЗА — pistol_idle,
        // подтверждено в игре: при ней рассадка модулей лучшая) ──────────
        // ВАЖНО: RotDeg — эйлер YXZ в формате Godot Vector3 (x=Rotation.X,
        // y=Rotation.Y, z=Rotation.Z). Числа ниже прочитаны напрямую из базиса
        // сцены через Basis.get_euler() — не перекладывать из scipy!
        ["grom:L"] = new Calib(
            new Vector3(-0.111381f, -0.140517f, -0.081181f),
            new Vector3(-32.04861f, -95.80743f, 48.54356f),
            new Vector3(0.3f, 0.3f, 0.3f)),
        ["grom:R"] = new Calib(
            new Vector3(0.133009f, -0.141475f, -0.054926f),
            new Vector3(-34.22388f, -37.83885f, 47.16749f),
            new Vector3(0.3f, 0.3f, 0.3f)),
        // ── Мясорубка (подгонено гизмо в сцене, база pistol_idle) ─────────
        ["myasorubka:R"] = new Calib(
            new Vector3(0.063035f, -0.053267f, -0.116917f),
            new Vector3(-49.98189f, 24.59652f, -87.65407f),
            new Vector3(0.35f, 0.35f, 0.35f)),
        ["myasorubka:L"] = new Calib(
            new Vector3(-0.032492f, -0.068444f, -0.146791f),
            new Vector3(-41.54691f, -33.35072f, 107.9206f),
            new Vector3(0.35f, 0.35f, 0.35f)),
        // ── Титановые клинки (на запястьях, масштаб неравномерный: 1/1/1.3) ─
        ["titan_blades:L"] = new Calib(
            new Vector3(-0.209368f, 0.169526f, 0.002141f),
            new Vector3(-50.93253f, -42.35896f, -76.42249f),
            new Vector3(1.0f, 1.0f, 1.3f)),
        ["titan_blades:R"] = new Calib(
            new Vector3(0.127283f, 0.263064f, 0.121289f),
            new Vector3(-51.85723f, 14.87723f, -74.15683f),
            new Vector3(1.0f, 1.0f, 1.3f)),
        // ── Электросабли (на запястьях) ──────────────────────────────────
        ["electro_sabres:L"] = new Calib(
            new Vector3(-0.349275f, 0.05121f, -0.152704f),
            new Vector3(14.42681f, 114.5433f, 65.18535f),
            new Vector3(0.7f, 0.7f, 0.9f)),
        ["electro_sabres:R"] = new Calib(
            new Vector3(0.382054f, 0.08159f, -0.128419f),
            new Vector3(50.09389f, -84.43734f, -28.9119f),
            new Vector3(0.7f, 0.7f, 0.9f)),
        // ── Репульсоры (на запястьях) ────────────────────────────────────
        ["repulsory:L"] = new Calib(
            new Vector3(0.001039f, -0.067901f, -0.078906f),
            new Vector3(-46.22443f, -31.22399f, 95.69341f),
            new Vector3(0.45f, 0.45f, 0.45f)),
        ["repulsory:R"] = new Calib(
            new Vector3(0.040385f, 0.007213f, -0.089114f),
            new Vector3(-50.31353f, 30.77958f, -100.8007f),
            new Vector3(0.45f, 0.45f, 0.45f)),
        // ── Плазма-иглы (на запястьях) ───────────────────────────────────
        ["plazma_igly:L"] = new Calib(
            new Vector3(-0.065457f, -0.009178f, -0.197803f),
            new Vector3(-8.453715f, 63.76308f, 123.1729f),
            new Vector3(0.3f, 0.24f, 0.24f)),
        ["plazma_igly:R"] = new Calib(
            new Vector3(0.140953f, -0.086973f, -0.028034f),
            new Vector3(-0.244199f, -63.79469f, 54.48223f),
            new Vector3(0.3f, 0.24f, 0.24f)),
        // ── Плечи (подгонено гизмо 24.11, база pistol_idle) ──────────────
        ["dalnoboy:L"] = new Calib(
            new Vector3(-0.331835f, 0.17843f, -0.222357f),
            new Vector3(-60.76522f, 173.4223f, 164.5022f),
            new Vector3(1.1f, 1.1f, 1.1f)),
        ["dalnoboy:R"] = new Calib(
            new Vector3(0.345122f, 0.135694f, -0.065921f),
            new Vector3(64.76963f, -77.22911f, 105.6452f),
            new Vector3(1.1f, 1.1f, 1.1f)),
        ["krio_blaster:L"] = new Calib(
            new Vector3(-0.107891f, 0.208325f, -0.168113f),
            new Vector3(58.51625f, -3.384543f, -170.8373f),
            new Vector3(0.75f, 0.65f, 0.65f)),
        ["krio_blaster:R"] = new Calib(
            new Vector3(0.174703f, 0.261807f, -0.117001f),
            new Vector3(-69.48236f, 144.5011f, -152.9189f),
            new Vector3(0.75f, 0.65f, 0.65f)),
        ["kuvarda:L"] = new Calib(
            new Vector3(-0.022746f, 0.223625f, -0.156476f),
            new Vector3(-56.56963f, -177.5877f, 164.6202f),
            new Vector3(0.7f, 0.6f, 0.6f)),
        ["kuvarda:R"] = new Calib(
            new Vector3(0.066299f, 0.23819f, -0.135548f),
            new Vector3(70.9038f, -37.22331f, 153.183f),
            new Vector3(0.7f, 0.6f, 0.6f)),
        ["relsotron:L"] = new Calib(
            new Vector3(-0.141657f, 0.211177f, -0.207599f),
            new Vector3(9.18292f, -99.52542f, 122.9978f),
            new Vector3(0.7f, 0.7f, 0.7f)),
        ["relsotron:R"] = new Calib(
            new Vector3(0.205454f, 0.234746f, -0.088061f),
            new Vector3(9.093729f, 80.84783f, -106.4058f),
            new Vector3(0.7f, 0.7f, 0.7f)),
        ["chain_blades:L"] = new Calib(
            new Vector3(0.003194f, 0.32038f, -0.156719f),
            new Vector3(-28.62823f, 118.9825f, -137.1028f),
            new Vector3(0.35f, 0.35f, 0.35f)),
        ["chain_blades:R"] = new Calib(
            new Vector3(0.116314f, 0.300861f, -0.098967f),
            new Vector3(-33.4048f, 111.9548f, -120.557f),
            new Vector3(0.35f, 0.35f, 0.35f)),
        ["plasmatron:L"] = new Calib(
            new Vector3(-0.09207f, 0.202725f, -0.167017f),
            new Vector3(9.345182f, -101.1491f, 120.5911f),
            new Vector3(0.4f, 0.3f, 0.5f)),
        ["plasmatron:R"] = new Calib(
            new Vector3(0.160932f, 0.264492f, -0.117395f),
            new Vector3(6.654753f, 82.65175f, -106.4291f),
            new Vector3(0.4f, 0.3f, 0.5f)),
        // ── Тарантул: хитиновые клинки на запястьях (калибровка владельца
        // 20.12, Tools/calib_loadout_tarantul.tscn, база pistol_idle) ─────
        ["tar_chitin_blades:L"] = new Calib(
            new Vector3(0.039928f, 0.274609f, 0.259096f),
            new Vector3(-34.08515f, 136.776f, -103.9892f),
            new Vector3(0.6f, 0.6f, 0.6f)),
        ["tar_chitin_blades:R"] = new Calib(
            new Vector3(-0.013993f, 0.21508f, 0.254262f),
            new Vector3(22.99103f, 67.73206f, -85.10929f),
            new Vector3(0.6f, 0.6f, 0.6f)),
        // ── Диски цепных клинков (дети модели оружия, локальный трансформ
        // относительно chain_blades) ──────────────────────────────────────
        ["chain_blades_disc:L"] = new Calib(
            new Vector3(0.004855f, 0.817017f, 0.929459f),
            new Vector3(-71.31153f, -12.6707f, 23.08157f),
            new Vector3(1.7f, 1.7f, 1.7f)),
        ["chain_blades_disc:R"] = new Calib(
            new Vector3(-0.329709f, 0.693288f, 0.942664f),
            new Vector3(-74.62574f, -11.49118f, -13.69792f),
            new Vector3(1.7f, 1.7f, 1.7f)),
        // ── Спина (сокет Spine, сторона B) ───────────────────────────────
        ["zalp:B"] = new Calib(
            new Vector3(-0.038533f, 0.155867f, -0.342664f),
            new Vector3(-88.28297f, 160.1527f, -155.9966f),
            new Vector3(0.6f, 0.48f, 0.6f)),
        ["tolchok:B"] = new Calib(
            new Vector3(0.008997f, -0.372849f, -0.026719f),
            new Vector3(64.15535f, 169.5505f, -3.986218f),
            new Vector3(0.6f, 0.6f, 0.6f)),
        ["emi_morta:B"] = new Calib(
            new Vector3(-0.16977f, 0.906217f, -0.736824f),
            new Vector3(19.83618f, -29.24752f, -21.09134f),
            new Vector3(1.0f, 1.0f, 1.0f)),
        // ── Спинное крепление и оружие на нём (сокет Spine2) ─────────────
        ["wpn_back_mount:B"] = new Calib(
            new Vector3(-0.092009f, 1.142094f, -0.619456f),
            new Vector3(2.920554f, -177.0717f, 179.9855f),
            new Vector3(1.2f, 1.5f, 1.2f)),
        ["cyclon:B"] = new Calib(
            new Vector3(0.01447f, -0.115251f, -0.098103f),
            new Vector3(-8.918575f, 168.4547f, -1.51158f),
            new Vector3(0.5f, 0.3f, 0.7f)),
        ["plazmagan:B"] = new Calib(
            new Vector3(-0.013909f, 0.215216f, -0.028481f),
            new Vector3(-8.422102f, 171.8282f, -179.5946f),
            new Vector3(0.75f, 0.75f, 0.75f)),
    };

    private static Calib DefaultFor(WeaponSlot slot) => slot switch
    {
        WeaponSlot.Hand => new Calib(Vector3.Zero, Vector3.Zero, new Vector3(0.35f, 0.35f, 0.35f)),
        WeaponSlot.Shoulder => new Calib(Vector3.Zero, Vector3.Zero, new Vector3(0.5f, 0.5f, 0.5f)),
        _ => new Calib(Vector3.Zero, Vector3.Zero, new Vector3(0.5f, 0.5f, 0.5f)),
    };

    /// Модули, садящиеся на общее крепление wpn_back_mount (на Spine2).
    private static readonly HashSet<string> MountMounted = new() { "cyclon", "plazmagan" };

    private const string MountModelPath =
        "res://Objects/Models/Heroes/OneManArmy/weapon/wpn_back_mount.glb";
    /// Диск цепных клинков — та же модель, что и снаряд: висит в
    /// электромагнитном поле модуля (лёгкое покачивание, см. _Process).
    private const string DiscScenePath =
        "res://Objects/Models/Heroes/OneManArmy/weapon/wpn_chain_blades_disc.glb";
    private const string DumpPath = "res://weapon_calib_dump.json";

    /// Амплитуда покачивания диска (мир, метры) и скорость (рад/с).
    private const float DiscBobAmplitude = 0.12f;
    private const float DiscBobSpeed = 2.4f;

    private const string BoneLeftHand = "mixamorig_LeftHand";
    private const string BoneRightHand = "mixamorig_RightHand";
    private const string BoneLeftShoulder = "mixamorig_LeftShoulder";
    private const string BoneRightShoulder = "mixamorig_RightShoulder";
    private const string BoneSpine = "mixamorig_Spine2";

    private Node3D _owner; // родитель с детьми-AutoWeapon (в игре — Player)
    private Node3D _visualNode; // нода «Visual», чей скелет носит оружие
    private Skeleton3D _skeleton;
    private readonly Dictionary<AutoWeapon, Node3D> _attached = new();
    private readonly Dictionary<string, Node3D> _sockets = new();
    private readonly Dictionary<string, Node3D> _tunables = new(); // ключ "id:сторона" → модель
    private readonly List<(Node3D Comp, Node3D Socket)> _scaleComps = new();
    /// Покачивающиеся диски цепных клинков: (узел, базовая локальная позиция).
    private readonly List<(Node3D Node, Vector3 BasePos)> _discs = new();
    private float _discTime;
    private Node3D _mountModel; // лениво, одно на сцену
    private float _syncTimer;
    private bool _dumpKeyHeld;

    public override void _Ready()
    {
        _owner = GetParent() as Node3D;
        _visualNode = _owner?.GetNodeOrNull<Node3D>("Visual");
        _skeleton = _visualNode != null ? FindSkeleton(_visualNode) : null;
        if (_skeleton == null)
            GD.PushWarning("WeaponVisuals: Skeleton3D не найден — визуал оружия отключён");
    }

    /// Player меняет ноду «Visual» в своём _Ready (замена героя на
    /// Рикошета) — дети успевают отработать _Ready раньше, поэтому
    /// свежий скелет ловим здесь, по факту смены ноды. Сокеты и крепление
    /// пересоздаются на новом скелете; компенсаторы масштаба со старым
    //  сокетом отваливаются сами (IsInstanceValid в HealScaleComps).
    private void RefreshVisual()
    {
        if (_owner == null || !GodotObject.IsInstanceValid(_owner)) return;
        var v = _owner.GetNodeOrNull<Node3D>("Visual");
        if (v == _visualNode && _skeleton != null) return;
        _visualNode = v;
        _skeleton = v != null ? FindSkeleton(v) : null;
        _sockets.Clear();
        _mountModel = null;
    }

    private static Skeleton3D FindSkeleton(Node n)
    {
        if (n is Skeleton3D s) return s;
        foreach (var child in n.GetChildren())
        {
            var found = FindSkeleton(child);
            if (found != null) return found;
        }
        return null;
    }

    public override void _PhysicsProcess(double delta)
    {
        HealScaleComps();
        _syncTimer -= (float)delta;
        if (_syncTimer > 0f) return;
        _syncTimer = 0.25f;
        Sync();
    }

    /// Бонус BoneAttachment3D несёт полный базис кости, включая масштаб
    /// Mixamo (0.03) — без компенсации модель съежилась бы. Компенсатором
    /// служит обёртка ScaleComp между сокетом и моделью: локальный масштаб
    /// модели остаётся ровно калибровочным (важно для F9-дампа и переноса
    /// чисел). Подстраиваем ScaleComp КАЖДЫЙ физтик (с допуском 5 %), а не
    /// один раз: при быстром перевесе/спавне базис кости на пару тиков
    /// может оказаться двойным (0.03·0.03) — одноразовая установка ловила
    /// этот момент и навсегда растягивала модель (~33×: эми-мортира на
    /// весь экран, баг владельца 06.12).
    private void HealScaleComps()
    {
        if (_scaleComps.Count == 0) return;
        for (int i = _scaleComps.Count - 1; i >= 0; i--)
        {
            var (comp, socket) = _scaleComps[i];
            if (!GodotObject.IsInstanceValid(comp) || !GodotObject.IsInstanceValid(socket))
            {
                _scaleComps.RemoveAt(i);
                continue;
            }
            var s = socket.GlobalTransform.Basis.Scale;
            // Скелет ещё не обновился (масштаб кости не опустился из 1.0) —
            // ждём; валидный масштаб кости Mixamo ~0.03.
            if (s.X > 0.99f || s.X < 0.0001f) continue;
            var want = new Vector3(1f / s.X, 1f / s.Y, 1f / s.Z);
            if (comp.Scale.DistanceTo(want) > want.Length() * 0.05f)
                comp.Scale = want;
        }
    }

    public override void _Process(double delta)
    {
        // Покачивание дисков цепных клинков в электромагнитном поле:
        // смещение по мировой вертикали, переведённое в локальное
        // пространство родителя (чтобы качало строго вверх-вниз).
        if (_discs.Count > 0)
        {
            _discTime += (float)delta;
            for (int i = _discs.Count - 1; i >= 0; i--)
            {
                var (disc, basePos) = _discs[i];
                if (!GodotObject.IsInstanceValid(disc))
                {
                    _discs.RemoveAt(i);
                    continue;
                }
                var parent3d = disc.GetParentNode3D();
                if (parent3d == null) continue;
                Vector3 worldDelta = Vector3.Up *
                    (DiscBobAmplitude * Mathf.Sin(_discTime * DiscBobSpeed));
                disc.Position = basePos +
                    parent3d.GlobalTransform.Basis.Inverse() * worldDelta;
            }
        }

        // Сброс калибровки в JSON по F9 (только отладочный запуск).
        if (!OS.IsDebugBuild()) return;
        bool held = Input.IsPhysicalKeyPressed(Key.F9);
        if (held && !_dumpKeyHeld) DumpCalibration();
        _dumpKeyHeld = held;
    }

    public override void _ExitTree()
    {
        // При выходе из игры тоже сбрасываем — подгон могли делать на паузе.
        DumpCalibration();
    }

    /// Привести визуалы в соответствие детям-AutoWeapon Player.
    private void Sync()
    {
        RefreshVisual();
        if (_skeleton == null || _owner == null) return;

        // Убрать визуалы оружия, которых больше нет (продажа/эволюция).
        var dead = new List<AutoWeapon>();
        foreach (var (weapon, node) in _attached)
        {
            if (!GodotObject.IsInstanceValid(weapon) || weapon.GetParent() != _owner)
            {
                node.GetParent()?.QueueFree(); // ScaleComp вместе с моделью
                node.QueueFree();
                dead.Add(weapon);
            }
        }
        foreach (var weapon in dead) _attached.Remove(weapon);

        // Повесить модели новым оружиям.
        foreach (var child in _owner.GetChildren())
        {
            if (child is not AutoWeapon weapon || _attached.ContainsKey(weapon)) continue;
            if (weapon.Config == null || string.IsNullOrEmpty(weapon.Config.ModelPath)) continue;

            Node3D parent;
            string side;
            if (MountMounted.Contains(weapon.WeaponId))
            {
                parent = MountNode();
                side = "B";
            }
            else
            {
                parent = GetSlotSocket(weapon, out side);
            }
            if (parent == null) continue;

            var model = GD.Load<PackedScene>(weapon.Config.ModelPath)?.Instantiate<Node3D>();
            if (model == null)
            {
                GD.PushWarning($"WeaponVisuals: не загрузилась {weapon.Config.ModelPath}");
                continue;
            }
            string key = $"{weapon.WeaponId}:{side}";
            var calib = Calibration.TryGetValue(key, out var c)
                ? c
                : DefaultFor(weapon.Config.Slot);
            model.Name = $"wpn_{weapon.WeaponId}_{side}";
            model.Position = calib.Pos;
            model.RotationDegrees = calib.RotDeg;
            model.Scale = calib.Scale;
            var comp = new Node3D { Name = "ScaleComp" };
            parent.AddChild(comp);
            comp.AddChild(model);
            _scaleComps.Add((comp, parent));
            _attached[weapon] = model;
            _tunables[key] = model;
            if (weapon.WeaponId == "chain_blades")
                AttachDisc(model, side);
        }
    }

    /// Диск цепных клинков — часть оружия (не только снаряд): ребёнок
    /// модели модуля с калибровкой "chain_blades_disc:сторона".
    private void AttachDisc(Node3D weaponModel, string side)
    {
        var disc = GD.Load<PackedScene>(DiscScenePath)?.Instantiate<Node3D>();
        if (disc == null)
        {
            GD.PushWarning($"WeaponVisuals: не загрузился {DiscScenePath}");
            return;
        }
        string dkey = $"chain_blades_disc:{side}";
        if (!Calibration.TryGetValue(dkey, out var dc)) return;
        disc.Name = $"disc_{side}";
        disc.Position = dc.Pos;
        disc.RotationDegrees = dc.RotDeg;
        disc.Scale = dc.Scale;
        weaponModel.AddChild(disc);
        _discs.Add((disc, dc.Pos));
    }

    /// Мировая позиция «дульного среза» модели оружия этого слота:
    /// опорная точка (край) объединённого world-AABB всех мешей модели
    /// по горизонтальному направлению «от героя наружу». null — модели
    /// нет (зовущий обязан сделать фолбэк). Снаряды стартуют отсюда.
    public Vector3? MuzzleWorldPosition(AutoWeapon weapon)
    {
        if (weapon.Config == null) return null;
        string side = weapon.Config.Slot == WeaponSlot.Back ? "B"
            : weapon.SlotInstance == 1 ? "L" : "R";
        if (!_tunables.TryGetValue($"{weapon.WeaponId}:{side}", out var model)
            || !GodotObject.IsInstanceValid(model))
            return null;

        // Объединённый AABB мешей модели в мировых координатах.
        var aabb = new Aabb();
        bool any = false;
        foreach (var vi in model.FindChildren("*", "VisualInstance3D", true, false))
        {
            var v = (VisualInstance3D)vi;
            var world = v.GetGlobalTransform() * v.GetAabb();
            aabb = any ? aabb.Merge(world) : world;
            any = true;
        }
        if (!any) return model.GlobalPosition;

        // Горизонтальное направление «от центра героя через оружие».
        Vector3 origin = _owner != null && GodotObject.IsInstanceValid(_owner)
            ? _owner.GlobalPosition
            : model.GlobalPosition;
        Vector3 outward = model.GlobalPosition - origin;
        outward.Y = 0;
        if (outward.LengthSquared() < 0.0001f) outward = Vector3.Forward;
        outward = outward.Normalized();

        // Самая дальняя от героя точка AABB — конец ствола.
        Vector3 best = aabb.GetCenter();
        float bestDot = float.MinValue;
        for (int i = 0; i < 8; i++)
        {
            Vector3 corner = aabb.Position + new Vector3(
                (i & 1) == 0 ? 0f : aabb.Size.X,
                (i & 2) == 0 ? 0f : aabb.Size.Y,
                (i & 4) == 0 ? 0f : aabb.Size.Z);
            float d = (corner - origin).Dot(outward);
            if (d > bestDot) { bestDot = d; best = corner; }
        }
        return best;
    }

    /// Визуальный диск цепных клинков, висящий на модели оружия
    /// (chain_blades:сторона → disc_сторона). ChainDiscs скрывает его
    /// на время полёта снаряда и возвращает видимость при возврате.
    /// null — модели или диска нет.
    public Node3D FindDisc(string side)
    {
        if (!_tunables.TryGetValue($"chain_blades:{side}", out var model)
            || !GodotObject.IsInstanceValid(model))
            return null;
        return model.GetNodeOrNull<Node3D>($"disc_{side}");
    }

    /// Костный сокет: BoneAttachment3D живёт ПОД Skeleton3D и движок
    /// сам ведёт его за костью после всех SkeletonModifier3D. Без этого
    /// (ручное копирование get_bone_global_pose) сокет видит сырую
    /// анимацию без разводки рук — оружие висит у груди.
    private Node3D GetSocket(string bone)
    {
        if (_sockets.TryGetValue(bone, out var existing)) return existing;
        int idx = _skeleton.FindBone(bone);
        if (idx < 0)
        {
            GD.PushWarning($"WeaponVisuals: кость {bone} не найдена");
            return null;
        }
        var socket = new BoneAttachment3D
        {
            BoneName = bone,
            OverridePose = false, // только следим за костью, позу не трогаем
            Name = $"Socket_{bone}",
        };
        _skeleton.AddChild(socket);
        _sockets[bone] = socket;
        return socket;
    }

    /// Костный сокет для оружия по слоту и номеру экземпляра.
    /// Экземпляр 1 — левая сторона (L), 2 — правая (R). Стороны
    /// калибруются раздельно — в анимациях руки несимметричны.
    private Node3D GetSlotSocket(AutoWeapon weapon, out string side)
    {
        bool right = weapon.SlotInstance != 1;
        side = right ? "R" : "L";
        string bone = weapon.Config.Slot switch
        {
            WeaponSlot.Hand => right ? BoneRightHand : BoneLeftHand,
            WeaponSlot.Shoulder => right ? BoneRightShoulder : BoneLeftShoulder,
            _ => BoneSpine,
        };
        if (weapon.Config.Slot == WeaponSlot.Back) side = "B";
        return GetSocket(bone);
    }

    /// Общее крепление на спине (ленивая инициализация): сокет Spine2 +
    /// модель wpn_back_mount; циклон/плазмаган вешаются на неё детьми.
    private Node3D MountNode()
    {
        if (_mountModel != null && GodotObject.IsInstanceValid(_mountModel))
            return _mountModel;
        var socket = GetSocket(BoneSpine);
        if (socket == null) return null;
        _mountModel = GD.Load<PackedScene>(MountModelPath)?.Instantiate<Node3D>();
        if (_mountModel == null)
        {
            GD.PushWarning($"WeaponVisuals: не загрузилось {MountModelPath}");
            return null;
        }
        _mountModel.Name = "BackMount";
        // Крепление тоже калибруется (положение/поворот/растяжение по
        // вертикали подобраны гизмо в сцене) — ключ "wpn_back_mount:B".
        if (Calibration.TryGetValue("wpn_back_mount:B", out var mc))
        {
            _mountModel.Position = mc.Pos;
            _mountModel.RotationDegrees = mc.RotDeg;
            _mountModel.Scale = mc.Scale;
        }
        var comp = new Node3D { Name = "ScaleComp" };
        socket.AddChild(comp);
        comp.AddChild(_mountModel);
        _scaleComps.Add((comp, socket));
        _tunables["wpn_back_mount:B"] = _mountModel;
        return _mountModel;
    }

    /// Сброс текущих трансформ откалиброванных моделей в JSON.
    private void DumpCalibration()
    {
        if (_tunables.Count == 0) return;
        var dict = new Godot.Collections.Dictionary<string, Variant>();
        foreach (var (key, node) in _tunables)
        {
            if (!GodotObject.IsInstanceValid(node)) continue;
            dict[key] = new Godot.Collections.Dictionary<string, Variant>
            {
                ["pos"] = new Godot.Collections.Array<Variant> { node.Position.X, node.Position.Y, node.Position.Z },
                ["rot"] = new Godot.Collections.Array<Variant> { node.RotationDegrees.X, node.RotationDegrees.Y, node.RotationDegrees.Z },
                ["scale"] = new Godot.Collections.Array<Variant> { node.Scale.X, node.Scale.Y, node.Scale.Z },
            };
        }
        using var f = Godot.FileAccess.Open(DumpPath, Godot.FileAccess.ModeFlags.Write);
        f?.StoreString(Json.Stringify(dict));
        GD.Print($"WeaponVisuals: калибровка сброшена в {ProjectSettings.GlobalizePath(DumpPath)}");
    }
}
