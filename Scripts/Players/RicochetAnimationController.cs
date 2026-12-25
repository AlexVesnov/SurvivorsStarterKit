using Godot;
using System.Collections.Generic;
using SuperheroSurvivors.Players;

/// Анимационный контроллер Рикошета (14.12): клипы разбиты по отдельным
/// FBX (Mixamo, клип в каждом — «mixamo_com»). Схема слоёв:
/// — Плеер «Lower» крутит ТОЛЬКО нижнюю часть тела (ноги + таз) из
///   пистолетного набора бега 4-way — по решению владельца ноги всегда
///   из анимаций с пистолетом;
/// — плеер «Upper» крутит верх тела: стойка из idle и одноразовые взмахи
///   (dagger/sword v.2) по хуку IHeroCombatFx.PlayMeleeSwing;
/// — огнестрел: полнотелые клипы пистолетного/винтовочного набора играет
///   Lower (Upper остановлен);
/// — смерть: полнотелый клип из Ricochet_Death глушит оба слоя.
/// Треки фильтруются по имени кости (нижний набор — Hips/ноги/ступни),
/// пути ретаргетятся на скелет героя. Логика поворота корня/разводки
/// рук скопирована из HeroAnimationController (22.11) сознательно —
/// наследование с обнулением приватов рискованнее для пути OMA.
public partial class RicochetAnimationController : Node3D, IHeroAnimController, IHeroCombatFx
{
    private const string Dir = "res://Objects/Models/Heroes/Ricochet";

    // Нижняя часть тела: всё, что ниже пояса. Позвоночник — верх (взмахи
    // клонят корпус, это важнее покачивания бега).
    private static readonly HashSet<string> LowerBones = new()
    {
        "mixamorig_Hips",
        "mixamorig_LeftUpLeg", "mixamorig_RightUpLeg",
        "mixamorig_LeftLeg", "mixamorig_RightLeg",
        "mixamorig_LeftFoot", "mixamorig_RightFoot",
        "mixamorig_LeftToeBase", "mixamorig_RightToeBase",
    };

    // Оружейные семейства → клипы верхнего взмаха.
    private static readonly Dictionary<string, string[]> SwingClips = new()
    {
        ["dagger"] = new[] { "swing_dagger_l", "swing_dagger_r" },
        ["sword"] = new[] { "swing_sword_l", "swing_sword_r" },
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
    private const string Lib = "ric";

    public float DeathClipLength { get; private set; } = 2.0f;
    public bool HasAnimations => _lower != null;

    public override void _Ready()
    {
        // Родитель контроллера — нода Visual (FBX-инстанс), сам Player —
        // на уровень выше (SwapVisualToRicochet садит нас в Visual).
        _parent = GetParent() as CharacterBody3D
                  ?? GetParent()?.GetParent() as CharacterBody3D;
        _skeleton = FindSkeleton(GetParent());
        if (_skeleton == null)
        {
            GD.PushWarning("RicochetAnimationController: скелет не найден");
            return;
        }

        // Два плеера на одном скелете, непересекающиеся наборы треков.
        _lower = new AnimationPlayer { Name = "RicLower", ProcessMode = ProcessModeEnum.Always };
        _upper = new AnimationPlayer { Name = "RicUpper", ProcessMode = ProcessModeEnum.Always };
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

        // Полные клипы (все треки) для огнестрела и смерти.
        AddFull("gun_pistol_fwd", Dir + "/Ricochet_Pistol _Run_Forward.fbx");
        AddFull("gun_pistol_back", Dir + "/Ricochet_Pistol _Run_Backward.fbx");
        AddFull("gun_pistol_left", Dir + "/Ricochet_Pistol_Strafe_Left.fbx");
        AddFull("gun_pistol_right", Dir + "/Ricochet_Pistol_Strafe_Right.fbx");
        AddFull("gun_rifle_fwd", Dir + "/ricochet_Run_Forward_rifle.fbx");
        AddFull("gun_rifle_back", Dir + "/ricochet_Run_Backward_rifle.fbx");
        AddFull("gun_rifle_left", Dir + "/ricochet_Run_Left_rifle.fbx");
        AddFull("gun_rifle_right", Dir + "/ricochet_Run_Right_rifle.fbx");
        AddFull("death", Dir + "/Ricochet_Death.fbx", loop: false);

        // Нижняя часть тела — всегда пистолетный бег.
        AddFiltered("loco_fwd", Dir + "/Ricochet_Pistol _Run_Forward.fbx", lowerOnly: true);
        AddFiltered("loco_back", Dir + "/Ricochet_Pistol _Run_Backward.fbx", lowerOnly: true);
        AddFiltered("loco_left", Dir + "/Ricochet_Pistol_Strafe_Left.fbx", lowerOnly: true);
        AddFiltered("loco_right", Dir + "/Ricochet_Pistol_Strafe_Right.fbx", lowerOnly: true);

        // Верх: стойка из idle + рубящие взмахи (обе руки, v.2).
        AddFiltered("upper_default", Dir + "/ricochet_Idle.fbx", upperOnly: true);
        AddFiltered("swing_dagger_l", Dir + "/Ricochet_dagger_knife_left v.2.fbx", upperOnly: true, loop: false);
        AddFiltered("swing_dagger_r", Dir + "/Ricochet_dagger_knife_right v.2.fbx", upperOnly: true, loop: false);
        AddFiltered("swing_sword_l", Dir + "/Ricochet_Sword_Slash_left.fbx", upperOnly: true, loop: false);
        AddFiltered("swing_sword_r", Dir + "/Ricochet_Sword_Slash_right.fbx", upperOnly: true, loop: false);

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

        DeathClipLength = (float)_clips["death"].Length;
    }

    /// Вырезает FBX-клип (первый клип сцены), фильтрует треки по частям
    /// тела и ретаргетит пути на наш скелет. Плеер-получатель — Lower:
    /// библиотека общая, Upper берёт клипы отсюда (имена уникальны).
    private void AddFull(string name, string fbxPath, bool loop = true)
        => AddClip(name, fbxPath, lowerOnly: false, upperOnly: false, loop: loop);

    private void AddFiltered(string name, string fbxPath, bool lowerOnly = false, bool upperOnly = false, bool loop = true)
        => AddClip(name, fbxPath, lowerOnly, upperOnly, loop);

    private void AddClip(string name, string fbxPath, bool lowerOnly, bool upperOnly, bool loop)
    {
        var scene = GD.Load<PackedScene>(fbxPath);
        if (scene == null)
        {
            GD.PushWarning($"RicochetAnim: не загрузился {fbxPath}");
            return;
        }
        var inst = scene.Instantiate();
        var src = FindAnimationPlayer(inst);
        if (src == null || src.GetAnimationList().Length == 0)
        {
            GD.PushWarning($"RicochetAnim: нет клипов в {fbxPath}");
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
            // Путь трека вида «<узлы>:<кость>» — кость достаём строковым
            // разбором (в C#-обвязке NodePath нет доступа к сабнеймам).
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

    /// Полное имя клипа в библиотеках плееров.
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

    /// Прыжка у Рикошета нет — хук Тарантула, здесь сознательно пусто.
    public void PlayJump() { }

    /// Броска паутинной бомбы у Рикошета нет — хук Тарантула, пусто.
    public void PlayThrow() { }

    /// Двуручных кастов у Рикошета нет — хук Элементалиста, пусто.
    public void PlayTwoHand(string element) { }

    public void PlayDeath()
    {
        _dead = true;
        _upper.Stop();
        if (_lower.HasAnimation(C("death")))
            _lower.Play(C("death"), 0.1);
    }

    public void PlayMeleeSwing(string weaponId, int slotInstance)
    {
        if (_dead || _currentFamily != "melee") return;
        string family = weaponId is "ric_sword" or "ric_katana" ? "sword" : "dagger";
        if (!SwingClips.TryGetValue(family, out var clips)) return;
        // Экземпляр 1 — левая рука (L), иначе правая.
        string clip = clips[slotInstance == 1 ? 0 : 1];
        if (_upper.HasAnimation(C(clip)))
            _upper.Play(C(clip), 0.08);
    }

    private void OnUpperFinished(StringName clip)
    {
        if (_dead) return;
        // После одноразового взмаха возвращаемся в стойку.
        if (_upper.HasAnimation(clip)
            && _upper.GetAnimation(clip).LoopMode == Animation.LoopModeEnum.None)
            _upper.Play(C("upper_default"), 0.15);
    }

    // ---- Пер-кадровая логика (копия HeroAnimationController 22.11) ----

    public override void _PhysicsProcess(double delta)
    {
        if (_lower == null || _dead || _parent == null) return;

        float dt = (float)delta;
        Vector3 vel = _parent.Velocity;
        vel.Y = 0f;
        float speed = vel.Length();

        UpdateTarget(dt);
        UpdateRotation(dt, speed, vel);

        string family = DetectFamily();
        if (family != _currentFamily)
        {
            _currentFamily = family;
            _currentLocomotion = ""; // форс переключения клипа
            if (family == "melee")
                _upper.Play(C("upper_default"), 0.2);
            else
                _upper.Stop();
        }

        UpdateLocomotion(speed, vel);
    }

    /// Семья по экипированному оружию: винтовочная > огнестрел > мили.
    private string DetectFamily()
    {
        bool gun = false, rifle = false, melee = false;
        if (_parent != null)
        {
            foreach (var child in _parent.GetChildren())
            {
                if (child is not AutoWeapon w || w.Config == null) continue;
                switch (w.WeaponId)
                {
                    case "ric_rifle": rifle = true; break;
                    case "ric_pistol": case "ric_smg": case "ric_revolver": gun = true; break;
                    default:
                        if (w.WeaponId.StartsWith("ric_")) melee = true;
                        break;
                }
            }
        }
        return rifle ? "rifle" : gun ? "gun" : melee ? "melee" : "gun";
    }

    private void UpdateLocomotion(float speed, Vector3 vel)
    {
        bool melee = _currentFamily == "melee";
        string prefix = _currentFamily == "rifle" ? "gun_rifle" : "gun_pistol";
        string loco = melee ? "loco" : prefix;

        string target;
        if (speed < MoveThresholdMps)
        {
            // Покоя у Рикошета нет отдельного клипа: тихий бег на месте.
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
                a.Y = 0f; b.Y = 0f;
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
