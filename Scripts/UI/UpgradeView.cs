using Godot;
using System.Collections.Generic;
using System.Threading.Tasks;
using SuperheroSurvivors.Core;

/// Экран выбора при левел-апе: 4 карточки, модель Brotato.
/// Класс и путь сохранены для совместимости с HUD.tscn (UpgradeContainer).
public partial class UpgradeView : Control
{
    private PackedScene _choicePanel;

    public override void _Ready()
    {
        _choicePanel = GD.Load<PackedScene>("res://Prefabs/UI/powerup_block.tscn");
        ProcessMode = ProcessModeEnum.Always;
        ClearChoices();
    }

    public Task<LevelUpOption> WaitChoiceAsync(List<LevelUpOption> options)
    {
        var tcs = new TaskCompletionSource<LevelUpOption>();
        ClearChoices();

        foreach (var option in options)
        {
            var panel = _choicePanel.Instantiate<Button>();
            panel.ProcessMode = ProcessModeEnum.Always;

            panel.GetNode<Label>("MarginContainer/VBoxContainer/VBoxPlayer/Name").Text = option.Title;
            panel.GetNode<Label>("MarginContainer/VBoxContainer/VBoxPlayer/Description").Text = option.Description;
            panel.GetNode<Control>("MarginContainer/VBoxContainer/VBoxEnemy").Visible = false;
            ApplyRarityStyle(panel, option.Rarity);

            var captured = option;
            panel.Pressed += () =>
            {
                foreach (var child in GetChildren())
                    if (child is Button button) button.Disabled = true;
                tcs.TrySetResult(captured);
            };
            AddChild(panel);
        }

        return tcs.Task;
    }

    public void ClearChoices()
    {
        foreach (var child in GetChildren())
        {
            RemoveChild(child);
            child.QueueFree();
        }
    }

    // ── Рамка редкости (дизайн v2.1): цвет = ТОЛЬКО ранг апгрейда ────────
    // Безранговые опции (апгрейды оружий) — дефолтная тема кнопки.
    private static Color RarityColor(RarityRank rank) => rank switch
    {
        RarityRank.Green => new Color(0.30f, 0.75f, 0.35f),
        RarityRank.Blue => new Color(0.30f, 0.55f, 0.95f),
        RarityRank.Purple => new Color(0.65f, 0.40f, 0.90f),
        _ => new Color(0.95f, 0.60f, 0.15f),
    };

    private static void ApplyRarityStyle(Button panel, RarityRank? rarity)
    {
        if (!rarity.HasValue) return;
        var color = RarityColor(rarity.Value);

        var normal = new StyleBoxFlat
        {
            BorderColor = color,
            BgColor = new Color(0.08f, 0.09f, 0.12f, 0.85f),
            CornerRadiusTopLeft = 8, CornerRadiusTopRight = 8,
            CornerRadiusBottomLeft = 8, CornerRadiusBottomRight = 8,
            ContentMarginLeft = 8, ContentMarginRight = 8,
        };
        normal.SetBorderWidthAll(3);
        normal.SetShadowSize(4);
        normal.ShadowColor = new Color(0f, 0f, 0f, 0.4f);

        var hover = (StyleBoxFlat)normal.Duplicate();
        hover.BgColor = new Color(0.13f, 0.15f, 0.19f, 0.95f);
        hover.BorderColor = color.Lightened(0.15f);

        var pressed = (StyleBoxFlat)normal.Duplicate();
        pressed.BgColor = new Color(0.05f, 0.06f, 0.08f, 0.95f);

        panel.AddThemeStyleboxOverride("normal", normal);
        panel.AddThemeStyleboxOverride("hover", hover);
        panel.AddThemeStyleboxOverride("pressed", pressed);
        panel.AddThemeStyleboxOverride("focus", normal);

        var name = panel.GetNode<Label>("MarginContainer/VBoxContainer/VBoxPlayer/Name");
        name.AddThemeColorOverride("font_color", color.Lightened(0.25f));
    }
}
