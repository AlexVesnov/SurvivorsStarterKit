using Godot;
using SuperheroSurvivors.Core;
using SuperheroSurvivors.Enemies;

public partial class Enemy : AnimatableBody3D
{
    /// Класс назначает EnemyManager при спавне. Нужен врагу для
    /// приоритета комбо: боссы получают урон комбо в первую очередь.
    [Export]
    public EnemyClass Class { get; set; } = EnemyClass.Minion;

    /// Приоритет цели для комбо. Больше = важнее: комбо с лимитом целей
    /// бьёт сначала по высокоприоритетным (решение владельца: боссы и
    /// элиты — в первую очередь, орда — по остаточному принципу).
    /// Значение = числовой класс: Boss (100) выше любого обычного;
    /// в M3 элиты/мини-боссы займут промежуточные значения.
    public int ComboPriority => (int)Class;

    /// Вне лимита целей комбо, начиная с этого приоритета: мини-боссы/боссы
    /// ВСЕГДА получают урон комбо, лимит MaxTargets считает только орду
    /// (решение владельца, день 5). Диапазоны классов: 0–9 орда, 10–49 элита
    /// (M3, лимит действует), 50+ мини-боссы и выше (лимит не действует).
    public const int ComboLimitExemptPriority = 50;

    public bool IsComboLimitExempt => ComboPriority >= ComboLimitExemptPriority;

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
    // Stunned (M2): движение и атака заморожены, горение тикает.
    // Marked — дальше по контенту, заявки приезжают через DamageInfo уже сейчас.
    private const float BurningDpsPerStack = 1f;
    private const float BurnTickSec = 0.5f;
    private float _burnDps;
    private double _burnUntil;
    private double _burnAppliedAt;   // когда последний раз подожгли — окно тайминг-бонуса
    private float _burnTickLeft;

    private double _stunUntil;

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

        // Stunned: заморожены движение и атака. Горение и затухание отброса
        // продолжаются — стан не отменяет уже висящие эффекты.
        bool stunned = IsStunned();
        if (!stunned)
        {
            Vector3 direction = (_gameManager.Player.GlobalPosition - GlobalPosition).LimitLength();
            Vector3 velocity = MovementSpeed * direction + SeparationPush;
            GlobalPosition += (float)delta * velocity;

            if (_attackCooldown.TimeLeft <= 0 && IsPlayerInAttackRange)
            {
                _attackCooldown.Start();
                _gameManager.Player.TakeDamages(DamageInfo.Auto("enemy", Damages, DamageType.Kinetic));
            }
        }
        SeparationPush = Vector3.Zero;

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

        if (!stunned && GlobalPosition.DistanceSquaredTo(_gameManager.Player.GlobalPosition) > 0.01f)
            LookAt(_gameManager.Player.GlobalPosition, Vector3.Up, true);
    }

    public void ApplyKnockback(Vector3 impulse) => _knockback += impulse;

    /// Статусы из DamageInfo. Запросы HasStatus/ConsumeStatus — для
    /// комбо-детектора (M2): он читает состояние ДО удара способностью
    /// и решает про множитель/казнь, не залезая в приватные поля врага.
    public void ApplyStatus(StatusApplication status)
    {
        double now = _gameManager.GameTime;
        switch (status.Type)
        {
            case StatusType.Burning:
                _burnDps = Mathf.Max(_burnDps, status.Stacks * BurningDpsPerStack);
                _burnUntil = Mathf.Max(_burnUntil, now + status.DurationSec);
                _burnAppliedAt = now; // реапликей обновляет окно тайминг-бонуса
                break;
            case StatusType.Stunned:
                _stunUntil = Mathf.Max(_stunUntil, now + status.DurationSec);
                break;
        }
    }

    public bool HasStatus(StatusType type) => type switch
    {
        StatusType.Burning => _burnUntil > _gameManager.GameTime,
        StatusType.Stunned => IsStunned(),
        _ => false,
    };

    /// Когда статус был применён в последний раз (игровое время).
    /// Для Burning — момент последнего поджога; нужно окну тайминг-бонуса.
    public double StatusAppliedAt(StatusType type) => type switch
    {
        StatusType.Burning => _burnAppliedAt,
        _ => 0,
    };

    /// Расход статуса эффектом комбо (детонация съедает Burning).
    public void ConsumeStatus(StatusType type)
    {
        switch (type)
        {
            case StatusType.Burning:
                _burnUntil = 0;
                _burnDps = 0;
                break;
            case StatusType.Stunned:
                _stunUntil = 0;
                break;
        }
    }

    private bool IsStunned() => _stunUntil > _gameManager.GameTime;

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
