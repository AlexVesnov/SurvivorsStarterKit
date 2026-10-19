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
            if (n.Contains("run")) SetOnce(ref _runClip, name);
            if (n.Contains("walk")) SetOnce(ref walkClip, name);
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
    }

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
    public void PlayHit()
    {
        if (_dead || _hitClip == null || _oneShotPlaying) return;
        _oneShotPlaying = true;
        _player.Play(_hitClip);
    }

    /// Смерть: играем fall, «утонул» и free решает Enemy по DeathClipLength.
    public void PlayDeath()
    {
        _dead = true;
        if (_deathClip != null) _player.Play(_deathClip);
    }

    public override void _Process(double delta)
    {
        if (_player == null || _dead || _oneShotPlaying) return;

        // Локомоция по фактической скорости родителя (м/с относительно
        // MovementSpeed — тот же приём, что был в EnemyVisualAnimator).
        float speedFactor = 0f;
        if (_enemy != null && delta > 0)
        {
            float moved = (_enemy.GlobalPosition - _lastParentPos).Length();
            speedFactor = Mathf.Clamp(moved / (float)delta / Mathf.Max(0.1f, _enemy.MovementSpeed), 0f, 1f);
        }
        if (_enemy != null) _lastParentPos = _enemy.GlobalPosition;

        var target = speedFactor > 0.25f ? _runClip : _idleClip;
        if (target != null && _player.CurrentAnimation != target)
            _player.Play(target);
    }
}
