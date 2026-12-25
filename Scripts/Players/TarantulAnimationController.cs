using Godot;
using System.Collections.Generic;
using SuperheroSurvivors.Core;
using SuperheroSurvivors.Players;

/// Анимационный контроллер Тарантула (15.12) — по образцу
/// RicochetAnimationController (14.12): те же Mixamo-FBX (клип «mixamo_com»
/// в каждом), та же двуслойная схема Lower/Upper на одном скелете.
///
/// Схема клипов (решения владельца 15.12):
/// — рои (руки без оружия): полнотелые Running/Strafe без изменений;
/// — мили (Когти/Хитиновые клинки/Жало): ноги из Running/Strafe (Lower),
///   удары руками из Boxing_Left/Right (Upper, одноразовые по хуку
///   PlayMeleeSwing), стойка верха из Idle;
/// — рендж (Пускатель/Нить/Ядовитый плевок): полнотелые Pistol-клипы;
/// — смерть: полнотелый dying глушит оба слоя;
/// — прыжок (спина «Паучий прыжок», хук PlayJump): полнотелый
///   Tarantul_Jump_Attack;
/// — бросок (спина «Паутинная бомба», хук PlayThrow): верх из Throw.
///
/// Треки фильтруются по имени кости (нижний набор — Hips/ноги/ступни);
/// у Тарантула пальцы ступней называются mixamorig_LeftToe (без Base) —
/// в набор входят оба варианта.
public partial class TarantulAnimationController : Node3D, IHeroAnimController, IHeroCombatFx
{
    private const string Dir = "Objects/Models/Heroes/Tarantul";

    // Нижняя часть тела: всё, что ниже пояса. Позвоночник — верх
    // (боксинг клонит корпус, это важнее покачивания бега).
    private static readonly HashSet<string> LowerBones = new()
    {
        "mixamorig_Hips",
        "mixamorig_LeftUpLeg", "mixamorig_RightUpLeg",
        "mixamorig_LeftLeg", "mixamorig_RightLeg",
        "mixamorig_LeftFoot", "mixamorig_RightFoot",
        "mixamorig_LeftToeBase", "mixamorig_RightToeBase",
        "mixamorig_LeftToe", "mixamorig_RightToe",
    };

    // Оружейные семейства рук → клипы верхних взмахов (боксинг).
    private static readonly Dictionary<string, string[]> SwingClips = new()
    {
        ["boxing"] = new[] { "swing_boxing_l", "swing_boxing_r" },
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
    [Export] public float SpreadDeg { get; set; } = 28f;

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
    private const string Lib = "tar";

    public float DeathClipLength { get; private set; } = 2.0f;
    public bool HasAnimations => _lower != null;

    public override void _Ready()
    {
        // Родитель контроллера — нода Visual (FBX-инстанс), сам Player —
        // на уровень выше (SwapVisualToTarantul садит нас в Visual).
        _parent = GetParent() as CharacterBody3D
                  ?? GetParent()?.GetParent() as CharacterBody3D;
        _skeleton = FindSkeleton(GetParent());
        if (_skeleton == null)
        {
            GD.PushWarning("TarantulAnimationController: скелет не найден");
            return;
        }

        _lower = new AnimationPlayer { Name = "TarLower", ProcessMode = ProcessModeEnum.Always };
        _upper = new AnimationPlayer { Name = "TarUpper", ProcessMode = ProcessModeEnum.Always };
        AddChild(_lower);
        AddChild(_upper);
        _upper.AnimationFinished += OnUpperFinished;
        _lower.AnimationFinished += OnLowerFinished;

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

        // Полнотелые клипы: пистолетный набор (рендж), беговой набор (рой/
        // «голые» руки), смерть и прыжок.
        AddFull("gun_fwd", Dir + "/Tarantul_Pistol_Run.fbx");
        AddFull("gun_back", Dir + "/Tarantul_Pistol_Run_Backward.fbx");
        AddFull("gun_left", Dir + "/Tarantul_Pistol_Strafe_Left.fbx");
        AddFull("gun_right", Dir + "/Tarantul_Pistol_Strafe_Right.fbx");
        AddFull("loco_fwd", Dir + "/Tarantul_Running_Forward.fbx");
        AddFull("loco_back", Dir + "/Tarantul_Running_Backward.fbx");
        AddFull("loco_left", Dir + "/Tarantul_Strafe_Left.fbx");
        AddFull("loco_right", Dir + "/Tarantul_Strafe_Right.fbx");
        AddFull("death", Dir + "/Tarantul_dying.fbx", loop: false);
        AddFull("jump", Dir + "/Tarantul_Jump_Attack.fbx", loop: false);

        // Нижняя часть тела — из бегового набора (мили: ноги отсюда,
        // ветка Рой берёт те же клипы целиком).
        AddFiltered("lower_fwd", Dir + "/Tarantul_Running_Forward.fbx", lowerOnly: true);
        AddFiltered("lower_back", Dir + "/Tarantul_Running_Backward.fbx", lowerOnly: true);
        AddFiltered("lower_left", Dir + "/Tarantul_Strafe_Left.fbx", lowerOnly: true);
        AddFiltered("lower_right", Dir + "/Tarantul_Strafe_Right.fbx", lowerOnly: true);

        // Верх: стойка из Idle + боксинговые взмахи обеих рук + бросок.
        AddFiltered("upper_default", Dir + "/Tarantul_Idle.fbx", upperOnly: true);
        AddFiltered("swing_boxing_l", Dir + "/Tarantul_Boxing_Left.fbx", upperOnly: true, loop: false);
        AddFiltered("swing_boxing_r", Dir + "/Tarantul_Boxing_Right.fbx", upperOnly: true, loop: false);
        AddFiltered("throw", Dir + "/Tarantul_Throw.fbx", upperOnly: true, loop: false);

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
            GD.PushWarning($"TarantulAnim: не загрузился {fbxPath}");
            return;
        }
        var inst = scene.Instantiate();
        var src = FindAnimationPlayer(inst);
        if (src == null || src.GetAnimationList().Length == 0)
        {
            GD.PushWarning($"TarantulAnim: нет клипов в {fbxPath}");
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
        _jumping = false;
        _upper.Stop();
        if (_lower.HasAnimation(C("death")))
            _lower.Play(C("death"), 0.1);
    }

    public void PlayMeleeSwing(string weaponId, int slotInstance)
    {
        if (_dead || _currentFamily != "melee") return;
        if (!SwingClips.TryGetValue("boxing", out var clips)) return;
        // Экземпляр 1 — левая рука (L), иначе правая.
        string clip = clips[slotInstance == 1 ? 0 : 1];
        if (_upper.HasAnimation(C(clip)))
            _upper.Play(C(clip), 0.08);
    }

    /// «Паучий прыжок»: возврат к локомоции происходит только по реальному
    /// сигналу окончания клипа, а не через пять сотых секунды после старта.
    public void PlayJump()
    {
        if (_dead || !_lower.HasAnimation(C("jump"))) return;
        _upper.Stop();
        _jumping = true;
        _lower.Play(C("jump"), 0.08);
    }

    /// «Паутинная бомба» (спина): верх броска поверх текущей локомоции.
    public void PlayThrow()
    {
        if (_dead || !_upper.HasAnimation(C("throw"))) return;
        _upper.Play(C("throw"), 0.08);
    }

    /// Двуручных кастов у Тарантула нет — хук Элементалиста, пусто.
    public void PlayTwoHand(string element) { }

    private bool _jumping;

    private void OnLowerFinished(StringName clip)
    {
        if (clip != (StringName)C("jump")) return;
        _jumping = false;
        _currentLocomotion = ""; // следующий тик подберёт актуальное направление
    }

    private void OnUpperFinished(StringName clip)
    {
        if (_dead) return;
        // После одноразового взмаха/броска возвращаемся в стойку.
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

        // Пока jump играет, смена направления или скорости не обрывает клип.
        UpdateTarget(dt);
        UpdateRotation(dt, speed, vel);

        string family = DetectFamily();
        if (family != _currentFamily)
        {
            _currentFamily = family;
            _currentLocomotion = "";
            if (!_jumping)
            {
                if (family == "melee") _upper.Play(C("upper_default"), 0.2);
                else _upper.Stop();
            }
        }

        if (!_jumping)
            UpdateLocomotion(speed, vel);
    }

    /// Семья по экипированному оружию В РУКАХ (спина/чутьё не считаем):
    /// рендж (пистолетные клипы) > мили (боксинг) > рой (бег). Пусто —
    /// бег, как ветка Рой.
    private string DetectFamily()
    {
        bool melee = false, ranged = false;
        if (_parent != null)
        {
            foreach (var child in _parent.GetChildren())
            {
                if (child is not AutoWeapon w || w.Config == null) continue;
                if (w.Config.Slot != WeaponSlot.Hand) continue;
                switch (w.WeaponId)
                {
                    case "tar_claws":
                    case "tar_chitin_blades":
                    case "tar_sting":
                        melee = true; break;
                    case "tar_web_launcher":
                    case "tar_thread":
                    case "tar_poison_spit":
                        ranged = true; break;
                }
            }
        }
        return ranged ? "ranged" : melee ? "melee" : "swarm";
    }

    private void UpdateLocomotion(float speed, Vector3 vel)
    {
        bool melee = _currentFamily == "melee";
        string prefix = _currentFamily == "ranged" ? "gun" : "loco";
        string loco = melee ? "lower" : prefix;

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

        // Контроллер — ребёнок ноды Visual (FBX-инстанс): разворачиваем
        // РОДИТЕЛЯ, иначе крутится «пустая» нода, а модель стоит к югу
        // (баг владельца 15.12: герой не поворачивался к врагам).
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
