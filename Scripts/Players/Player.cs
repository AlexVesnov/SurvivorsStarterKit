using Godot;
using System;
using SuperheroSurvivors.Core;

public partial class Player : CharacterBody3D
{
    [Export]
    public float Speed { get; private set; } = 5.0f;

    public StatBlock Stats { get; } = new();

    private float _lifepoints;

    private GameManager _gameManager;
    private Node3D _visual;
    private AnimationTree _animationTree;
    public float gravity = ProjectSettings.GetSetting("physics/3d/default_gravity").AsSingle();

    public float CurrentHealth => _lifepoints;

    /// Остаток щита (M6, «Эгида»): поглощает урон до обнуления, HP не трогает.
    /// Регенерируется самим оружием по своему кулдауну, между уровнями
    /// не переносится (заряд — внутриуровневый ресурс).
    public float ShieldPoints { get; private set; }

    /// Срок жизни текущего заряда (игровое время; 0 = не истекает).
    /// «Стена» (M6.3) даёт большой щит с ограничением по времени.
    private double _shieldUntil;

    /// Щит жив, только если есть заряд и не вышел срок.
    public bool HasActiveShield
        => ShieldPoints > 0f
        && (_shieldUntil <= 0.0 || GameManager.Instance.GameTime < _shieldUntil);

    /// Полная перезарядка щита до величины заряда оружия (не стакается).
    /// durationSec > 0 — заряд сгорает через это время (способность «Стена»).
    public void SetShield(float charge, double durationSec = 0.0)
    {
        ShieldPoints = Mathf.Max(0f, charge);
        double now = GameManager.Instance?.GameTime ?? 0.0;
        _shieldUntil = durationSec > 0.0 ? now + durationSec : 0.0;
    }

    /// Внешняя скорость, которую способности (рывок) задают герою вручную.
    /// Пока не Vector3.Zero — обычный ввод движения игнорируется.
    /// Задаётся только с физического тика, рендером не трогается.
    public Vector3 ExternalVelocity { get; set; } = Vector3.Zero;

    /// Неуязвимость: рывок проходит сквозь врагов без получения урона.
    public bool Invulnerable { get; set; }

    public override void _Ready()
    {
        _gameManager = GetNode<GameManager>("/root/GameManager");
        _gameManager.Player = this;

        // 100 HP: цель баланса M3 — удар элиты (~35–45) ощутим, мини-босс
        // (50+) убивает за 2–3 удара, вампиризм — подушка против чип-урона
        // орды, а не неуязвимость (плейтест M3: 200 HP + 100% вампиризма
        // позволяли танчить всё).
        Stats.SetBase(StatType.MaxHealth, 100f);
        Stats.SetBase(StatType.Armor, 0f);
        Stats.SetBase(StatType.MoveSpeed, Speed);
        Stats.SetBase(StatType.Damage, 1f);
        Stats.SetBase(StatType.MeleeDamage, 1f);
        Stats.SetBase(StatType.RangedDamage, 1f);
        Stats.SetBase(StatType.AttackSpeed, 1f);
        Stats.SetBase(StatType.CritChance, 0.05f);
        Stats.SetBase(StatType.CritMultiplier, 2f);
        Stats.SetBase(StatType.PickupRadius, 2.5f);
        Stats.SetBase(StatType.AreaScale, 1f);
        _lifepoints = Stats.Final(StatType.MaxHealth);
        _gameManager.UpdateLifeBar();

        _visual = GetNode<Node3D>("Visual");
        _animationTree = GetNode<AnimationTree>("AnimationTree");
    }

    public override void _PhysicsProcess(double delta)
    {
        Vector3 velocity = Velocity;

        if (!IsOnFloor())
            velocity.Y -= gravity * (float)delta;

        Vector2 inputDir = Input.GetVector("left", "right", "up", "down");
        Vector3 direction = (Transform.Basis * new Vector3(inputDir.X, 0, inputDir.Y)).Normalized();
        float speed = Stats.Final(StatType.MoveSpeed);

        if (ExternalVelocity != Vector3.Zero)
        {
            // Рывок: способность управляет движением, ввод игнорируется.
            velocity.X = ExternalVelocity.X;
            velocity.Z = ExternalVelocity.Z;
        }
        else if (direction != Vector3.Zero)
        {
            velocity.X = direction.X * speed;
            velocity.Z = direction.Z * speed;
        }
        else
        {
            velocity.X = Mathf.MoveToward(Velocity.X, 0, speed);
            velocity.Z = Mathf.MoveToward(Velocity.Z, 0, speed);
        }

        Velocity = velocity;
        MoveAndSlide();

        velocity.Y = 0;
        _animationTree.Set("parameters/walking/blend_amount", velocity.LimitLength(1).Length());
        if (Mathf.IsZeroApprox(velocity.Length())) return;

        _visual.LookAt(Position + 10 * velocity, Vector3.Up, true);
    }

    public void TakeDamages(DamageInfo info)
    {
        if (Invulnerable) return; // рывок: супергерой проходит сквозь орду

        float damage = Math.Max(1f, info.Amount - Stats.Final(StatType.Armor));

        // Щит «Эгиды» ест урон первым (сгоревший по времени заряд не считается).
        if (HasActiveShield)
        {
            float absorbed = Math.Min(ShieldPoints, damage);
            ShieldPoints -= absorbed;
            damage -= absorbed;
        }

        _lifepoints = Math.Clamp(_lifepoints - damage, 0, Stats.Final(StatType.MaxHealth));
        GameEvents.RaisePlayerDamaged(damage);

        if (_lifepoints <= 0)
            Die();
    }

    public void Heal(float amount)
    {
        _lifepoints = Math.Clamp(_lifepoints + amount, 0, Stats.Final(StatType.MaxHealth));
        GameEvents.RaisePlayerHealed(amount);
    }

    /// Прямая установка HP (M4): RunState переносит здоровье между уровнями
    /// цепочки — свежий герой новой сцены получает ровно столько, сколько
    /// было при выходе через портал.
    public void SetHealth(float value)
    {
        _lifepoints = Math.Clamp(value, 1f, Stats.Final(StatType.MaxHealth));
        GameEvents.RaisePlayerHealed(0f);
    }

    private async void Die()
    {
        GetTree().Paused = true;
        GD.Print("Герой пал. Перезапуск забега...");
        GameEvents.RaisePlayerDied(); // телеметрия: минута смерти (M3)
        RunState.Reset(); // M4: смерть = новый забег с 1-го уровня цепочки
        await ToSignal(GetTree().CreateTimer(2.0), SceneTreeTimer.SignalName.Timeout);
        GetTree().Paused = false;
        GetTree().ReloadCurrentScene();
    }
}
