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
/// тип заполнен — оружия этого типа в витрине не попадают. Реролл платный.
///
/// Плейтест 12.10: экран на весь размер окна, крупные карточки, панель
/// экипировки с уровнями, подсказки с характеристиками при наведении
/// (нативный TooltipText — работает и на паузе). Весь UI из кода (урок
/// дня 5); значки оружия — Symbol из конфига, арт потом.
public partial class ShopView : Control
{
    private GameManager _gm;
    private ShopData _data;
    private readonly System.Random _rng = new();
    private readonly List<WeaponConfig> _offers = new();

    private Label _goldLabel;
    private HBoxContainer _equippedRow;
    private HBoxContainer _comboPlanRow;
    private Label _comboInfoLabel;
    private HBoxContainer _tierUpRow;
    private HBoxContainer _offersRow;
    private Label _emptyLabel;
    private Button _rerollButton;

    private static readonly string[] SlotNames = { "РУКА", "ПЛЕЧО", "СПИНА" };

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always; // клики и тултипы работают на паузе
        // Полноэкранный rect: без этого ShopView получает бокс 0×0 в (0,0),
        // дети-якоря схлопываются (плейтест 12.10: витрина не отображалась).
        SetAnchorsPreset(LayoutPreset.FullRect);
        ZIndex = 100; // затемнение перекрывает HUD (EnrageTimeline и пр.)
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
        var dim = new ColorRect { Color = new Color(0.02f, 0.02f, 0.05f, 0.94f) };
        dim.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(dim);

        var margin = new MarginContainer();
        margin.SetAnchorsPreset(LayoutPreset.FullRect);
        margin.AddThemeConstantOverride("margin_left", 40);
        margin.AddThemeConstantOverride("margin_right", 40);
        margin.AddThemeConstantOverride("margin_top", 28);
        margin.AddThemeConstantOverride("margin_bottom", 28);
        AddChild(margin);

        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 12);
        margin.AddChild(box);

        // Шапка: название + золото.
        var header = new HBoxContainer();
        box.AddChild(header);
        var title = new Label { Text = "МАГАЗИН" };
        title.AddThemeFontSizeOverride("font_size", 38);
        header.AddChild(title);
        var headerSpacer = new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        header.AddChild(headerSpacer);
        _goldLabel = new Label();
        _goldLabel.AddThemeFontSizeOverride("font_size", 28);
        _goldLabel.AddThemeColorOverride("font_color", new Color(1f, 0.82f, 0.25f));
        header.AddChild(_goldLabel);

        var subtitle = new Label
        {
            Text = $"Уровень {RunState.LevelIndex + 1} пройден. Слоты: рука (сразу), вторая рука (с ур. 2), два плеча (с ур. 3), спина (после блока).",
        };
        subtitle.AddThemeFontSizeOverride("font_size", 15);
        subtitle.AddThemeColorOverride("font_color", new Color(1, 1, 1, 0.55f));
        box.AddChild(subtitle);

        // ── Экипировка ──
        box.AddChild(SectionLabel("СНАРЯЖЕНИЕ"));
        _equippedRow = new HBoxContainer();
        _equippedRow.AddThemeConstantOverride("separation", 10);
        box.AddChild(_equippedRow);

        // ── Комбо-план (M6.3, решение владельца 15.10): порядок ударов
        // связки — ◀ ▶ меняют местами; мостики честные (ветки оружий).
        box.AddChild(SectionLabel("КОМБО-ПЛАН — порядок ударов связки (◀ ▶ меняют местами; зелёный +7.5% / жёлтый 0 / красный −7.5%)"));
        _comboPlanRow = new HBoxContainer();
        _comboPlanRow.AddThemeConstantOverride("separation", 6);
        box.AddChild(_comboPlanRow);
        _comboInfoLabel = new Label();
        _comboInfoLabel.AddThemeFontSizeOverride("font_size", 14);
        _comboInfoLabel.AddThemeColorOverride("font_color", new Color(1f, 0.85f, 0.3f));
        box.AddChild(_comboInfoLabel);

        // ── Тир-апы (M6.4): оружия на 4-м уровне — покупка 5-го за золото ──
        box.AddChild(SectionLabel("ТИР-АПЫ — оружие на 4-м уровне: покупка 5-го (наведи — характеристики)"));
        _tierUpRow = new HBoxContainer();
        _tierUpRow.AddThemeConstantOverride("separation", 10);
        box.AddChild(_tierUpRow);

        // ── Витрина ──
        box.AddChild(SectionLabel("В ПРОДАЖЕ — наведи курсор для характеристик"));
        var offersScroll = new ScrollContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0, 200), // иначе VBox может схлопнуть скролл в 0
        };
        box.AddChild(offersScroll);
        _offersRow = new HBoxContainer();
        _offersRow.AddThemeConstantOverride("separation", 10);
        _offersRow.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        offersScroll.AddChild(_offersRow);

        _emptyLabel = new Label
        {
            Text = "Свободных слотов больше нет — вся экипировка заполнена.",
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        _emptyLabel.AddThemeFontSizeOverride("font_size", 18);
        box.AddChild(_emptyLabel);

        // ── Нижняя панель ──
        var bottom = new HBoxContainer();
        bottom.AddThemeConstantOverride("separation", 12);
        box.AddChild(bottom);
        _rerollButton = new Button();
        _rerollButton.AddThemeFontSizeOverride("font_size", 20);
        _rerollButton.CustomMinimumSize = new Vector2(220, 54);
        _rerollButton.Pressed += Reroll;
        bottom.AddChild(_rerollButton);

        var bottomSpacer = new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        bottom.AddChild(bottomSpacer);

        var next = new Button { Text = "Дальше →" };
        next.AddThemeFontSizeOverride("font_size", 24);
        next.CustomMinimumSize = new Vector2(260, 54);
        next.Pressed += Continue;
        bottom.AddChild(next);
    }

    private static Label SectionLabel(string text)
    {
        var label = new Label { Text = text };
        label.AddThemeFontSizeOverride("font_size", 16);
        label.AddThemeColorOverride("font_color", new Color(1, 1, 1, 0.65f));
        return label;
    }

    private void Rebuild()
    {
        OnGoldChanged(RunState.Gold);
        RebuildEquipped();
        RebuildComboPlan();
        RebuildTierUps();
        RebuildOffers();

        bool canReroll = RunState.Gold >= _data.RerollCost && _offers.Count > 0;
        _rerollButton.Text = $"Реролл витрины ({_data.RerollCost} з)";
        _rerollButton.Disabled = !canReroll;
    }

    // ── Комбо-план ───────────────────────────────────────────────────────

    /// Карточки оружий в порядке связки, между ними — цветные мостики
    /// (классификация пар веток из ядра). ◀ ▶ переставляют оружие в плане.
    private void RebuildComboPlan()
    {
        foreach (var child in _comboPlanRow.GetChildren()) { _comboPlanRow.RemoveChild(child); child.QueueFree(); }

        var equipped = _gm.Player.GetChildren().OfType<AutoWeapon>()
            .Where(w => w.Config != null).ToList();
        RunState.SyncComboOrder(equipped.Select(w => w.WeaponId));
        var ordered = RunState.ComboOrder
            .Select(id => equipped.FirstOrDefault(w => w.WeaponId == id))
            .Where(w => w != null).ToList();

        for (int i = 0; i < ordered.Count; i++)
        {
            var weapon = ordered[i];
            var card = new HBoxContainer();
            card.AddThemeConstantOverride("separation", 2);
            var panel = new PanelContainer();
            panel.AddThemeStyleboxOverride("panel",
                CardStyle(new Color(0.13f, 0.14f, 0.19f)));
            var vb = new VBoxContainer();
            panel.AddChild(vb);
            var sym = new Label
            {
                Text = $"{weapon.Config.Symbol} {weapon.Config.DisplayName}",
                HorizontalAlignment = HorizontalAlignment.Center,
            };
            sym.AddThemeFontSizeOverride("font_size", 14);
            vb.AddChild(sym);
            card.AddChild(panel);

            var move = new HBoxContainer();
            move.AddThemeConstantOverride("separation", 2);
            int index = i;
            var left = new Button { Text = "◀", Disabled = index == 0 };
            left.AddThemeFontSizeOverride("font_size", 12);
            left.Pressed += () => MoveInPlan(index, -1);
            var right = new Button { Text = "▶", Disabled = index == ordered.Count - 1 };
            right.AddThemeFontSizeOverride("font_size", 12);
            right.Pressed += () => MoveInPlan(index, +1);
            move.AddChild(left);
            move.AddChild(right);
            card.AddChild(move);
            _comboPlanRow.AddChild(card);

            if (i < ordered.Count - 1)
            {
                var bridge = new Label { Text = "—", VerticalAlignment = VerticalAlignment.Center };
                bridge.AddThemeFontSizeOverride("font_size", 22);
                bridge.AddThemeColorOverride("font_color", BridgeColor(weapon.Config.Branch, ordered[i + 1].Config.Branch));
                _comboPlanRow.AddChild(bridge);
            }
        }

        _comboInfoLabel.Text = FinisherText(ordered);
    }

    private void MoveInPlan(int index, int delta)
    {
        int target = index + delta;
        if (target < 0 || target >= RunState.ComboOrder.Count) return;
        (RunState.ComboOrder[index], RunState.ComboOrder[target]) =
            (RunState.ComboOrder[target], RunState.ComboOrder[index]);
        RebuildComboPlan();
    }

    private static Color BridgeColor(ComboBranch a, ComboBranch b)
        => ComboMath.ClassifyBridge(a, b) switch
        {
            ComboMath.BridgeKind.SameBranch => new Color(0.25f, 0.75f, 0.35f),
            ComboMath.BridgeKind.Antipode => new Color(0.88f, 0.32f, 0.32f),
            _ => new Color(0.91f, 0.76f, 0.25f),
        };

    /// Что даст финишер плана: связка 2–3 — эффект способности последнего
    /// оружия, 4–5 — большой урон (эффект не применяется). План — справка,
    /// в бою кнопки свободные (решение владельца 15.10).
    private static string FinisherText(List<AutoWeapon> ordered)
    {
        if (ordered.Count < 2)
            return "Финишера нет — экипируй минимум два оружия.";
        var last = ordered[^1];
        string ability = AbilityName(last.Config);
        return ordered.Count <= 3
            ? $"Финишер связки: «{ability}» — эффект на сильнейшего врага в радиусе."
            : $"Финишер связки: большой урон ×3 (связки 4–5 эффект не применяют). Последний удар — «{ability}».";
    }

    private static string AbilityName(WeaponConfig config)
    {
        if (string.IsNullOrEmpty(config.AbilityConfigPath)) return config.DisplayName;
        var ability = GD.Load<AbilityConfig>(config.AbilityConfigPath);
        return ability != null && ability.DisplayName.Length > 0
            ? ability.DisplayName
            : config.DisplayName;
    }

    // ── Грейд-апы (дизайн v2.1, раздел 4в; заменили тир-апы M6.4) ────────

    /// Карточки апгрейда грейда: экипированные оружия на границах 5/10/15
    /// (гейт качения) и на 20-м («мастерство» до оранжевого). Цены фиксированы
    /// по уровню: 100/200/350/550.
    private void RebuildTierUps()
    {
        foreach (var child in _tierUpRow.GetChildren()) { _tierUpRow.RemoveChild(child); child.QueueFree(); }

        bool any = false;
        foreach (var weapon in _gm.Player.GetChildren().OfType<AutoWeapon>())
        {
            if (weapon.Config == null) continue;
            bool gate = weapon.NeedsTierUp;
            bool master = WeaponGrade.CanMasterUp(weapon.Level, weapon.Grade);
            if (!gate && !master) continue;
            any = true;

            int price = WeaponGrade.TierUpCost(weapon.Level);
            int nextGrade = weapon.Grade + 1;
            string label = master
                ? $"{WeaponGrade.Name(nextGrade)} ×{WeaponGrade.Mult(nextGrade):0.00} — усиление эффекта"
                : $"{WeaponGrade.Name(nextGrade)} ×{WeaponGrade.Mult(nextGrade):0.00} — уровни {weapon.Level + 1}–{weapon.Level + 5}";

            var card = new Button { CustomMinimumSize = new Vector2(230, 96) };
            card.ClipText = true;
            card.Text = $"★ ГРЕЙД-АП\n{weapon.Config.Symbol} {weapon.Config.DisplayName} ({weapon.SlotLabel})\n" +
                        $"{label} — {price} золота";
            card.AddThemeFontSizeOverride("font_size", 15);
            card.TooltipText = TooltipFor(weapon.Config, weapon.MaxLevel);
            card.Disabled = RunState.Gold < price;

            // Рамка карточки — цветом грейда, который откроет покупка.
            var style = new StyleBoxFlat
            {
                BorderColor = GradeColor(nextGrade),
                BgColor = new Color(0.08f, 0.09f, 0.12f, 0.9f),
                CornerRadiusTopLeft = 8, CornerRadiusTopRight = 8,
                CornerRadiusBottomLeft = 8, CornerRadiusBottomRight = 8,
            };
            style.SetBorderWidthAll(3);
            card.AddThemeStyleboxOverride("normal", style);
            card.AddThemeStyleboxOverride("hover", style);
            card.AddThemeStyleboxOverride("pressed", style);

            var captured = weapon;
            card.Pressed += () => BuyTierUp(captured);
            _tierUpRow.AddChild(card);
        }

        if (!any)
        {
            var hint = new Label { Text =
                "Грейд-апы появятся на границах уровней оружия 5/10/15/20 (качай оружие в бою)." };
            hint.AddThemeFontSizeOverride("font_size", 13);
            hint.AddThemeColorOverride("font_color", new Color(1, 1, 1, 0.35f));
            _tierUpRow.AddChild(hint);
        }
    }

    private static Color GradeColor(int grade) => grade switch
    {
        1 => new Color(0.30f, 0.75f, 0.35f),
        2 => new Color(0.30f, 0.55f, 0.95f),
        3 => new Color(0.65f, 0.40f, 0.90f),
        4 => new Color(0.95f, 0.60f, 0.15f),
        _ => new Color(0.55f, 0.57f, 0.62f),
    };

    private void BuyTierUp(AutoWeapon weapon)
    {
        if (weapon == null || !GodotObject.IsInstanceValid(weapon)) return;
        bool gate = weapon.NeedsTierUp;
        bool master = WeaponGrade.CanMasterUp(weapon.Level, weapon.Grade);
        if (!gate && !master) return;
        int price = WeaponGrade.TierUpCost(weapon.Level);
        if (RunState.Gold < price) return;

        RunState.Gold -= price;
        GameEvents.RaiseGoldChanged(RunState.Gold);

        weapon.BuyGradeUp();
        weapon.Upgrade(); // гейт 5/10/15: покупка открыла следующий уровень

        Rebuild();
    }

    /// Пять карточек слотов: (0,1) руки, (2,3) плечи, (4) спина. В каждой —
    /// занятое оружие со значком, именем и уровнем либо «пусто».
    private void RebuildEquipped()
    {
        foreach (var child in _equippedRow.GetChildren()) { _equippedRow.RemoveChild(child); child.QueueFree(); }

        var bySlot = new Dictionary<int, List<AutoWeapon>>();
        foreach (var weapon in _gm.Player.GetChildren().OfType<AutoWeapon>())
        {
            if (weapon.Config == null) continue;
            int slot = (int)weapon.Config.Slot;
            if (!bySlot.TryGetValue(slot, out var list)) bySlot[slot] = list = new List<AutoWeapon>();
            list.Add(weapon);
        }

        var caps = _data.SlotCaps(); // отрисовываем ПОЛНЫЙ набор слотов
        var unlocked = _data.UnlockedSlots(RunState.LevelIndex);
        bool secondHandLocked = RunState.LevelIndex < _data.SecondHandUnlockAfterLevels;
        for (int slot = 0; slot < caps.Count; slot++)
        {
            bySlot.TryGetValue(slot, out var weapons);
            weapons ??= new List<AutoWeapon>();
            weapons = weapons.OrderBy(w => w.Config.DisplayName).ToList();

            for (int i = 0; i < caps[slot]; i++)
            {
                var card = new PanelContainer { CustomMinimumSize = new Vector2(220, 118) };
                card.AddThemeStyleboxOverride("panel", CardStyle(new Color(0.16f, 0.17f, 0.22f)));
                var vbox = new VBoxContainer();
                card.AddChild(vbox);

                var slotLabel = new Label { Text = SlotNames[slot] };
                slotLabel.AddThemeFontSizeOverride("font_size", 12);
                slotLabel.AddThemeColorOverride("font_color", new Color(1, 1, 1, 0.45f));
                vbox.AddChild(slotLabel);

                // Вторая рука до сдачи 1-го уровня — закрыта гейтингом
                // (решение владельца 15.10), показываем как плечи/спина.
                if (slot == (int)WeaponSlot.Hand && i == 1 && secondHandLocked && weapons.Count <= i)
                {
                    var locked = new Label { Text = $"🔒 откроется: ур. {_data.SecondHandUnlockAfterLevels + 1}" };
                    locked.AddThemeFontSizeOverride("font_size", 13);
                    locked.AddThemeColorOverride("font_color", new Color(1, 1, 1, 0.35f));
                    vbox.AddChild(locked);
                    _equippedRow.AddChild(card);
                    continue;
                }

                if (i < weapons.Count)
                {
                    var weapon = weapons[i];
                    // SlotLabel (M8.4): при дублях в одном слоте «рука 1»/
                    // «рука 2» различают экземпляры с раздельной прокачкой.
                    var nameLabel = new Label { Text = $"{weapon.Config.Symbol}  {weapon.Config.DisplayName} ({weapon.SlotLabel})\nур. {weapon.Level} · {WeaponGrade.Name(weapon.Grade)}" };
                    nameLabel.AddThemeFontSizeOverride("font_size", 14);
                    nameLabel.AddThemeColorOverride("font_color", GradeColor(weapon.Grade).Lightened(0.25f));
                    vbox.AddChild(nameLabel);
                    card.TooltipText = TooltipFor(weapon.Config, weapon.Level);
                }
                else if (!unlocked.Contains(slot))
                {
                    // Слот закрыт прогрессом (плейтест M6.1) — подсказываем,
                    // когда откроется, вместо «пусто».
                    int opensAtLevel = slot == (int)WeaponSlot.Shoulder
                        ? _data.ShoulderUnlockAfterLevels + 1
                        : _data.BackUnlockAfterLevels + 1;
                    var locked = new Label { Text = $"🔒 откроется: ур. {opensAtLevel}" };
                    locked.AddThemeFontSizeOverride("font_size", 13);
                    locked.AddThemeColorOverride("font_color", new Color(1, 1, 1, 0.35f));
                    vbox.AddChild(locked);
                }
                else
                {
                    var empty = new Label { Text = "— пусто —" };
                    empty.AddThemeFontSizeOverride("font_size", 14);
                    empty.AddThemeColorOverride("font_color", new Color(1, 1, 1, 0.3f));
                    vbox.AddChild(empty);
                }
                _equippedRow.AddChild(card);
            }
        }
    }

    private void RebuildOffers()
    {
        foreach (var child in _offersRow.GetChildren()) { _offersRow.RemoveChild(child); child.QueueFree(); }
        _emptyLabel.Visible = _offers.Count == 0;

        var occ = Occupied();
        // Гейтинг второй руки (решение владельца 15.10): пока 1-й уровень
        // не сдан, ручное оружие в витрину не попадает — слотов рук 1.
        var caps = _data.SlotCapsFor(RunState.LevelIndex);

        foreach (var config in _offers)
        {
            var card = new Button { CustomMinimumSize = new Vector2(212, 300) };
            card.ClipText = true;
            card.Text = $"{config.Symbol}\n\n{config.DisplayName}\n" +
                        $"{SlotNames[(int)config.Slot]} · {config.Price} золота\n\n" +
                        "(наведи — характеристики)";
            card.AddThemeFontSizeOverride("font_size", 16);
            card.TooltipText = TooltipFor(config, 1);

            bool affordable = RunState.Gold >= config.Price;
            bool slotFree = ShopMath.CanAccept(occ[(int)config.Slot], caps[(int)config.Slot]);
            card.Disabled = !affordable || !slotFree;

            var captured = config;
            card.Pressed += () => Buy(captured);
            _offersRow.AddChild(card);
        }
    }

    private static StyleBoxFlat CardStyle(Color bg)
    {
        var style = new StyleBoxFlat { BgColor = bg, BorderColor = new Color(1, 1, 1, 0.12f) };
        style.SetBorderWidthAll(2);
        style.SetCornerRadiusAll(6);
        return style;
    }

    /// Подсказка с характеристиками уровня оружия (уровень 1 — для витрины,
    /// текущий — для экипировки). internal: переиспользует StartWeaponView.
    internal static string TooltipFor(WeaponConfig config, int levelNumber)
    {
        int count = config.Levels.Count;
        if (count == 0) return config.DisplayName;
        var level = config.Levels[Mathf.Clamp(levelNumber, 1, count) - 1];

        var lines = new List<string> { $"{config.DisplayName} (ур. {levelNumber})", "" };
        lines.Add($"Урон: {level.Damage}");
        lines.Add($"Кулдаун: {level.CooldownSec:0.#} с");
        float projectileRange = level.ProjectileSpeed > 0f ? level.ProjectileSpeed * level.Lifetime : float.MaxValue;
        lines.Add($"Дальность: {Mathf.Min(level.AttackRange, projectileRange):0.#} м");
        if (level.ProjectileSpeed > 0f)
            lines.Add($"Скорость снаряда: {level.ProjectileSpeed:0.#} м/с");
        if (level.Amount > 1) lines.Add($"Снарядов за выстрел: {level.Amount}");
        if (level.Pierce > 0) lines.Add($"Пробивание: {level.Pierce}");
        if (level.LifestealPercent > 0f) lines.Add($"Вампиризм: {level.LifestealPercent * 100f:0}% урона");
        if (!string.IsNullOrEmpty(level.Note))
        {
            lines.Add("");
            lines.Add(level.Note);
        }
        return string.Join("\n", lines);
    }

    // ── Логика ───────────────────────────────────────────────────────────

    private void RollOffers()
    {
        var entries = _data.Entries();
        // M8.4: дубли разрешены — купленное оружие остаётся в пуле
        // витрины (новый экземпляр — отдельные уровень/тир-ап). Пул
        // фильтруем только по свободным слотам и гейтингу прогресса.
        var unlocked = _data.UnlockedSlots(RunState.LevelIndex);
        var picked = ShopMath.RollOfferIndices(entries, null, Occupied(), _data.SlotCapsFor(RunState.LevelIndex), _data.OfferCount, _rng, unlocked, excludeOwned: false);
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
        if (!_data.UnlockedSlots(RunState.LevelIndex).Contains((int)config.Slot)) return; // слот ещё закрыт прогрессом
        var occ = Occupied();
        var caps = _data.SlotCapsFor(RunState.LevelIndex); // вторая рука — по гейтингу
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
