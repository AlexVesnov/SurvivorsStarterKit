using Godot;
using System.Collections.Generic;
using System.Linq;
using SuperheroSurvivors.Combat;
using SuperheroSurvivors.Core;

namespace SuperheroSurvivors.UI;

/// Экран магазина между уровнями (M5, решения владельца 11.10;
/// магазин v2 — шаг 2-2, магазин v3 — шаг 2-8, правки плейтеста 18.10):
/// после канала портала игра паузится.
///
/// Структура v3 (2-8/2-9):
/// 1. Ряд ОРУЖИЯ — 4 предложения из общего каталога (без привязки к
///    ячейке; дубли разрешены между роллами, внутри одного — нет).
///    Покупка кладёт оружие в любой свободный слот его типа; карточка
///    становится слотом грейд-апа (текущий грейд + описание следующего).
///    Для оружия на границах 5/10/15/20 грейд-слоты дублируются в ряду.
///    Свой реролл (EquipmentRerollCost) — только некупленные карточки.
/// 2. Ряд ЭКИПИРОВКИ — 5 ячеек слотов: занятые — оружие с ★ грейд-апом
///    и кнопкой «Продать» (50 % от ВСЕХ вложений, шаг 2-8), свободные —
///    «пусто». Предложений здесь больше нет.
/// 3. Комбо-план (без изменений, M6.3).
/// 4. Витрина — 5 карточек: уровни оружия (слот 1 — FirstSlotWeaponChance)
///    + предметы с весами рангов. Купленная карточка остаётся пустой до
///    реролла; когда куплены все 5 — бесплатный автоматический реролл
///    (решение владельца 18.10: иных бесплатных рероллов нет). Предмет
///    можно 🔒 заблокировать: карточка не рероллится и переживает уровень.
///
/// Плейтест 12.10: экран на весь размер окна, крупные карточки, подсказки
/// с характеристиками при наведении (нативный TooltipText — работает и на
/// паузе). Весь UI из кода (урок дня 5); значки оружия — Symbol из конфига.
public partial class ShopView : Control
{
    private const int WeaponOfferCount = 4;

    private GameManager _gm;
    private ShopData _data;
    private readonly System.Random _rng = new();

    /// Ряд оружия (2-8): 4 карточки. Каждая — либо предложение покупки
    /// (Config != null), либо слот грейд-апа свежекупленного оружия
    /// (Bought != null). Роллятся на входе и реролле; покупка карточку
    /// не переролливает — она становится грейд-слотом.
    private class WeaponOffer
    {
        public WeaponConfig Config;
        public AutoWeapon Bought;
    }
    private readonly List<WeaponOffer> _weaponOffers = new();

    /// Витрина: экипированное оружие, которому можно купить уровень (не
    /// максимум, не гейт грейд-апа), — индексы этого списка идут в
    /// ShowcaseCard.WeaponIndex. Карточки собираются ItemMath.RollShowcase
    /// (шаг 2-5): смесь уровней оружия и предметов; купленные карточки
    /// становятся пустыми до реролла (2-9).
    private readonly List<AutoWeapon> _eligibleWeapons = new();
    private readonly List<ShowcaseCard> _showcase = new();

    /// Пул предметов плоскими элементами (параллельно _data.ItemCatalog) —
    /// для ItemMath с фильтром MinRunLevel и лимитами копий.
    private readonly List<ItemEntry> _itemEntries = new();

    /// Есть ли вообще что рероллить (оружие или доступные предметы).
    private bool _showcasePossible;

    private Label _goldLabel;
    private HBoxContainer _equippedRow;
    private HBoxContainer _weaponRow;
    private HBoxContainer _comboPlanRow;
    private Label _comboInfoLabel;
    private HBoxContainer _offersRow;
    private Label _emptyLabel;
    private Button _rerollEquipmentButton;
    private Button _rerollShowcaseButton;

    private static readonly string[] SlotNames = { "РУКА", "ПЛЕЧО", "СПИНА" };

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always; // клики и тултипы работают на паузе
        // Полноэкранный rect. ВАЖНО (баг 28.10): SetAnchorsPreset сохраняет
        // текущий (нулевой) rect через offsets — нужны явные нулевые
        // offsets, иначе ShopView 0×0, контейнеры раздуваются до контентного
        // минимума и вылезают за экран («магазин съехал и обрезан»).
        MakeFullRect(this);
        ZIndex = 100; // затемнение перекрывает HUD (EnrageTimeline и пр.)
        _gm = GameManager.Instance;
        _data = _gm?.Shop;

        if (_data == null || _gm?.Player == null) { Continue(); return; }

        BuildUi();
        GameEvents.GoldChanged += OnGoldChanged;
        RollWeaponOffers();
        RollShowcase();
        Rebuild();
    }

    /// Якоря на весь родитель + нулевые offsets (честный FullRect).
    private static void MakeFullRect(Control c)
    {
        c.AnchorLeft = 0f; c.AnchorTop = 0f;
        c.AnchorRight = 1f; c.AnchorBottom = 1f;
        c.OffsetLeft = 0f; c.OffsetTop = 0f;
        c.OffsetRight = 0f; c.OffsetBottom = 0f;
    }

    public override void _ExitTree() => GameEvents.GoldChanged -= OnGoldChanged;

    // ── UI ───────────────────────────────────────────────────────────────

    private void BuildUi()
    {
        // Затемнение на весь экран.
        var dim = new ColorRect { Color = new Color(0.02f, 0.02f, 0.05f, 0.94f) };
        MakeFullRect(dim);
        AddChild(dim);

        var margin = new MarginContainer();
        MakeFullRect(margin);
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
            Text = $"Уровень {RunState.LevelIndex + 1} пройден. Слоты: рука (сразу), вторая рука (с ур. 2), два плеча (с ур. 3), спина (после блока). " +
                   "Уровни оружия — во витрине (25/50/100/175 з. по сегментам), грейд-апы — ★ в ряду оружия и на карточке экипировки (5/10/15/20).",
        };
        subtitle.AddThemeFontSizeOverride("font_size", 15);
        subtitle.AddThemeColorOverride("font_color", new Color(1, 1, 1, 0.55f));
        box.AddChild(subtitle);

        // ── Скролл со ВСЕМ содержимым (28.10): контент по минимальной
        // высоте (~900 px) не влезал в 720p — нижняя панель с рероллами
        // и «Дальше» уходила за экран. Теперь ряды оружия/экипировки/
        // комбо/витрины скроллятся, шапка и нижняя панель — закреплены. ──
        var offersScroll = new ScrollContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Auto,
            VerticalScrollMode = ScrollContainer.ScrollMode.Auto,
        };
        box.AddChild(offersScroll);
        var content = new VBoxContainer();
        content.AddThemeConstantOverride("separation", 12);
        content.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        offersScroll.AddChild(content);

        // ── Ряд ОРУЖИЯ (шаг 2-8): 4 предложения из каталога, покупка в
        // любой свободный слот этого типа; купленная карточка — слот
        // грейд-апа с описанием следующего грейда ──
        content.AddChild(SectionLabel("ОРУЖИЕ — 4 предложения (покупка в любой свободный слот этого типа; наведи — характеристики)"));
        _weaponRow = new HBoxContainer { Name = "WeaponRow" };
        _weaponRow.AddThemeConstantOverride("separation", 10);
        content.AddChild(_weaponRow);

        // ── Ряд экипировки (шаг 2-2, в v3 без предложений — 2-8): ячейки
        // слотов; занятые — карточка с ★ грейд-апом и «Продать» на месте,
        // свободные — «пусто» ──
        content.AddChild(SectionLabel("ЭКИПИРОВКА — занятые ячейки: ★ грейд-ап и продажа за 50 % вложений (наведи — характеристики)"));
        _equippedRow = new HBoxContainer { Name = "EquipmentRow" };
        _equippedRow.AddThemeConstantOverride("separation", 10);
        content.AddChild(_equippedRow);

        // ── Комбо-план (M6.3, решение владельца 15.10): порядок ударов
        // связки — ◀ ▶ меняют местами; мостики честные (ветки оружий).
        content.AddChild(SectionLabel("КОМБО-ПЛАН — порядок ударов связки (◀ ▶ меняют местами; зелёный +7.5% / жёлтый 0 / красный −7.5%)"));
        _comboPlanRow = new HBoxContainer { Name = "ComboPlanRow" };
        _comboPlanRow.AddThemeConstantOverride("separation", 6);
        content.AddChild(_comboPlanRow);
        _comboInfoLabel = new Label();
        _comboInfoLabel.AddThemeFontSizeOverride("font_size", 14);
        _comboInfoLabel.AddThemeColorOverride("font_color", new Color(1f, 0.85f, 0.3f));
        content.AddChild(_comboInfoLabel);

        // ── Витрина (шаги 2-2/2-5/2-9): уровни экипированного оружия +
        // предметы с весами рангов; купленная карточка пуста до реролла;
        // 🔒 блокирует карточку предмета от рероллов и между уровнями ──
        content.AddChild(SectionLabel("ВИТРИНА — уровни оружия и предметы; купленное место пусто до реролла; 🔒 — не рероллится; наведи — характеристики"));
        _offersRow = new HBoxContainer { Name = "ShowcaseRow" };
        _offersRow.AddThemeConstantOverride("separation", 10);
        _offersRow.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        content.AddChild(_offersRow);

        _emptyLabel = new Label
        {
            Text = "Покупок нет: все слоты заполнены и оружие на максимуме.",
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        _emptyLabel.AddThemeFontSizeOverride("font_size", 18);
        content.AddChild(_emptyLabel);

        // ── Нижняя панель: два раздельных реролла (решение 18.10) ──
        var bottom = new HBoxContainer { Name = "BottomBar" };
        bottom.AddThemeConstantOverride("separation", 12);
        box.AddChild(bottom);

        _rerollEquipmentButton = new Button { Name = "RerollEquipment" };
        _rerollEquipmentButton.AddThemeFontSizeOverride("font_size", 20);
        _rerollEquipmentButton.CustomMinimumSize = new Vector2(260, 54);
        _rerollEquipmentButton.Pressed += RerollEquipment;
        bottom.AddChild(_rerollEquipmentButton);

        _rerollShowcaseButton = new Button { Name = "RerollShowcase" };
        _rerollShowcaseButton.AddThemeFontSizeOverride("font_size", 20);
        _rerollShowcaseButton.CustomMinimumSize = new Vector2(240, 54);
        _rerollShowcaseButton.Pressed += RerollShowcase;
        bottom.AddChild(_rerollShowcaseButton);

        var bottomSpacer = new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        bottom.AddChild(bottomSpacer);

        var next = new Button { Text = "Дальше →", Name = "NextButton" };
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
        RebuildWeaponRow();
        RebuildComboPlan();
        RebuildShowcase();

        _rerollEquipmentButton.Text = $"Реролл оружия ({_data.EquipmentRerollCost} з)";
        _rerollEquipmentButton.Disabled = RunState.Gold < _data.EquipmentRerollCost
            || !_weaponOffers.Any(o => o.Config != null);
        _rerollShowcaseButton.Text = $"Реролл витрины ({_data.RerollCost} з)";
        _rerollShowcaseButton.Disabled = RunState.Gold < _data.RerollCost || !_showcasePossible;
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

    // ── Ряд экипировки (шаг 2-2) ─────────────────────────────────────────

    /// Ячейки слотов: (0,1) руки, (2,3) плечи, (4) спина. Занятая —
    /// оружие со значком, именем, уровнем и (на границах 5/10/15/20)
    /// кнопкой ★ грейд-апа НА МЕСТЕ оружия. Свободная открытая — карточка
    /// покупки оружия из каталога этого типа слота. Закрытая прогрессом —
    /// подсказка, когда откроется.
    private void RebuildEquipped()
    {
        foreach (var child in _equippedRow.GetChildren()) { _equippedRow.RemoveChild(child); child.QueueFree(); }

        var bySlot = WeaponsBySlot();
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
                var card = new PanelContainer { CustomMinimumSize = new Vector2(220, 128) };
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
                    AddLockedHint(vbox, $"🔒 откроется: ур. {_data.SecondHandUnlockAfterLevels + 1}");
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

                    // ★ Грейд-ап НА МЕСТЕ оружия (шаг 2-2, решение 18.10):
                    // гейт качения 5/10/15 и «мастерство» на 20-м.
                    bool gate = weapon.NeedsTierUp;
                    bool master = WeaponGrade.CanMasterUp(weapon.Level, weapon.Grade);
                    if (gate || master)
                    {
                        int price = WeaponGrade.TierUpCost(weapon.Level);
                        int nextGrade = weapon.Grade + 1;
                        var gradeButton = new Button
                        {
                            Text = $"★ Грейд-ап: {WeaponGrade.Name(nextGrade)} — {price} з.",
                            ClipText = true,
                        };
                        gradeButton.AddThemeFontSizeOverride("font_size", 13);
                        gradeButton.AddThemeColorOverride("font_color", GradeColor(nextGrade));
                        gradeButton.Disabled = RunState.Gold < price;
                        var captured = weapon;
                        gradeButton.Pressed += () => BuyTierUp(captured);
                        vbox.AddChild(gradeButton);
                    }

                    // Продажа (шаги 2-6/2-8, решение владельца 18.10): только
                    // оружие, возврат 50 % от ВСЕХ вложений — покупка +
                    // лвл-апы + грейд-апы (ShopMath.SellPrice). Предметы
                    // не продаются.
                    int sellPrice = ShopMath.SellPrice(weapon.InvestedGold);
                    if (sellPrice > 0)
                    {
                        var sell = new Button
                        {
                            Text = $"Продать: +{sellPrice} з.",
                            ClipText = true,
                        };
                        sell.AddThemeFontSizeOverride("font_size", 13);
                        sell.AddThemeColorOverride("font_color", new Color(0.95f, 0.75f, 0.35f));
                        sell.TooltipText = "Вернуть 50 % от всех вложений в это оружие (покупка + уровни + грейд-апы). Предметы не продаются.";
                        var capturedForSell = weapon;
                        sell.Pressed += () => SellWeapon(capturedForSell);
                        vbox.AddChild(sell);
                    }
                }
                else if (!unlocked.Contains(slot))
                {
                    // Слот закрыт прогрессом (плейтест M6.1) — подсказываем,
                    // когда откроется, вместо «пусто».
                    int opensAtLevel = slot == (int)WeaponSlot.Shoulder
                        ? _data.ShoulderUnlockAfterLevels + 1
                        : _data.BackUnlockAfterLevels + 1;
                    AddLockedHint(vbox, $"🔒 откроется: ур. {opensAtLevel}");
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

    private static void AddLockedHint(VBoxContainer vbox, string text)
    {
        var locked = new Label { Text = text };
        locked.AddThemeFontSizeOverride("font_size", 13);
        locked.AddThemeColorOverride("font_color", new Color(1, 1, 1, 0.35f));
        vbox.AddChild(locked);
    }

    // ── Ряд оружия (шаг 2-8) ─────────────────────────────────────────────

    /// 4 карточки предложений + грейд-слоты. Предложение: покупка в любой
    /// свободный слот типа оружия (кнопка неактивна, если таких нет или
    /// не хватает золота). Купленная карточка — слот грейд-апа: текущий
    /// грейд и описание следующего; кнопка покупки — на границах 5/10/15/20.
    /// Грейд-слоты дополнительно дублируются для ЛЮБОГО экипированного
    /// оружия на границе (решение владельца 18.10 — «как было раньше»).
    private void RebuildWeaponRow()
    {
        foreach (var child in _weaponRow.GetChildren()) { _weaponRow.RemoveChild(child); child.QueueFree(); }

        foreach (var entry in _weaponOffers)
        {
            if (entry.Config != null) _weaponRow.AddChild(BuildOfferCard(entry.Config));
            else if (entry.Bought != null && GodotObject.IsInstanceValid(entry.Bought))
                _weaponRow.AddChild(BuildGradeCard(entry.Bought));
        }

        // Грейд-слоты для оружия на границах, купленного НЕ на этой витрине.
        foreach (var weapon in _gm.Player.GetChildren().OfType<AutoWeapon>())
        {
            if (weapon.Config == null) continue;
            if (!weapon.NeedsTierUp && !WeaponGrade.CanMasterUp(weapon.Level, weapon.Grade)) continue;
            if (_weaponOffers.Any(o => o.Bought == weapon)) continue; // уже есть слот
            _weaponRow.AddChild(BuildGradeCard(weapon));
        }
    }

    private Control BuildOfferCard(WeaponConfig config)
    {
        var card = new Button { CustomMinimumSize = new Vector2(212, 150) };
        card.ClipText = true;
        int freeCells = FreeCellsOf(config.Slot);
        bool affordable = RunState.Gold >= config.Price;
        card.Text = $"{config.Symbol}\n\n{config.DisplayName}\n{SlotNames[(int)config.Slot].ToLower()} · {config.Price} золота";
        card.AddThemeFontSizeOverride("font_size", 16);
        card.TooltipText = TooltipFor(config, 1);
        card.Disabled = freeCells <= 0 || !affordable;
        var captured = config;
        card.Pressed += () => Buy(captured);
        return card;
    }

    /// Слот грейд-апа: текущий грейд, описание следующего, покупка
    /// на границах 5/10/15/20 (мастерство на 20-м). Без гейта — справочно.
    private Control BuildGradeCard(AutoWeapon weapon)
    {
        var card = new PanelContainer { CustomMinimumSize = new Vector2(212, 150) };
        card.AddThemeStyleboxOverride("panel",
            CardStyle(new Color(GradeColor(weapon.Grade), 0.14f)));
        var vbox = new VBoxContainer();
        card.AddChild(vbox);

        var nameLabel = new Label
        {
            Text = $"★ {weapon.Config.Symbol} {weapon.Config.DisplayName} ({weapon.SlotLabel})",
        };
        nameLabel.AddThemeFontSizeOverride("font_size", 14);
        vbox.AddChild(nameLabel);

        var gradeLabel = new Label { Text = $"Грейд: {WeaponGrade.Name(weapon.Grade)}" };
        gradeLabel.AddThemeFontSizeOverride("font_size", 13);
        gradeLabel.AddThemeColorOverride("font_color", GradeColor(weapon.Grade).Lightened(0.25f));
        vbox.AddChild(gradeLabel);
        card.TooltipText = GradeTooltip(weapon);

        bool gate = weapon.NeedsTierUp;
        bool master = WeaponGrade.CanMasterUp(weapon.Level, weapon.Grade);
        if (gate || master)
        {
            int price = WeaponGrade.TierUpCost(weapon.Level);
            int nextGrade = weapon.Grade + 1;
            var buy = new Button
            {
                Text = $"★ Грейд-ап: {WeaponGrade.Name(nextGrade)} — {price} з.",
                ClipText = true,
            };
            buy.AddThemeFontSizeOverride("font_size", 13);
            buy.AddThemeColorOverride("font_color", GradeColor(nextGrade));
            buy.Disabled = RunState.Gold < price;
            var captured = weapon;
            buy.Pressed += () => BuyTierUp(captured);
            vbox.AddChild(buy);
        }
        else
        {
            var hint = new Label { Text = "Грейд-ап: ур. 5/10/15/20" };
            hint.AddThemeFontSizeOverride("font_size", 12);
            hint.AddThemeColorOverride("font_color", new Color(1, 1, 1, 0.4f));
            vbox.AddChild(hint);
        }
        return card;
    }

    /// Подсказка грейд-слота: текущий множитель, что даст следующий
    /// грейд (множитель + открытие/усиление эффекта оружия).
    private static string GradeTooltip(AutoWeapon weapon)
    {
        int grade = weapon.Grade;
        var lines = new List<string>
        {
            $"{weapon.Config.DisplayName} — грейд: {WeaponGrade.Name(grade)} (×{WeaponGrade.Mult(grade):0.##} к характеристикам)",
            "",
        };
        if (grade < WeaponGrade.MaxGrade)
        {
            int next = grade + 1;
            lines.Add($"Следующий: {WeaponGrade.Name(next)} — множитель ×{WeaponGrade.Mult(next):0.##}");
            if (next == 3) lines.Add("Фиолетовый открывает уникальный эффект оружия.");
            if (next == 4) lines.Add("Оранжевый усиливает уникальный эффект.");
        }
        string note = weapon.Current?.Note;
        if (WeaponGrade.EffectActive(grade) && !string.IsNullOrEmpty(note))
        {
            lines.Add("");
            lines.Add($"Текущий эффект: {note}");
        }
        return string.Join("\n", lines);
    }

    /// Пять карточек витрины (шаг 2-5; правки 2-9): смесь уровней
    /// экипированного оружия (цена по сегменту следующего уровня) и
    /// предметов из пула (раскраска рамки — фиксированный ранг). Купленные
    /// карточки — пустые слоты до реролла. У предметов — 🔒 блокировка:
    /// карточка не рероллится и переживает переход на другой уровень.
    private void RebuildShowcase()
    {
        foreach (var child in _offersRow.GetChildren()) { _offersRow.RemoveChild(child); child.QueueFree(); }

        for (int slotIndex = 0; slotIndex < _showcase.Count; slotIndex++)
        {
            var cardInfo = _showcase[slotIndex];
            if (cardInfo.IsWeapon && cardInfo.WeaponIndex < _eligibleWeapons.Count)
            {
                var weapon = _eligibleWeapons[cardInfo.WeaponIndex];
                int price = ShopMath.WeaponLevelPrice(weapon.Level + 1, _data.LevelPrices);
                var card = new Button { CustomMinimumSize = new Vector2(212, 150) };
                card.ClipText = true;
                card.Text = $"{weapon.Config.Symbol}\n\n{weapon.Config.DisplayName} ({weapon.SlotLabel})\n" +
                            $"уровень {weapon.Level + 1} · {price} золота";
                card.AddThemeFontSizeOverride("font_size", 16);
                card.TooltipText = TooltipFor(weapon.Config, weapon.Level + 1);
                card.Disabled = price <= 0 || RunState.Gold < price;
                var captured = weapon;
                int slot = slotIndex;
                card.Pressed += () => BuyWeaponLevel(captured, slot);
                _offersRow.AddChild(card);
                continue;
            }

            if (cardInfo.IsItem && cardInfo.ItemIndex < _data.ItemCatalog.Count)
            {
                var config = _data.ItemCatalog[cardInfo.ItemIndex];
                if (config == null) { AddPlaceholder(); continue; }
                var wrap = new VBoxContainer();
                var card = new Button { CustomMinimumSize = new Vector2(212, 150) };
                card.ClipText = true;
                card.Text = $"{config.Symbol}\n\n{config.DisplayName}\n" +
                            $"{RankName(config.Rank)} · {config.Price} золота";
                card.AddThemeFontSizeOverride("font_size", 15);
                var style = CardStyle(new Color(RarityColor(config.Rank), 0.16f));
                style.BorderColor = new Color(RarityColor(config.Rank), 0.55f);
                card.AddThemeStyleboxOverride("normal", style);
                card.TooltipText = string.IsNullOrEmpty(config.Description)
                    ? config.DisplayName
                    : config.Description;
                card.Disabled = RunState.Gold < config.Price;
                var captured = config;
                int slot = slotIndex;
                card.Pressed += () => BuyItem(captured, slot);
                wrap.AddChild(card);

                // 🔒 Блокировка (2-9): не рероллится, переживает уровень.
                bool locked = RunState.LockedShowcase.TryGetValue(slotIndex, out var lockedId)
                              && lockedId == config.ItemId;
                var lockButton = new Button { Text = locked ? "🔒 заблокирован" : "🔓 блокировать" };
                lockButton.AddThemeFontSizeOverride("font_size", 12);
                int lockSlot = slotIndex;
                string lockItemId = config.ItemId;
                lockButton.Pressed += () => ToggleLock(lockSlot, lockItemId);
                wrap.AddChild(lockButton);

                _offersRow.AddChild(wrap);
                continue;
            }

            AddPlaceholder();
        }

        _emptyLabel.Visible = !_showcasePossible;
    }

    /// Переключение блокировки карточки предмета (2-9). Заблокированная
    /// карточка не рероллится платным рероллом и не пропадает при переходе
    /// на следующий уровень (состояние — в RunState.LockedShowcase).
    private void ToggleLock(int slotIndex, string itemId)
    {
        if (RunState.LockedShowcase.TryGetValue(slotIndex, out var current) && current == itemId)
            RunState.LockedShowcase.Remove(slotIndex);
        else
            RunState.LockedShowcase[slotIndex] = itemId;
        Rebuild();
    }

    private void AddPlaceholder()
    {
        var placeholder = new Button
        {
            CustomMinimumSize = new Vector2(212, 150),
            Disabled = true,
            Text = "—",
        };
        placeholder.AddThemeFontSizeOverride("font_size", 15);
        _offersRow.AddChild(placeholder);
    }

    /// Цвет ранга предмета: рамка карточки = редкость (решение 17.10).
    private static Color RarityColor(RarityRank rank) => rank switch
    {
        RarityRank.Blue => new Color(0.30f, 0.55f, 0.95f),
        RarityRank.Purple => new Color(0.65f, 0.40f, 0.90f),
        RarityRank.Orange => new Color(0.95f, 0.60f, 0.15f),
        _ => new Color(0.35f, 0.78f, 0.40f),
    };

    private static string RankName(RarityRank rank) => rank switch
    {
        RarityRank.Blue => "синий",
        RarityRank.Purple => "фиолетовый",
        RarityRank.Orange => "оранжевый",
        _ => "зелёный",
    };

    private static StyleBoxFlat CardStyle(Color bg)
    {
        var style = new StyleBoxFlat { BgColor = bg, BorderColor = new Color(1, 1, 1, 0.12f) };
        style.SetBorderWidthAll(2);
        style.SetCornerRadiusAll(6);
        return style;
    }

    private static Color GradeColor(int grade) => grade switch
    {
        1 => new Color(0.30f, 0.75f, 0.35f),
        2 => new Color(0.30f, 0.55f, 0.95f),
        3 => new Color(0.65f, 0.40f, 0.90f),
        4 => new Color(0.95f, 0.60f, 0.15f),
        _ => new Color(0.55f, 0.57f, 0.62f),
    };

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

    /// Свободных ячеек данного типа слота с учётом гейтинга прогресса.
    private int FreeCellsOf(WeaponSlot slot)
    {
        if (!_data.UnlockedSlots(RunState.LevelIndex).Contains((int)slot)) return 0;
        int occupied = _gm.Player.GetChildren().OfType<AutoWeapon>()
            .Count(w => w.Config != null && w.Config.Slot == slot);
        return ShopMath.FreeSlots(occupied, _data.SlotCapsFor(RunState.LevelIndex)[(int)slot]);
    }

    /// Ролл ряда оружия (2-8): WeaponOfferCount РАЗНЫХ оружий. Сначала —
    /// из покупаемых прямо сейчас (открытый слот со свободной ячейкой),
    /// недостающие добираются из остального каталога (дубли внутри одного
    /// ролла нет, между роллами — можно, M8.4). Без этого на ранних
    /// уровнях витрина почти вся выключена: плечи/спина закрыты прогрессом.
    private void RollWeaponOffers()
    {
        _weaponOffers.Clear();
        foreach (var config in DrawOfferPool())
            _weaponOffers.Add(new WeaponOffer { Config = config });
    }

    /// До WeaponOfferCount разных конфигов: сначала покупаемые сейчас,
    /// потом любые. Детерминировано при seeded Random.
    private List<WeaponConfig> DrawOfferPool()
    {
        var buyable = _data.Catalog
            .Where(c => c != null && FreeCellsOf(c.Slot) > 0).ToList();
        var rest = _data.Catalog
            .Where(c => c != null && FreeCellsOf(c.Slot) <= 0).ToList();
        var result = new List<WeaponConfig>(WeaponOfferCount);
        var rng = _rng;
        for (int k = 0; k < WeaponOfferCount; k++)
        {
            var pool = buyable.Count > 0 ? buyable : rest;
            if (pool.Count == 0) break;
            int idx = rng.Next(pool.Count);
            result.Add(pool[idx]);
            pool.RemoveAt(idx);
        }
        return result;
    }

    /// Ролл витрины (шаг 2-5; правки 2-9): пул экипированного оружия,
    /// которому можно купить уровень, плюс пул предметов (гейтинг
    /// MinRunLevel, лимиты копий, заблокированные слоты). Заблокированные
    /// карточки (RunState.LockedShowcase) встают на свои слоты и из пула
    /// розыгрыша исключаются. Карточки — ItemMath.RollShowcase: слот 1 —
    /// FirstSlotWeaponChance на уровень оружия, остальное — равновесный
    /// микс без возврата, истощение = пустые слоты.
    private void RollShowcase()
    {
        _eligibleWeapons.Clear();
        foreach (var weapon in _gm.Player.GetChildren().OfType<AutoWeapon>())
        {
            if (weapon.Config == null) continue;
            if (weapon.Level >= weapon.MaxLevel || weapon.NeedsTierUp) continue;
            _eligibleWeapons.Add(weapon);
        }

        _itemEntries.Clear();
        var lockedPreset = new List<ShowcaseCard>(_data.OfferCount);
        for (int i = 0; i < _data.OfferCount; i++) lockedPreset.Add(ShowcaseCard.Empty());
        var excludeLocked = new HashSet<int>();
        foreach (var (slotIndex, itemId) in RunState.LockedShowcase)
        {
            int catalogIndex = -1;
            for (int i = 0; i < _data.ItemCatalog.Count; i++)
                if (_data.ItemCatalog[i] != null && _data.ItemCatalog[i].ItemId == itemId)
                { catalogIndex = i; break; }
            if (catalogIndex < 0 || slotIndex < 0 || slotIndex >= lockedPreset.Count) continue;
            lockedPreset[slotIndex] = ShowcaseCard.Item(catalogIndex);
            excludeLocked.Add(catalogIndex);
        }

        foreach (var config in _data.ItemCatalog)
        {
            if (config == null) continue;
            _itemEntries.Add(config.Entry());
        }

        int runLevel = RunState.LevelIndex + 1;
        _showcasePossible = _eligibleWeapons.Count > 0
            || _itemEntries.Any(e => e.IsAvailable(runLevel, RunState.ItemCopies));

        // Веса рангов предметов — строка таблицы 20×4 (M9.1а) по
        // эффективному уровню забега (решение владельца 18.10: витрина
        // предметов падает с теми же шансами рангов, что и левел-ап).
        int difficulty = _gm.Scaling?.DifficultyIndex ?? 0;
        float selfImp = _gm.Player?.Stats.Final(StatType.SelfImprovement) ?? 0f;
        var rankWeights = RarityMath.RankWeights(
            RarityMath.EffectiveRunLevel(runLevel, difficulty, selfImp));

        var weaponIndices = Enumerable.Range(0, _eligibleWeapons.Count).ToList();
        _showcase.Clear();
        _showcase.AddRange(ItemMath.RollShowcase(
            weaponIndices, _itemEntries, RunState.ItemCopies,
            runLevel, rankWeights, _data.OfferCount, _data.FirstSlotWeaponChance, _rng,
            lockedPreset, excludeLocked));
    }

    private Dictionary<int, List<AutoWeapon>> WeaponsBySlot()
    {
        var bySlot = new Dictionary<int, List<AutoWeapon>>();
        foreach (var weapon in _gm.Player.GetChildren().OfType<AutoWeapon>())
        {
            if (weapon.Config == null) continue;
            int slot = (int)weapon.Config.Slot;
            if (!bySlot.TryGetValue(slot, out var list)) bySlot[slot] = list = new List<AutoWeapon>();
            list.Add(weapon);
        }
        return bySlot;
    }

    /// Покупка предложения ряда оружия (2-8): оружие уходит в ЛЮБОЙ
    /// свободный открытый слот своего типа. Карточка становится слотом
    /// грейд-апа, витрина и прочие карточки НЕ переролливаются
    /// (решение владельца 18.10: бесплатных рероллов нет).
    private void Buy(WeaponConfig config)
    {
        if (config == null || RunState.Gold < config.Price) return;
        if (FreeCellsOf(config.Slot) <= 0) return; // нет свободной ячейки этого типа

        RunState.Gold -= config.Price;
        GameEvents.RaiseGoldChanged(RunState.Gold);

        // Оружие сразу в билд героя — CaptureRunState увезёт его на
        // следующий уровень вместе со всем остальным.
        AutoWeapon bought = null;
        var scene = GD.Load<PackedScene>(config.WeaponScenePath);
        if (scene != null)
        {
            bought = scene.Instantiate<AutoWeapon>();
            bought.Config = config;
            bought.InvestedGold = config.Price; // 2-8: продажа — 50 % вложений
            // force_readable_name: дубликат «Grom» получит «Grom2», а не
            // служебное «@Node3D@N» — иначе дубль терялся при переходе
            // на следующий уровень (захват не находил ноду по служебному имени).
            _gm.Player.AddChild(bought, forceReadableName: true);
        }

        // Купленная карточка — слот грейд-апа (с описанием следующего).
        var entry = _weaponOffers.FirstOrDefault(o => o.Config == config);
        if (entry != null && bought != null) { entry.Config = null; entry.Bought = bought; }
        Rebuild();
    }

    /// Покупка обычного уровня экипированного оружия (шаг 2-2): цена по
    /// сегменту следующего уровня (ShopMath.WeaponLevelPrice). Границы
    /// 5/10/15/20 отсекает NeedsTierUp — там сначала ★ грейд-ап. Карточка
    /// становится пустой до реролла (2-9), витрина НЕ переролливается.
    private void BuyWeaponLevel(AutoWeapon weapon, int slotIndex)
    {
        if (weapon == null || !GodotObject.IsInstanceValid(weapon)) return;
        if (weapon.Level >= weapon.MaxLevel || weapon.NeedsTierUp) return;
        int price = ShopMath.WeaponLevelPrice(weapon.Level + 1, _data.LevelPrices);
        if (price <= 0 || RunState.Gold < price) return;

        RunState.Gold -= price;
        GameEvents.RaiseGoldChanged(RunState.Gold);
        weapon.Upgrade();
        weapon.InvestedGold += price; // 2-8: вложения для продажи 50 %

        MarkCardBought(slotIndex);
        Rebuild();
    }

    /// Покупка предмета витрины (шаг 2-5; правки 2-9): эффекты кладутся
    /// в StatBlock героя с SourceId инстанса `item:<ItemId>:<n>` (копии
    /// стекаются аддитивно, снятие — RemoveModifiersFrom; дизайн 7.2).
    /// MaxHealth с положительным значением лечит сразу (как HealOnTake
    /// в UpgradePool), динамические эффекты — через ItemDynamics.
    /// Предметы не продаются (решение владельца 18.10, как в Brotato).
    /// Карточка становится пустой до реролла; блокировка с покупки
    /// снимается; витрина НЕ переролливается.
    private void BuyItem(ItemConfig config, int slotIndex)
    {
        if (config == null || !GodotObject.IsInstanceValid(_gm.Player)) return;
        if (RunState.Gold < config.Price) return;

        RunState.Gold -= config.Price;
        GameEvents.RaiseGoldChanged(RunState.Gold);

        RunState.ItemCopies.TryGetValue(config.ItemId, out int owned);
        string sourceId = $"item:{config.ItemId}:{owned}";
        var player = _gm.Player;

        foreach (var effect in config.Effects)
        {
            if (effect == null) continue;
            player.Stats.AddModifier(effect.Stat, new StatModifier(
                sourceId,
                effect.Multiplicative ? 0f : effect.Value,
                effect.Multiplicative ? 1f + effect.Value : 1f));
            // Положительный бонус к максимуму ОЗ сопровождает лечение.
            if (effect.Stat == StatType.MaxHealth && effect.Value > 0f)
                player.Heal(effect.Value);
        }

        RunState.ItemCopies[config.ItemId] = owned + 1;
        RunState.LockedShowcase.Remove(slotIndex); // купленная карточка не locked
        ItemDynamics.Refresh(player);
        GameManager.Instance.UpdateLifeBar();

        MarkCardBought(slotIndex);
        Rebuild();
    }

    /// Купленная карточка витрины — пустой слот до реролла (2-9). Когда
    /// куплены ВСЕ карточки — бесплатный автоматический реролл (единственный
    /// бесплатный реролл, решение владельца 18.10).
    private void MarkCardBought(int slotIndex)
    {
        if (slotIndex < 0 || slotIndex >= _showcase.Count) return;
        _showcase[slotIndex] = ShowcaseCard.Empty();
        if (_showcase.All(c => c.IsEmpty))
        {
            RunState.LockedShowcase.Clear();
            RollShowcase(); // бесплатно: все 5 карточек куплены
        }
    }

    /// Продажа экипированного оружия (шаги 2-6/2-8): возврат 50 % от всех
    /// вложений (ShopMath.SellPrice), оружие удаляется из экипировки.
    /// Комбо-план приводится к новой экипировке; рероллов нет (2-8).
    private void SellWeapon(AutoWeapon weapon)
    {
        if (weapon == null || !GodotObject.IsInstanceValid(weapon)) return;
        int sellPrice = ShopMath.SellPrice(weapon.InvestedGold);
        if (sellPrice <= 0) return;

        RunState.Gold += sellPrice;
        GameEvents.RaiseGoldChanged(RunState.Gold);

        var player = _gm.Player;
        // Сначала убираем из дерева синхронно: QueueFree отложен, а
        // пересборка ниже читает GetChildren() в том же кадре.
        weapon.GetParent()?.RemoveChild(weapon);
        weapon.QueueFree();
        RunState.SyncComboOrder(player.GetChildren().OfType<AutoWeapon>().Select(w => w.WeaponId));

        // Карточки уровня проданного оружия больше нечего покупать —
        // очищаем их (пустые до реролла, 2-9). Без бесплатного реролла:
        // он — только за скупку всех 5 карточек.
        for (int i = 0; i < _showcase.Count; i++)
        {
            if (_showcase[i].IsWeapon && _showcase[i].WeaponIndex < _eligibleWeapons.Count
                && ReferenceEquals(_eligibleWeapons[_showcase[i].WeaponIndex], weapon))
                _showcase[i] = ShowcaseCard.Empty();
        }

        Rebuild();
    }

    /// Покупка грейд-апа (кнопка ★ в ряду оружия / на ячейке экипировки):
    /// гейт качения 5/10/15 и «мастерство» 20-го (M9.1в, 100/200/350/550).
    /// Рероллов нет (2-8, решение владельца 18.10).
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
        weapon.InvestedGold += price; // 2-8: вложения для продажи 50 %

        Rebuild();
    }

    /// Реролл ряда оружия (2-8, своя цена): переролливаются только
    /// НЕКУПЛЕННЫЕ предложения; купленные грейд-слоты и слоты грейд-апов
    /// экипированного оружия остаются (они строятся заново из экипировки).
    private void RerollEquipment()
    {
        if (RunState.Gold < _data.EquipmentRerollCost) return;
        RunState.Gold -= _data.EquipmentRerollCost;
        GameEvents.RaiseGoldChanged(RunState.Gold);
        var fresh = DrawOfferPool();
        int offerIndex = 0;
        foreach (var entry in _weaponOffers)
        {
            if (entry.Config == null) continue; // купленная — грейд-слот, не трогаем
            entry.Config = offerIndex < fresh.Count ? fresh[offerIndex++] : null;
        }
        while (offerIndex < fresh.Count)
            _weaponOffers.Add(new WeaponOffer { Config = fresh[offerIndex++] });
        Rebuild();
    }

    /// Реролл витрины: переролливаются все НЕзаблокированные карточки,
    /// заблокированные (🔒) остаются на своих слотах и между уровнями (2-9).
    private void RerollShowcase()
    {
        if (RunState.Gold < _data.RerollCost) return;
        RunState.Gold -= _data.RerollCost;
        GameEvents.RaiseGoldChanged(RunState.Gold);
        RollShowcase();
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
