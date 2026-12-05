using Godot;

namespace SuperheroSurvivors.UI;

/// Параллелограмм-панель из согласованного мокапа главного меню (26.11):
/// боковые стороны наклонены, две чёрные обводки — жирная внешняя и тонкая
/// внутренняя линия по контуру (штрихом, иначе заливки сливаются в одну
/// сплошную рамку). Комикс-тень-сдвиг. Рисуем полигонами — StyleBoxFlat
/// такое не умеет. Параметры меняются на лету (hover/press).
public partial class ComicParallelogram : Control
{
    private Color _fill = new(1.0f, 0.82f, 0.25f);
    private bool _pressedLook;

    public Color Fill
    {
        get => _fill;
        set { _fill = value; QueueRedraw(); }
    }

    public bool PressedLook
    {
        get => _pressedLook;
        set { _pressedLook = value; QueueRedraw(); }
    }

    /// Сдвиг верхней кромки вправо (наклон боковых сторон).
    public float Skew { get; set; } = 16f;

    /// Толщина жирной внешней обводки.
    public float OuterBorder { get; set; } = 6f;

    /// Толщина тонкой внутренней линии.
    public float InnerBorder { get; set; } = 2.5f;

    public override void _Draw()
    {
        var w = Size.X;
        var h = Size.Y;
        if (w < 24 || h < 24) return;

        var ink = ComicTheme.Ink;
        var fill = _pressedLook ? _fill.Darkened(0.08f) : _fill;

        // Комикс-тень (сдвиг вниз-вправо).
        DrawColoredPolygon(Shift(Para(w, h, 0), 4, 5), new Color(0, 0, 0, 0.45f));
        // Жирная внешняя чёрная обводка.
        DrawColoredPolygon(Para(w, h, 0), ink);
        // Заливка внутри неё.
        DrawColoredPolygon(Para(w, h, OuterBorder), fill);
        // Тонкая внутренняя обводка: кольцо внутри заливки с красным зазором
        // от внешней рамы (если начинать сразу у рамы — кольца сливаются
        // в одну сплошную обводку). Рисуем заливкой, не штрихом.
        const float gap = 5f;
        DrawColoredPolygon(Para(w, h, OuterBorder + gap), ink);
        DrawColoredPolygon(Para(w, h, OuterBorder + gap + InnerBorder), fill);
    }

    /// Точки параллелограмма с inset-ом по всем сторонам (наклон сохраняем).
    private Vector2[] Para(float w, float h, float inset)
    {
        float s = Mathf.Max(6f, Skew - inset * 0.6f);
        return new[]
        {
            new Vector2(s + inset, inset),
            new Vector2(w - inset, inset),
            new Vector2(w - s - inset, h - inset),
            new Vector2(inset, h - inset),
        };
    }

    private static Vector2[] Shift(Vector2[] pts, float dx, float dy)
    {
        var r = new Vector2[pts.Length];
        for (int i = 0; i < pts.Length; i++) r[i] = pts[i] + new Vector2(dx, dy);
        return r;
    }
}
