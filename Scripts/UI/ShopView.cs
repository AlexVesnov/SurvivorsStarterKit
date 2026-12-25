using Godot;
using System;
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
///    Для оружия на границах 5/10 грейд-слоты дублируются в ряду.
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
    private const int WeaponOfferCount = 5; // 5 оружий в ряду (решение владельца 19.12)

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
    private HBoxContainer _equipSquares;   // v5: мини-квадраты справа у героя
    private HBoxContainer _weaponRow;
    private HBoxContainer _comboPlanRow;
    private Label _comboInfoLabel;
    private HBoxContainer _offersRow;
    private Label _emptyLabel;
    private Button _rerollEquipmentButton;
    private Button _rerollShowcaseButton;
    private Control _popup;                // всплывающая карточка экипировки
    private Control _overlay;              // оверлей (характеристики/предметы)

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
        // Фон-комикс вместо плоского затемнения (26.11).
        AddChild(ComicTheme.HalftoneBackground());
        var dim = new ColorRect { Color = new Color(0.02f, 0.02f, 0.05f, 0.55f) };
        MakeFullRect(dim);
        AddChild(dim);

        // ── Шапка: слева кнопки оверлеев, центр — баннер, справа золото ──
        var statsBtn = ComicTheme.ComicButton("ХАРАКТЕРИСТИКИ", ComicTheme.Blue, 20, minWidth: 250);
        statsBtn.SetAnchorsPreset(LayoutPreset.TopLeft);
        statsBtn.Position = new Vector2(30, 22);
        statsBtn.Pressed += ShowStatsOverlay;
        AddChild(statsBtn);

        var itemsBtn = ComicTheme.ComicButton("МОИ ПРЕДМЕТЫ", ComicTheme.Blue, 20, minWidth: 230);
        itemsBtn.SetAnchorsPreset(LayoutPreset.TopLeft);
        itemsBtn.Position = new Vector2(296, 22);
        itemsBtn.Pressed += ShowItemsOverlay;
        AddChild(itemsBtn);

        var banner = new PanelContainer();
        banner.AddThemeStyleboxOverride("panel",
            ComicTheme.PanelBox(ComicTheme.Yellow, border: 7, skew: 22));
        banner.SetAnchorsPreset(LayoutPreset.CenterTop);
        banner.OffsetLeft = -230; banner.OffsetRight = 230;
        banner.OffsetTop = 16; banner.OffsetBottom = 96;
        AddChild(banner);
        var bannerBox = new CenterContainer();
        banner.AddChild(bannerBox);
        bannerBox.AddChild(ComicTheme.Banner("МАГАЗИН", 44));

        _goldLabel = new Label();
        _goldLabel.AddThemeFontOverride("font", ComicTheme.Russo());
        _goldLabel.AddThemeFontSizeOverride("font_size", 32);
        _goldLabel.AddThemeColorOverride("font_color", ComicTheme.Yellow);
        var goldPanel = new PanelContainer();
        goldPanel.AddThemeStyleboxOverride("panel",
            ComicTheme.PanelBox(ComicTheme.Orange, border: 5, skew: 14));
        goldPanel.SetAnchorsPreset(LayoutPreset.TopRight);
        goldPanel.OffsetLeft = -260; goldPanel.OffsetRight = -30;
        goldPanel.OffsetTop = 22; goldPanel.OffsetBottom = 92;
        goldPanel.AddChild(new CenterContainer());
        goldPanel.GetChild<CenterContainer>(0).AddChild(_goldLabel);
        AddChild(goldPanel);

        // ── Левая колонка: продажа + витрина + комбо ──
        var left = new VBoxContainer();
        left.SetAnchorsPreset(LayoutPreset.TopLeft);
        left.OffsetLeft = 30; left.OffsetRight = 1290;
        left.OffsetTop = 110; left.OffsetBottom = 1000;
        left.AddThemeConstantOverride("separation", 10);
        AddChild(left);

        // Продажа: реролл рядом с заголовком.
        var saleHead = new HBoxContainer();
        saleHead.AddThemeConstantOverride("separation", 16);
        saleHead.AddChild(ComicTheme.Section("ОРУЖИЕ НА ПРОДАЖУ", 22));
        _rerollEquipmentButton = ComicTheme.ComicButton("РЕРОЛЛ", ComicTheme.Blue, 18, minWidth: 190);
        _rerollEquipmentButton.Pressed += RerollEquipment;
        saleHead.AddChild(_rerollEquipmentButton);
        left.AddChild(saleHead);

        _weaponRow = new HBoxContainer { Name = "WeaponRow" };
        _weaponRow.AddThemeConstantOverride("separation", 12);
        _weaponRow.SizeFlagsVertical = SizeFlags.ExpandFill;
        left.AddChild(_weaponRow);

        var showHead = new HBoxContainer();
        showHead.AddThemeConstantOverride("separation", 16);
        showHead.AddChild(ComicTheme.Section("ВИТРИНА", 22));
        _rerollShowcaseButton = ComicTheme.ComicButton("РЕРОЛЛ", ComicTheme.Blue, 18, minWidth: 190);
        _rerollShowcaseButton.Pressed += RerollShowcase;
        showHead.AddChild(_rerollShowcaseButton);
        left.AddChild(showHead);

        _offersRow = new HBoxContainer { Name = "ShowcaseRow" };
        _offersRow.AddThemeConstantOverride("separation", 10);
        _offersRow.SizeFlagsVertical = SizeFlags.ExpandFill;
        left.AddChild(_offersRow);

        left.AddChild(ComicTheme.Section("КОМБО-ПЛАН", 18));
        _comboPlanRow = new HBoxContainer { Name = "ComboPlanRow" };
        _comboPlanRow.AddThemeConstantOverride("separation", 6);
        left.AddChild(_comboPlanRow);
        _comboInfoLabel = new Label();
        _comboInfoLabel.AddThemeFontOverride("font", ComicTheme.Russo());
        _comboInfoLabel.AddThemeFontSizeOverride("font_size", 13);
        _comboInfoLabel.AddThemeColorOverride("font_color", ComicTheme.Yellow);
        left.AddChild(_comboInfoLabel);

        _emptyLabel = ComicTheme.Body(
            "Покупок нет: все слоты заполнены и оружие на максимуме.", 18,
            new Color(1, 1, 1, 0.6f));
        _emptyLabel.HorizontalAlignment = HorizontalAlignment.Center;
        left.AddChild(_emptyLabel);

        // ── Нижняя панель: «Дальше» ──
        var next = ComicTheme.ComicButton("ДАЛЕЕ »", ComicTheme.Orange, 28, minWidth: 280);
        next.SetAnchorsPreset(LayoutPreset.BottomRight);
        next.OffsetLeft = -320; next.OffsetRight = -30;
        next.OffsetTop = -90; next.OffsetBottom = -24;
        next.Pressed += Continue;
        AddChild(next);

        // ── Правая панель героя (макап v5, 26.11): портрет, имя, ряд из
        // пяти мини-квадратов экипировки; клик по квадрату — карточка ──
        var heroPanel = new PanelContainer();
        heroPanel.AddThemeStyleboxOverride("panel",
            ComicTheme.PanelBox(ComicTheme.DarkPanel, border: 8, skew: 0));
        heroPanel.SetAnchorsPreset(LayoutPreset.TopRight);
        heroPanel.OffsetLeft = -600; heroPanel.OffsetRight = -30;
        heroPanel.OffsetTop = 110; heroPanel.OffsetBottom = 1000;
        AddChild(heroPanel);

        var heroBox = new VBoxContainer();
        heroBox.AddThemeConstantOverride("separation", 10);
        heroPanel.AddChild(heroBox);

        var heroName = ComicTheme.Banner(HeroName(), 30);
        heroBox.AddChild(heroName);
        var heroSpec = ComicTheme.Body(HeroSpecLine(), 16, new Color(0.8f, 0.8f, 0.85f));
        heroSpec.HorizontalAlignment = HorizontalAlignment.Center;
        heroBox.AddChild(heroSpec);

        // Портрет — арт героя (пока статичная картинка вместо SubViewport).
        var art = new TextureRect
        {
            Texture = GD.Load<Texture2D>(HeroArtPath()),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspect,
            CustomMinimumSize = new Vector2(520, 560),
        };
        heroBox.AddChild(art);

        var eqLabel = ComicTheme.Section("ЭКИПИРОВКА", 18);
        eqLabel.HorizontalAlignment = HorizontalAlignment.Center;
        heroBox.AddChild(eqLabel);

        _equipSquares = new HBoxContainer { Name = "EquipSquares" };
        _equipSquares.AddThemeConstantOverride("separation", 10);
        _equipSquares.Alignment = BoxContainer.AlignmentMode.Center;
        heroBox.AddChild(_equipSquares);
    }

    private static string HeroName() => RunState.HeroIndex switch
    {
        1 => "TARANTUL",
        2 => "THE ELEMENTALIST",
        3 => "RICOCHET",
        _ => "ONE-MAN ARMY",
    };

    private string HeroSpecLine()
    {
        int spec = RunState.SpecializationIndex;
        var specs = Core.HeroSpec.For(RunState.HeroIndex);
        if (spec < 0 || spec >= specs.Length) return "без специализации";
        var sp = specs[spec];
        return $"{sp.Icon} {sp.Name}";
    }

    private static string HeroArtPath() => RunState.HeroIndex switch
    {
        1 => "res://Resources/UI/Art/hero_tarantul.png",
        2 => "res://Resources/UI/Art/hero_elementalist.png",
        3 => "res://Resources/UI/Art/hero_deadpool.jpg",
        _ => "res://Resources/UI/Art/hero_oma.jpg",
    };

    private void Rebuild()
    {
        OnGoldChanged(RunState.Gold);
        RebuildEquipped();
        RebuildWeaponRow();
        RebuildComboPlan();
        RebuildShowcase();

        _rerollEquipmentButton.Text = $"РЕРОЛЛ — {_data.EquipmentRerollCost} З.";
        _rerollEquipmentButton.Disabled = RunState.Gold < _data.EquipmentRerollCost
            || !_weaponOffers.Any(o => o.Config != null);
        _rerollShowcaseButton.Text = $"РЕРОЛЛ — {_data.RerollCost} З.";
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
        RunState.SyncComboOrder(equipped.Select(w => w.InstanceId));
        var ordered = RunState.ComboOrder
            .Select(id => equipped.FirstOrDefault(w => w.InstanceId == id))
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
            sym.AddThemeFontOverride("font", ComicTheme.Russo());
            sym.AddThemeFontSizeOverride("font_size", 14);
            sym.AddThemeColorOverride("font_color", ComicTheme.Paper);
            vb.AddChild(sym);
            card.AddChild(panel);

            var move = new HBoxContainer();
            move.AddThemeConstantOverride("separation", 2);
            int index = i;
            var left = new Button { Text = "◀", Disabled = index == 0 };
            left.AddThemeFontOverride("font", ComicTheme.Russo());
            left.AddThemeFontSizeOverride("font_size", 12);
            left.Pressed += () => MoveInPlan(index, -1);
            var right = new Button { Text = "▶", Disabled = index == ordered.Count - 1 };
            right.AddThemeFontOverride("font", ComicTheme.Russo());
            right.AddThemeFontSizeOverride("font_size", 12);
            right.Pressed += () => MoveInPlan(index, +1);
            move.AddChild(left);
            move.AddChild(right);
            card.AddChild(move);
            _comboPlanRow.AddChild(card);

            if (i < ordered.Count - 1)
            {
                var bridge = new Label { Text = "—", VerticalAlignment = VerticalAlignment.Center };
                bridge.AddThemeFontOverride("font", ComicTheme.Russo());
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
        _gm.RefreshComboLoadout();
        RebuildComboPlan();
    }

    private static Color BridgeColor(ComboBranch a, ComboBranch b)
        => ComboMath.ClassifyBridge(a, b) switch
        {
            ComboMath.BridgeKind.SameBranch => new Color(0.25f, 0.75f, 0.35f),
            ComboMath.BridgeKind.Antipode => new Color(0.88f, 0.32f, 0.32f),
            _ => new Color(0.91f, 0.76f, 0.25f),
        };

    /// N оружий образуют N−1 соседних способностей. Финишер требует строго
    /// возрастающего порядка кнопок; одиночный удар финишера не создаёт.
    private static string FinisherText(List<AutoWeapon> ordered)
    {
        if (ordered.Count < 2)
            return "Способностей нет — экипируй минимум два оружия.";
        int abilities = ordered.Count - 1;
        string ability = AbilityName(ordered[^1].Config);
        if (abilities == 1)
            return $"Одна способность: {ordered[0].Config.DisplayName} + {ordered[1].Config.DisplayName}. Финишера нет.";
        return abilities <= 3
            ? $"Способностей: {abilities}. Возрастающая цепь 2–3: «{ability}» — эффект на сильнейшего врага."
            : "4 способности. Строгая цепь ЛКМ → ПКМ → Q → E запускает большой урон ×3.";
    }

    private static string AbilityName(WeaponConfig config)
    {
        if (string.IsNullOrEmpty(config.AbilityConfigPath)) return config.DisplayName;
        var ability = GD.Load<AbilityConfig>(config.AbilityConfigPath);
        return ability != null && ability.DisplayName.Length > 0
            ? ability.DisplayName
            : config.DisplayName;
    }

    // ── Экипировка (магазин v5, 26.11) ──────────────────────────────────

    /// Пять мини-квадратов справа у портрета героя: символ оружия и уровень,
    /// рамка — цвет грейда. Клик по занятому квадрату — всплывающая карточка
    /// с характеристиками, ★ грейд-апом и продажей (макап v5: вместо
    /// hover-карточки — клик, надёжнее работает на паузе).
    private void RebuildEquipped()
    {
        foreach (var child in _equipSquares.GetChildren()) { _equipSquares.RemoveChild(child); child.QueueFree(); }
        CloseEquipPopup();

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
                // Вторая рука до сдачи 1-го уровня — закрыта гейтингом
                // (решение владельца 15.10), показываем как плечи/спина.
                if (slot == (int)WeaponSlot.Hand && i == 1 && secondHandLocked && weapons.Count <= i)
                {
                    _equipSquares.AddChild(BuildSquare($"🔒\nур. {_data.SecondHandUnlockAfterLevels + 1}", 13,
                        ComicTheme.Gray, disabled: true));
                    continue;
                }

                if (i < weapons.Count)
                {
                    var weapon = weapons[i];
                    // SlotLabel (M8.4): при дублях в одном слоте «рука 1»/
                    // «рука 2» различают экземпляры с раздельной прокачкой.
                    var square = BuildSquare($"{weapon.Config.Symbol}\nУР.{weapon.Level}", 16,
                        GradeColor(weapon.Grade));
                    square.TooltipText = TooltipFor(weapon.Config, weapon.Level);
                    var captured = weapon;
                    square.Pressed += () => ToggleEquipPopup(captured);
                    _equipSquares.AddChild(square);
                }
                else if (!unlocked.Contains(slot))
                {
                    // Слот закрыт прогрессом (плейтест M6.1) — подсказываем,
                    // когда откроется, вместо «пусто».
                    int opensAtLevel = slot == (int)WeaponSlot.Shoulder
                        ? _data.ShoulderUnlockAfterLevels + 1
                        : _data.BackUnlockAfterLevels + 1;
                    _equipSquares.AddChild(BuildSquare($"🔒\nур. {opensAtLevel}", 13,
                        ComicTheme.Gray, disabled: true));
                }
                else
                {
                    _equipSquares.AddChild(BuildSquare("—", 22, ComicTheme.Gray, disabled: true));
                }
            }
        }
    }

    /// Мини-квадрат экипировки: бумажная заливка, обводка цветом грейда.
    private Button BuildSquare(string text, int fontSize, Color edge, bool disabled = false)
    {
        var b = new Button { Text = text, ClipText = true, Disabled = disabled };
        b.CustomMinimumSize = new Vector2(96, 96);
        b.AddThemeFontOverride("font", ComicTheme.Russo());
        b.AddThemeFontSizeOverride("font_size", fontSize);

        StyleBoxFlat Make(Color fill) => new()
        {
            BgColor = fill,
            BorderColor = ComicTheme.Ink,
            ShadowColor = new Color(0, 0, 0, 0.4f),
            ShadowSize = 3,
            ShadowOffset = new Vector2(2, 2),
        };

        var normal = Make(new Color(ComicTheme.Paper, disabled ? 0.45f : 0.95f));
        normal.SetBorderWidthAll(4);
        normal.SetCornerRadiusAll(4);
        var hover = (StyleBoxFlat)normal.Duplicate();
        hover.BgColor = ComicTheme.Paper;
        var pressed = (StyleBoxFlat)normal.Duplicate();
        pressed.BgColor = new Color(ComicTheme.Paper, 0.8f);
        b.AddThemeStyleboxOverride("normal", normal);
        b.AddThemeStyleboxOverride("hover", hover);
        b.AddThemeStyleboxOverride("pressed", pressed);

        b.AddThemeColorOverride("font_color", ComicTheme.Ink);
        b.AddThemeColorOverride("font_hover_color", ComicTheme.Ink);
        b.AddThemeColorOverride("font_pressed_color", ComicTheme.Ink);
        b.AddThemeColorOverride("font_disabled_color", new Color(ComicTheme.Ink, 0.4f));
        // Цветная «скобка» грейда — тонкая рамка поверх: кладём цвет в
        // border hover-стиля, а основная обводка всегда Ink.
        hover.BorderColor = edge;
        pressed.BorderColor = edge;
        return b;
    }

    // ── Всплывающая карточка экипировки (v5) ────────────────────────────

    private AutoWeapon _popupWeapon;

    private void ToggleEquipPopup(AutoWeapon weapon)
    {
        if (_popup != null && GodotObject.IsInstanceValid(_popup) && _popup.Visible
            && ReferenceEquals(_popupWeapon, weapon))
        { CloseEquipPopup(); return; }
        OpenEquipPopup(weapon);
    }

    private void OpenEquipPopup(AutoWeapon weapon)
    {
        CloseEquipPopup();
        _popupWeapon = weapon;

        _popup = ComicTheme.Card(GradeColor(weapon.Grade), new Vector2(520, 0));
        // Справа над квадратами экипировки (как в мокапе v5), а не по центру.
        _popup.AnchorLeft = 1f; _popup.AnchorRight = 1f;
        _popup.AnchorTop = 0f; _popup.AnchorBottom = 1f;
        _popup.OffsetLeft = -600; _popup.OffsetRight = -40;
        _popup.OffsetTop = 110; _popup.OffsetBottom = -110;
        _popup.ZIndex = 150;
        AddChild(_popup);

        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 8);
        var scroll = new ScrollContainer();
        scroll.SizeFlagsVertical = SizeFlags.ExpandFill;
        scroll.AddChild(box);
        // ScrollContainer требует прямого ребёнка с измеримым размером.
        box.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _popup.AddChild(scroll);

        var title = ComicTheme.Banner($"{weapon.Config.Symbol} {weapon.Config.DisplayName} ({weapon.SlotLabel})", 24);
        box.AddChild(title);
        var gradeLine = ComicTheme.Body(
            $"{WeaponGrade.Name(weapon.Grade)} · ур. {weapon.Level} · рамка редкости, рост — из уровней оружия",
            15, ComicTheme.SubText);
        gradeLine.HorizontalAlignment = HorizontalAlignment.Center;
        box.AddChild(gradeLine);

        var stats = ComicTheme.Wrapped(TooltipFor(weapon.Config, weapon.Level, weapon.Grade), 15, 480);
        box.AddChild(stats);
        string note = weapon.Current?.Note;
        if (WeaponGrade.EffectActive(weapon.Grade) && !string.IsNullOrEmpty(note))
            box.AddChild(ComicTheme.Wrapped($"Эффект: {note}", 14, 480, new Color(0.35f, 0.3f, 0.15f)));

        // ★ Грейд — отдельная покупка после уровней 5/10, не гейт уровней.
        if (weapon.GradeUpAvailable)
        {
            int price = weapon.GradeUpPrice;
            int nextGrade = weapon.Grade + 1;
            var gradeBtn = ComicTheme.ComicButton(
                $"★ ГРЕЙД-АП: {WeaponGrade.Name(nextGrade).ToUpper()} — {price} З.",
                GradeColor(nextGrade), 16, minWidth: 440);
            gradeBtn.Disabled = RunState.Gold < price;
            var captured = weapon;
            gradeBtn.Pressed += () => { BuyTierUp(captured); CloseEquipPopup(); };
            box.AddChild(gradeBtn);
        }

        // Продажа (2-6/2-8): 50 % от всех вложений. Предметы не продаются.
        int sellPrice = ShopMath.SellPrice(weapon.InvestedGold);
        if (sellPrice > 0)
        {
            var sell = ComicTheme.ComicButton($"ПРОДАТЬ: +{sellPrice} З.", ComicTheme.Yellow, 16, minWidth: 440);
            sell.TooltipText = "Вернуть 50 % от всех вложений в это оружие (покупка + уровни + грейд-апы).";
            var capturedForSell = weapon;
            sell.Pressed += () => { SellWeapon(capturedForSell); CloseEquipPopup(); };
            box.AddChild(sell);
        }

        var close = ComicTheme.ComicButton("ЗАКРЫТЬ", ComicTheme.Blue, 16, minWidth: 440);
        close.Pressed += CloseEquipPopup;
        box.AddChild(close);
    }

    private void CloseEquipPopup()
    {
        if (_popup != null && GodotObject.IsInstanceValid(_popup)) _popup.QueueFree();
        _popup = null;
        _popupWeapon = null;
    }

    // ── Оверлеи: характеристики и предметы (v5) ─────────────────────────

    private void ShowStatsOverlay()
    {
        var lines = new List<string>();
        foreach (StatType stat in Enum.GetValues<StatType>())
        {
            float v = _gm.Player.Stats.Final(stat);
            lines.Add($"{StatName(stat)}: {v:0.##}");
        }
        OpenOverlay("ХАРАКТЕРИСТИКИ", string.Join("\n", lines));
    }

    private void ShowItemsOverlay()
    {
        var lines = new List<string>();
        foreach (var pair in RunState.ItemCopies)
        {
            var config = _data.ItemCatalog.FirstOrDefault(c => c != null && c.ItemId == pair.Key);
            lines.Add(config == null
                ? $"{pair.Key} ×{pair.Value}"
                : $"{config.Symbol} {config.DisplayName} ×{pair.Value} — {config.Description}");
        }
        OpenOverlay("МОИ ПРЕДМЕТЫ",
            lines.Count == 0 ? "Предметов пока нет — заходи во вкладку «Витрина»." : string.Join("\n", lines));
    }

    private static string StatName(StatType stat) => stat switch
    {
        StatType.MaxHealth => "Макс. здоровье",
        StatType.Armor => "Броня",
        StatType.MoveSpeed => "Скорость передвижения",
        StatType.SpeedPercent => "Скорость передвижения, %",
        StatType.Damage => "Урон, %",
        StatType.MeleeDamage => "Ближний бой",
        StatType.RangedDamage => "Дальний бой",
        StatType.ElementalDamage => "Стихийный урон",
        StatType.CommandDamage => "Командование",
        StatType.AttackSpeed => "Скорость атаки",
        StatType.CritChance => "Шанс крита",
        StatType.CritMultiplier => "Множитель крита",
        StatType.HealthRegen => "Регенерация (за 5 с)",
        StatType.ShieldRegen => "Регенерация щита (за 5 с)",
        StatType.Dodge => "Уклонение",
        StatType.Lifesteal => "Вампиризм",
        StatType.ExperiencePercent => "Опыт, %",
        StatType.PickupRadius => "Радиус подбора",
        StatType.AreaScale => "Масштаб областей",
        StatType.DurationPercent => "Длительность, %",
        StatType.RangeBonus => "Бонус дальности, м",
        StatType.ExplosionDamage => "Урон взрывов, %",
        StatType.ExplosionRadius => "Радиус взрывов, %",
        StatType.KnockbackBonus => "Отталкивание, м",
        StatType.BounceBonus => "Отскоки",
        StatType.PierceBonus => "Пробивание",
        StatType.SelfImprovement => "Самосовершенствование",
        StatType.RangePercent => "Дальность атаки, %",
        _ => stat.ToString(),
    };

    /// Общий оверлей: затемнение + бумажная карточка по центру, закрытие
    /// кнопкой «ЗАКРЫТЬ» (и кликом по затемнению).
    private void OpenOverlay(string title, string text)
    {
        _overlay?.QueueFree();
        _overlay = new Control { ZIndex = 200 };
        MakeFullRect(_overlay);

        var dim = new ColorRect { Color = new Color(0.02f, 0.02f, 0.05f, 0.72f) };
        MakeFullRect(dim);
        dim.GuiInput += (@event) =>
        {
            if (@event is InputEventMouseButton { Pressed: true }) CloseOverlay();
        };
        _overlay.AddChild(dim);

        var panel = ComicTheme.Card(ComicTheme.Blue, new Vector2(780, 640));
        panel.SetAnchorsPreset(LayoutPreset.Center);
        panel.OffsetLeft = -390; panel.OffsetRight = 390;
        panel.OffsetTop = -320; panel.OffsetBottom = 320;
        _overlay.AddChild(panel);

        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 10);
        panel.AddChild(box);

        var t = ComicTheme.Banner(title, 30);
        box.AddChild(t);

        var scroll = new ScrollContainer { CustomMinimumSize = new Vector2(740, 470) };
        box.AddChild(scroll);
        scroll.AddChild(ComicTheme.Wrapped(text, 17, 720));

        var close = ComicTheme.ComicButton("ЗАКРЫТЬ", ComicTheme.Orange, 20, minWidth: 220);
        close.Pressed += CloseOverlay;
        box.AddChild(close);

        AddChild(_overlay);
    }

    private void CloseOverlay()
    {
        if (_overlay != null && GodotObject.IsInstanceValid(_overlay)) _overlay.QueueFree();
        _overlay = null;
    }

    // ── Ряд оружия (шаг 2-8) ─────────────────────────────────────────────

    /// 4 карточки предложений + грейд-слоты. Предложение: покупка в любой
    /// свободный слот типа оружия (кнопка неактивна, если таких нет или
    /// не хватает золота). Купленная карточка — слот грейд-апа: текущий
    /// грейд и описание следующего; кнопка покупки — на границах 5/10.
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
            if (!weapon.GradeUpAvailable) continue;
            if (_weaponOffers.Any(o => o.Bought == weapon)) continue; // уже есть слот
            _weaponRow.AddChild(BuildGradeCard(weapon));
        }
    }

    private Control BuildOfferCard(WeaponConfig config)
    {
        var card = new Button();
        int freeCells = FreeCellsOf(config.Slot);
        bool affordable = RunState.Gold >= config.Price;
        var level = config.GetLevel(WeaponProgressionSchema.BaseLevel);
        // Покупка даёт базу 0 любому герою; улучшение 1 оплачивается отдельно.
        FillWeaponCard(card, config, level, WeaponProgressionSchema.BaseLevel, config.Price, GradeColor(1));
        card.TooltipText = TooltipFor(config, WeaponProgressionSchema.BaseLevel);
        card.Disabled = freeCells <= 0 || !affordable;
        var captured = config;
        card.Pressed += () => Buy(captured);
        return card;
    }

    /// Слот грейд-апа: текущий грейд, описание следующего, покупка
    /// на границах 5/10 (мастерство на 10-м). Без гейта — справочно.
    private Control BuildGradeCard(AutoWeapon weapon)
    {
        var card = new PanelContainer { CustomMinimumSize = new Vector2(240, 310) };
        card.AddThemeStyleboxOverride("panel",
            CardStyle(new Color(GradeColor(weapon.Grade), 0.20f)));
        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 4);
        card.AddChild(vbox);

        var art = ArtWindow(WeaponArt(weapon.Config.WeaponId), new Vector2(220, 116), weapon.Config.Symbol, light: true);
        vbox.AddChild(art);

        var nameLabel = new Label
        {
            Text = $"{weapon.Config.Symbol} {weapon.Config.DisplayName} ({weapon.SlotLabel})",
            HorizontalAlignment = HorizontalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.Word,
        };
        nameLabel.AddThemeFontOverride("font", ComicTheme.Russo());
        nameLabel.AddThemeFontSizeOverride("font_size", 14);
        nameLabel.AddThemeColorOverride("font_color", ComicTheme.Paper);
        vbox.AddChild(nameLabel);

        var lvlBadge = LevelBadge(weapon.Level, weapon.Grade);
        lvlBadge.SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
        vbox.AddChild(lvlBadge);

        var gradeLabel = new Label
        {
            Text = $"Грейд: {WeaponGrade.Name(weapon.Grade)}",
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        gradeLabel.AddThemeFontOverride("font", ComicTheme.Russo());
        gradeLabel.AddThemeFontSizeOverride("font_size", 13);
        gradeLabel.AddThemeColorOverride("font_color", GradeColor(weapon.Grade).Lightened(0.25f));
        vbox.AddChild(gradeLabel);
        card.TooltipText = GradeTooltip(weapon);

        if (weapon.GradeUpAvailable)
        {
            int price = weapon.GradeUpPrice;
            int nextGrade = weapon.Grade + 1;
            var buy = new Button
            {
                Text = $"★ Грейд-ап: {WeaponGrade.Name(nextGrade)} — {price} з.",
                ClipText = true,
            };
            buy.AddThemeFontOverride("font", ComicTheme.Russo());
            buy.AddThemeFontSizeOverride("font_size", 13);
            buy.AddThemeColorOverride("font_color", GradeColor(nextGrade));
            buy.Disabled = RunState.Gold < price;
            var captured = weapon;
            buy.Pressed += () => BuyTierUp(captured);
            vbox.AddChild(buy);
        }
        else
        {
            var hint = new Label { Text = "Грейд-ап: ур. 5/10" };
            hint.AddThemeFontOverride("font", ComicTheme.Russo());
            hint.AddThemeFontSizeOverride("font_size", 12);
            hint.AddThemeColorOverride("font_color", new Color(1, 1, 1, 0.45f));
            vbox.AddChild(hint);
        }
        return card;
    }

    /// Подсказка грейд-слота: текущий грейд, что даст следующий
    /// (цвет рамки + открытие уникального эффекта оружия; численный
    /// рост характеристик идёт из уровней — оружие-v2, 22.12).
    private static string GradeTooltip(AutoWeapon weapon)
    {
        int grade = weapon.Grade;
        var lines = new List<string>
        {
            $"{weapon.Config.DisplayName} — грейд: {WeaponGrade.Name(grade)}",
            "",
        };
        if (grade < WeaponGrade.MaxGrade)
        {
            int next = grade + 1;
            lines.Add($"Следующий: {WeaponGrade.Name(next)} — новый цвет рамки.");
            if (next == 2) lines.Add("Синий открывает первый уникальный эффект оружия.");
            if (next == 3) lines.Add("Фиолетовый открывает или усиливает второй эффект оружия.");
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
                var card = new Button();
                var nextLevel = weapon.Config.GetLevel(weapon.Level + 1, weapon.Grade);
                // Покупка обычного уровня сама по себе не меняет купленный грейд.
                FillWeaponCard(card, weapon.Config, nextLevel, weapon.Level + 1, price,
                    GradeColor(weapon.Grade), weapon.Grade);
                card.AddThemeColorOverride("font_color", ComicTheme.Ink);
                card.AddThemeColorOverride("font_hover_color", ComicTheme.Ink);
                card.AddThemeColorOverride("font_pressed_color", ComicTheme.Ink);
                card.AddThemeColorOverride("font_disabled_color", new Color(ComicTheme.Ink, 0.4f));
                card.TooltipText = TooltipFor(weapon.Config, weapon.Level + 1, weapon.Grade);
                card.Disabled = price <= 0 || RunState.Gold < price;
                var captured = weapon;
                int slot = slotIndex;
                card.Pressed += () => BuyWeaponLevel(captured, slot);

                // 🔒 Блокировка — как у предметов (решение владельца 19.12):
                // карточка не рероллится и переживает переход на уровень.
                var wrap = new VBoxContainer();
                wrap.AddChild(card);
                string wpnLockId = "wpn:" + weapon.Config.WeaponId;
                bool wpnLocked = RunState.LockedShowcase.TryGetValue(slotIndex, out var wl)
                                 && wl == wpnLockId;
                var wpnLockButton = ComicTheme.ComicButton(
                    wpnLocked ? "🔒 ЗАБЛОКИРОВАН" : "🔓 БЛОКИРОВАТЬ",
                    wpnLocked ? ComicTheme.Yellow : ComicTheme.Blue, 13, minWidth: 240);
                int wpnLockSlot = slotIndex;
                wpnLockButton.Pressed += () => ToggleLock(wpnLockSlot, wpnLockId);
                wrap.AddChild(wpnLockButton);
                _offersRow.AddChild(wrap);
                continue;
            }

            if (cardInfo.IsItem && cardInfo.ItemIndex < _data.ItemCatalog.Count)
            {
                var config = _data.ItemCatalog[cardInfo.ItemIndex];
                if (config == null) { AddPlaceholder(); continue; }
                var wrap = new VBoxContainer();
                var card = new Button();
                FillItemCard(card, config);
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
                var lockButton = ComicTheme.ComicButton(
                    locked ? "🔒 ЗАБЛОКИРОВАН" : "🔓 БЛОКИРОВАТЬ",
                    locked ? ComicTheme.Yellow : ComicTheme.Blue, 13, minWidth: 240);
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
            CustomMinimumSize = new Vector2(240, 310),
            Disabled = true,
            Text = "—",
        };
        placeholder.AddThemeFontOverride("font", ComicTheme.Russo());
        placeholder.AddThemeFontSizeOverride("font_size", 15);
        placeholder.AddThemeStyleboxOverride("disabled", CardStyle(new Color(ComicTheme.Paper, 0.3f)));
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

    /// Комикс-карточка: тёмная заливка, чёрная обводка, мягкая тень.
    private static StyleBoxFlat CardStyle(Color bg)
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
        style.ContentMarginLeft = 8;
        style.ContentMarginRight = 8;
        style.ContentMarginTop = 6;
        style.ContentMarginBottom = 6;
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

    // ── Арты и иконки карточек (мокап владельца 19.12) ───────────────────

    private static readonly Dictionary<string, Texture2D> _artCache = new();

    /// Арт оружия: рендер 3D-модели (UI/WeaponArt/<WeaponId>.png), фолбэк —
    /// символ оружия. Рендеры готовит _tools/blender_render_art.py.
    /// internal — переиспользует StartWeaponView (карточки стартового
    /// оружия, запрос владельца 19.12).
    internal static Texture2D WeaponArt(string weaponId)
    {
        if (_artCache.TryGetValue(weaponId, out var cached)) return cached;
        Texture2D tex = null;
        string path = $"res://UI/WeaponArt/{weaponId}.png";
        if (ResourceLoader.Exists(path)) tex = GD.Load<Texture2D>(path);
        _artCache[weaponId] = tex;
        return tex;
    }

    /// Иконка предмета магазина (UI/Icons/<ItemId>.png).
    private static Texture2D ItemIcon(string itemId)
    {
        if (_artCache.TryGetValue("item:" + itemId, out var cached)) return cached;
        Texture2D tex = null;
        string path = $"res://UI/Icons/{itemId}.png";
        if (ResourceLoader.Exists(path)) tex = GD.Load<Texture2D>(path);
        _artCache["item:" + itemId] = tex;
        return tex;
    }

    /// Тег типа урона для пилюли карточки (дизайн: дальний/ближний/
    /// стихийный/командование — шкала урона оружия).
    private static string DamageScaleName(DamageScale scale) => scale switch
    {
        DamageScale.Melee => "БЛИЖНИЙ БОЙ",
        DamageScale.Ranged => "ДАЛЬНИЙ БОЙ",
        DamageScale.Elemental => "СТИХИЙНЫЙ",
        DamageScale.Command => "КОМАНДОВАНИЕ",
        _ => scale.ToString(),
    };

    /// Строки характеристик уровня БЕЗ нулевых значений (карточки).
    internal static List<string> WeaponStatLines(WeaponLevelData level)
    {
        var lines = new List<string>();
        if (level.Damage > 0f) lines.Add($"Урон: {level.Damage:0.#}");
        if (level.CooldownSec > 0f) lines.Add($"Кулдаун: {level.CooldownSec:0.#} с");
        float projectileRange = level.ProjectileSpeed > 0f ? level.ProjectileSpeed * level.Lifetime : float.MaxValue;
        if (level.AttackRange > 0f)
            lines.Add($"Дальность: {Mathf.Min(level.AttackRange, projectileRange):0.#} м");
        if (level.ProjectileSpeed > 0f) lines.Add($"Скорость снаряда: {level.ProjectileSpeed:0.#} м/с");
        if (level.Amount > 1) lines.Add($"Снарядов: {level.Amount}");
        if (level.AreaRadius > 0f) lines.Add($"Радиус: {level.AreaRadius:0.#} м");
        if (level.Pierce > 0) lines.Add($"Пробивание: {level.Pierce}");
        if (level.Bounces > 0) lines.Add($"Отскоки: {level.Bounces}");
        if (level.Knockback > 0f) lines.Add($"Отталкивание: {level.Knockback:0.#}");
        if (level.LifestealPercent > 0f) lines.Add($"Вампиризм: {level.LifestealPercent * 100f:0}%");
        return lines;
    }

    /// ART-окно с текстурой (или символом-фолбэком по центру). Оружие —
    /// на светлом фоне (рендеры с прозрачностью читаются лучше, мокап
    /// 19.12), иконки предметов — на тёмном (сами тёмные).
    private static Control ArtWindow(Texture2D tex, Vector2 size, string fallback, bool light)
    {
        var box = new PanelContainer { CustomMinimumSize = size, ClipContents = true };
        var style = new StyleBoxFlat
        {
            BgColor = light
                ? new Color(0.90f, 0.92f, 0.96f)
                : new Color(0.10f, 0.12f, 0.17f, 0.95f),
            BorderColor = light
                ? new Color(0.55f, 0.58f, 0.66f)
                : new Color(ComicTheme.Ink),
        };
        style.SetBorderWidthAll(2);
        style.SetCornerRadiusAll(4);
        box.AddThemeStyleboxOverride("panel", style);

        if (tex != null)
        {
            var tr = new TextureRect
            {
                Texture = tex,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = light
                    ? TextureRect.StretchModeEnum.KeepAspect
                    : TextureRect.StretchModeEnum.KeepAspectCovered,
                // PanelContainer игнорирует якоря детей — растяжение только
                // через size flags (иначе картинка схлопывалась в угол).
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                SizeFlagsVertical = SizeFlags.ExpandFill,
            };
            box.AddChild(tr);
        }
        else
        {
            var l = new Label
            {
                Text = fallback,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                SizeFlagsVertical = SizeFlags.ExpandFill,
            };
            l.AddThemeFontSizeOverride("font_size", 42);
            if (!light) l.AddThemeColorOverride("font_color", ComicTheme.Paper);
            box.AddChild(l);
        }
        return box;
    }

    /// Нейтральная тёмная пилюля-тег.
    private static Control TagPill(string text)
    {
        var pill = new PanelContainer();
        var style = new StyleBoxFlat { BgColor = new Color(ComicTheme.Ink, 0.88f) };
        style.SetCornerRadiusAll(9);
        style.ContentMarginLeft = 10; style.ContentMarginRight = 10;
        style.ContentMarginTop = 2; style.ContentMarginBottom = 2;
        pill.AddThemeStyleboxOverride("panel", style);
        var l = new Label { Text = text };
        l.AddThemeFontOverride("font", ComicTheme.Russo());
        l.AddThemeFontSizeOverride("font_size", 11);
        l.AddThemeColorOverride("font_color", ComicTheme.Paper);
        pill.AddChild(l);
        return pill;
    }

    /// Цена-параллелограмм (жёлтый скошенный ярлык с чёрной обводкой).
    private static Control PriceTag(int price)
    {
        var tag = new PanelContainer { CustomMinimumSize = new Vector2(64, 28) };
        var style = new StyleBoxFlat
        {
            BgColor = ComicTheme.Yellow,
            BorderColor = ComicTheme.Ink,
            // Skew — МНОЖИТЕЛЬ сдвига от высоты (не пиксели): 10 давал сдвиг
            // 10×высота и превращал ярлык в диагональную полосу (баг 19.12).
            Skew = new Vector2(0.35f, 0f),
        };
        style.SetBorderWidthAll(2);
        style.SetCornerRadiusAll(3);
        style.ContentMarginLeft = 10; style.ContentMarginRight = 10;
        tag.AddThemeStyleboxOverride("panel", style);
        var l = new Label
        {
            Text = $"{price} з",
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        l.AddThemeFontOverride("font", ComicTheme.Russo());
        l.AddThemeFontSizeOverride("font_size", 13);
        l.AddThemeColorOverride("font_color", ComicTheme.Ink);
        tag.AddChild(l);
        return tag;
    }

    /// «УР. N/10» + два ромба тиров: закрашен — пройденный грейд-ап
    /// (5-й и 10-й уровни), контур — впереди.
    private static Control LevelBadge(int level, int grade = 1)
    {
        var box = new HBoxContainer();
        int done = Mathf.Clamp(grade - 1, 0, 2); // фактически купленные грейды
        string diamonds = new string('◆', done) + new string('◇', 2 - done);
        var l = new Label { Text = $"УР. {level}/10  {diamonds}" };
        l.AddThemeFontOverride("font", ComicTheme.Russo());
        l.AddThemeFontSizeOverride("font_size", 12);
        l.AddThemeColorOverride("font_color", GradeColor(Mathf.Clamp(grade, 1, 3)));
        box.AddChild(l);
        return box;
    }

    /// Наполнение карточки оружия по утверждённому мокапу: ART-окно,
    /// пилюля типа урона, название, до 6 строк характеристик, «УР. N/10»
    /// с ромбами тиров, цена-параллелограмм в правом нижнем углу.
    /// Рамка — жирная, цвета грейда. Ширина 264 (решение владельца
    /// 19.12 — ряд магазина плотнее, меньше пустоты).
    private static void FillWeaponCard(Button card, WeaponConfig config, WeaponLevelData level,
        int levelNumber, int price, Color edge, int grade = 1)
    {
        card.Text = "";
        card.ClipContents = true;
        card.CustomMinimumSize = new Vector2(240, 310);
        var normal = CardStyle(new Color(ComicTheme.Paper, 0.95f));
        normal.BorderColor = edge;
        normal.SetBorderWidthAll(5);
        var hover = (StyleBoxFlat)normal.Duplicate();
        hover.BgColor = ComicTheme.Paper;
        var pressed = (StyleBoxFlat)normal.Duplicate();
        pressed.BgColor = new Color(ComicTheme.Paper, 0.8f);
        card.AddThemeStyleboxOverride("normal", normal);
        card.AddThemeStyleboxOverride("hover", hover);
        card.AddThemeStyleboxOverride("pressed", pressed);
        card.AddThemeStyleboxOverride("focus", normal);
        // Недоступная (нет золота/ячеек) карточка НЕ теряет фон (баг
        // владельца 19.12): disabled = normal + полноценный цвет текста.
        card.AddThemeStyleboxOverride("disabled", normal);
        card.AddThemeColorOverride("font_disabled_color", ComicTheme.Ink);

        var vbox = new VBoxContainer();
        vbox.SetAnchorsPreset(LayoutPreset.FullRect);
        vbox.AddThemeConstantOverride("separation", 5);
        vbox.OffsetLeft = 10; vbox.OffsetRight = -10;
        vbox.OffsetTop = 8; vbox.OffsetBottom = -8;
        card.AddChild(vbox);

        var art = ArtWindow(WeaponArt(config.WeaponId), new Vector2(220, 116), config.Symbol, light: true);
        vbox.AddChild(art);

        var tag = TagPill($"{DamageScaleName(config.DamageScale)} · {SlotNames[(int)config.Slot]}");
        tag.SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
        vbox.AddChild(tag);

        var name = new Label
        {
            Text = config.DisplayName,
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        name.AddThemeFontOverride("font", ComicTheme.Russo());
        name.AddThemeFontSizeOverride("font_size", 15);
        name.AddThemeColorOverride("font_color", ComicTheme.Ink);
        vbox.AddChild(name);

        var stats = WeaponStatLines(level);
        if (stats.Count > 6) stats = stats.GetRange(0, 6);
        var statLabel = new Label { Text = string.Join("\n", stats) };
        statLabel.AddThemeFontOverride("font", ComicTheme.Russo());
        statLabel.AddThemeFontSizeOverride("font_size", 12);
        statLabel.AddThemeColorOverride("font_color", new Color(ComicTheme.Ink, 0.85f));
        vbox.AddChild(statLabel);

        var bottom = new HBoxContainer();
        vbox.AddChild(bottom);
        var lvl = LevelBadge(levelNumber, grade);
        lvl.SizeFlagsHorizontal = SizeFlags.Expand | SizeFlags.ShrinkCenter;
        bottom.AddChild(lvl);
        var priceTag = PriceTag(price);
        priceTag.SizeFlagsHorizontal = SizeFlags.ShrinkEnd;
        bottom.AddChild(priceTag);
    }

    /// Строка эффекта предмета: бонус зелёным со «+», минус красным
    /// со «−» (без слова «дебафф», решение владельца 19.12).
    private static Label ItemEffectLine(ItemEffect effect)
    {
        float v = effect.Value;
        bool negative = v < 0f;
        float abs = Math.Abs(v);
        // Дробные статы хранятся долями (0.06 = 6 %) — аддитивные тоже.
        // Баг 20.12: аддитивные печатались сырым числом («+0,06 Урон, %»).
        bool percent = IsFractionStat(effect.Stat) || effect.Multiplicative;
        string valueText = percent ? $"{abs * 100f:0.##}" : $"{abs:0.##}";
        string name = StatName(effect.Stat);
        if (percent) name = name.Replace(", %", ""); // знак % ушёл в значение
        var l = new Label { Text = $"{(negative ? "−" : "+")}{valueText}{(percent ? " %" : "")} {name}" };
        l.AddThemeFontOverride("font", ComicTheme.Russo());
        l.AddThemeFontSizeOverride("font_size", 12);
        l.AddThemeColorOverride("font_color", negative ? ComicTheme.Debuff : ComicTheme.Buff);
        return l;
    }

    /// Дробные (процентные) статы: модификатор — доля единицы
    /// (0.06 = +6 %), а не плоское число как у здоровья/брони.
    private static bool IsFractionStat(StatType s) => s is
        StatType.Damage or StatType.Dodge or StatType.Lifesteal or
        StatType.ExperiencePercent or StatType.DurationPercent or
        StatType.RangePercent or StatType.ExplosionDamage or
        StatType.ExplosionRadius or StatType.CritChance or
        StatType.SpeedPercent;

    /// Наполнение карточки предмета: иконка, название, эффекты
    /// (зелёные/красные), рамка — ранг предмета.
    private static void FillItemCard(Button card, ItemConfig config, int priceOverride = -1)
    {
        card.Text = "";
        card.ClipContents = true;
        card.CustomMinimumSize = new Vector2(240, 310);
        var rarity = RarityColor(config.Rank);
        var normal = CardStyle(new Color(rarity, 0.18f));
        normal.BorderColor = rarity;
        normal.SetBorderWidthAll(5);
        var hover = (StyleBoxFlat)normal.Duplicate();
        hover.BgColor = new Color(rarity, 0.30f);
        var pressed = (StyleBoxFlat)normal.Duplicate();
        pressed.BgColor = new Color(rarity, 0.10f);
        card.AddThemeStyleboxOverride("normal", normal);
        card.AddThemeStyleboxOverride("hover", hover);
        card.AddThemeStyleboxOverride("pressed", pressed);
        card.AddThemeStyleboxOverride("focus", normal);
        // Как у оружия: без золота карточка сохраняет фон (баг 19.12).
        card.AddThemeStyleboxOverride("disabled", normal);
        card.AddThemeColorOverride("font_color", ComicTheme.Paper);
        card.AddThemeColorOverride("font_hover_color", ComicTheme.Paper);
        card.AddThemeColorOverride("font_pressed_color", ComicTheme.Paper);
        card.AddThemeColorOverride("font_disabled_color", new Color(ComicTheme.Paper, 0.55f));

        var vbox = new VBoxContainer();
        vbox.SetAnchorsPreset(LayoutPreset.FullRect);
        vbox.AddThemeConstantOverride("separation", 5);
        vbox.OffsetLeft = 10; vbox.OffsetRight = -10;
        vbox.OffsetTop = 8; vbox.OffsetBottom = -8;
        card.AddChild(vbox);

        // Иконка на всю ширину карточки (решение владельца 19.12).
        var icon = ArtWindow(ItemIcon(config.ItemId), new Vector2(220, 128), config.Symbol, light: false);
        vbox.AddChild(icon);

        var name = new Label
        {
            Text = config.DisplayName,
            HorizontalAlignment = HorizontalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.Word,
        };
        name.AddThemeFontOverride("font", ComicTheme.Russo());
        name.AddThemeFontSizeOverride("font_size", 15);
        name.AddThemeColorOverride("font_color", rarity.Lightened(0.30f));
        vbox.AddChild(name);

        foreach (var effect in config.Effects)
            vbox.AddChild(ItemEffectLine(effect));

        var spacer = new Control { SizeFlagsVertical = SizeFlags.Expand };
        vbox.AddChild(spacer);

        var bottom = new HBoxContainer();
        vbox.AddChild(bottom);
        var rank = new Label { Text = RankName(config.Rank) };
        rank.AddThemeFontOverride("font", ComicTheme.Russo());
        rank.AddThemeFontSizeOverride("font_size", 12);
        rank.AddThemeColorOverride("font_color", rarity);
        rank.SizeFlagsHorizontal = SizeFlags.Expand | SizeFlags.ShrinkCenter;
        bottom.AddChild(rank);
        var priceTag = PriceTag(priceOverride >= 0 ? priceOverride : config.Price);
        priceTag.SizeFlagsHorizontal = SizeFlags.ShrinkEnd;
        bottom.AddChild(priceTag);
    }

    /// Подсказка с характеристиками общего уровня 0…10.
    /// internal: переиспользует StartWeaponView.
    internal static string TooltipFor(WeaponConfig config, int levelNumber, int grade = 1)
    {
        if (config.BaseLevel == null && config.Levels.Count == 0)
            return config.DisplayName;
        var level = config.GetLevel(levelNumber, grade);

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
        var buyable = _data.CatalogFor(RunState.HeroIndex)
            .Where(c => c != null && FreeCellsOf(c.Slot) > 0).ToList();
        var rest = _data.CatalogFor(RunState.HeroIndex)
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
            if (weapon.Level >= weapon.MaxLevel) continue;
            _eligibleWeapons.Add(weapon);
        }

        _itemEntries.Clear();
        var lockedPreset = new List<ShowcaseCard>(_data.OfferCount);
        for (int i = 0; i < _data.OfferCount; i++) lockedPreset.Add(ShowcaseCard.Empty());
        var excludeLocked = new HashSet<int>();
        foreach (var (slotIndex, itemId) in RunState.LockedShowcase)
        {
            if (slotIndex < 0 || slotIndex >= lockedPreset.Count) continue;
            if (itemId.StartsWith("wpn:", StringComparison.Ordinal))
            {
                // Заблокированная карточка УРОВНЯ оружия: оружие ищется
                // среди экипированного (индекс в _eligibleWeapons).
                string weaponId = itemId["wpn:".Length..];
                int weaponIndex = _eligibleWeapons.FindIndex(w => w.Config.WeaponId == weaponId);
                if (weaponIndex < 0) continue; // оружие пропало (продано/гейт) — слот пустой
                lockedPreset[slotIndex] = ShowcaseCard.Weapon(weaponIndex);
                continue;
            }
            int catalogIndex = -1;
            for (int i = 0; i < _data.ItemCatalog.Count; i++)
                if (_data.ItemCatalog[i] != null && _data.ItemCatalog[i].ItemId == itemId)
                { catalogIndex = i; break; }
            if (catalogIndex < 0) continue;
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
            bought.SetLevel(0); // Price покупает боеспособную базу, не улучшение 1
            bought.InvestedGold = config.Price; // 2-8: продажа — 50 % вложений
            // force_readable_name: дубликат «Grom» получит «Grom2», а не
            // служебное «@Node3D@N» — иначе дубль терялся при переходе
            // на следующий уровень (захват не находил ноду по служебному имени).
            _gm.Player.AddChild(bought, forceReadableName: true);
            _gm.RefreshComboLoadout();
        }

        // Купленная карточка — слот грейд-апа (с описанием следующего).
        var entry = _weaponOffers.FirstOrDefault(o => o.Config == config);
        if (entry != null && bought != null) { entry.Config = null; entry.Bought = bought; }
        Rebuild();
    }

    /// Покупка обычного уровня экипированного оружия: цена по сегменту
    /// следующего уровня. Грейды не блокируют уровни 1–10. Карточка
    /// становится пустой до реролла (2-9), витрина НЕ переролливается.
    private void BuyWeaponLevel(AutoWeapon weapon, int slotIndex)
    {
        if (weapon == null || !GodotObject.IsInstanceValid(weapon)) return;
        if (weapon.Level >= weapon.MaxLevel) return;
        int price = ShopMath.WeaponLevelPrice(weapon.Level + 1, _data.LevelPrices);
        if (price <= 0 || RunState.Gold < price) return;

        RunState.Gold -= price;
        GameEvents.RaiseGoldChanged(RunState.Gold);
        weapon.Upgrade();
        weapon.InvestedGold += price; // 2-8: вложения для продажи 50 %

        RunState.LockedShowcase.Remove(slotIndex); // купленная карточка не locked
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
        RunState.SyncComboOrder(player.GetChildren().OfType<AutoWeapon>().Select(w => w.InstanceId));
        _gm.RefreshComboLoadout();

        // Карточки уровня проданного оружия больше нечего покупать —
        // очищаем их (пустые до реролла, 2-9). Без бесплатного реролла:
        // он — только за скупку всех 5 карточек.
        for (int i = 0; i < _showcase.Count; i++)
        {
            if (_showcase[i].IsWeapon && _showcase[i].WeaponIndex < _eligibleWeapons.Count
                && ReferenceEquals(_eligibleWeapons[_showcase[i].WeaponIndex], weapon))
                _showcase[i] = ShowcaseCard.Empty();
        }
        // Блокировки карточек проданного оружия больше ни на что не
        // указывают — снимаем (иначе слот молча пустует после реролла).
        string soldId = "wpn:" + weapon.Config.WeaponId;
        var staleLocks = RunState.LockedShowcase
            .Where(p => p.Value == soldId).Select(p => p.Key).ToList();
        foreach (var key in staleLocks) RunState.LockedShowcase.Remove(key);

        Rebuild();
    }

    /// Покупка грейд-апа: первый после уровня 5, второй после уровня 10
    /// и первого грейда. Цена всегда берётся из конфига конкретного оружия.
    private void BuyTierUp(AutoWeapon weapon)
    {
        if (weapon == null || !GodotObject.IsInstanceValid(weapon)) return;
        if (!weapon.GradeUpAvailable) return;
        int price = weapon.GradeUpPrice;
        if (RunState.Gold < price) return;

        RunState.Gold -= price;
        GameEvents.RaiseGoldChanged(RunState.Gold);

        if (!weapon.BuyGradeUp())
        {
            RunState.Gold += price; // состояние могло измениться между кликами
            GameEvents.RaiseGoldChanged(RunState.Gold);
            return;
        }
        weapon.InvestedGold += price;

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

    private void OnGoldChanged(int gold) => _goldLabel.Text = gold.ToString();
}
