using Godot;
using SuperheroSurvivors.Core;
using SuperheroSurvivors.Enemies;
using SuperheroSurvivors.Levels;

namespace SuperheroSurvivors.UI;

/// Таймлайн уровня (M4, решение владельца 10.10): вместо анонсов сундуков —
/// видимая шкала времени: enrage-зона, ступени сложности и ОТМЕТКИ СПАВНА
/// мини-боссов на этой шкале. Точка невозврата читается заранее (принцип
/// «телеграфированные ступени» из дня 6). Создаётся из кода GameManager.
public partial class EnrageTimeline : Control
{
    private const float BarWidth = 700f;
    private const float BarHeight = 22f;
    private const float MarkAbove = 14f;   // ромбы над шкалой
    private const float TextBelow = 24f;   // подпись под шкалой

    private ScalingModel _model;
    private LevelFlow _flow;
    private Font _font;

    public override void _Ready()
    {
        _model = GameManager.Instance?.Scaling;
        _flow = GameManager.Instance?.LevelFlow;
        _font = ThemeDB.FallbackFont;

        // Верх по центру экрана. Якоря задаём ЯВНО через свойства — пресет
        // CenterTop с Position/Size даёт якоря по размеру родителя на момент
        // _Ready, и при пересборке HUD шкала уезжала в левый верхний угол.
        AnchorLeft = 0.5f;
        AnchorRight = 0.5f;
        AnchorTop = 0f;
        AnchorBottom = 0f;
        GrowHorizontal = GrowDirection.Both;
        OffsetLeft = -BarWidth / 2f;
        OffsetRight = BarWidth / 2f;
        OffsetTop = 36f;
        OffsetBottom = 36f + BarHeight + MarkAbove + TextBelow + 4f;
        // Видна только во время эскалации: до порога таймер уровня — один
        // GameTime-лейбл в углу, дублировать его обратным отсчётом не надо.
        Visible = false;
    }

    public override void _PhysicsProcess(double _)
    {
        if (_model == null) _model = GameManager.Instance?.Scaling;
        if (_flow == null) _flow = GameManager.Instance?.LevelFlow;

        double now = GameManager.Instance != null ? GameManager.Instance.GameTime : 0;
        // Баланс 16.10: на уровнях без эскалации (1–2 в блоке) шкала
        // не показывается вообще — не отрисовываем несбыточный обратный отсчёт.
        bool enrageStarted = _model != null && EnrageStart < double.MaxValue && now >= EnrageStart;
        if (Visible != enrageStarted) Visible = enrageStarted;
        if (Visible) QueueRedraw(); // курсор времени идёт по физтикам, как весь геймплей
    }

    private float SpanSec => _model != null ? _model.LevelDurationSec + 60f : 360f;

    /// Старт enrage текущего уровня (по уровню в блоке). MaxValue = на этом
    /// уровне эскалации нет — шкала скрыта, в _Draw защита не нужна, но
    /// оставляем ранний выход на случай рефакторов видимости.
    private double EnrageStart => _model != null
        ? _model.EnrageStartSecFor(RunState.LevelIndex % 5)
        : double.MaxValue;

    public override void _Draw()
    {
        if (_model == null || _font == null || EnrageStart >= double.MaxValue) return;

        float x(float sec) => sec / SpanSec * BarWidth;
        float yTop = MarkAbove;
        var barRect = new Rect2(0, yTop, BarWidth, BarHeight);

        // Фон и «мирная» зона до enrage.
        DrawRect(barRect, new Color(0.1f, 0.1f, 0.12f, 0.85f));
        float enrageStart = (float)EnrageStart;
        DrawRect(new Rect2(0, yTop, x(enrageStart), BarHeight), new Color(0.25f, 0.6f, 0.35f, 0.9f));

        // Enrage-зона: краснеет ступенями — «повышение сложности видно».
        float span = SpanSec;
        int stages = Mathf.Max(1, Mathf.CeilToInt((span - enrageStart) / Mathf.Max(_model.EnrageStageSec, 1f)));
        for (int i = 0; i < stages; i++)
        {
            float from = enrageStart + i * _model.EnrageStageSec;
            if (from >= span) break;
            float to = Mathf.Min(from + _model.EnrageStageSec, span);
            float deep = Mathf.Clamp(0.35f + 0.12f * i, 0f, 0.95f);
            DrawRect(new Rect2(x(from), yTop, x(to) - x(from), BarHeight), new Color(0.85f, 0.15f, 0.1f, deep));
        }

        // Рамка и отметки ступеней.
        DrawRect(barRect, new Color(0, 0, 0, 0.9f), filled: false, width: 1.5f);
        for (int i = 0; i < stages; i++)
        {
            float at = enrageStart + i * _model.EnrageStageSec;
            if (at >= span) break;
            DrawLine(new Vector2(x(at), yTop), new Vector2(x(at), yTop + BarHeight), new Color(1f, 1f, 1f, 0.35f), 1f);
        }

        // Ромбы спавна: мини-босс уровня (или финальный супербосс) и разносчики.
        float bossAt = _flow != null && _flow.IsFinal
            ? _flow.CurrentLevel.FinalBossAtSec
            : _model.MiniBossFirstAtSec;
        DrawMark(x(bossAt), yTop, new Color(1f, 0.6f, 0.1f));
        for (float at = enrageStart + _model.EnrageMiniBossEverySec; at <= span; at += _model.EnrageMiniBossEverySec)
            DrawMark(x(at), yTop, new Color(1f, 0.85f, 0.2f));

        // Курсор текущего времени.
        double now = GameManager.Instance != null ? GameManager.Instance.GameTime : 0;
        float cx = x((float)now);
        DrawLine(new Vector2(cx, yTop - 4f), new Vector2(cx, yTop + BarHeight + 4f), new Color(1f, 1f, 1f, 0.9f), 3f);

        // Подпись: до enrage — обратный отсчёт, после — ступень.
        string caption = now < enrageStart
            ? $"до эскалации {Mathf.CeilToInt(enrageStart - (float)now)} с"
            : $"ЭСКАЛАЦИЯ {ScalingMath.EnrageStage(now, enrageStart, _model.EnrageStageSec)}";
        DrawString(_font, new Vector2(0, yTop + BarHeight + TextBelow), caption,
            fontSize: 18, modulate: new Color(1f, 1f, 1f, 0.85f));
    }

    /// Ромб-отметка спавна над шкалой.
    private void DrawMark(float x, float yTop, Color color)
    {
        var center = new Vector2(x, yTop - 8f);
        var points = new[]
        {
            center + new Vector2(0, -6f),
            center + new Vector2(6f, 0),
            center + new Vector2(0, 6f),
            center + new Vector2(-6f, 0),
        };
        DrawColoredPolygon(points, color);
    }
}
