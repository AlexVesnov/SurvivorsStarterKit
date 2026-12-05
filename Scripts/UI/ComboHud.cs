using Godot;
using System.Collections.Generic;
using System.Linq;
using SuperheroSurvivors.Combat;
using SuperheroSurvivors.Core;

namespace SuperheroSurvivors.UI;

/// HUD комбо-ряда (M6.2+6.6, объединённые владельцем 14.10). Из кода
/// (урок дня 5), внизу по центру поверх всего:
///  • верхняя строка — открытая связка: символы ударов + цветные «мостики»
///    между соседними ударами (зелёный — та же ветка, жёлтый — нейтральный,
///    красный — антиподы); строка гаснет по мере истечения окна 1.5 с;
///  • нижний ряд — пять квадратов слотов (рука/рука/плечо/плечо/спина):
///    символ оружия, подпись кнопки, тёмный оверлей с секундами кулдауна.
/// Опрос состояния — каждый _Process (дешевле событийной синхронизации).
public partial class ComboHud : Control
{
    private static readonly Color Green = new(0.25f, 0.75f, 0.35f);
    private static readonly Color Yellow = new(0.91f, 0.76f, 0.25f);
    private static readonly Color Red = new(0.88f, 0.32f, 0.32f);

    private GameManager _gm;
    private HBoxContainer _chainRow;
    private HBoxContainer _planRow;
    private HBoxContainer _slotsRow;
    private readonly List<SlotSquare> _squares = new();
    private int _weaponCount = -1; // пересборка квадратов при смене билда
    private string _planSignature = ""; // пересборка полосы плана при смене порядка

    private sealed class SlotSquare
    {
        public PanelContainer Panel;
        public Label Symbol;
        public Label Key;
        public ColorRect Overlay;
        public Label Cooldown;
        public WeaponSlot Slot;
        public int Index;
    }

    public override void _Ready()
    {
        _gm = GameManager.Instance;
        ZIndex = 60; // над таймлайном enrage, под магазином (100)

        // Якоря ЯВНО через свойства (урок EnrageTimeline): пресет с
        // Position/Size даёт якоря по размеру родителя на момент _Ready —
        // у пустого ComboHud rect 0×0, и вся панель уезжала за экран.
        AnchorLeft = 0.5f;
        AnchorRight = 0.5f;
        AnchorTop = 1f;
        AnchorBottom = 1f;
        GrowHorizontal = GrowDirection.Both;
        GrowVertical = GrowDirection.Begin;
        OffsetLeft = -180f;
        OffsetRight = 180f;
        OffsetTop = -156f;
        OffsetBottom = -8f;

        var box = new VBoxContainer();
        box.SetAnchorsPreset(LayoutPreset.FullRect);
        box.AddThemeConstantOverride("separation", 4);
        AddChild(box);

        _chainRow = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        _chainRow.AddThemeConstantOverride("separation", 4);
        box.AddChild(_chainRow);

        // План связки (решение владельца 15.10): всегда виден — символы
        // оружий в порядке плана, цветные мостики, золотой «Ф» — финишер
        // (тултип с названием). Порядок меняется в магазине.
        _planRow = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        _planRow.AddThemeConstantOverride("separation", 4);
        box.AddChild(_planRow);

        _slotsRow = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        _slotsRow.AddThemeConstantOverride("separation", 8);
        box.AddChild(_slotsRow);
    }

    public override void _Process(double delta)
    {
        if (_gm?.Player == null) return;
        var weapons = _gm.Player.GetChildren().OfType<AutoWeapon>().ToList();
        if (weapons.Count != _weaponCount)
        {
            _weaponCount = weapons.Count;
            RebuildSquares(weapons);
        }
        UpdateChain();
        UpdatePlan(weapons);
        UpdateSquares(weapons);
    }

    // ── План связки (постоянная полоса) ──────────────────────────────────

    private void UpdatePlan(List<AutoWeapon> weapons)
    {
        RunState.SyncComboOrder(weapons.Select(w => w.WeaponId));
        string signature = string.Join("|", RunState.ComboOrder);
        if (signature == _planSignature) return;
        _planSignature = signature;

        foreach (var child in _planRow.GetChildren()) child.QueueFree();
        var ordered = RunState.ComboOrder
            .Select(id => weapons.FirstOrDefault(w => w.WeaponId == id))
            .Where(w => w != null).ToList();

        for (int i = 0; i < ordered.Count; i++)
        {
            var weapon = ordered[i];
            var chip = new Label { Text = FirstSymbol(weapon.Config.Symbol) };
            chip.AddThemeFontSizeOverride("font_size", 18);
            chip.AddThemeColorOverride("font_color",
                new Color(weapon.Config.Tint.R, weapon.Config.Tint.G, weapon.Config.Tint.B, 0.95f));
            chip.TooltipText = $"{weapon.Config.DisplayName} — {AbilityName(weapon.Config)}";
            _planRow.AddChild(chip);

            if (i < ordered.Count - 1)
            {
                var bridge = new Label { Text = "—" };
                bridge.AddThemeFontSizeOverride("font_size", 16);
                bridge.AddThemeColorOverride("font_color",
                    BridgeColorOf(weapon.Config.Branch, ordered[i + 1].Config.Branch));
                _planRow.AddChild(bridge);
            }
        }

        if (ordered.Count >= 2)
        {
            var fin = new Label { Text = "Ф" };
            fin.AddThemeFontSizeOverride("font_size", 16);
            fin.AddThemeColorOverride("font_color", new Color(1f, 0.82f, 0.25f));
            fin.TooltipText = FinisherText(ordered);
            _planRow.AddChild(new Label { Text = "→" });
            _planRow.AddChild(fin);
        }
    }

    private static Color BridgeColorOf(ComboBranch a, ComboBranch b)
        => ComboMath.ClassifyBridge(a, b) switch
        {
            ComboMath.BridgeKind.SameBranch => Green,
            ComboMath.BridgeKind.Antipode => Red,
            _ => Yellow,
        };

    private static string AbilityName(WeaponConfig config)
    {
        if (string.IsNullOrEmpty(config.AbilityConfigPath)) return config.DisplayName;
        var ability = GD.Load<AbilityConfig>(config.AbilityConfigPath);
        return ability != null && ability.DisplayName.Length > 0
            ? ability.DisplayName
            : config.DisplayName;
    }

    private static string FinisherText(List<AutoWeapon> ordered)
    {
        string ability = AbilityName(ordered[^1].Config);
        return ordered.Count <= 3
            ? $"Финишер связки: «{ability}» — эффект на сильнейшего врага в радиусе."
            : $"Финишер связки: большой урон ×3 (связки 4–5 эффект не применяют). Последний удар — «{ability}».";
    }

    // ── Открытая связка ──────────────────────────────────────────────────

    private void UpdateChain()
    {
        var row = _gm.Row;
        int n = row != null && row.IsOpen ? row.OpenLength : 0;
        int children = _chainRow.GetChildCount();
        if (children != n * 2 - 1)
        {
            foreach (var child in _chainRow.GetChildren()) child.QueueFree();
            for (int i = 0; i < n; i++)
            {
                var chip = new Label
                {
                    Text = i < row.OpenSymbols.Count ? row.OpenSymbols[i].ToString() : "?",
                };
                chip.AddThemeFontSizeOverride("font_size", 30);
                chip.AddThemeColorOverride("font_color", new Color(1, 1, 1, 0.95f));
                _chainRow.AddChild(chip);
                if (i < n - 1)
                {
                    var bridge = new Label { Text = "—" };
                    bridge.AddThemeFontSizeOverride("font_size", 26);
                    var (g, y, r) = row.OpenBridges;
                    bridge.AddThemeColorOverride("font_color",
                        i < g + y + r ? BridgeColor(i, g, y) : new Color(1, 1, 1, 0.4f));
                    _chainRow.AddChild(bridge);
                }
            }
        }

        // Затухание строки по остатку окна: связка «дышит» перед закрытием.
        double frac = row != null ? row.WindowFraction(_gm.GameTime) : 1.0;
        float alpha = 0.35f + 0.65f * (float)frac;
        foreach (var child in _chainRow.GetChildren())
            if (child is Label l) l.SelfModulate = new Color(1, 1, 1, alpha);
    }

    /// Цвет i-го мостика: мостиков ровно n−1, порядок их классов не хранится
    /// (счётчики) — восстанавливаем по веткам ударов: классифицируем пару
    /// соседних веток напрямую, цвета совпадают со счётчиками ряда.
    private Color BridgeColor(int bridgeIndex, int g, int y)
    {
        var branches = _gm.Row.OpenBranches;
        if (bridgeIndex + 1 >= branches.Count) return new Color(1, 1, 1, 0.4f);
        return ComboMath.ClassifyBridge(branches[bridgeIndex], branches[bridgeIndex + 1]) switch
        {
            ComboMath.BridgeKind.SameBranch => Green,
            ComboMath.BridgeKind.Antipode => Red,
            _ => Yellow,
        };
    }

    // ── Квадраты слотов ──────────────────────────────────────────────────

    private void RebuildSquares(List<AutoWeapon> weapons)
    {
        foreach (var child in _slotsRow.GetChildren()) child.QueueFree();
        _squares.Clear();

        var defs = new (WeaponSlot slot, int index, string key)[]
        {
            (WeaponSlot.Hand, 0, "ЛКМ"), (WeaponSlot.Hand, 1, "ПКМ"),
            (WeaponSlot.Shoulder, 0, "Q"), (WeaponSlot.Shoulder, 1, "E"),
            (WeaponSlot.Back, 0, "ПРОБЕЛ"),
        };
        foreach (var (slot, index, key) in defs)
        {
            var panel = new PanelContainer { CustomMinimumSize = new Vector2(56, 56) };
            panel.AddThemeStyleboxOverride("panel", SquareStyle(new Color(ComicTheme.Paper, 0.95f)));

            var inner = new MarginContainer();
            inner.AddThemeConstantOverride("margin_left", 4);
            inner.AddThemeConstantOverride("margin_right", 4);
            inner.AddThemeConstantOverride("margin_top", 3);
            inner.AddThemeConstantOverride("margin_bottom", 3);
            panel.AddChild(inner);

            var vb = new VBoxContainer();
            inner.AddChild(vb);

            var symbol = new Label
            {
                Text = "",
                HorizontalAlignment = HorizontalAlignment.Center,
            };
            symbol.AddThemeFontOverride("font", ComicTheme.Russo());
            symbol.AddThemeFontSizeOverride("font_size", 24);
            symbol.AddThemeColorOverride("font_color", ComicTheme.Ink);
            symbol.SizeFlagsVertical = SizeFlags.ExpandFill;
            vb.AddChild(symbol);

            var keyLabel = new Label
            {
                Text = key,
                HorizontalAlignment = HorizontalAlignment.Center,
            };
            keyLabel.AddThemeFontOverride("font", ComicTheme.Russo());
            keyLabel.AddThemeFontSizeOverride("font_size", 10);
            keyLabel.AddThemeColorOverride("font_color", ComicTheme.SubText);
            vb.AddChild(keyLabel);

            // Оверлей кулдауна: тёмная плашка + секунды. Поверх панели.
            var overlay = new ColorRect
            {
                Color = new Color(0.02f, 0.02f, 0.04f, 0.72f),
                Visible = false,
                MouseFilter = MouseFilterEnum.Ignore,
            };
            overlay.SetAnchorsPreset(LayoutPreset.FullRect);
            panel.AddChild(overlay);

            var cooldown = new Label
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                MouseFilter = MouseFilterEnum.Ignore,
            };
            cooldown.AddThemeFontOverride("font", ComicTheme.Russo());
            cooldown.AddThemeFontSizeOverride("font_size", 18);
            cooldown.AddThemeColorOverride("font_color", ComicTheme.Yellow);
            cooldown.AddThemeColorOverride("font_shadow_color", ComicTheme.Ink);
            cooldown.AddThemeConstantOverride("shadow_offset_x", 2);
            cooldown.AddThemeConstantOverride("shadow_offset_y", 2);
            cooldown.SetAnchorsPreset(LayoutPreset.FullRect);
            panel.AddChild(cooldown);

            _slotsRow.AddChild(panel);
            _squares.Add(new SlotSquare
            {
                Panel = panel, Symbol = symbol, Key = keyLabel,
                Overlay = overlay, Cooldown = cooldown, Slot = slot, Index = index,
            });
        }
    }

    private void UpdateSquares(List<AutoWeapon> weapons)
    {
        // Индикация продолжения связки: пока ряд открыт, кнопки слотов,
        // которыми связку ещё можно продолжить, подсвечены золотым;
        // использованные в связке — приглушены.
        var used = new HashSet<string>();
        bool chainOpen = _gm.Row != null && _gm.Row.IsOpen;
        if (chainOpen)
            foreach (var id in _gm.Row.OpenWeaponIds) used.Add(id);

        foreach (var sq in _squares)
        {
            var weapon = weapons.FirstOrDefault(w =>
                w.Config != null && w.Config.Slot == sq.Slot && SlotIndex(weapons, w) == sq.Index);

            bool equipped = weapon != null;
            bool usedInChain = equipped && chainOpen && used.Contains(weapon.WeaponId);
            sq.Symbol.Text = equipped ? FirstSymbol(weapon.Config.Symbol) : "";

            if (!equipped)
                sq.Key.SelfModulate = new Color(1, 1, 1, 0.35f);
            else if (chainOpen && !usedInChain)
                sq.Key.SelfModulate = new Color(1f, 0.82f, 0.25f); // золото: продолжи связку этой кнопкой
            else if (chainOpen)
                sq.Key.SelfModulate = new Color(1, 1, 1, 0.4f); // уже била в этой связке
            else
                sq.Key.SelfModulate = new Color(1, 1, 1, 1);
            sq.Key.AddThemeColorOverride("font_color",
                equipped && chainOpen && !usedInChain
                    ? new Color(1f, 0.82f, 0.25f)
                    : new Color(1, 1, 1, 0.55f));

            var ability = equipped ? weapon.ActiveAbility : null;
            bool onCooldown = ability != null && GodotObject.IsInstanceValid(ability)
                && ability.CooldownLeft > 0.05f;
            sq.Overlay.Visible = onCooldown;
            sq.Cooldown.Visible = onCooldown;
            if (onCooldown)
                sq.Cooldown.Text = Mathf.CeilToInt(ability.CooldownLeft).ToString();
        }
    }

    /// Индекс экземпляра оружия в своём слоте — тот же порядок, что и
    /// SlotActionName у AutoWeapon: считаем оружия этого слота до него.
    private static int SlotIndex(List<AutoWeapon> weapons, AutoWeapon self)
    {
        int index = 0;
        foreach (var w in weapons)
        {
            if (w == self) break;
            if (w.Config != null && self.Config != null && w.Config.Slot == self.Config.Slot) index++;
        }
        return index;
    }

    private static string FirstSymbol(string symbol)
        => string.IsNullOrEmpty(symbol) ? "?" : symbol[..1];

    private static StyleBoxFlat SquareStyle(Color bg)
    {
        var style = new StyleBoxFlat
        {
            BgColor = bg,
            BorderColor = ComicTheme.Ink,
            ShadowColor = new Color(0, 0, 0, 0.4f),
            ShadowSize = 3,
            ShadowOffset = new Vector2(2, 2),
        };
        style.SetBorderWidthAll(3);
        style.SetCornerRadiusAll(4);
        return style;
    }
}
