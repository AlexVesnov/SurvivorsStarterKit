using Godot;
using SuperheroSurvivors.Core;

namespace SuperheroSurvivors.UI;

/// Счётчик золота в HUD (M4). Создаётся из кода GameManager — ручные
/// .tscn с динамикой не пишем (урок дня 5). Подписка на статический
/// GameEvents — отписка в _ExitTree (урок дня 2).
public partial class GoldCounter : Label
{
    public override void _Ready()
    {
        Text = "0";
        AddThemeColorOverride("font_color", ComicTheme.Yellow);
        AddThemeColorOverride("font_shadow_color", ComicTheme.Ink);
        AddThemeConstantOverride("shadow_offset_x", 2);
        AddThemeConstantOverride("shadow_offset_y", 2);
        AddThemeFontOverride("font", ComicTheme.Russo());
        AddThemeFontSizeOverride("font_size", 26);
        GameEvents.GoldChanged += OnGoldChanged;
        OnGoldChanged(RunState.Gold);
    }

    public override void _ExitTree()
    {
        GameEvents.GoldChanged -= OnGoldChanged;
    }

    private void OnGoldChanged(int gold) => Text = gold.ToString();
}
