using Godot;

namespace SuperheroSurvivors.Players;

/// Анимационный контроллер героя (22.11, вариант 3 с консультации):
/// — локомоция 4-way: run_fwd/run_back/strafe_left/strafe_right по
///   направлению скорости В ЛОКАЛЬНОЙ системе визуала (бленд кроссфейдом);
/// — корень разворачивается к ближайшему врагу с гистерезисом смены цели
///   (порог по углу, перепроверка по интервалу), поворот ограничен по
///   скорости; без врагов — по направлению бега;
/// — руки разводятся и наводятся на цель аддитивной дельтой поверх
///   анимированной позы костей (в _process, после AnimationPlayer; схема
///   один в один повторяет калибровочную сцену Tools/calib_loadout.tscn —
///   по ней же подгоняется экипировка); углы — экспорты;
/// — полнотелые клипы (смерть) глушат слой: _dead замирает.
/// Сидит на ноде Visual. Ротацией визуала владеет только он (Player.cs
/// больше не делает LookAt по скорости, когда HasAnimations).
public partial class HeroAnimationController : Node3D, IHeroAnimController
{
    [Export] public float LocomotionFadeSec { get; set; } = 0.25f;
    [Export] public float MoveThresholdMps { get; set; } = 0.5f;

    [ExportGroup("Поворот корня")]
    [Export] public float TurnSpeedDeg { get; set; } = 540f;
    [Export] public float TargetSwitchAngleDeg { get; set; } = 18f;
    [Export] public float RetargetIntervalSec { get; set; } = 0.2f;

    [ExportGroup("Наведение рук")]
    [Export] public bool AimArms { get; set; } = true;
    [Export] public float MaxPitchDeg { get; set; } = 45f;
    /// Pitch, когда врагов рядом нет: руки всегда «в бою» (подняты вперёд),
    /// а не висят вдоль корпуса, как в исходном клипе бега.
    [Export] public float IdlePitchDeg { get; set; } = -30f;
    /// Разводка предплечий от оси корпуса (та же стойка, что даёт
    /// калибровочная сцена Tools/calib_loadout.tscn — значения должны
    /// совпадать, иначе подгонка оружия в сцене не перенесётся в игру).
    [Export] public float SpreadDeg { get; set; } = 28f;

    private AnimationPlayer _player;
    private CharacterBody3D _parent;
    private Skeleton3D _skeleton;
    private int _armL = -1;
    private int _armR = -1;

    private string _runFwd, _runBack, _strafeL, _strafeR, _idle, _death;

    private global::Enemy _lockedEnemy;
    private float _retargetCountdown;
    private bool _dead;
    private string _currentLocomotion = "";

    /// Длительность смертного клипа (полная — герой один, SceneTree на
    /// паузе, торопиться некуда).
    public float DeathClipLength { get; private set; } = 2.0f;

    public bool HasAnimations => _idleClip != null || _runFwd != null;
    private string _idleClip => _idle ?? _runFwd;

    public override void _Ready()
    {
        _parent = GetParent() as CharacterBody3D;
        _player = FindAnimationPlayer(this);
        if (_player == null) return;
        // Die() в Player ставит паузу дерева сразу — смертный клип должен
        // играть поверх паузы, иначе поражение визуально мгновенное.
        _player.ProcessMode = ProcessModeEnum.Always;
        _player.AnimationFinished += OnAnimationFinished;
        MapClips();

        if (AimArms)
        {
            _skeleton = FindSkeleton(this);
            if (_skeleton != null)
            {
                // Разводка кладётся дельтой поверх анимированной позы кости
                // ОДИН раз за кадр — строго по схеме калибровочной сцены.
                // ProcessPriority=100: обрабатываемся ПОСЛЕ AnimationPlayer
                // (у него приоритет 0), читаем уже проигранные ключи.
                // SkeletonModifier3D для этого НЕ подходит: скелет обновляется
                // дважды за кадр (физика+рендер), а ключи перезаписывают
                // позу один раз — дельта накапливалась, отрисованная кисть
                // и крепление оружия расходились на лишнюю дельту.
                ProcessPriority = 100;
                _armL = FindBoneByNamePart("leftarm");
                _armR = FindBoneByNamePart("rightarm");
            }
        }
    }

    private int FindBoneByNamePart(string part)
    {
        for (int i = 0; i < _skeleton.GetBoneCount(); i++)
        {
            if (_skeleton.GetBoneName(i).ToLowerInvariant().Contains(part))
                return i;
        }
        GD.PushWarning($"HeroAnimationController: кость '*{part}*' не найдена");
        return -1;
    }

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
        foreach (var c in n.GetChildren())
        {
            var r = FindSkeleton(c);
            if (r != null) return r;
        }
        return null;
    }

    /// Маппинг по именам клипов GLB (сборка Blender даёт ровно такие),
    /// с keyword-фолбэком под будущие добавки.
    private void MapClips()
    {
        foreach (var name in _player.GetAnimationList())
        {
            var n = name.ToLowerInvariant();
            if (n.Contains("run_fwd") || n.Contains("run forward")) SetOnce(ref _runFwd, name);
            if (n.Contains("run_back") || n.Contains("backward")) SetOnce(ref _runBack, name);
            if (n.Contains("strafe_left") || n.Contains("strafe left")) SetOnce(ref _strafeL, name);
            if (n.Contains("strafe_right") || n.Contains("strafe right")) SetOnce(ref _strafeR, name);
            if (n.Contains("pistol") && n.Contains("idle")) SetOnce(ref _idle, name);
            if (n.Contains("death") || n.Contains("die")) SetOnce(ref _death, name);
        }
        // Фолбэки: любой idle/run по ключевым словам.
        foreach (var name in _player.GetAnimationList())
        {
            var n = name.ToLowerInvariant();
            if (n.Contains("idle")) SetOnce(ref _idle, name);
            if (_runFwd == null && n.Contains("run")) SetOnce(ref _runFwd, name);
        }

        Loop(_runFwd); Loop(_runBack); Loop(_strafeL); Loop(_strafeR); Loop(_idle);

        if (_death != null)
            DeathClipLength = (float)_player.GetAnimation(_death).Length;
        if (_runBack == null) _runBack = _runFwd;
        if (_strafeL == null) _strafeL = _runFwd;
        if (_strafeR == null) _strafeR = _runFwd;
    }

    private static void SetOnce(ref string slot, string value) => slot ??= value;

    private void Loop(string clip)
    {
        if (clip == null) return;
        var a = _player.GetAnimation(clip);
        if (a != null) a.LoopMode = Animation.LoopModeEnum.Linear;
    }

    private void OnAnimationFinished(StringName clip) { }

    public void PlayDash() { /* резерв: клипа рывка пока нет */ }

    public void PlayHit() { /* резерв: реакции на урон пока нет */ }

    /// Поражение: полнотелый клип поверх паузы дерева (ProcessMode Always).
    public void PlayDeath()
    {
        _dead = true;
        if (_death != null) _player.Play(_death, 0.1);
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_player == null || _dead) return;

        float dt = (float)delta;
        Vector3 vel = _parent?.Velocity ?? Vector3.Zero;
        vel.Y = 0f;
        float speed = vel.Length();

        UpdateTarget(dt);
        UpdateRotation(dt, speed, vel);
        UpdateLocomotion(speed, vel);
    }

    /// Разводка рук: дельта P·S поверх анимированной позы предплечий.
    /// Ключи клипа каждый кадр перезаписывают позу костей (треки есть),
    /// поэтому накопления нет — как в калибровочной сцене. Если анимация
    /// не играет (пауза клипа), позу не трогаем — иначе дельта набежала бы.
    public override void _Process(double delta)
    {
        if (_dead || _skeleton == null || _armL < 0 || _armR < 0) return;
        if (_player == null || !_player.IsPlaying()) return;

        float pitchRad = Mathf.DegToRad(ComputePitchDeg());
        float spreadRad = Mathf.DegToRad(SpreadDeg);

        // Локальные оси кости Mixamo (Y — вдоль кости). ВАЖНО: в Godot
        // forward = −Z, поэтому «ось +Z» — это Vector3.Back. Разводка:
        // левая −28° вокруг +Z, правая +28°; питч вокруг +X; порядок P·S
        // — точь-в-точь как Basis.from_euler в калибровочной сцене.
        var deltaL = new Basis(Vector3.Right, pitchRad)
                   * new Basis(Vector3.Back, -spreadRad);
        var deltaR = new Basis(Vector3.Right, pitchRad)
                   * new Basis(Vector3.Back, spreadRad);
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
            pitch = Mathf.RadToDeg(Mathf.Atan2(-to.Y, dxz)); // > 0 — цель выше
            pitch = Mathf.Clamp(pitch, -MaxPitchDeg, MaxPitchDeg);
        }
        return pitch;
    }

    // ---- Цель и поворот корня ----

    private void UpdateTarget(float dt)
    {
        _retargetCountdown -= dt;
        if (_retargetCountdown > 0f) return;
        _retargetCountdown = RetargetIntervalSec;

        var gm = global::GameManager.Instance;
        if (gm == null) return;
        var candidate = gm.NearestEnemy(GlobalPosition);

        // Текущая цель жива? Не трогаем.
        if (_lockedEnemy != null
            && GodotObject.IsInstanceValid(_lockedEnemy)
            && !_lockedEnemy.IsDead)
        {
            // Гистерезис: новая цель принимается, только если её направление
            // заметно (по порогу угла) отличается от направления старой —
            // иначе при двух равноудалённых врагах корень дёргается.
            if (candidate != null && candidate != _lockedEnemy)
            {
                Vector3 a = (_lockedEnemy.GlobalPosition - GlobalPosition);
                Vector3 b = (candidate.GlobalPosition - GlobalPosition);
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

        // Модель из Mixamo смотрит «лицом» в +Z (проверено в игре 22.11:
        // с -Z герой разворачивался спиной к цели).
        float wantYaw = Mathf.Atan2(dir.X, dir.Z);
        float curYaw = GlobalRotation.Y;
        float maxStep = Mathf.DegToRad(TurnSpeedDeg) * dt;
        float newYaw = MoveAngleToward(curYaw, wantYaw, maxStep);
        GlobalRotation = new Vector3(0f, newYaw, 0f);
    }

    /// Кратчайший поворот yaw к цели с ограничением шага (через wrap в ±π).
    private static float MoveAngleToward(float from, float to, float maxStep)
    {
        float diff = Mathf.Wrap(to - from, -Mathf.Pi, Mathf.Pi);
        return from + Mathf.Clamp(diff, -maxStep, maxStep);
    }

    // ---- Локомоция 4-way ----

    private void UpdateLocomotion(float speed, Vector3 vel)
    {
        string target;
        if (speed < MoveThresholdMps)
        {
            target = _idleClip;
        }
        else
        {
            // Скорость в локальной системе визуала: +Z = вперёд (лицо модели),
            // +X = вправо.
            Vector3 local = GlobalTransform.Basis.Inverse() * vel;
            float fwd = local.Z;    // > 0 — движение вперёд
            float right = local.X;  // > 0 — вправо
            if (Mathf.Abs(fwd) >= Mathf.Abs(right))
                target = fwd >= 0f ? _runFwd : _runBack;
            else
                target = right >= 0f ? _strafeR : _strafeL;
        }
        if (target == null) return;
        if (target == _currentLocomotion) return;
        _currentLocomotion = target;
        _player.Play(target, LocomotionFadeSec);
    }
}
