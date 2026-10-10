using Godot;
using SuperheroSurvivors.Core;

namespace SuperheroSurvivors.UI;

/// Экран победы (M4): финальный супербосс повержен. Итоговая статистика
/// забега — то, чем игроки делятся скриншотами (дизайн-документ, раздел 6.2).
/// Создаётся из кода GameManager (урок дня 5). Паузит игру, ProcessMode
/// Always — кнопка жива на паузе. «Новый забег» — свежий цикл с 1-го уровня.
public partial class VictoryScreen : Control
{
    public VictoryScreen(Godot.Collections.Dictionary data)
    {
        ProcessMode = ProcessModeEnum.Always;
        SetAnchorsPreset(LayoutPreset.FullRect);

        var panel = new PanelContainer
        {
            ProcessMode = ProcessModeEnum.Always,
        };
        panel.SetAnchorsPreset(LayoutPreset.Center);
        panel.Position = new Vector2(-220, -190);
        panel.Size = new Vector2(440, 330);

        var box = new VBoxContainer();
        panel.AddChild(box);

        var title = new Label
        {
            Text = "🏆 ПОБЕДА!",
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        title.AddThemeFontSizeOverride("font_size", 40);
        title.AddThemeColorOverride("font_color", new Color(1f, 0.85f, 0.3f));
        box.AddChild(title);

        box.AddChild(MakeStat("Уровень героя", data.TryGetValue("playerLevel", out var lvl) ? lvl.ToString() : "-"));
        box.AddChild(MakeStat("Убито врагов", SumValues(data, "killsByClass")));
        box.AddChild(MakeStat("Урон за забег", data.TryGetValue("damageDealt", out var dmg) ? $"{dmg:F0}" : "-"));
        box.AddChild(MakeStat("Рекордный удар", data.TryGetValue("maxHit", out var hit) ? $"{hit:F0}" : "-"));
        box.AddChild(MakeStat("Урон по герою", data.TryGetValue("damageTaken", out var taken) ? $"{taken:F0}" : "-"));
        box.AddChild(MakeStat("Золото собрано", data.TryGetValue("goldCollected", out var gold) ? gold.ToString() : "-"));
        box.AddChild(MakeStat("Сундуков открыто", SumValues(data, "chestsOpened")));
        box.AddChild(MakeStat("Время забега", FormatTime(data)));

        var again = new Button
        {
            Text = "НОВЫЙ ЗАБЕГ",
            ProcessMode = ProcessModeEnum.Always,
        };
        again.AddThemeFontSizeOverride("font_size", 22);
        again.Pressed += OnRestart;
        box.AddChild(again);

        AddChild(panel);
    }

    private Label MakeStat(string name, string value)
    {
        var label = new Label
        {
            Text = $"{name}:  {value}",
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        label.AddThemeFontSizeOverride("font_size", 20);
        return label;
    }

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
        GetTree().ReloadCurrentScene();
    }

    public override void _Ready() => GetTree().Paused = true;
}
