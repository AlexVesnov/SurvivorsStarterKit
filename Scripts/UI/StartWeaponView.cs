using Godot;
using System.Linq;
using SuperheroSurvivors.Combat;
using SuperheroSurvivors.Core;

namespace SuperheroSurvivors.UI;

/// Экран старта СВЕЖЕГО забега: выбор УРОВНЯ СЛОЖНОСТИ (диздок 6.1, пять
/// ступеней по образцу Heat из Hades; решение владельца 16.10) + стартового
/// оружия (M6.4+, вместо жёсткого Грома из player.tscn — ОДНО ручное
/// оружие, так мили-билды не привязаны к стартовому стрелковому). Пока
/// выбор оружия не сделан — пауза. Вторая рука в магазине открывается после
/// сдачи 1-го уровня (гейтинг как у плеч, ShopData).
public partial class StartWeaponView : Control
{
    /// Пять уровней сложности (диздок 6.1): индекс = DifficultyIndex.
    /// Эскалация гейтится сложностью: 1–2 — без неё, 3 — поздний мягкий
    /// старт, 4–5 — полный темп (EnrageStartSecByDifficulty модели).
    private static readonly string[] DifficultyNames =
        { "Рекрут", "Боец", "Ветеран", "Элита", "Легенда" };
    private static readonly string[] DifficultyHints =
    {
        "Обучение: эскалации нет, орда мягкая. HP/урон врагов ×1.00",
        "Эскалации нет, орда плотнее. HP/урон ×1.06",
        "Эскалация с позднего старта (3:30), мягкая. HP/урон ×1.12",
        "Полная эскалация с 2:30. HP/урон ×1.26",
        "Полная эскалация, враги тяжелее всего. HP/урон ×1.40",
    };

    private GameManager _gm;
    private Button[] _difficultyButtons;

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

        var title = new Label { Text = "НОВЫЙ ЗАБЕГ" };
        title.AddThemeFontSizeOverride("font_size", 36);
        title.HorizontalAlignment = HorizontalAlignment.Center;
        box.AddChild(title);

        // ── Уровень сложности (Heat-стиль; выбор пишется сразу в модель,
        // переживает уровни цепочки; умолчание — прошлый выбор игрока) ──
        var diffTitle = new Label { Text = "УРОВЕНЬ СЛОЖНОСТИ" };
        diffTitle.AddThemeFontSizeOverride("font_size", 20);
        diffTitle.HorizontalAlignment = HorizontalAlignment.Center;
        box.AddChild(diffTitle);

        var diffRow = new HBoxContainer();
        diffRow.AddThemeConstantOverride("separation", 10);
        diffRow.Alignment = BoxContainer.AlignmentMode.Center;
        box.AddChild(diffRow);

        int count = System.Math.Min(DifficultyNames.Length,
            _gm.Scaling?.EnrageStartSecByDifficulty.Count ?? 0);
        _difficultyButtons = new Button[count];
        for (int i = 0; i < count; i++)
        {
            int captured = i;
            var btn = new Button { CustomMinimumSize = new Vector2(130, 74) };
            btn.Text = $"{i + 1}\n{DifficultyNames[i]}";
            btn.AddThemeFontSizeOverride("font_size", 16);
            btn.TooltipText = DifficultyHints[i];
            btn.Pressed += () => ChooseDifficulty(captured);
            _difficultyButtons[i] = btn;
            diffRow.AddChild(btn);
        }
        RefreshDifficultyHighlight();

        // ── Стартовое оружие ──
        var weaponTitle = new Label { Text = "СТАРТОВОЕ ОРУЖИЕ" };
        weaponTitle.AddThemeFontSizeOverride("font_size", 20);
        weaponTitle.HorizontalAlignment = HorizontalAlignment.Center;
        box.AddChild(weaponTitle);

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

    /// Сложность выбрана: пишем в модель (читают спавнер, шкала-таймлайн,
    /// множители HP/урона и телеметрия) и подсвечиваем кнопку.
    private void ChooseDifficulty(int index)
    {
        if (_gm?.Scaling == null || index < 0 || index >= _difficultyButtons.Length) return;
        _gm.Scaling.DifficultyIndex = index;
        RefreshDifficultyHighlight();
    }

    private void RefreshDifficultyHighlight()
    {
        if (_difficultyButtons == null || _gm?.Scaling == null) return;
        for (int i = 0; i < _difficultyButtons.Length; i++)
            _difficultyButtons[i].Modulate = i == _gm.Scaling.DifficultyIndex
                ? new Color(1.2f, 1.05f, 0.55f)
                : new Color(1, 1, 1);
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
