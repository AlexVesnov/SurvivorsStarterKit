using Godot;
using SuperheroSurvivors.Core;

namespace SuperheroSurvivors.UI;

/// Телеграф эскалации (M3): всплывает по центру экрана на ступень enrage
/// и на вход босса в фазу. Решение владельца день 6: точка невозврата
/// ВИДНА (телеграфированные ступени). Создаётся из кода GameManager —
/// ручные .tscn с динамическими ресурсами не пишем (урок дня 5).
public partial class EnrageAnnouncer : Label
{
    private const float ShowSec = 2.5f;
    private Tween _tween;

    public override void _Ready()
    {
        Text = "";
        HorizontalAlignment = HorizontalAlignment.Center;
        // Комикс-телеграф (мокап HUD v2, 26.11): оранжевая панель-«баннер»
        // с чёрной обводкой, крупный Russo One.
        AddThemeColorOverride("font_color", ComicTheme.Ink);
        AddThemeColorOverride("font_shadow_color", new Color(1, 1, 1, 0.35f));
        AddThemeConstantOverride("shadow_offset_x", 2);
        AddThemeConstantOverride("shadow_offset_y", 2);
        AddThemeFontOverride("font", ComicTheme.Russo());
        AddThemeFontSizeOverride("font_size", 42);

        var style = ComicTheme.PanelBox(ComicTheme.Orange, border: 6, skew: 18);
        style.ContentMarginLeft = 28;
        style.ContentMarginRight = 28;
        AddThemeStyleboxOverride("normal", style);

        // Растягиваемся по ширине родителя, anchor — верх по центру.
        SetAnchorsPreset(LayoutPreset.CenterTop);
        GrowHorizontal = GrowDirection.Both;
        Position = new Vector2(-400, 90);
        Size = new Vector2(800, 60);

        Modulate = new Color(1, 1, 1, 0);

        GameEvents.EnrageStageChanged += OnEnrageStage;
        GameEvents.EnemyPhaseChanged += OnBossPhase;
    }

    /// Подписки на статические GameEvents — отписка обязательна (урок дня 2):
    /// нода живёт один забег и умирает вместе со сценой.
    public override void _ExitTree()
    {
        GameEvents.EnrageStageChanged -= OnEnrageStage;
        GameEvents.EnemyPhaseChanged -= OnBossPhase;
    }

    private void OnEnrageStage(int stage) => ShowText($"!! ЭСКАЛАЦИЯ {stage} !!");

    private void OnBossPhase(Enemy _source, string phaseName, Vector3 _, int _summons)
    {
        if (phaseName.Length > 0) ShowText($"Босс: {phaseName}");
    }

    private void ShowText(string text)
    {
        Text = text;
        _tween?.Kill(); // перебиваем предыдущее затухание, если телеграфы идут подряд
        Modulate = new Color(1, 1, 1, 1);
        _tween = CreateTween();
        _tween.SetProcessMode(Tween.TweenProcessMode.Idle); // визуал — по кадрам, не по физтикам
        _tween.TweenProperty(this, "modulate:a", 0.0, ShowSec)
            .SetTrans(Tween.TransitionType.Quint)
            .SetEase(Tween.EaseType.In);
    }
}
