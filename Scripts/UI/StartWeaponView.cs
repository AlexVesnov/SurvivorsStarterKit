using Godot;
using System.Linq;
using SuperheroSurvivors.Combat;
using SuperheroSurvivors.Core;

namespace SuperheroSurvivors.UI;

/// Экран выбора стартового оружия (M6.4+, решение владельца 15.10):
/// в начале СВЕЖЕГО забега вместо жёсткого Грома из player.tscn игрок
/// выбирает ОДНО ручное оружие — так мили-билды не привязаны к стартовому
/// стрелковому. Пока выбора нет — пауза. Вторая рука в магазине открывается
/// после сдачи 1-го уровня (гейтинг как у плеч, ShopData).
public partial class StartWeaponView : Control
{
    private GameManager _gm;

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always; // клики работают на паузе
        SetAnchorsPreset(LayoutPreset.FullRect);
        ZIndex = 100;
        _gm = GameManager.Instance;
        if (_gm?.Shop == null || _gm?.Player == null) { Close(); return; }

        GetTree().Paused = true;
        BuildUi();
    }

    private void BuildUi()
    {
        var dim = new ColorRect { Color = new Color(0.02f, 0.02f, 0.05f, 0.96f) };
        dim.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(dim);

        var center = new CenterContainer();
        center.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(center);

        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 18);
        center.AddChild(box);

        var title = new Label { Text = "ВЫБЕРИ СТАРТОВОЕ ОРУЖИЕ" };
        title.AddThemeFontSizeOverride("font_size", 36);
        title.HorizontalAlignment = HorizontalAlignment.Center;
        box.AddChild(title);

        var subtitle = new Label
        {
            Text = "Одно оружие для руки. Вторая рука откроется после первого уровня.",
        };
        subtitle.AddThemeFontSizeOverride("font_size", 16);
        subtitle.AddThemeColorOverride("font_color", new Color(1, 1, 1, 0.55f));
        subtitle.HorizontalAlignment = HorizontalAlignment.Center;
        box.AddChild(subtitle);

        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 14);
        row.Alignment = BoxContainer.AlignmentMode.Center;
        box.AddChild(row);

        foreach (var config in _gm.Shop.Catalog)
        {
            if (config == null || config.Slot != WeaponSlot.Hand) continue;

            var card = new Button { CustomMinimumSize = new Vector2(200, 260) };
            card.ClipText = true;
            card.Text = $"{config.Symbol}\n\n{config.DisplayName}\n\n(наведи — характеристики)";
            card.AddThemeFontSizeOverride("font_size", 18);
            card.TooltipText = ShopView.TooltipFor(config, 1);

            var captured = config;
            card.Pressed += () => Choose(captured);
            row.AddChild(card);
        }
    }

    /// Выбор сделан: оружие — первой руке (кнопка ЛКМ), экран закрывается.
    private void Choose(WeaponConfig config)
    {
        if (config == null || string.IsNullOrEmpty(config.WeaponScenePath)) { Close(); return; }
        var scene = GD.Load<PackedScene>(config.WeaponScenePath);
        if (scene == null) { Close(); return; }

        var weapon = scene.Instantiate<AutoWeapon>();
        weapon.Config = config;
        // Имя ноды — PascalCase от WeaponId: переживает захват/восстановление
        // RunState (поиск по имени идёт первым).
        weapon.Name = string.Concat(config.WeaponId.Split('_')
            .Select(s => s.Length > 0 ? char.ToUpperInvariant(s[0]) + s[1..] : s));
        _gm.Player.AddChild(weapon);

        Close();
    }

    private void Close()
    {
        GetTree().Paused = false;
        QueueFree();
    }
}
