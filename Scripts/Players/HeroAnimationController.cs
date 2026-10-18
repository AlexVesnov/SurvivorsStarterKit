using Godot;

namespace SuperheroSurvivors.Players;

/// Анимационный контроллер героя (18.10) — для ригованной модели Tripo
/// (Mixamo-скелет, клипы в одном FBX через bridge). Сидит на ноде Visual.
/// Локомоция: run/idle по фактической скорости родителя; смерть — defeat.
/// Слоты под будущие клипы (dash/hit) зарезервированы: Tripo-запросом
/// докидываем клипы, маппинг подхватит по ключевым словам имени.
/// Пока клипов нет — старая процедурная покачка в Player.cs остаётся
/// запасным путём (HasAnimations == false).
public partial class HeroAnimationController : Node3D
{
    private AnimationPlayer _player;
    private CharacterBody3D _parent;

    private string _runClip;
    private string _idleClip;
    private string _dashClip;  // резерв: клип рывка появится в Tripo
    private string _hitClip;   // резерв: реакция на урон
    private string _deathClip;

    private bool _oneShotPlaying;
    private bool _dead;

    /// Длительность смертного клипа (полная, без обрезки — герой один,
    /// SceneTree на паузе, торопиться некуда).
    public float DeathClipLength { get; private set; } = 2.0f;

    public bool HasAnimations => _runClip != null || _idleClip != null;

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

    /// Маппинг по ключевым словам имени клипа. Текущий набор Tripo:
    /// run_001, walk_001 (деградация run), turn_001 (= idle: повороты
    /// корпуса стоя), defeat_03_001 (смерть). Будущие: dash*, hit*.
    private void MapClips()
    {
        foreach (var name in _player.GetAnimationList())
        {
            var n = name.ToLowerInvariant();
            if (n.Contains("run")) SetOnce(ref _runClip, name);
            if (n.Contains("walk") && _runClip == null) SetOnce(ref _runClip, name);
            if (n.Contains("idle") || n.Contains("turn") || n.Contains("fold")) SetOnce(ref _idleClip, name);
            if (n.Contains("dash") || n.Contains("lunge") || n.Contains("rush")) SetOnce(ref _dashClip, name);
            if (n.Contains("jerk") || n.Contains("flinch") || n.Contains("hit") || n.Contains("stagger"))
                SetOnce(ref _hitClip, name);
            if (n.Contains("defeat") || n.Contains("fall") || n.Contains("death") || n.Contains("die"))
                SetOnce(ref _deathClip, name);
        }

        Loop(_runClip);
        Loop(_idleClip);

        if (_deathClip != null)
            DeathClipLength = (float)_player.GetAnimation(_deathClip).Length;
        if (_idleClip == null) _idleClip = _runClip;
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

    /// Резерв под клип рывка (фирменная механика героя) — пока клипа
    /// нет, no-op; когда Tripo-запрос добавит dash-анимацию в FBX,
    /// пересадка сведётся к вызову из точки старта рывка.
    public void PlayDash()
    {
        if (_dead || _dashClip == null || _oneShotPlaying) return;
        _oneShotPlaying = true;
        _player.Play(_dashClip);
    }

    /// Резерв под реакцию на урон. Не перебивает идущий one-shot.
    public void PlayHit()
    {
        if (_dead || _hitClip == null || _oneShotPlaying) return;
        _oneShotPlaying = true;
        _player.Play(_hitClip);
    }

    /// Поражение: играем defeat поверх паузы дерева (ProcessMode Always).
    public void PlayDeath()
    {
        _dead = true;
        if (_deathClip != null) _player.Play(_deathClip);
    }

    public override void _Process(double delta)
    {
        if (_player == null || _dead || _oneShotPlaying) return;

        // Герой бинарен: бежит (≈9 м/с) или стоит. Порог 0,5 м/с отсекает
        // инерционный занос MoveToward после остановки.
        float speed = _parent?.Velocity.Length() ?? 0f;
        var target = speed > 0.5f ? _runClip : _idleClip;
        if (target != null && _player.CurrentAnimation != target)
            _player.Play(target);
    }
}
