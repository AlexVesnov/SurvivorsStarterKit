using Godot;
using System.Collections.Generic;
using SuperheroSurvivors.Combat;
using SuperheroSurvivors.Core;
using SuperheroSurvivors.Diagnostics;

/// Корень HUD + пул вылетающих цифр урона.
/// Скрипт висит на корне HUD (instance в main_scene.tscn) — пути относительно него.
public partial class DamageLabelManager : Control
{
    public const uint InitialQueue = 50;

    private readonly Queue<Label> _queue = new();
    private readonly List<Label> _displayedLabels = new();

    private Camera3D _camera;

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        _camera = GetNode<Camera3D>("../Player/Camera3D");
        GameEvents.EnemyDamaged += OnEnemyDamaged;
        GameEvents.ComboTriggered += OnComboTriggered;

        for (uint i = 0; i < InitialQueue; ++i)
            _queue.Enqueue(NewPooledLabel());
    }

    public override void _ExitTree()
    {
        // Сцена перезагружается через ReloadCurrentScene, а событие статическое:
        // без отписки мёртвый инстанс продолжает получать EnemyDamaged и трогает
        // уже освобождённые Label — отсюда поток ObjectDisposedException.
        GameEvents.EnemyDamaged -= OnEnemyDamaged;
        GameEvents.ComboTriggered -= OnComboTriggered;
    }

    /// Всплывашка имени комбо — обратная связь «механика сработала».
    /// Без неё go/no-go непроверяем: игрок должен ВИДЕТЬ, что комбо было.
    private void OnComboTriggered(string comboName, Vector3 worldPosition)
    {
        var label = GetLabel();
        label.Text = comboName;
        label.LabelSettings = new LabelSettings
        {
            FontSize = 38,
            FontColor = new Color(1f, 0.85f, 0.25f),
            OutlineSize = 6,
            OutlineColor = new Color(0, 0, 0),
        };

        Vector2 labelPos = _camera.UnprojectPosition(worldPosition);
        labelPos.X -= label.Size.X / 2;
        labelPos.Y -= 90;
        label.Position = labelPos;

        var tween = CreateTween();
        tween.TweenProperty(label, "position:y", labelPos.Y - 70, 1.0f);
        tween.Parallel().TweenProperty(label, "modulate", new Color(1, 1, 1, 0), 0.5f).SetDelay(0.5f);
        tween.TweenCallback(Callable.From(() => ReturnToPool(label)));
    }

    private static Label NewPooledLabel() => new() { ProcessMode = ProcessModeEnum.Always };

    public Label GetLabel()
    {
        if (PerfCounters.Enabled) PerfCounters.LabelsShown++;
        var label = _queue.Count == 0 ? NewPooledLabel() : _queue.Dequeue();
        label.Modulate = new Color(1, 1, 1, 1);
        _displayedLabels.Add(label);
        AddChild(label);
        return label;
    }

    public void ReturnToPool(Label label)
    {
        if (PerfCounters.Enabled) PerfCounters.LabelsReturned++;
        _queue.Enqueue(label);
        _displayedLabels.Remove(label);
        RemoveChild(label);
    }

    private void OnEnemyDamaged(Enemy enemy, DamageResult result)
    {
        var info = result.Info;
        if (!GodotObject.IsInstanceValid(enemy)) return;
        // Служебные источники не рисуют цифр: казнь (миллионное число
        // мешает читать бой) и любые DoT-тики (после перехода на дробный урон
        // иначе каждый малый тик рисовал бы «0» и засорял пул лейблов).
        if (info.SourceId == ComboSystem.ExecuteSourceId || info.IsPeriodic) return;

        var label = GetLabel();
        // Показываем полную силу попадания после защиты, ДО ограничения
        // оставшимися HP: 10 по 9 HP и добивание 2 HP ударом 10 оба дают «10».
        // ActualHpRemoved остаётся в боевой математике, лечении и телеметрии.
        label.Text = Mathf.RoundToInt(result.AfterMitigation).ToString();
        label.LabelSettings = new LabelSettings
        {
            FontSize = info.IsCrit ? 42 : 26,
            FontColor = info.IsCrit ? new Color(1f, 0.9f, 0.2f) : ColorFor(info.Type),
            OutlineSize = 4,
            OutlineColor = new Color(0, 0, 0),
        };

        Vector2 labelPos = _camera.UnprojectPosition(enemy.GlobalPosition);
        labelPos.X -= label.Size.X / 2;
        labelPos.Y -= 50;
        label.Position = labelPos;

        var tween = CreateTween();
        tween.TweenProperty(label, "position:y", labelPos.Y - 50, 0.75f);
        tween.Parallel().TweenProperty(label, "modulate", new Color(1, 1, 1, 0), 0.5f).SetDelay(0.25f);
        tween.TweenCallback(Callable.From(() => ReturnToPool(label)));
    }

    private static Color ColorFor(DamageType type) => type switch
    {
        DamageType.Fire => new Color(1f, 0.55f, 0.2f),
        DamageType.Tech => new Color(0.4f, 0.85f, 1f),
        _ => new Color(1f, 1f, 1f),
    };
}
