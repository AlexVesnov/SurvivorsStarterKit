using Godot;
using System.Collections.Generic;
using System.Linq;
using SuperheroSurvivors.Combat;
using SuperheroSurvivors.Core;

namespace SuperheroSurvivors.UI;

/// Экран магазина между уровнями (M5, решения владельца 11.10):
/// после канала портала игра паузится, здесь покупаются НОВЫЕ оружия
/// за золото (апгрейды — за опыт внутри уровня, как и договорились).
/// Пять слотов снаряжения: две руки, два плеча, спина (WeaponConfig.Slot);
/// тип заполнен — оружия этого типа в витрине не попадают. Реролл платный
/// (золото, конкурирует с покупкой). Весь UI из кода (урок дня 5).
public partial class ShopView : Control
{
    private GameManager _gm;
    private ShopData _data;
    private readonly System.Random _rng = new();
    private readonly List<WeaponConfig> _offers = new();

    private Label _goldLabel;
    private Label _slotsLabel;
    private HBoxContainer _offersRow;
    private Label _emptyLabel;
    private Button _rerollButton;

    private static readonly string[] SlotNames = { "Руки", "Плечи", "Спина" };

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always; // клики работают на паузе
        _gm = GameManager.Instance;
        _data = _gm?.Shop;

        if (_data == null || _gm?.Player == null) { Continue(); return; }

        BuildUi();
        GameEvents.GoldChanged += OnGoldChanged;
        RollOffers();
        Rebuild();
    }

    public override void _ExitTree() => GameEvents.GoldChanged -= OnGoldChanged;

    // ── UI ───────────────────────────────────────────────────────────────

    private void BuildUi()
    {
        // Затемнение на весь экран.
        var dim = new ColorRect { Color = new Color(0.02f, 0.02f, 0.05f, 0.92f) };
        dim.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(dim);

        var panel = new PanelContainer();
        panel.SetAnchorsPreset(LayoutPreset.Center);
        panel.GrowHorizontal = GrowDirection.Both;
        panel.GrowVertical = GrowDirection.Both;
        panel.OffsetLeft = -470; panel.OffsetRight = 470;
        panel.OffsetTop = -270; panel.OffsetBottom = 270;
        AddChild(panel);

        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 10);
        panel.AddChild(box);

        var title = new Label { Text = "МАГАЗИН", HorizontalAlignment = HorizontalAlignment.Center };
        title.AddThemeFontSizeOverride("font_size", 28);
        box.AddChild(title);

        var subtitle = new Label
        {
            Text = $"Уровень {RunState.LevelIndex + 1} пройден — экипируйся к следующему",
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        subtitle.AddThemeFontSizeOverride("font_size", 14);
        subtitle.AddThemeColorOverride("font_color", new Color(1, 1, 1, 0.6f));
        box.AddChild(subtitle);

        _goldLabel = new Label { HorizontalAlignment = HorizontalAlignment.Center };
        _goldLabel.AddThemeFontSizeOverride("font_size", 22);
        _goldLabel.AddThemeColorOverride("font_color", new Color(1f, 0.82f, 0.25f));
        box.AddChild(_goldLabel);

        _slotsLabel = new Label { HorizontalAlignment = HorizontalAlignment.Center };
        _slotsLabel.AddThemeFontSizeOverride("font_size", 14);
        box.AddChild(_slotsLabel);

        var scroll = new ScrollContainer { CustomMinimumSize = new Vector2(0, 250) };
        box.AddChild(scroll);
        _offersRow = new HBoxContainer();
        _offersRow.AddThemeConstantOverride("separation", 8);
        scroll.AddChild(_offersRow);

        _emptyLabel = new Label
        {
            Text = "Все слоты заполнены — больше купить нечего.",
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        _emptyLabel.AddThemeFontSizeOverride("font_size", 15);
        box.AddChild(_emptyLabel);

        var bottom = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.End };
        bottom.AddThemeConstantOverride("separation", 10);
        box.AddChild(bottom);

        _rerollButton = new Button();
        _rerollButton.Pressed += Reroll;
        bottom.AddChild(_rerollButton);

        var next = new Button { Text = "Дальше →" };
        next.AddThemeFontSizeOverride("font_size", 18);
        next.Pressed += Continue;
        bottom.AddChild(next);
    }

    private void Rebuild()
    {
        OnGoldChanged(RunState.Gold);

        // Строка занятости слотов.
        var occ = Occupied();
        var caps = _data.SlotCaps();
        _slotsLabel.Text = string.Join("   ", Enumerable.Range(0, 3)
            .Select(i => $"{SlotNames[i]} {occ[i]}/{caps[i]}"));

        // Карточки предложений.
        foreach (var child in _offersRow.GetChildren()) { _offersRow.RemoveChild(child); child.QueueFree(); }
        _emptyLabel.Visible = _offers.Count == 0;
        _offersRow.Visible = _offers.Count > 0;

        foreach (var config in _offers)
        {
            var card = new Button { CustomMinimumSize = new Vector2(168, 236) };
            card.Text = $"{config.DisplayName}\n" +
                        $"{SlotNames[(int)config.Slot]} · {config.Price} золота\n\n" +
                        $"{config.Description}";
            card.ClipText = true;
            card.AddThemeFontSizeOverride("font_size", 13);

            bool affordable = RunState.Gold >= config.Price;
            bool slotFree = ShopMath.CanAccept(occ[(int)config.Slot], caps[(int)config.Slot]);
            card.Disabled = !affordable || !slotFree;
            if (!slotFree) card.Text += "\n\n(слот заполнен)";
            else if (!affordable) card.Text += "\n\n(не хватает золота)";

            var captured = config;
            card.Pressed += () => Buy(captured);
            _offersRow.AddChild(card);
        }

        bool canReroll = RunState.Gold >= _data.RerollCost && _offers.Count > 0;
        _rerollButton.Text = $"Реролл ({_data.RerollCost} з)";
        _rerollButton.Disabled = !canReroll;
    }

    // ── Логика ───────────────────────────────────────────────────────────

    private void RollOffers()
    {
        var entries = _data.Entries();
        var owned = new HashSet<string>(
            _gm.Player.GetChildren().OfType<AutoWeapon>().Select(w => w.WeaponId));
        var picked = ShopMath.RollOfferIndices(entries, owned, Occupied(), _data.SlotCaps(), _data.OfferCount, _rng);
        _offers.Clear();
        foreach (int i in picked) _offers.Add(_data.Catalog[i]);
    }

    private int[] Occupied()
    {
        var occ = new int[3];
        foreach (var weapon in _gm.Player.GetChildren().OfType<AutoWeapon>())
            if (weapon.Config != null) occ[(int)weapon.Config.Slot]++;
        return occ;
    }

    private void Buy(WeaponConfig config)
    {
        if (RunState.Gold < config.Price) return;
        var occ = Occupied();
        var caps = _data.SlotCaps();
        if (!ShopMath.CanAccept(occ[(int)config.Slot], caps[(int)config.Slot])) return;

        RunState.Gold -= config.Price;
        GameEvents.RaiseGoldChanged(RunState.Gold);

        // Оружие сразу в билд героя — CaptureRunState увезёт его на
        // следующий уровень вместе со всем остальным.
        var scene = GD.Load<PackedScene>(config.WeaponScenePath);
        if (scene != null)
        {
            var weapon = scene.Instantiate<AutoWeapon>();
            weapon.Config = config;
            _gm.Player.AddChild(weapon);
        }

        _offers.Remove(config);
        Rebuild();
    }

    private void Reroll()
    {
        if (RunState.Gold < _data.RerollCost) return;
        RunState.Gold -= _data.RerollCost;
        GameEvents.RaiseGoldChanged(RunState.Gold);
        RollOffers();
        Rebuild();
    }

    /// Кнопка «Дальше»: снимаем паузу и отдаём GameManager'у финал уровня
    /// (состояние в RunState → телеметрия → перезагрузка сцены).
    private void Continue()
    {
        GetTree().Paused = false;
        QueueFree();
        _gm?.FinishLevelExit();
    }

    private void OnGoldChanged(int gold) => _goldLabel.Text = $"Золото: {gold}";
}
