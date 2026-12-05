using Godot;

namespace SuperheroSurvivors.UI;

/// Главное меню (финальный мокап владельца 26.11, Main_menu_final): полный
/// комикс-арт с названием на весь экран (верх/низ не обрезаются), снизу —
/// ряд параллелограммов с двойной чёрной обводкой, жирный тёмный текст.
/// Порядок и цвета по мокапу: НОВАЯ ИГРА — жёлтая, ПРОДОЛЖИТЬ — оранжевая,
/// АПГРЕЙДЫ — жёлтая, СУРВПЕДИЯ — светло-синяя, НАСТРОЙКИ — жёлтая,
/// ВЫХОД — красная (переименования и цвет ВЫХОДа — правки владельца 26.11).
/// Сцена стартует вместо main_scene; переключение — ChangeSceneToFile.
public partial class MainMenuView : Control
{
    public override void _Ready()
    {
        ComicTheme.FullRect(this);

        // Арт на весь экран: широкая версия menu_wide.jpg (16:9, центр —
        // оригинальный арт целиком, края — зеркальные тёмные полосы).
        // KeepAspectCovered: на 16:9 показывается вся картинка без кропа.
        var cover = new TextureRect
        {
            Texture = GD.Load<Texture2D>("res://Resources/UI/Art/menu_wide.jpg"),
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
        };
        ComicTheme.FullRect(cover);
        AddChild(cover);

        // Лёгкое затемнение снизу — панели читаются.
        var strip = new ColorRect { Color = new Color(0.03f, 0.03f, 0.05f, 0.45f) };
        strip.AnchorLeft = 0f; strip.AnchorRight = 1f;
        strip.AnchorTop = 1f; strip.AnchorBottom = 1f;
        strip.OffsetTop = -260; strip.OffsetBottom = 0;
        AddChild(strip);

        // ── Ряд параллелограммов-кнопок (порядок — финальный мокап) ──
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 26);
        row.AnchorLeft = 0f; row.AnchorRight = 1f;
        row.AnchorTop = 1f; row.AnchorBottom = 1f;
        row.OffsetTop = -200; row.OffsetBottom = -50;
        row.Alignment = BoxContainer.AlignmentMode.Center;
        AddChild(row);

        row.AddChild(MakePanel("НОВАЯ ИГРА", ComicTheme.Yellow, OnNewGame));
        row.AddChild(MakePanel("ПРОДОЛЖИТЬ", ComicTheme.Orange, null,
            disabled: true, tooltip: "Появится с системой сохранений"));
        row.AddChild(MakePanel("АПГРЕЙДЫ", ComicTheme.Yellow,
            () => ShowStub("АПГРЕЙДЫ", "Мета-прогрессия между забегами.\nОткроется после первого полного забега.")));
        row.AddChild(MakePanel("СУРВПЕДИЯ", ComicTheme.Blue,
            () => ShowStub("СУРВПЕДИЯ", "Герои, оружие, враги — справочник игры.\nПоявится с наполнением контентом.")));
        row.AddChild(MakePanel("НАСТРОЙКИ", ComicTheme.Yellow,
            () => ShowStub("НАСТРОЙКИ", "Язык, звук, управление.\nПоявится в ближайших итерациях.")));
        row.AddChild(MakePanel("ВЫХОД", ComicTheme.Red, () => GetTree().Quit()));
    }

    /// Параллелограмм-кнопка: двойная чёрная обводка (ComicParallelogram),
    /// жирный тёмный текст; hover — светлее, press — темнее.
    private Control MakePanel(string label, Color color, System.Action onPress,
        bool disabled = false, string tooltip = null)
    {
        var wrap = new Button { ClipText = true };
        wrap.CustomMinimumSize = new Vector2(238, 150);        wrap.AddThemeStyleboxOverride("normal", new StyleBoxEmpty());
        wrap.AddThemeStyleboxOverride("hover", new StyleBoxEmpty());
        wrap.AddThemeStyleboxOverride("pressed", new StyleBoxEmpty());
        wrap.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
        wrap.Disabled = disabled;
        if (tooltip != null) wrap.TooltipText = tooltip;

        var fill = disabled ? new Color(0.5f, 0.5f, 0.53f) : color;
        var para = new ComicParallelogram { Fill = fill, Skew = 26f };
        ComicTheme.FullRect(para);
        para.MouseFilter = MouseFilterEnum.Ignore;
        wrap.AddChild(para);

        var text = new Label
        {
            Text = label,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        text.AddThemeFontOverride("font", ComicTheme.Russo());
        text.AddThemeFontSizeOverride("font_size", 25);
        text.AddThemeColorOverride("font_color", ComicTheme.Ink);
        text.SetAnchorsPreset(LayoutPreset.FullRect);
        wrap.AddChild(text);

        if (!disabled)
        {
            wrap.MouseEntered += () => para.Fill = fill.Lightened(0.1f);
            wrap.MouseExited += () => { para.Fill = fill; para.PressedLook = false; };
            wrap.ButtonDown += () => para.PressedLook = true;
            wrap.ButtonUp += () => para.PressedLook = false;
        }
        if (onPress != null) wrap.Pressed += () => onPress();
        return wrap;
    }

    private void OnNewGame()
    {
        RunState.Reset();
        GetTree().ChangeSceneToFile("res://Scenes/hero_select.tscn");
    }

    /// Заглушка «скоро»: тёмная панель по центру с текстом и кнопкой.
    private void ShowStub(string title, string text)
    {
        var overlay = new Control();
        ComicTheme.FullRect(overlay);
        overlay.ZIndex = 50;
        AddChild(overlay);
        overlay.AddChild(ComicTheme.Dim(0.7f));

        var panel = ComicTheme.Card(ComicTheme.Yellow, new Vector2(560, 300));
        panel.SetAnchorsPreset(LayoutPreset.Center);
        panel.Position = new Vector2(-280, -150);
        overlay.AddChild(panel);

        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 16);
        panel.AddChild(box);

        box.AddChild(ComicTheme.Banner(title, 36));
        box.AddChild(ComicTheme.Wrapped(text, 18, 500, ComicTheme.SubText));
        var ok = ComicTheme.ComicButton("ПОНЯТНО", ComicTheme.Yellow, 24, minWidth: 200);
        ok.Pressed += () => overlay.QueueFree();
        box.AddChild(ok);
    }
}
