using Godot;

namespace SuperheroSurvivors.Enemies;

/// Процедурная анимация врага (18.10): модели Tripo приходят без рига —
/// KayKit-AnimationTree снят. Живость даём кодом на ноде Visual:
/// боб в движении, дыхание на месте, выпад вперёд при контактной атаке.
/// Крен не крутим: корень врага сам LookAt на героя каждый тик.
/// Смерть («утонул») анимирует Enemy через твин — пока Dying=true,
/// этот скрипт перестаёт писать Position, чтобы не драться с твином.
public partial class EnemyVisualAnimator : Node3D
{
    private const float BobFrequency = 9.0f;
    private const float BobAmplitude = 0.06f;
    private const float IdleFrequency = 2.2f;
    private const float IdleAmplitude = 0.01f;

    /// Выпад при атаке: смещение вперёд (м, локально) и длительность.
    /// Локальный +Z — по направлению к герою (корень смотрит use_model_front).
    private const float LungeDistance = 0.35f;
    private const float LungeDuration = 0.28f;

    private Enemy _enemy;
    private Vector3 _lastParentPos;
    private float _animTime;
    private float _lungeLeft;

    /// Ставит Enemy при смерти: твин забирает Position на себя.
    public bool Dying { get; set; }

    public override void _Ready()
    {
        _enemy = GetParent() as Enemy;
        _lastParentPos = _enemy?.GlobalPosition ?? GlobalPosition;
    }

    /// Выпад при атаке. Зовёт только контактный PerformAttack базы —
    /// стрелки (RangedEnemy) не выпадают.
    public void OnParentAttack() => _lungeLeft = LungeDuration;

    public override void _Process(double delta)
    {
        if (Dying) return;

        float dt = (float)delta;
        _animTime += dt;

        // Скорость родителя по смещению позиции — универсально для любого
        // движения (преследование, кольцо лучника, отброс, энрейдж).
        float speedFactor = 0f;
        if (_enemy != null && dt > 0f)
        {
            Vector3 moved = _enemy.GlobalPosition - _lastParentPos;
            float refSpeed = Mathf.Max(0.1f, _enemy.MovementSpeed);
            speedFactor = Mathf.Clamp(moved.Length() / dt / refSpeed, 0f, 1f);
        }
        if (_enemy != null) _lastParentPos = _enemy.GlobalPosition;

        float bob = Mathf.Abs(Mathf.Sin(_animTime * BobFrequency)) * BobAmplitude * speedFactor;
        float idle = Mathf.Sin(_animTime * IdleFrequency) * IdleAmplitude * (1f - speedFactor);

        float lunge = 0f;
        if (_lungeLeft > 0f)
        {
            _lungeLeft = Mathf.Max(0f, _lungeLeft - dt);
            float t = 1f - _lungeLeft / LungeDuration; // 0..1
            lunge = LungeDistance * 4f * t * (1f - t); // парабола: рывок и возврат
        }

        Position = new Vector3(0f, bob + idle, lunge);
    }
}
