using Godot;
using System.Collections.Generic;
using SuperheroSurvivors.Core;
using SuperheroSurvivors.Players;

/// Анимационный контроллер Элементалиста (15.12) — по образцу
/// TarantulAnimationController: те же Mixamo-FBX (клип «mixamo_com» в
/// каждом), та же двуслойная схема Lower/Upper на одном скелете.
///
/// Схема клипов (решения владельца 15.12):
/// — локомоция: полнотелые Run Forward/Backward + Strafe Left/Right;
/// — ручные касты (огонь/воздух/сосулька): верх из
///   Magic_Attack_Left/Right_hand поверх беговых ног (хук PlayMeleeSwing
///   по стороне слота, семья «cast»);
/// — двуручные касты (Огненный шар/сфера, Шаровая молния): верх из
///   Standing_2H_Magic_Attack_fire/air (хук PlayTwoHand, семья «twohand»);
/// — призыв земли (Стебли/Шип/Кулак/Кристаллы): верх из Summon
///   (хук PlayThrow, семья «summon»);
/// — мили «Ледяное касание»: тоже верх Magic_Attack (без модели оружия);
/// — смерть: полнотелый dying глушит оба слоя.
///
/// Треки фильтруются по имени кости (нижний набор — Hips/ноги/ступни);
/// набор включает оба варианта имён костей Mixamo (с Base и без).
public partial class ElementalistAnimationController : Node3D, IHeroAnimController, IHeroCombatFx
{
    private const string Dir = "Objects/Models/Heroes/The Elementalist";

    // Нижняя часть тела: всё, что ниже пояса. Позвоночник — верх
    // (касты клонят корпус, это важнее покачивания бега).
    private static readonly HashSet<string> LowerBones = new()
    {
        "mixamorig_Hips",
        "mixamorig_LeftUpLeg", "mixamorig_RightUpLeg",
        "mixamorig_LeftLeg", "mixamorig_RightLeg",
        "mixamorig_LeftFoot", "mixamorig_RightFoot",
        "mixamorig_LeftToeBase", "mixamorig_RightToeBase",
        "mixamorig_LeftToe", "mixamorig_RightToe",
    };

    [Export] public float LocomotionFadeSec { get; set; } = 0.25f;
    [Export] public float MoveThresholdMps { get; set; } = 0.5f;
    [ExportGroup("Поворот корня")]
    [Export] public float TurnSpeedDeg { get; set; } = 540f;
    [Export] public float TargetSwitchAngleDeg { get; set; } = 18f;
    [Export] public float RetargetIntervalSec { get; set; } = 0.2f;
    [ExportGroup("Наведение рук")]
    [Export] public bool AimArms { get; set; } = true;
    [Export] public float MaxPitchDeg { get; set; } = 45f;
    [Export] public float IdlePitchDeg { get; set; } = -30f;
    [Export] public float SpreadDeg { get; set; } = 20f;

    private CharacterBody3D _parent;
    private Skeleton3D _skeleton;
    private int _armL = -1;
    private int _armR = -1;
    private AnimationPlayer _lower;
    private AnimationPlayer _upper;

    private bool _dead;
    private string _currentLocomotion = "";
    private string _currentFamily = "";
    private global::Enemy _lockedEnemy;
    private float _retargetCountdown;
    private readonly Dictionary<string, Animation> _clips = new();
    private const string Lib = "elem";

    public float DeathClipLength { get; private set; } = 2.0f;
    public bool HasAnimations => _lower != null;

    public override void _Ready()
    {
        // Родитель контроллера — нода Visual (FBX-инстанс), сам Player —
        // на уровень выше (SwapVisualToElementalist садит нас в Visual).
        _parent = GetParent() as CharacterBody3D
                  ?? GetParent()?.GetParent() as CharacterBody3D;
        _skeleton = FindSkeleton(GetParent());
        if (_skeleton == null)
        {
            GD.PushWarning("ElementalistAnimationController: скелет не найден");
            return;
        }

        _lower = new AnimationPlayer { Name = "ElemLower", ProcessMode = ProcessModeEnum.Always };
        _upper = new AnimationPlayer { Name = "ElemUpper", ProcessMode = ProcessModeEnum.Always };
        AddChild(_lower);
        AddChild(_upper);
        _upper.AnimationFinished += OnUpperFinished;

        BuildClips();

        if (AimArms)
        {
            ProcessPriority = 100; // после обоих плееров: дельта на проигранные ключи
            _armL = FindBoneByNamePart("leftarm");
            _armR = FindBoneByNamePart("rightarm");
        }
    }

    // ---- Сбор и фильтрация клипов ----

    private string _skelRelPath;

    private void BuildClips()
    {
        _skelRelPath = GetPathTo(_skeleton);

        // Полнотелая локомоция + смерть (FBX-имена с пробелами —
        // см. инвентарь ассетов героя).
        AddFull("loco_fwd", Dir + "/Elementalis_Standing_Run_Forward.fbx");
        AddFull("loco_back", Dir + "/Elementalis_ Run_Back.fbx");
        AddFull("loco_left", Dir + "/Elementalis_Standing_Run_Left.fbx");
        AddFull("loco_right", Dir + "/Elementalis_Standing_Run_Right.fbx");
        AddFull("death", Dir + "/Elementalist_Dying.fbx", loop: false);

        // Нижняя часть тела — из бегового набора.
        AddFiltered("lower_fwd", Dir + "/Elementalis_Standing_Run_Forward.fbx", lowerOnly: true);
        AddFiltered("lower_back", Dir + "/Elementalis_ Run_Back.fbx", lowerOnly: true);
        AddFiltered("lower_left", Dir + "/Elementalis_Standing_Run_Left.fbx", lowerOnly: true);
        AddFiltered("lower_right", Dir + "/Elementalis_Standing_Run_Right.fbx", lowerOnly: true);

        // Верх: стойка из Idle + ручные/двуручные касты + призыв.
        AddFiltered("upper_default", Dir + "/Elementalis_Standing Idle.fbx", upperOnly: true);
        AddFiltered("cast_l", Dir + "/Elementalist_Magic_Attack_Left_hand.fbx", upperOnly: true, loop: false);
        AddFiltered("cast_r", Dir + "/Elementalist_Magic_Attack_Right_hand.fbx", upperOnly: true, loop: false);
        AddFiltered("twohand_fire", Dir + "/Elementalist_Standing 2H Magic Attack_fire.fbx", upperOnly: true, loop: false);
        AddFiltered("twohand_air", Dir + "/Elementalist_Standing_2H_Magic_Attack_Air.fbx", upperOnly: true, loop: false);
        AddFiltered("summon", Dir + "/Elementalist_Summon.fbx", upperOnly: true, loop: false);

        // Один пул клипов — две библиотеки (ресурсы шарятся между плеерами).
        var lowerLib = new AnimationLibrary();
        var upperLib = new AnimationLibrary();
        foreach (var (name, clip) in _clips)
        {
            lowerLib.AddAnimation(name, clip);
            upperLib.AddAnimation(name, clip);
        }
        _lower.AddAnimationLibrary(Lib, lowerLib);
        _upper.AddAnimationLibrary(Lib, upperLib);

        DeathClipLength = _clips.TryGetValue("death", out var d) ? (float)d.Length : 2.0f;
    }

    /// Вырезает FBX-клип (первый клип сцены), фильтрует треки по частям
    /// тела и ретаргетит пути на наш скелет.
    private void AddFull(string name, string fbxPath, bool loop = true)
        => AddClip(name, fbxPath, lowerOnly: false, upperOnly: false, loop: loop);

    private void AddFiltered(string name, string fbxPath, bool lowerOnly = false, bool upperOnly = false, bool loop = true)
        => AddClip(name, fbxPath, lowerOnly, upperOnly, loop);

    private void AddClip(string name, string fbxPath, bool lowerOnly, bool upperOnly, bool loop)
    {
        var scene = GD.Load<PackedScene>(fbxPath);
        if (scene == null)
        {
            GD.PushWarning($"ElementalistAnim: не загрузился {fbxPath}");
            return;
        }
        var inst = scene.Instantiate();
        var src = FindAnimationPlayer(inst);
        if (src == null || src.GetAnimationList().Length == 0)
        {
            GD.PushWarning($"ElementalistAnim: нет клипов в {fbxPath}");
            inst.Free();
            return;
        }
        var source = src.GetAnimation(src.GetAnimationList()[0]);
        inst.Free();

        // C#-обвязка Animation не имеет удаления треков — собираем новый
        // клип, копируя только нужные треки и ретаргетя пути на скелет.
        var clip = new Animation { Length = source.Length };
        for (int i = 0; i < source.GetTrackCount(); i++)
        {
            string raw = source.TrackGetPath(i).ToString();
            int colon = raw.LastIndexOf(':');
            if (colon < 0 || colon == raw.Length - 1) continue;
            string bone = raw.Substring(colon + 1);
            bool isLower = LowerBones.Contains(bone);
            bool wanted = lowerOnly ? isLower : upperOnly ? !isLower : true;
            if (!wanted) continue;

            int nt = clip.AddTrack(source.TrackGetType(i));
            clip.TrackSetPath(nt, new NodePath($"{_skelRelPath}:{bone}"));
            clip.TrackSetInterpolationType(nt, source.TrackGetInterpolationType(i));
            int keys = source.TrackGetKeyCount(i);
            for (int k = 0; k < keys; k++)
                clip.TrackInsertKey(nt, source.TrackGetKeyTime(i, k),
                    source.TrackGetKeyValue(i, k));
        }
        if (loop) clip.LoopMode = Animation.LoopModeEnum.Linear;
        _clips[name] = clip;
    }

    private static string C(string name) => $"{Lib}/{name}";

    private static AnimationPlayer FindAnimationPlayer(Node n)
    {
        if (n is AnimationPlayer p) return p;
        foreach (var c in n.GetChildren())
        {
            var r = FindAnimationPlayer(c);
            if (r != null) return r;
        }
        return null;
    }

    private static Skeleton3D FindSkeleton(Node n)
    {
        if (n is Skeleton3D s) return s;
        if (n == null) return null;
        foreach (var c in n.GetChildren())
        {
            var r = FindSkeleton(c);
            if (r != null) return r;
        }
        return null;
    }

    private int FindBoneByNamePart(string part)
    {
        for (int i = 0; i < _skeleton.GetBoneCount(); i++)
        {
            if (_skeleton.GetBoneName(i).ToLowerInvariant().Contains(part))
                return i;
        }
        return -1;
    }

    // ---- Публичные хуки ----

    public void PlayDash() { }
    public void PlayHit() { }

    public void PlayDeath()
    {
        _dead = true;
        _upper.Stop();
        if (_lower.HasAnimation(C("death")))
            _lower.Play(C("death"), 0.1);
    }

    /// Ручной каст (огонь/воздух/сосулька/ледяное касание): одноразовый
    /// верх поверх локомоции, сторона по экземпляру слота (1 — левая).
    public void PlayMeleeSwing(string weaponId, int slotInstance)
    {
        if (_dead) return;
        string clip = slotInstance == 1 ? "cast_l" : "cast_r";
        if (_upper.HasAnimation(C(clip)))
            _upper.Play(C(clip), 0.08);
    }

    public void PlayJump() { }

    /// Призыв земли (Стебли/Шип/Кулак/Кристаллы): верх Summon.
    public void PlayThrow()
    {
        if (_dead || !_upper.HasAnimation(C("summon"))) return;
        _upper.Play(C("summon"), 0.08);
    }

    /// Двуручный каст: «fire» — 2H огонь, иначе 2H воздух.
    public void PlayTwoHand(string element)
    {
        if (_dead) return;
        string clip = element == "fire" ? "twohand_fire" : "twohand_air";
        if (_upper.HasAnimation(C(clip)))
            _upper.Play(C(clip), 0.08);
    }

    private void OnUpperFinished(StringName clip)
    {
        if (_dead) return;
        // После одноразового каста возвращаемся в стойку.
        if (_upper.HasAnimation(clip)
            && _upper.GetAnimation(clip).LoopMode == Animation.LoopModeEnum.None)
            _upper.Play(C("upper_default"), 0.15);
    }

    // ---- Пер-кадровая логика ----

    public override void _PhysicsProcess(double delta)
    {
        if (_lower == null || _dead || _parent == null) return;

        float dt = (float)delta;
        Vector3 vel = _parent.Velocity;
        vel.Y = 0f;
        float speed = vel.Length();

        UpdateTarget(dt);
        UpdateRotation(dt, speed, vel);
        UpdateFamily();

        // Локомоция: у кастующих семей (ручные касты/двуруч/призыв)
        // ноги крутят отдельно, верх в стойке/касте; «голые» руки —
        // полнотелый бег.
        UpdateLocomotion(speed, vel);
    }

    /// Семья по экипированному оружию В РУКАХ (плечи/спина не считаем):
    /// cast (огненная стрела/сосулька/ветер/цепная/жар-птица/ледяное
    /// касание) > двуруч нет в руках > summon нет в руках. Пусто —
    /// полнотелый бег.
    private void UpdateFamily()
    {
        string family = "loco";
        if (_parent != null)
        {
            foreach (var child in _parent.GetChildren())
            {
                if (child is not AutoWeapon w || w.Config == null) continue;
                if (w.Config.Slot != WeaponSlot.Hand) continue;
                family = "cast";
                break;
            }
        }
        if (family != _currentFamily)
        {
            _currentFamily = family;
            _currentLocomotion = "";
            if (family == "cast")
                _upper.Play(C("upper_default"), 0.2);
            else
                _upper.Stop();
        }
    }

    private void UpdateLocomotion(float speed, Vector3 vel)
    {
        bool layered = _currentFamily == "cast";
        string loco = layered ? "lower" : "loco";

        string target;
        if (speed < MoveThresholdMps)
        {
            target = $"{loco}_fwd";
        }
        else
        {
            Vector3 local = GlobalTransform.Basis.Inverse() * vel;
            if (Mathf.Abs(local.Z) >= Mathf.Abs(local.X))
                target = local.Z >= 0f ? $"{loco}_fwd" : $"{loco}_back";
            else
                target = local.X >= 0f ? $"{loco}_right" : $"{loco}_left";
        }
        if (target == _currentLocomotion) return;
        _currentLocomotion = target;
        _lower.Play(C(target), LocomotionFadeSec);
    }

    public override void _Process(double delta)
    {
        if (_dead || _skeleton == null || _armL < 0 || _armR < 0) return;
        bool playing = (_lower.IsPlaying() && _lower.CurrentAnimation != "") || _upper.IsPlaying();
        if (!playing) return;

        float pitchRad = Mathf.DegToRad(ComputePitchDeg());
        float spreadRad = Mathf.DegToRad(SpreadDeg);
        var deltaL = new Basis(Vector3.Right, pitchRad) * new Basis(Vector3.Back, -spreadRad);
        var deltaR = new Basis(Vector3.Right, pitchRad) * new Basis(Vector3.Back, spreadRad);
        ApplyDelta(_armL, deltaL);
        ApplyDelta(_armR, deltaR);
    }

    private void ApplyDelta(int bone, Basis delta)
    {
        var pose = _skeleton.GetBonePose(bone);
        pose.Basis = delta * pose.Basis;
        _skeleton.SetBonePose(bone, pose);
    }

    private float ComputePitchDeg()
    {
        float pitch = IdlePitchDeg;
        global::Enemy enemy = (_lockedEnemy != null && GodotObject.IsInstanceValid(_lockedEnemy))
            ? _lockedEnemy : null;
        if (enemy != null)
        {
            Vector3 to = enemy.GlobalPosition - GlobalPosition;
            float dxz = new Vector2(to.X, to.Z).Length();
            pitch = Mathf.RadToDeg(Mathf.Atan2(-to.Y, dxz));
            pitch = Mathf.Clamp(pitch, -MaxPitchDeg, MaxPitchDeg);
        }
        return pitch;
    }

    private void UpdateTarget(float dt)
    {
        _retargetCountdown -= dt;
        if (_retargetCountdown > 0f) return;
        _retargetCountdown = RetargetIntervalSec;

        var gm = global::GameManager.Instance;
        if (gm == null) return;
        var candidate = gm.NearestEnemy(GlobalPosition);

        if (_lockedEnemy != null
            && GodotObject.IsInstanceValid(_lockedEnemy)
            && !_lockedEnemy.IsDead)
        {
            if (candidate != null && candidate != _lockedEnemy)
            {
                Vector3 a = _lockedEnemy.GlobalPosition - GlobalPosition;
                Vector3 b = candidate.GlobalPosition - GlobalPosition;
                a.Y = 0; b.Y = 0;
                if (a.LengthSquared() > 0.01f && b.LengthSquared() > 0.01f
                    && Mathf.RadToDeg(a.AngleTo(b)) > TargetSwitchAngleDeg)
                    _lockedEnemy = candidate;
            }
        }
        else
        {
            _lockedEnemy = candidate;
        }
    }

    private void UpdateRotation(float dt, float speed, Vector3 vel)
    {
        Vector3 dir = Vector3.Zero;
        global::Enemy enemy = (_lockedEnemy != null && GodotObject.IsInstanceValid(_lockedEnemy))
            ? _lockedEnemy : null;
        if (enemy != null)
        {
            dir = enemy.GlobalPosition - GlobalPosition;
            dir.Y = 0f;
        }
        else if (speed > MoveThresholdMps)
        {
            dir = vel;
        }
        if (dir.LengthSquared() < 0.001f) return;
        dir = dir.Normalized();

        // Контроллер — ребёнок ноды Visual: разворачиваем РОДИТЕЛЯ
        // (паттерн 15.12, баг «герой не поворачивается к врагам»).
        var visual = GetParent() as Node3D;
        if (visual == null) return;

        float wantYaw = Mathf.Atan2(dir.X, dir.Z);
        float curYaw = visual.GlobalRotation.Y;
        float maxStep = Mathf.DegToRad(TurnSpeedDeg) * dt;
        float newYaw = curYaw + Mathf.Clamp(
            Mathf.Wrap(wantYaw - curYaw, -Mathf.Pi, Mathf.Pi), -maxStep, maxStep);
        visual.GlobalRotation = new Vector3(visual.GlobalRotation.X, newYaw,
            visual.GlobalRotation.Z);
    }
}
