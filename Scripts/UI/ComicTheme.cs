using Godot;

namespace SuperheroSurvivors.UI;

/// Комикс-UI-кит (решения владельца 25–26.11): палитра, шрифты Bangers /
/// Russo One (кириллица), скошенные панели с двойной обводкой, halftone-фон.
/// Все экраны строятся из кода через хелперы этого класса — единый стиль
/// без дублирования. Цвета — из ui-мокапов (документы/ui-мокапы).
public static class ComicTheme
{
    public static readonly Color Ink = new(0.078f, 0.078f, 0.094f);        // 20,20,24
    public static readonly Color Paper = new(0.949f, 0.918f, 0.839f);      // 242,234,214
    public static readonly Color Yellow = new(1.0f, 0.82f, 0.25f);         // 255,209,63
    public static readonly Color Orange = new(1.0f, 0.47f, 0.16f);         // 255,120,40
    public static readonly Color Blue = new(0.35f, 0.75f, 1.0f);           // 90,190,255
    public static readonly Color Red = new(0.9f, 0.24f, 0.24f);            // 230,60,60
    public static readonly Color Green = new(0.43f, 0.78f, 0.43f);         // 110,200,110
    public static readonly Color Gray = new(0.59f, 0.6f, 0.63f);           // 150,152,160
    public static readonly Color Buff = new(0.24f, 0.67f, 0.31f);          // баффы
    public static readonly Color Debuff = new(0.86f, 0.27f, 0.24f);        // дебаффы
    public static readonly Color DarkPanel = new(0.125f, 0.13f, 0.17f);    // 32,34,44
    public static readonly Color SubText = new(0.55f, 0.54f, 0.5f);        // вторичный текст на бумаге

    private static FontFile _bangers;
    private static FontFile _russo;

    /// Латиница и цифры — Bangers, кириллица — Russo One (в ней есть обе).
    /// Возвращаем клон с нужным размером через variation нельзя — Godot
    /// клонирует шрифт по размеру на контроле, поэтому отдаём базу.
    public static Font DisplayFont(string sampleText)
    {
        bool cyrillic = false;
        if (!string.IsNullOrEmpty(sampleText))
        {
            foreach (char c in sampleText)
            {
                if (c is >= '\u0400' and <= '\u04FF') { cyrillic = true; break; }
            }
        }
        if (cyrillic) return Russo();
        _bangers ??= TryLoad("res://Resources/Fonts/Bangers-Regular.ttf");
        return _bangers ?? Russo();
    }

    /// Шрифт по умолчанию (кириллица — Russo One).
    public static Font Russo()
    {
        _russo ??= TryLoad("res://Resources/Fonts/RussoOne-Regular.ttf");
        return _russo ?? ThemeDB.FallbackFont;
    }

    private static FontFile TryLoad(string path)
    {
        var f = GD.Load<FontFile>(path);
        if (f == null)
            GD.PushWarning($"ComicTheme: шрифт не найден: {path}");
        return f;
    }

    /// Применить комикс-шрифт к контролу (Label/Button/Panel и пр.).
    public static void Fontify(Control c, int size, string sample = null)
    {
        c.AddThemeFontOverride("font", DisplayFont(sample ?? (c as Label)?.Text ?? (c as Button)?.Text ?? ""));
        c.AddThemeFontSizeOverride("font_size", size);
        c.AddThemeColorOverride("font_color", Ink);
        c.AddThemeColorOverride("font_outline_color", Ink);
        c.AddThemeConstantOverride("outline_size", 0);
    }

    // ── Панели ───────────────────────────────────────────────────────────

    /// Скошенная комикс-панель: заливка + толстая обводка + «тень»-сдвиг.
    /// skew имитируем срезанными углами (StyleBoxFlat content_margin).
    public static StyleBoxFlat PanelBox(Color fill, int border = 6, int skew = 14)
    {
        var s = new StyleBoxFlat
        {
            BgColor = fill,
            BorderColor = Ink,
            ShadowColor = new Color(0, 0, 0, 0.45f),
            ShadowSize = 5,
            ShadowOffset = new Vector2(3, 4),
        };
        s.SetBorderWidthAll(border);
        s.SetCornerRadiusAll(0);
        s.ContentMarginLeft = skew;
        s.ContentMarginRight = skew;
        s.ContentMarginTop = border + 2;
        s.ContentMarginBottom = border + 2;
        return s;
    }

    /// Панель-«карточка»: бумага + серая внутренняя обводка.
    public static StyleBoxFlat CardBox(Color edge)
    {
        var s = new StyleBoxFlat
        {
            BgColor = Paper,
            BorderColor = edge,
            ShadowColor = new Color(0, 0, 0, 0.4f),
            ShadowSize = 4,
            ShadowOffset = new Vector2(2, 3),
        };
        s.SetBorderWidthAll(5);
        s.SetCornerRadiusAll(0);
        s.ContentMarginLeft = 12;
        s.ContentMarginRight = 12;
        s.ContentMarginTop = 10;
        s.ContentMarginBottom = 10;
        return s;
    }

    // ── Кнопки ───────────────────────────────────────────────────────────

    /// Комикс-кнопка: заливка, обводка, скошенные края. Hover/press —
    /// осветление/утопление.
    public static Button ComicButton(string text, Color fill, int fontSize = 26, int minWidth = 0)
    {
        var b = new Button { Text = text };
        b.AddThemeFontOverride("font", DisplayFont(text));
        b.AddThemeFontSizeOverride("font_size", fontSize);
        b.AddThemeColorOverride("font_color", Ink);
        b.AddThemeStyleboxOverride("normal", PanelBox(fill, border: 5, skew: 10));
        var hover = PanelBox(fill.Lightened(0.12f), border: 5, skew: 10);
        b.AddThemeStyleboxOverride("hover", hover);
        var pressed = PanelBox(fill.Darkened(0.08f), border: 5, skew: 10);
        pressed.ShadowSize = 1;
        pressed.ShadowOffset = new Vector2(1, 1);
        b.AddThemeStyleboxOverride("pressed", pressed);
        b.AddThemeStyleboxOverride("disabled", PanelBox(new Color(0.35f, 0.35f, 0.37f), border: 5, skew: 10));
        b.AddThemeColorOverride("font_disabled_color", new Color(1, 1, 1, 0.5f));
        if (minWidth > 0)
            b.CustomMinimumSize = new Vector2(minWidth, fontSize + 26);
        return b;
    }

    // ── Текст ────────────────────────────────────────────────────────────

    /// Заголовок-«баннер» (жёлтая панель + крупный текст).
    public static Label Banner(string text, int size = 44)
    {
        var l = new Label
        {
            Text = text,
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        l.AddThemeFontOverride("font", DisplayFont(text));
        l.AddThemeFontSizeOverride("font_size", size);
        l.AddThemeColorOverride("font_color", Ink);
        return l;
    }

    /// Подпись секции (жёлтый текст на тёмном фоне).
    public static Label Section(string text, int size = 22)
    {
        var l = new Label { Text = text };
        l.AddThemeFontOverride("font", DisplayFont(text));
        l.AddThemeFontSizeOverride("font_size", size);
        l.AddThemeColorOverride("font_color", Yellow);
        return l;
    }

    /// Обычный текст на бумаге.
    public static Label Body(string text, int size = 16, Color? color = null)
    {
        var l = new Label { Text = text };
        l.AddThemeFontOverride("font", DisplayFont(text));
        l.AddThemeFontSizeOverride("font_size", size);
        l.AddThemeColorOverride("font_color", color ?? Ink);
        l.AutowrapMode = TextServer.AutowrapMode.Word;
        return l;
    }

    /// Многострочное тело с переносами по ширине.
    public static Label Wrapped(string text, int size, float width, Color? color = null)
    {
        var l = Body(text, size, color);
        l.CustomMinimumSize = new Vector2(width, 0);
        return l;
    }

    // ── Фон ──────────────────────────────────────────────────────────────

    private static Texture2D _halftone;

    /// Тёмный halftone-фон (мокап владельца 26.11): точки БЛЁКЛЫЕ, радиус и
    /// видимость растут от центра к краям; в центральной зоне точек нет
    /// вовсе. Рисуем один раз под базовый вьюпорт 1920×1080 (со stretch
    /// keep он всегда такой) — без тайлинга, поэтому градиент один на весь
    /// экран, а не «зонами».
    public static Texture2D HalftoneTexture()
    {
        if (_halftone != null) return _halftone;
        const int w = 1920, h = 1080;
        const float cx = w / 2f, cy = h / 2f;
        var img = Image.CreateEmpty(w, h, false, Image.Format.Rgba8);
        img.Fill(new Color(0.11f, 0.12f, 0.16f));
        const int step = 26;
        for (int y = step / 2; y < h; y += step)
        {
            for (int x = step / 2; x < w; x += step)
            {
                float dx = (x - cx) / cx, dy = (y - cy) / cy;
                float d = Mathf.Sqrt(dx * dx + dy * dy); // 0 центр → ~1.4 угол
                const float start = 0.55f;               // ближе к центру — пусто
                float t = Mathf.Clamp((d - start) / 0.5f, 0f, 1f);
                if (t <= 0f) continue;
                float r = Mathf.Lerp(0.8f, 4.5f, t);
                float a = Mathf.Lerp(0.04f, 0.13f, t);
                DrawDot(img, x, y, r, new Color(0.42f, 0.45f, 0.56f, a));
            }
        }
        _halftone = ImageTexture.CreateFromImage(img);
        return _halftone;
    }

    private static void DrawDot(Image img, int cx, int cy, float r, Color c)
    {
        int ri = Mathf.CeilToInt(r);
        for (int dy = -ri; dy <= ri; dy++)
        {
            for (int dx = -ri; dx <= ri; dx++)
            {
                if (dx * dx + dy * dy > r * r) continue;
                int px = cx + dx, py = cy + dy;
                if (px < 0 || py < 0 || px >= img.GetWidth() || py >= img.GetHeight()) continue;
                // Блендинг вручную: SetPixel ПИШЕТ rgba как есть (без смешивания),
                // из-за этого полупрозрачные точки превращались в «дыры», сквозь
                // которые просвечивала арена (баг владельца 19.12).
                Color basec = img.GetPixel(px, py);
                float a = c.A;
                img.SetPixel(px, py, new Color(
                    c.R * a + basec.R * (1f - a),
                    c.G * a + basec.G * (1f - a),
                    c.B * a + basec.B * (1f - a),
                    1f));
            }
        }
    }

    /// Полноэкранный halftone-фон (растягиваем готовую текстуру, не тайлим —
    /// иначе радиальный градиент повторяется зонами).
    public static TextureRect HalftoneBackground()
    {
        var t = new TextureRect
        {
            Texture = HalftoneTexture(),
            StretchMode = TextureRect.StretchModeEnum.Scale,
        };
        t.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        return t;
    }

    /// Затемнение поверх игры (под экраны паузы).
    public static ColorRect Dim(float alpha = 0.94f)
    {
        var d = new ColorRect { Color = new Color(0.02f, 0.02f, 0.05f, alpha) };
        d.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        return d;
    }

    // ── Параллелограммы (мокап владельца 26.11) ─────────────────────────

    /// Скошенный баннер: ComicParallelogram + текст по центру.
    public static Control SkewBanner(string text, Color fill, Vector2 min,
        int fontSize = 36, float skew = 18f)
    {
        var wrap = new Control { CustomMinimumSize = min };
        var para = new ComicParallelogram { Fill = fill, Skew = skew };
        FullRect(para);
        para.MouseFilter = Control.MouseFilterEnum.Ignore;
        wrap.AddChild(para);
        var label = Banner(text, fontSize);
        label.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        label.VerticalAlignment = VerticalAlignment.Center;
        wrap.AddChild(label);
        return wrap;
    }

    /// Скошенная кнопка: ComicParallelogram + тёмный жирный текст.
    /// Hover — светлее, press — темнее. Состояние disabled меняем снаружи:
    /// b.Disabled + para.Fill = Gray.
    public static Button SkewButton(string text, Color fill, int fontSize = 26,
        int minWidth = 0, float skew = 14f)
    {
        var b = new Button { ClipText = true };
        b.AddThemeStyleboxOverride("normal", new StyleBoxEmpty());
        b.AddThemeStyleboxOverride("hover", new StyleBoxEmpty());
        b.AddThemeStyleboxOverride("pressed", new StyleBoxEmpty());
        b.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());

        var para = new ComicParallelogram { Fill = fill, Skew = skew };
        FullRect(para);
        para.MouseFilter = Control.MouseFilterEnum.Ignore;
        b.AddChild(para);

        var label = new Label
        {
            Text = text,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        label.AddThemeFontOverride("font", DisplayFont(text));
        label.AddThemeFontSizeOverride("font_size", fontSize);
        label.AddThemeColorOverride("font_color", Ink);
        label.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        b.AddChild(label);

        b.MouseEntered += () => { if (!b.Disabled) para.Fill = fill.Lightened(0.1f); };
        b.MouseExited += () => { para.Fill = fill; para.PressedLook = false; };
        b.ButtonDown += () => para.PressedLook = true;
        b.ButtonUp += () => para.PressedLook = false;

        b.CustomMinimumSize = new Vector2(minWidth > 0 ? minWidth : 120, fontSize + 36);
        return b;
    }

    // ── Раскладки ────────────────────────────────────────────────────────

    public static T FullRect<T>(T c) where T : Control
    {
        c.AnchorLeft = 0f; c.AnchorTop = 0f;
        c.AnchorRight = 1f; c.AnchorBottom = 1f;
        c.OffsetLeft = 0f; c.OffsetTop = 0f;
        c.OffsetRight = 0f; c.OffsetBottom = 0f;
        return c;
    }

    public static PanelContainer Card(Color edge, Vector2 min)
    {
        var p = new PanelContainer { CustomMinimumSize = min };
        p.AddThemeStyleboxOverride("panel", CardBox(edge));
        return p;
    }
}
