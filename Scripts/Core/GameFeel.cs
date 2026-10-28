using Godot;
using SuperheroSurvivors.Core;
using SuperheroSurvivors.Enemies;

/// M7: game feel — hit-stop, слоу-мо, скриншейк одной точкой.
/// Подписан на GameEvents, крутит Engine.TimeScale (hit-stop/слоу-мо) и
/// трясёт камеру героя с затуханием. ProcessMode Always: отсчёт эффектов
/// идёт в реальном времени — таймскейл не «зависает» после паузы (магазин,
/// левел-ап) и корректно восстанавливается. На паузе новые эффекты не стартуют.
public partial class GameFeel : Node
{
    [Export] public float HitStopDurationSec { get; set; } = 0.045f;
    [Export] public float HitStopScale { get; set; } = 0.25f;
    [Export] public float HitStopMinDamage { get; set; } = 12f;
    [Export] public float SlowMoScale { get; set; } = 0.35f;
    [Export] public float SlowMoDurationSec { get; set; } = 0.28f;
    [Export] public float ShakeMax { get; set; } = 0.35f;
    [Export] public float ShakeDecayPerSec { get; set; } = 5f;
    [Export] public float ShakeMaxOffsetMeters { get; set; } = 0.22f;

    /// Минимум между стопами одного каста: AoE бьёт 20 врагов за кадр —
    /// стоп должен сработать один раз на применение способности.
    private const float CastStopWindowSec = 0.12f;

    private float _tsScale = 1f;
    private float _tsLeftSec;
    private string _lastStopCastId = "";
    private ulong _lastStopCastMsec;

    private float _shake;
    private double _shakeT;
    private Camera3D _camera;
    private Vector3 _cameraBase;
    private bool _hasCameraBase;

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        GameEvents.EnemyDamaged += OnEnemyDamaged;
        GameEvents.EnemyDied += OnEnemyDied;
        GameEvents.ComboTriggered += OnComboTriggered;
        GameEvents.PlayerDamaged += OnPlayerDamaged;
    }

    public override void _ExitTree()
    {
        // Чеклист плейтеста: подписка на статический GameEvents без отписки
        // даёт ObjectDisposedException после рестарта сцены.
        GameEvents.EnemyDamaged -= OnEnemyDamaged;
        GameEvents.EnemyDied -= OnEnemyDied;
        GameEvents.ComboTriggered -= OnComboTriggered;
        GameEvents.PlayerDamaged -= OnPlayerDamaged;
        Engine.TimeScale = 1.0;
    }

    /// Публичный API (в т.ч. для headless-чеков): запрос hit-stop/слоу-мо.
    /// Стражи: нулевой/отрицательный масштаб или длительность игнорируем —
    /// баг 28.10: экспорты, сохранённые в сцене как null, читались как 0,
    /// TimeScale вставал в 0 навсегда (восстановление не отрабатывало).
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

    public override void _Process(double delta)
    {
        // delta приходит уже умноженным на таймскейл — реальное время
        // восстанавливаем делением, чтобы эффект длился секунды, а не кадры.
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

        UpdateShake(realDelta);
    }

    private void OnEnemyDamaged(Enemy enemy, DamageInfo info)
    {
        if (!GameFeelMath.ShouldHitStop(info.Amount, info.IsAbility, info.IsCrit, HitStopMinDamage))
            return;

        // Один стоп на каст (CastId общий у всех попаданий применения).
        ulong now = Time.GetTicksMsec();
        if (info.CastId.Length > 0
            && info.CastId == _lastStopCastId
            && now - _lastStopCastMsec < (ulong)(CastStopWindowSec * 1000f))
            return;

        _lastStopCastId = info.CastId;
        _lastStopCastMsec = now;
        HitStop(HitStopDurationSec, HitStopScale);
        Shake(Mathf.Min(info.Amount * 0.006f, 0.15f));
    }

    private void OnEnemyDied(Enemy enemy, DamageInfo info)
    {
        // Именные элиты/мини-боссы (21+/51+) — по диапазону класса.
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
        else if (enemy.Class.IsElite())
        {
            Shake(0.08f);
        }
    }

    private void OnComboTriggered(string comboName, Vector3 position)
    {
        // Слоу-мо на финишерах и детонациях — драматургия комбо (раздел 8).
        HitStop(SlowMoDurationSec, SlowMoScale);
        Shake(0.15f);
    }

    private void OnPlayerDamaged(float amount)
    {
        // Получили по морде — отклик чуть сильнее обычной тряски.
        Shake(Mathf.Min(0.08f + amount * 0.008f, 0.3f));
    }

    private void UpdateShake(double realDelta)
    {
        if (_shake <= 0.0001f)
        {
            if (_shake != 0f || _hasCameraBase) { _shake = 0f; RestoreCamera(); }
            return;
        }

        var cam = ResolveCamera();
        if (cam == null) { _shake = 0f; return; }

        if (!_hasCameraBase)
        {
            _cameraBase = cam.Position;
            _hasCameraBase = true;
        }

        _shakeT += realDelta * 30.0;
        float amp = Mathf.Min(_shake, ShakeMaxOffsetMeters);
        var (x, y, z) = GameFeelMath.ShakeOffset(amp, _shakeT);
        cam.Position = _cameraBase + new Vector3(x, y, z);
        _shake = GameFeelMath.Decay(_shake, ShakeDecayPerSec, (float)realDelta);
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
