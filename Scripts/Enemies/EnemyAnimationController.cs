using Godot;

namespace SuperheroSurvivors.Enemies;

/// Анимационный контроллер врага (18.10) — для моделей Tripo С ригом
/// (клипы приезжают в одном FBX через bridge). Сидит на ноде Visual.
/// Маппит клипы по ключевым словам имени (Tripo называет кастомные клипы
/// кусками промта — ищем по смыслу), включает зацикливание циклам,
/// крутит простую машину состояний: локомоция (run/idle по скорости
/// родителя) ↔ одноразовые клипы (attack/hit) → смерть (fall).
/// Безриговые модели (Рой, дрон, Голиаф) используют EnemyVisualAnimator.
public partial class EnemyAnimationController : Node3D
{
    private AnimationPlayer _player;
    private Enemy _enemy;
    private Vector3 _lastParentPos;

    private string _runClip;   // локомоция в движении
    private string _idleClip;  // стояние
    private string _attackClip;
    private string _hitClip;
    private string _deathClip;

    /// Одноразовый клип сейчас играет (attack/hit) — локомоция не трогает.
    private bool _oneShotPlaying;
    private bool _dead;

    /// Длительность смертного клипа (Enemy ждёт её перед «утонул»).
    public float DeathClipLength { get; private set; } = 0.6f;

    /// Клипов не найдено — контроллер неактивен (префаб без анимаций).
    public bool HasAnimations => _runClip != null || _idleClip != null;

    /// --- Явный маппинг клипов (26.10, бандит с автоматом). Пусто/нет в
    /// GLB — fallback на keyword-маппинг ниже (старые префабы без правок).
    /// Имена = имена action в GLB (см. рецепты Tools/blender/*.json).
    [Export] public string RunForwardClip { get; set; } = "";
    [Export] public string RunBackwardClip { get; set; } = "";
    [Export] public string StrafeLeftClip { get; set; } = "";
    [Export] public string StrafeRightClip { get; set; } = "";
    [Export] public string IdleClip { get; set; } = "";
    [Export] public string HitStayClip { get; set; } = "";
    [Export] public string HitMoveClip { get; set; } = "";
    [Export] public string AttackClip { get; set; } = "";

    private string _fwd;   // разрешённые имена после Ready
    private string _back;
    private string _left;
    private string _right;
    private string _idle;
    private string _hitStay;
    private string _hitMove;
    private float _lastSpeedFactor;

    // Скорость родителя, замеренная в _PhysicsProcess (27.10): движение
    // врага крутится в физике, а замер в _Process давал алиасинг — на
    // большинстве кадров скорость была нулевой и враг деградировал в
    // idle-фолбэк (репро diag_game_repro). Кадры рендера только читают.
    private Vector3 _velocity;
    private float _speedFactor;

    public override void _Ready()
    {
        _enemy = GetParent() as Enemy;
        _lastParentPos = _enemy?.GlobalPosition ?? GlobalPosition;
        _player = FindAnimationPlayer(this);
        if (_player == null) return;
        _player.AnimationFinished += OnAnimationFinished;
        MapClips();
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

    /// Маппинг по ключевым словам имени клипа. Tripo-клипы: run_001,
    /// walk_001, fall_001, fold_arms_001, + кастомные с именами-промтами
    /// («…swings the right fist…» = attack, «…torso jerks backward…» = hit).
    private void MapClips()
    {
        string walkClip = null;
        foreach (var name in _player.GetAnimationList())
        {
            var n = name.ToLowerInvariant();
            // «hit»-клипы не должны матчиться как локомоция: rifle_hit_run_6m
            // содержит «run» и алфавитно идёт раньше rifle_run_5m — без этой
            // защиты он становился и run-, и idle-клипом автоматчика (баг 26.10).
            bool isHit = n.Contains("jerk") || n.Contains("flinch")
                || n.Contains("hit") || n.Contains("stagger");
            if (n.Contains("run") && !isHit) SetOnce(ref _runClip, name);
            if (n.Contains("walk") && !isHit) SetOnce(ref walkClip, name);
            if (n.Contains("idle") || n.Contains("fold") || n.Contains("turn")) SetOnce(ref _idleClip, name);
            if (n.Contains("jerk") || n.Contains("flinch") || n.Contains("hit") || n.Contains("stagger"))
                SetOnce(ref _hitClip, name);
            if (n.Contains("defeat") || n.Contains("fall") || n.Contains("death") || n.Contains("die"))
                SetOnce(ref _deathClip, name);
            if (n.Contains("swing") || n.Contains("punch") || n.Contains("attack") || n.Contains("haymaker"))
                SetOnce(ref _attackClip, name);
        }

        if (_runClip == null) _runClip = walkClip; // деградация: бега нет — ходьба

        // Зацикливание: FBX приходит без loop-флагов (плейтест 18.10).
        Loop(_runClip);
        Loop(_idleClip);

        if (_deathClip != null)
            // Полная длина fall: провал в пол стартует только после падения,
            // иначе движения складываются и смерть выглядит двойной (плейтест).
            DeathClipLength = (float)_player.GetAnimation(_deathClip).Length;
        if (_idleClip == null) _idleClip = _runClip; // маршевая стойка лучше, чем бег на месте
        // NB: walk сознательно НЕ используем как idle (бисект 19.10): walk↔run
        // на одном скелете даёт полупрозрачный «призрачный» силуэт-дубль при
        // переключениях — при модели без walk проблемы нет.

        // Явный маппинг побеждает keyword; отсутствующий клип — деградация
        // по цепочке (назад/вбок → вперёд → keyword run → keyword walk).
        _fwd = Resolve(RunForwardClip, _runClip);
        _back = Resolve(RunBackwardClip, _fwd);
        _left = Resolve(StrafeLeftClip, _fwd);
        _right = Resolve(StrafeRightClip, _fwd);
        _idle = Resolve(IdleClip, _idleClip);
        _hitStay = Resolve(HitStayClip, _hitClip);
        _hitMove = Resolve(HitMoveClip, _hitStay);
        _attackClip = Resolve(AttackClip, _attackClip);

        Loop(_fwd); Loop(_back); Loop(_left); Loop(_right); Loop(_idle);
    }

    /// Explicit-клип валиден только если реально есть у плеера.
    private string Resolve(string explicitName, string fallback)
        => !string.IsNullOrEmpty(explicitName) && _player.HasAnimation(explicitName)
            ? explicitName
            : fallback;

    private static void SetOnce(ref string slot, string value)
    {
        slot ??= value;
    }

    private void Loop(string clip)
    {
        if (clip == null) return;
        var a = _player.GetAnimation(clip);
        if (a != null) a.LoopMode = Animation.LoopModeEnum.Linear;
    }

    private void OnAnimationFinished(StringName clip)
    {
        _oneShotPlaying = false;
    }

    public void PlayAttack()
    {
        if (_dead || _attackClip == null || _oneShotPlaying) return;
        _oneShotPlaying = true;
        _player.Play(_attackClip);
    }

    /// Реакция на урон. Не перебивает уже идущий one-shot (спам дроби).
    /// Хит в движении (покачивание корпуса на бегу) предпочтительнее стоячего.
    public void PlayHit()
    {
        if (_dead || _oneShotPlaying) return;
        var clip = _lastSpeedFactor > 0.25f ? _hitMove : _hitStay;
        if (clip == null) return;
        _oneShotPlaying = true;
        _player.Play(clip);
    }

    /// Смерть: играем fall, «утонул» и free решает Enemy по DeathClipLength.
    public void PlayDeath()
    {
        _dead = true;
        if (_deathClip != null) _player.Play(_deathClip);
    }

    /// Замер скорости — строго в физических тиках (см. поля выше).
    public override void _PhysicsProcess(double delta)
    {
        if (_enemy == null || delta <= 0) return;
        var pos = _enemy.GlobalPosition;
        var step = pos - _lastParentPos;
        _velocity = step / (float)delta;
        _speedFactor = Mathf.Clamp(
            step.Length() / (float)delta / Mathf.Max(0.1f, _enemy.MovementSpeed), 0f, 1f);
        _lastParentPos = pos;
    }

    public override void _Process(double delta)
    {
        if (_player == null || _dead || _oneShotPlaying) return;

        float speedFactor = _speedFactor;
        Vector3 velocity = _velocity;
        _lastSpeedFactor = speedFactor;

        // Направленный клип: скорость в локальной системе врага. ВАЖНО:
        // Enemy.cs зовёт look_at(..., use_model_front: TRUE) — вперёд у
        // модели +Z, а не −Z (так было изначально, модели смотрят на
        // героя лицом). Подтверждено diag_directions: при приближении
        // local.z > 0. До 26.10 знак был перевёрнут: пистолетчик при
        // приближении играл клип БЕГА НАЗАД, при отходе — вперёд (у
        // миньона/воина незаметно: у них один клип на все направления).
        // x — стрейф. При фронте +Z правая рука персонажа смотрит в −X
        // локальных координат (right = forward × up): движение с local.x>0
        // — это шаг влево. Жёсткое переключение без кроссфейда —
        // «призрачный силуэт» 19.10 так и не диагностирован, не будим его.
        string target = _idle;
        if (speedFactor > 0.25f && _enemy != null)
        {
            var local = _enemy.GlobalTransform.Basis.Inverse() * velocity;
            if (Mathf.Abs(local.X) > Mathf.Abs(local.Z) * 1.2f)
                target = local.X > 0f ? _left : _right;
            else
                target = local.Z > 0f ? _fwd : _back;
            if (target == null) target = _idle;
        }
        if (target != null && _player.CurrentAnimation != target)
            _player.Play(target);
    }
}
