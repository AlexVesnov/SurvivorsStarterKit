using Godot;
using System.Linq;
using SuperheroSurvivors.Combat;
using SuperheroSurvivors.Core;

namespace SuperheroSurvivors.UI;

/// Экран итогов забега (M4; мокап владельца 26.11 «ПОБЕДА!»): зелёный
/// баннер сверху, слева бумажная карточка героя (арт + имя + спек),
/// в центре тёмные панели «СТАТИСТИКА» и «БИЛД», справа оранжевая
/// панель «НАГРАДЫ». Снизу — ЗАНОВО / В МЕНЮ / УЛУЧШЕНИЯ.
/// Создаётся из кода GameManager (урок дня 5). Паузит игру,
/// ProcessMode Always — кнопки живы на паузе.
public partial class VictoryScreen : Control
{
    public VictoryScreen(Godot.Collections.Dictionary data)
    {
        ProcessMode = ProcessModeEnum.Always;
        SetAnchorsPreset(LayoutPreset.FullRect);
        ZIndex = 120; // поверх всего боевого HUD

        AddChild(ComicTheme.HalftoneBackground());

        // ── Баннер «ПОБЕДА!» ──
        var banner = new PanelContainer();
        banner.AddThemeStyleboxOverride("panel",
            ComicTheme.PanelBox(ComicTheme.Green, border: 7, skew: 20));
        banner.AnchorLeft = 0.5f; banner.AnchorRight = 0.5f;
        banner.AnchorTop = 0f; banner.AnchorBottom = 0f;
        banner.OffsetLeft = -330; banner.OffsetRight = 330;
        banner.OffsetTop = 26; banner.OffsetBottom = 106;
        AddChild(banner);
        var bannerBox = new CenterContainer();
        banner.AddChild(bannerBox);
        bannerBox.AddChild(ComicTheme.Banner("ПОБЕДА!", 52));

        var sub = ComicTheme.Body(HeroLine(), 18, ComicTheme.Paper);
        sub.AnchorLeft = 0.5f; sub.AnchorRight = 0.5f;
        sub.AnchorTop = 0f; sub.AnchorBottom = 0f;
        sub.OffsetLeft = -330; sub.OffsetRight = 330;
        sub.OffsetTop = 116; sub.OffsetBottom = 150;
        sub.HorizontalAlignment = HorizontalAlignment.Center;
        AddChild(sub);

        // ── Слева: карточка героя ──
        var heroCard = new PanelContainer();
        heroCard.AddThemeStyleboxOverride("panel",
            ComicTheme.PanelBox(ComicTheme.Paper, border: 7, skew: 0));
        heroCard.AnchorLeft = 0f; heroCard.AnchorRight = 0f;
        heroCard.AnchorTop = 0f; heroCard.AnchorBottom = 0f;
        heroCard.OffsetLeft = 140; heroCard.OffsetRight = 620;
        heroCard.OffsetTop = 220; heroCard.OffsetBottom = 900;
        AddChild(heroCard);

        var heroMargin = new MarginContainer();
        heroMargin.AddThemeConstantOverride("margin_left", 20);
        heroMargin.AddThemeConstantOverride("margin_right", 20);
        heroMargin.AddThemeConstantOverride("margin_top", 20);
        heroMargin.AddThemeConstantOverride("margin_bottom", 20);
        heroCard.AddChild(heroMargin);

        var heroBox = new VBoxContainer();
        heroBox.AddThemeConstantOverride("separation", 10);
        heroMargin.AddChild(heroBox);

        var art = new TextureRect
        {
            Texture = GD.Load<Texture2D>(HeroArtPath()),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspect,
            SizeFlagsVertical = SizeFlags.ExpandFill,
        };
        heroBox.AddChild(art);
        var heroName = ComicTheme.Banner(HeroName(), 30);
        heroBox.AddChild(heroName);
        var heroRole = ComicTheme.Body(HeroRole(), 17, ComicTheme.SubText);
        heroRole.HorizontalAlignment = HorizontalAlignment.Center;
        heroBox.AddChild(heroRole);

        // ── Центр: статистика + билд ──
        var statsPanel = new PanelContainer();
        statsPanel.AddThemeStyleboxOverride("panel",
            ComicTheme.PanelBox(ComicTheme.DarkPanel, border: 5, skew: 0));
        statsPanel.AnchorLeft = 0.5f; statsPanel.AnchorRight = 0.5f;
        statsPanel.AnchorTop = 0f; statsPanel.AnchorBottom = 0f;
        statsPanel.OffsetLeft = -350; statsPanel.OffsetRight = 350;
        statsPanel.OffsetTop = 220; statsPanel.OffsetBottom = 620;
        AddChild(statsPanel);

        var statsMargin = new MarginContainer();
        statsMargin.AddThemeConstantOverride("margin_left", 30);
        statsMargin.AddThemeConstantOverride("margin_right", 30);
        statsMargin.AddThemeConstantOverride("margin_top", 18);
        statsMargin.AddThemeConstantOverride("margin_bottom", 18);
        statsPanel.AddChild(statsMargin);
        var statsBox = new VBoxContainer();
        statsBox.AddThemeConstantOverride("separation", 8);
        statsMargin.AddChild(statsBox);
        statsBox.AddChild(ComicTheme.Section("СТАТИСТИКА", 22));
        statsBox.AddChild(StatRow("Время забега", FormatTime(data)));
        statsBox.AddChild(StatRow("Уровень героя", data.TryGetValue("playerLevel", out var lvl) ? lvl.ToString() : "-"));
        statsBox.AddChild(StatRow("Убийства", SumValues(data, "killsByClass")));
        statsBox.AddChild(StatRow("Золото собрано", data.TryGetValue("goldCollected", out var gold) ? gold.ToString() : "-"));
        statsBox.AddChild(StatRow("Урон нанесён", data.TryGetValue("damageDealt", out var dmg) ? $"{dmg:F0}" : "-"));
        statsBox.AddChild(StatRow("Рекордный удар", data.TryGetValue("maxHit", out var hit) ? $"{hit:F0}" : "-"));
        statsBox.AddChild(StatRow("Уклонений", data.TryGetValue("dodges", out var dodges) ? dodges.ToString() : "-"));

        // Билд (оружие + предметы) — из игрока, если жив.
        var buildPanel = new PanelContainer();
        buildPanel.AddThemeStyleboxOverride("panel",
            ComicTheme.PanelBox(ComicTheme.DarkPanel, border: 5, skew: 0));
        buildPanel.AnchorLeft = 0.5f; buildPanel.AnchorRight = 0.5f;
        buildPanel.AnchorTop = 0f; buildPanel.AnchorBottom = 0f;
        buildPanel.OffsetLeft = -350; buildPanel.OffsetRight = 350;
        buildPanel.OffsetTop = 650; buildPanel.OffsetBottom = 900;
        AddChild(buildPanel);

        var buildMargin = new MarginContainer();
        buildMargin.AddThemeConstantOverride("margin_left", 30);
        buildMargin.AddThemeConstantOverride("margin_right", 30);
        buildMargin.AddThemeConstantOverride("margin_top", 18);
        buildMargin.AddThemeConstantOverride("margin_bottom", 18);
        buildPanel.AddChild(buildMargin);
        var buildBox = new VBoxContainer();
        buildBox.AddThemeConstantOverride("separation", 10);
        buildMargin.AddChild(buildBox);
        buildBox.AddChild(ComicTheme.Section("БИЛД", 22));
        var weaponsRow = new HBoxContainer();
        weaponsRow.AddThemeConstantOverride("separation", 12);
        buildBox.AddChild(weaponsRow);
        var gm = GameManager.Instance;
        if (gm?.Player != null)
        {
            foreach (var child in gm.Player.GetChildren())
            {
                if (child is not AutoWeapon w || w.Config == null) continue;
                weaponsRow.AddChild(BuildChip($"{w.Config.Symbol} {w.Config.DisplayName} ур.{w.Level}"));
            }
        }
        var itemsRow = new HBoxContainer();
        itemsRow.AddThemeConstantOverride("separation", 12);
        buildBox.AddChild(itemsRow);
        if (gm?.Shop != null)
        {
            foreach (var pair in RunState.ItemCopies)
            {
                var config = gm.Shop.ItemCatalog.FirstOrDefault(c => c != null && c.ItemId == pair.Key);
                if (config != null)
                    itemsRow.AddChild(BuildChip($"{config.Symbol} {config.DisplayName} ×{pair.Value}"));
            }
        }

        // ── Справа: награды ──
        var rewardPanel = new PanelContainer();
        rewardPanel.AddThemeStyleboxOverride("panel",
            ComicTheme.PanelBox(ComicTheme.Orange, border: 6, skew: 10));
        rewardPanel.AnchorLeft = 1f; rewardPanel.AnchorRight = 1f;
        rewardPanel.AnchorTop = 0f; rewardPanel.AnchorBottom = 0f;
        rewardPanel.OffsetLeft = -620; rewardPanel.OffsetRight = -240;
        rewardPanel.OffsetTop = 220; rewardPanel.OffsetBottom = 430;
        AddChild(rewardPanel);
        var rewardCenter = new CenterContainer();
        rewardPanel.AddChild(rewardCenter);
        var rewardBox = new VBoxContainer();
        rewardCenter.AddChild(rewardBox);
        rewardBox.AddChild(ComicTheme.Banner("НАГРАДЫ", 26));
        int upgradePoints = data.TryGetValue("upgradePoints", out var pts) ? (int)pts : 0;
        var ptsLabel = ComicTheme.Banner($"+{upgradePoints}", 40);
        rewardBox.AddChild(ptsLabel);
        var ptsSub = ComicTheme.Body("очков апгрейдов", 15, ComicTheme.Ink);
        ptsSub.HorizontalAlignment = HorizontalAlignment.Center;
        rewardBox.AddChild(ptsSub);

        // ── Снизу: кнопки ──
        var again = ComicTheme.ComicButton("ЗАНОВО", ComicTheme.Orange, 30, minWidth: 300);
        again.AnchorLeft = 0.5f; again.AnchorRight = 0.5f;
        again.AnchorTop = 1f; again.AnchorBottom = 1f;
        again.OffsetLeft = -500; again.OffsetRight = -180;
        again.OffsetTop = -130; again.OffsetBottom = -50;
        again.ProcessMode = ProcessModeEnum.Always;
        again.Pressed += OnRestart;
        AddChild(again);

        var menu = ComicTheme.ComicButton("В МЕНЮ", ComicTheme.Blue, 30, minWidth: 300);
        menu.AnchorLeft = 0.5f; menu.AnchorRight = 0.5f;
        menu.AnchorTop = 1f; menu.AnchorBottom = 1f;
        menu.OffsetLeft = -150; menu.OffsetRight = 150;
        menu.OffsetTop = -130; menu.OffsetBottom = -50;
        menu.ProcessMode = ProcessModeEnum.Always;
        menu.Pressed += OnMenu;
        AddChild(menu);

        var upgrades = ComicTheme.ComicButton("УЛУЧШЕНИЯ", ComicTheme.Green, 30, minWidth: 300);
        upgrades.AnchorLeft = 0.5f; upgrades.AnchorRight = 0.5f;
        upgrades.AnchorTop = 1f; upgrades.AnchorBottom = 1f;
        upgrades.OffsetLeft = 180; upgrades.OffsetRight = 500;
        upgrades.OffsetTop = -130; upgrades.OffsetBottom = -50;
        upgrades.ProcessMode = ProcessModeEnum.Always;
        upgrades.Pressed += () => GetTree().ChangeSceneToFile("res://Scenes/main_menu.tscn");
        AddChild(upgrades);
    }

    private static Control BuildChip(string text)
    {
        var chip = new PanelContainer();
        chip.AddThemeStyleboxOverride("panel",
            ComicTheme.PanelBox(ComicTheme.Paper, border: 3, skew: 6));
        var l = ComicTheme.Body(text, 15, ComicTheme.Ink);
        chip.AddChild(l);
        return chip;
    }

    private static Control StatRow(string name, string value)
    {
        var row = new HBoxContainer();
        var n = new Label { Text = name, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        n.AddThemeFontOverride("font", ComicTheme.Russo());
        n.AddThemeFontSizeOverride("font_size", 18);
        n.AddThemeColorOverride("font_color", ComicTheme.Paper);
        row.AddChild(n);
        var v = new Label { Text = value };
        v.AddThemeFontOverride("font", ComicTheme.Russo());
        v.AddThemeFontSizeOverride("font_size", 18);
        v.AddThemeColorOverride("font_color", ComicTheme.Yellow);
        row.AddChild(v);
        return row;
    }

    private static string HeroName() => RunState.HeroIndex switch
    {
        1 => "TARANTUL",
        2 => "THE ELEMENTALIST",
        3 => "RICOCHET",
        _ => "ONE-MAN ARMY",
    };

    private static string HeroRole()
    {
        int spec = RunState.SpecializationIndex;
        var specs = HeroSpec.For(RunState.HeroIndex);
        string specName = spec >= 0 && spec < specs.Length ? specs[spec].Name : "";
        return specName.Length > 0 ? $"Специализация: {specName}" : "Без специализации";
    }

    private static string HeroLine()
    {
        string name = HeroName();
        int spec = RunState.SpecializationIndex;
        var specs = HeroSpec.For(RunState.HeroIndex);
        if (spec < 0 || spec >= specs.Length) return name;
        return $"{name} · {specs[spec].Icon} {specs[spec].Name}";
    }

    private static string HeroArtPath() => RunState.HeroIndex switch
    {
        1 => "res://Resources/UI/Art/hero_tarantul.png",
        2 => "res://Resources/UI/Art/hero_elementalist.png",
        3 => "res://Resources/UI/Art/hero_deadpool.jpg",
        _ => "res://Resources/UI/Art/hero_oma.jpg",
    };

    private static string SumValues(Godot.Collections.Dictionary data, string key)
    {
        if (!data.ContainsKey(key)) return "0";
        var d = data[key].AsGodotDictionary();
        long sum = 0;
        foreach (var pair in d)
            sum += (int)pair.Value;
        return sum.ToString();
    }

    private static string FormatTime(Godot.Collections.Dictionary data)
    {
        if (!data.TryGetValue("durationSec", out var sec)) return "-";
        float s = (float)sec;
        return $"{Mathf.FloorToInt(s / 60f):00}:{Mathf.FloorToInt(s % 60f):00}";
    }

    private void OnRestart()
    {
        GetTree().Paused = false;
        GameManager.Instance?.ReloadScene();
    }

    private void OnMenu()
    {
        GetTree().Paused = false;
        RunState.Reset();
        GetTree().ChangeSceneToFile("res://Scenes/main_menu.tscn");
    }

    public override void _Ready() => GetTree().Paused = true;
}
