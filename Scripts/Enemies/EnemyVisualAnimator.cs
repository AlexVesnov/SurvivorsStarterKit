using Godot;

namespace SuperheroSurvivors.Enemies;

/// Процедурная анимация врага (18.10): модели Tripo приходят без рига —
/// KayKit-AnimationTree снят. Живость даём кодом на ноде Visual:
/// прыжковый боб в движении (вместо шагов — орда читается как «саранча»),
/// наклон корпуса в бег + покачивание, дыхание на месте, выпад вперёд
/// при контактной атаке. Корень врага сам LookAt на героя каждый тик —
/// наклон пишем в локальный Rotation, он не накапливается.
/// Смерть («утонул») анимирует Enemy через твин — пока Dying=true,
/// этот скрипт перестаёт писать трансформ, чтобы не драться с твином.
public partial class EnemyVisualAnimator : Node3D
{
    // Прыжковый боб: амплитуда поднята до 0.12 м — при росте орды 2.45 м
    // и камере игры 0.06 м не читалось вообще (плейтест 18.10).
    private const float BobFrequency = 7.0f;
    private const float BobAmplitude = 0.12f;
    private const float IdleFrequency = 2.2f;
    private const float IdleAmplitude = 0.012f;

    // Наклон корпуса «в бег» (как у героя, LeanAngle 0.14) и покачивание
    // вокруг локальной оси X в такт бобу — заменяет отсутствие шагов ног.
    private const float RunLeanAngle = 0.16f;
    private const float RockAngle = 0.07f;

    /// Выпад при атаке: смещение вперёд (м, локально) и длительность.
    /// Локальный +Z — по направлению к герою (корень смотрит use_model_front).
    private const float LungeDistance = 0.5f;
    private const float LungeDuration = 0.3f;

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

        // Наклон «в бег» + покачивание в такт бобу. Поворот локальный:
        // корень каждый физ-тик LookAt-ит героя, накопления нет. Знак как у
        // героя (RotateObjectLocal(+Right, LeanAngle) — положительный X =
        // наклон вперёд при фронте +Z).
        float rock = Mathf.Sin(_animTime * BobFrequency) * RockAngle * speedFactor;
        Rotation = new Vector3(RunLeanAngle * speedFactor + rock, 0f, 0f);
    }
}
