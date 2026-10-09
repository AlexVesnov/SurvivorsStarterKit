using Godot;
using SuperheroSurvivors.Core;

public partial class Enemy : AnimatableBody3D
{
    [Export]
    public int Lifepoints { get; set; } = 10;

    [Export]
    public uint Damages { get; set; } = 2;

    [Export]
    public float MovementSpeed = 4f;

    [Export]
    public int Experience { get; private set; } = 1;

    /// Внешний толчок от разделения орды. Задаёт EnemyManager, обнуляется каждый тик.
    public Vector3 SeparationPush;

    /// Импульс отталкивания от оружия (Knockback). Затухает в _PhysicsProcess.
    private Vector3 _knockback;

    // Burning (M1, первый статус): дот 1 урон/сек на стак, тик раз в 0,5 с.
    // Stunned и Marked — M2, заявки приезжают через DamageInfo уже сейчас.
    private const float BurningDpsPerStack = 1f;
    private const float BurnTickSec = 0.5f;
    private float _burnDps;
    private double _burnUntil;
    private float _burnTickLeft;

    private GameManager _gameManager;
    private GpuParticles3D _damageParticles;
    private Timer _attackCooldown;

    public bool IsPlayerInAttackRange => (_gameManager.Player.GlobalPosition - GlobalPosition).Length() <= 2f;

    public override void _Ready()
    {
        _gameManager = GetNode<GameManager>("/root/GameManager");
        _damageParticles = GetNode<GpuParticles3D>("DamageParticles");
        _attackCooldown = GetNode<Timer>("AttackCooldown");
        AddToGroup("enemies");
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_gameManager.Player == null) return;

        Vector3 direction = (_gameManager.Player.GlobalPosition - GlobalPosition).LimitLength();
        Vector3 velocity = MovementSpeed * direction + SeparationPush;
        GlobalPosition += (float)delta * velocity;
        SeparationPush = Vector3.Zero;

        if (_attackCooldown.TimeLeft <= 0 && IsPlayerInAttackRange)
        {
            _attackCooldown.Start();
            _gameManager.Player.TakeDamages(DamageInfo.Auto("enemy", Damages, DamageType.Kinetic));
        }

        if (IsQueuedForDeletion()) return;

        // Отброс от оружия: импульс движения с затуханием, не стакается бесконечно.
        if (_knockback.LengthSquared() > 0.0004f)
        {
            GlobalPosition += _knockback * (float)delta;
            _knockback = _knockback.MoveToward(Vector3.Zero, 10f * (float)delta);
        }

        // Горение: тикает пока _burnUntil в будущем; реапликей берётся
        // максимум стаков и продлевается время.
        if (_burnUntil > _gameManager.GameTime)
        {
            _burnTickLeft -= (float)delta;
            if (_burnTickLeft <= 0f)
            {
                _burnTickLeft = BurnTickSec;
                TakeDamages(DamageInfo.Auto("burning", _burnDps * BurnTickSec, DamageType.Fire));
            }
        }

        if (direction != Vector3.Zero)
            LookAt(_gameManager.Player.GlobalPosition, Vector3.Up, true);
    }

    public void ApplyKnockback(Vector3 impulse) => _knockback += impulse;

    /// Статусы из DamageInfo. Burning работает; Stunned/Marked — M2,
    /// заявки уже ездят по трубе, реализация появится с комбо-детектором.
    public void ApplyStatus(StatusApplication status)
    {
        switch (status.Type)
        {
            case StatusType.Burning:
                _burnDps = Mathf.Max(_burnDps, status.Stacks * BurningDpsPerStack);
                _burnUntil = Mathf.Max(_burnUntil, _gameManager.GameTime + status.DurationSec);
                break;
        }
    }

    public void TakeDamages(DamageInfo info)
    {
        _damageParticles.Restart();

        if (info.Statuses.Count > 0)
        {
            foreach (var status in info.Statuses)
                ApplyStatus(status);
        }

        Lifepoints -= (int)info.Amount;
        if (Lifepoints > 0)
        {
            GameEvents.RaiseEnemyDamaged(this, info);
            return;
        }

        GameEvents.RaiseEnemyDamaged(this, info);
        GameEvents.RaiseEnemyDied(this);
        _gameManager.OnEnemyKilled(this);
        QueueFree();
    }
}
