using Godot;
using SuperheroSurvivors.Core;
using SuperheroSurvivors.Enemies;

/// M7: game feel — hit-stop, слоу-мо, скриншейк одной точкой.
/// VFX-03: единственный владелец итогового Camera3D.Position. Обычный
/// deterministic shake и explosion trauma суммируются и ограничиваются здесь.
public partial class GameFeel : Node
{
    public static GameFeel Instance { get; private set; }

    [Export] public float HitStopDurationSec { get; set; } = 0.045f;
    [Export] public float HitStopScale { get; set; } = 0.25f;
    [Export] public float HitStopMinDamage { get; set; } = 12f;
    [Export] public float SlowMoScale { get; set; } = 0.35f;
    [Export] public float SlowMoDurationSec { get; set; } = 0.28f;
    [Export] public float ShakeMax { get; set; } = 0.35f;
    [Export] public float ShakeDecayPerSec { get; set; } = 5f;
    [Export] public float ShakeMaxOffsetMeters { get; set; } = 0.22f;
    [Export] public float CombinedShakeMaxOffsetMeters { get; set; } = 0.3f;

    private const float CastStopWindowSec = 0.12f;

    private float _tsScale = 1f;
    private float _tsLeftSec;
    private string _lastStopCastId = "";
    private ulong _lastStopCastMsec;

    private float _shake;
    private double _shakeT;
    private float _explosionTrauma;
    private float _explosionDecay = 1.7f;
    private int _explosionPriority;
    private Vector3 _explosionOffset;
    private Camera3D _camera;
    private Vector3 _cameraBase;
    private bool _hasCameraBase;

    public override void _Ready()
    {
        Instance = this;
        ProcessMode = ProcessModeEnum.Always;
        GameEvents.EnemyDamaged += OnEnemyDamaged;
        GameEvents.EnemyDied += OnEnemyDied;
        GameEvents.ComboTriggered += OnComboTriggered;
        GameEvents.PlayerDamaged += OnPlayerDamaged;
    }

    public override void _ExitTree()
    {
        if (Instance == this) Instance = null;
        GameEvents.EnemyDamaged -= OnEnemyDamaged;
        GameEvents.EnemyDied -= OnEnemyDied;
        GameEvents.ComboTriggered -= OnComboTriggered;
        GameEvents.PlayerDamaged -= OnPlayerDamaged;
        RestoreCamera();
        Engine.TimeScale = 1.0;
    }

    public void HitStop(float durationSec, float scale)
    {
        if (GetTree().Paused) return;
        if (durationSec <= 0f || scale <= 0.01f) return;
        scale = Mathf.Min(scale, 1f);
        var merged = GameFeelMath.MergeRequest(_tsScale, _tsLeftSec, scale, durationSec);
        _tsScale = merged.Scale;
        _tsLeftSec = merged.Duration;
        Engine.TimeScale = _tsScale;
    }

    public void Shake(float strength) => _shake = Mathf.Min(_shake + strength, ShakeMax);

    /// Мировой VFX передаёт силу, дистанционный радиус, длительность и приоритет.
    /// Камера здесь не ищется: дистанция вычисляется от уже известного Player.
    public void ShakeWorld(Vector3 source, float strength, float reach,
        float durationSec, int priority = 0)
    {
        var player = GameManager.Instance?.Player;
        if (player == null || !GodotObject.IsInstanceValid(player) || reach <= 0f) return;
        float distance = (player.GlobalPosition - source).Length();
        if (distance >= reach) return;
        AddExplosionTrauma(strength * (1f - distance / reach), durationSec, priority);
    }

    public void AddExplosionTrauma(float amount, float durationSec, int priority = 0)
    {
        if (amount <= 0f || durationSec <= 0f) return;
        if (_explosionTrauma > 0f && priority < _explosionPriority) return;
        bool wasActive = _explosionTrauma > 0f;
        _explosionTrauma = Mathf.Min(1f, _explosionTrauma + amount);
        _explosionDecay = wasActive
            ? Mathf.Max(_explosionDecay, 1f / durationSec)
            : 1f / durationSec;
        _explosionPriority = priority;
    }

    public override void _Process(double delta)
    {
        double realDelta = Engine.TimeScale > 0.0001 ? delta / Engine.TimeScale : delta;
        if (_tsLeftSec > 0f)
        {
            _tsLeftSec -= (float)realDelta;
            if (_tsLeftSec <= 0f)
            {
                _tsLeftSec = 0f;
                _tsScale = 1f;
                Engine.TimeScale = 1.0;
            }
        }
        UpdateShake(realDelta, delta);
    }

    private void OnEnemyDamaged(Enemy enemy, DamageResult info)
    {
        if (!GameFeelMath.ShouldHitStop(info.ActualHpRemoved, info.IsAbility, info.IsCrit, HitStopMinDamage))
            return;
        ulong now = Time.GetTicksMsec();
        if (info.CastId.Length > 0 && info.CastId == _lastStopCastId
            && now - _lastStopCastMsec < (ulong)(CastStopWindowSec * 1000f)) return;
        _lastStopCastId = info.CastId;
        _lastStopCastMsec = now;
        HitStop(HitStopDurationSec, HitStopScale);
        Shake(Mathf.Min(info.ActualHpRemoved * 0.006f, 0.15f));
    }

    private void OnEnemyDied(Enemy enemy, DamageResult info)
    {
        if (enemy.Class.IsBoss())
        {
            Shake(0.35f);
            HitStop(0.06f, 0.3f);
        }
        else if (enemy.Class.IsMiniBossOrAbove())
        {
            Shake(0.2f);
            HitStop(0.03f, 0.35f);
        }
        else if (enemy.Class.IsElite()) Shake(0.08f);
    }

    private void OnComboTriggered(string comboName, Vector3 position)
    {
        HitStop(SlowMoDurationSec, SlowMoScale);
        Shake(0.15f);
    }

    private void OnPlayerDamaged(float amount)
        => Shake(Mathf.Min(0.08f + amount * 0.008f, 0.3f));

    private void UpdateShake(double realDelta, double scaledDelta)
    {
        bool regularActive = _shake > 0.0001f;
        bool explosionActive = _explosionTrauma > 0f;
        if (!regularActive && !explosionActive)
        {
            if (_shake != 0f || _hasCameraBase) { _shake = 0f; RestoreCamera(); }
            return;
        }

        var cam = ResolveCamera();
        if (cam == null)
        {
            _shake = 0f;
            _explosionTrauma = 0f;
            return;
        }
        if (!_hasCameraBase)
        {
            _cameraBase = cam.Position;
            _hasCameraBase = true;
        }

        Vector3 offset = Vector3.Zero;
        if (regularActive)
        {
            _shakeT += realDelta * 30.0;
            float amp = Mathf.Min(_shake, ShakeMaxOffsetMeters);
            var (x, y, z) = GameFeelMath.ShakeOffset(amp, _shakeT);
            offset += new Vector3(x, y, z);
            _shake = GameFeelMath.Decay(_shake, ShakeDecayPerSec, (float)realDelta);
        }
        if (explosionActive && !GetTree().Paused)
        {
            // Сохраняем старую trauma-формулу, scaled delta и ровно два RNG-roll
            // на активный кадр старого CameraShaker, включая финальный кадр.
            _explosionTrauma = Mathf.Max(0f,
                _explosionTrauma - (float)scaledDelta * _explosionDecay);
            float s = _explosionTrauma * _explosionTrauma * 0.3f;
            float x = (float)GD.RandRange(-s, s);
            float z = (float)GD.RandRange(-s, s);
            _explosionOffset = _explosionTrauma > 0f ? new Vector3(x, 0f, z) : Vector3.Zero;
            if (_explosionTrauma <= 0f) _explosionPriority = 0;
        }
        offset += _explosionOffset;
        if (!explosionActive) _explosionOffset = Vector3.Zero;
        cam.Position = _cameraBase + offset.LimitLength(CombinedShakeMaxOffsetMeters);
    }

    private void RestoreCamera()
    {
        if (_hasCameraBase && _camera != null && GodotObject.IsInstanceValid(_camera))
            _camera.Position = _cameraBase;
        _hasCameraBase = false;
    }

    private Camera3D ResolveCamera()
    {
        if (_camera != null && GodotObject.IsInstanceValid(_camera)) return _camera;
        _hasCameraBase = false;
        var gm = GetNodeOrNull<GameManager>("/root/GameManager");
        _camera = gm?.Player?.GetNodeOrNull<Camera3D>("Camera3D");
        return _camera;
    }
}
