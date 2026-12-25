using Godot;
using SuperheroSurvivors.Core;

/// Индикатор направления на портал-эвакуатор (20.12, решение владельца):
/// после открытия портала на краю экрана показывается жёлтая стрелка,
/// указывающая на него, пока тот вне поля зрения. На экране — стрелка
/// скрыта: самолёт и луч видны и так. Слушает события PortalOpened/Used.
public partial class PortalIndicator : Control
{
    private const string ArrowTexturePath = "res://UI/Icons/portal_arrow.png";
    private const float EdgeMargin = 56f;   // отступ стрелки от края экрана
    private const float AimHeight = 3f;     // целимся чуть выше основания портала

    private TextureRect _arrow;
    private bool _active;

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        SetAnchorsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;

        _arrow = new TextureRect
        {
            Texture = GD.Load<Texture2D>(ArrowTexturePath),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepCentered,
            CustomMinimumSize = new Vector2(64, 64),
            Size = new Vector2(64, 64),
            PivotOffset = new Vector2(32, 32),
            MouseFilter = MouseFilterEnum.Ignore,
            Visible = false,
        };
        AddChild(_arrow);

        GameEvents.PortalOpened += OnPortalOpened;
        GameEvents.PortalUsed += OnPortalUsed;
    }

    public override void _ExitTree()
    {
        GameEvents.PortalOpened -= OnPortalOpened;
        GameEvents.PortalUsed -= OnPortalUsed;
    }

    private void OnPortalOpened() => _active = true;

    private void OnPortalUsed()
    {
        _active = false;
        if (GodotObject.IsInstanceValid(_arrow)) _arrow.Visible = false;
    }

    public override void _Process(double delta)
    {
        if (!_active || !GodotObject.IsInstanceValid(_arrow)) return;
        var portal = GetTree().GetFirstNodeInGroup("exit_portal") as Node3D;
        var camera = GetViewport().GetCamera3D();
        if (portal == null || camera == null || !camera.IsInsideTree())
        {
            _arrow.Visible = false;
            return;
        }

        Vector3 aimAt = portal.GlobalPosition + Vector3.Up * AimHeight;
        Vector2 screen = camera.UnprojectPosition(aimAt);
        Vector2 size = GetViewportRect().Size;

        // Позади камеры UnprojectPosition зеркалит — разворачиваем вектор,
        // иначе стрелка показывает противоположный край.
        if (camera.IsPositionBehind(aimAt))
            screen = size - screen;

        bool onScreen = screen.X >= 0 && screen.X <= size.X
                        && screen.Y >= 0 && screen.Y <= size.Y
                        && !camera.IsPositionBehind(aimAt);
        if (onScreen)
        {
            _arrow.Visible = false;
            return;
        }

        // Край экрана: направление от центра к проекции, зажатое прямоугольником.
        var center = size * 0.5f;
        var dir = screen - center;
        if (dir.LengthSquared() < 0.001f) dir = Vector2.Right;
        float halfW = size.X * 0.5f - EdgeMargin;
        float halfH = size.Y * 0.5f - EdgeMargin;
        float scale = Mathf.Min(halfW / Mathf.Abs(dir.X), halfH / Mathf.Abs(dir.Y));
        _arrow.Position = center + dir * scale - _arrow.PivotOffset;
        _arrow.Rotation = dir.Angle();
        _arrow.Visible = true;
    }
}
