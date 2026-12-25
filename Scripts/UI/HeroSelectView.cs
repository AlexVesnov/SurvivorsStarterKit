using Godot;
using SuperheroSurvivors.Core;

namespace SuperheroSurvivors.UI;

/// Экран выбора героя (мокап владельца 25.11, правки 26.11): параллелограммы
/// с двойной обводкой (SkewBanner/SkewButton/ComicParallelogram), сверху —
/// жёлтый баннер «ВЫБОР ГЕРОЯ»; слева — карточки героев (арт + имя + номер,
/// выбранная жёлтая); в центре — большой арт в бумажной рамке; справа —
/// красный баннер имени (имя строкой 1, роль строкой 2), панель статов
/// двумя колонками, панель специализаций (круглые иконки, эффекты зелёным
/// плюсами и красным минусами по строкам) и бумажная карточка описания.
/// Правые блоки не перекрывают центральный арт (рамка 590..1330, колонка
/// с 1360). HeroIndex/SpecializationIndex пишем в RunState, стат-эффект
/// применит GameManager.
public partial class HeroSelectView : Control
{
    private class HeroDef
    {
        public string Id, Name, Role, Desc, Art;
        public int[] Bars; // ОЗ, Броня, Реген, Скорость, Уклонение (0–10)
        public bool Playable;
    }

    private class CardRef
    {
        public ComicParallelogram Para;
        public Label Name, Num;
    }

    private static readonly HeroDef[] Heroes =
    {
        new()
        {
            Id = "oma", Name = "ONE-MAN ARMY", Role = "Сбалансированный боец",
            Desc = "Солдат будущего с арсеналом на все случаи. Умеет всё, " +
                   "не блещет ни в чём — кроме выживаемости.",
            Art = "res://Resources/UI/Art/hero_oma.jpg",
            Bars = new[] { 5, 4, 3, 5, 2 },
            Playable = true,
        },
        new()
        {
            Id = "tarantul", Name = "TARANTUL", Role = "Мастер уклонения",
            Desc = "Скользкий охотник. Высокий шанс уворота, контратаки, " +
                   "клинки и паутинные раскаты.",
            Art = "res://Resources/UI/Art/hero_tarantul.png",
            Bars = new[] { 4, 3, 4, 6, 9 },
            Playable = true,
        },
        new()
        {
            Id = "elementalist", Name = "THE ELEMENTALIST", Role = "Маг стихий",
            Desc = "Маг стихий в современном обличии. Огненные шары, ледяные " +
                   "сосульки, молнии и каменные кулаки — но тонкий, как стекло.",
            Art = "res://Resources/UI/Art/hero_elementalist.png",
            Bars = new[] { 3, 1, 2, 4, 3 },
            Playable = true,
        },
        new()
        {
            Id = "ricochet", Name = "RICOCHET", Role = "Провокатор",
            Desc = "Болтливый наёмник с исцелением. Смеётся над болью — " +
                   "а она и правда проходит.",
            Art = "res://Resources/UI/Art/hero_deadpool.jpg",
            Bars = new[] { 6, 2, 8, 5, 4 },
            Playable = true,
        },
    };

    private static readonly string[] BarNames = { "ОЗ", "БРОНЯ", "РЕГЕН", "СКОРОСТЬ", "УКЛОНЕНИЕ" };

    private int _selected;
    private int _spec = -1;
    private TextureRect _portrait;
    private Label _nameLabel, _roleLabel, _specNameLabel, _descLabel;
    private VBoxContainer _effectsBox;
    private PanelContainer _statsPanel;
    private ComicParallelogram _namePara, _fightPara;
    private Button _fight;
    private readonly System.Collections.Generic.List<Button> _cards = new();
    private readonly System.Collections.Generic.List<CardRef> _cardRefs = new();
    private readonly System.Collections.Generic.List<Button> _specIcons = new();
    private HBoxContainer _specRow;
    /// Текущий набор специализаций выбранного героя (пер-геройские
    /// наборы 16.12: свои спеки у всех четырёх героев, числа из
    /// документов/супергерои.xlsx).
    private HeroSpec.Spec[] _specs = HeroSpec.OneManArmy;

    public override void _Ready()
    {
        ComicTheme.FullRect(this);
        AddChild(ComicTheme.HalftoneBackground());

        // ── Шапка — жёлтый скошенный баннер ──
        var banner = ComicTheme.SkewBanner("ВЫБОР ГЕРОЯ", ComicTheme.Yellow,
            new Vector2(520, 74), 40, skew: 22f);
        banner.AnchorLeft = 0.5f; banner.AnchorRight = 0.5f;
        banner.AnchorTop = 0f; banner.AnchorBottom = 0f;
        banner.OffsetLeft = -260; banner.OffsetRight = 260;
        banner.OffsetTop = 22; banner.OffsetBottom = 96;
        AddChild(banner);

        BuildCards();
        BuildCenterFrame();
        BuildRightColumn();

        // ── Снизу: «ДАЛЕЕ» и «НАЗАД» (скошенные кнопки) ──
        // «ДАЛЕЕ» ведёт на экран сложности и стартового оружия (26.11),
        // а не сразу в забег — В БОЙ там.
        _fight = ComicTheme.SkewButton("ДАЛЕЕ", ComicTheme.Orange, 30,
            minWidth: 330, skew: 16f);
        _fightPara = _fight.GetChild<ComicParallelogram>(0);
        _fight.AnchorLeft = 0.5f; _fight.AnchorRight = 0.5f;
        _fight.AnchorTop = 1f; _fight.AnchorBottom = 1f;
        _fight.OffsetLeft = -350; _fight.OffsetRight = -20;
        _fight.OffsetTop = -108; _fight.OffsetBottom = -40;
        _fight.Pressed += OnFight;
        AddChild(_fight);

        var back = ComicTheme.SkewButton("НАЗАД", ComicTheme.Gray, 26,
            minWidth: 220, skew: 16f);
        back.AnchorLeft = 0.5f; back.AnchorRight = 0.5f;
        back.AnchorTop = 1f; back.AnchorBottom = 1f;
        back.OffsetLeft = 20; back.OffsetRight = 240;
        back.OffsetTop = -108; back.OffsetBottom = -40;
        back.Pressed += () => GetTree().ChangeSceneToFile("res://Scenes/main_menu.tscn");
        AddChild(back);

        Select(RunState.HeroPicked ? RunState.HeroIndex : 0);
        if (RunState.SpecializationIndex >= 0)
            SelectSpec(RunState.SpecializationIndex);
        else
            SelectSpec(0);
    }

    // ── Слева: карточки героев ────────────────────────────────────────────
    private void BuildCards()
    {
        var cards = new VBoxContainer();
        cards.AddThemeConstantOverride("separation", 16);
        cards.AnchorLeft = 0f; cards.AnchorRight = 0f;
        cards.AnchorTop = 0f; cards.AnchorBottom = 1f;
        cards.OffsetLeft = 40; cards.OffsetRight = 380;
        cards.OffsetTop = 126; cards.OffsetBottom = -126;
        AddChild(cards);

        for (int i = 0; i < Heroes.Length; i++)
        {
            int captured = i;
            var h = Heroes[i];
            var card = new Button { ClipText = true };
            card.CustomMinimumSize = new Vector2(0, 150);
            card.SizeFlagsVertical = SizeFlags.ExpandFill;
            card.AddThemeStyleboxOverride("normal", new StyleBoxEmpty());
            card.AddThemeStyleboxOverride("hover", new StyleBoxEmpty());
            card.AddThemeStyleboxOverride("pressed", new StyleBoxEmpty());
            card.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
            card.Pressed += () => Select(captured);

            var para = new ComicParallelogram { Skew = 12f };
            ComicTheme.FullRect(para);
            para.MouseFilter = MouseFilterEnum.Ignore;
            card.AddChild(para);

            var margins = new MarginContainer();
            margins.AddThemeConstantOverride("margin_left", 20);
            margins.AddThemeConstantOverride("margin_right", 16);
            margins.AddThemeConstantOverride("margin_top", 10);
            margins.AddThemeConstantOverride("margin_bottom", 10);
            margins.SetAnchorsPreset(LayoutPreset.FullRect);
            margins.MouseFilter = MouseFilterEnum.Ignore;
            card.AddChild(margins);

            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 12);
            row.MouseFilter = MouseFilterEnum.Ignore;
            margins.AddChild(row);

            var thumb = new TextureRect
            {
                Texture = GD.Load<Texture2D>(h.Art),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
                CustomMinimumSize = new Vector2(112, 0),
            };
            thumb.MouseFilter = MouseFilterEnum.Ignore;
            row.AddChild(thumb);

            var texts = new VBoxContainer();
            texts.MouseFilter = MouseFilterEnum.Ignore;
            row.AddChild(texts);

            var nm = new Label
            {
                Text = h.Name,
                AutowrapMode = TextServer.AutowrapMode.Word,
                CustomMinimumSize = new Vector2(170, 0),
            };
            nm.AddThemeFontOverride("font", ComicTheme.Russo());
            nm.AddThemeFontSizeOverride("font_size", 18);
            texts.AddChild(nm);

            var spacer = new Control { SizeFlagsVertical = SizeFlags.ExpandFill };
            spacer.MouseFilter = MouseFilterEnum.Ignore;
            texts.AddChild(spacer);

            var num = new Label { Text = $"#{i + 1}" };
            num.AddThemeFontOverride("font", ComicTheme.Russo());
            num.AddThemeFontSizeOverride("font_size", 30);
            texts.AddChild(num);

            cards.AddChild(card);
            _cards.Add(card);
            _cardRefs.Add(new CardRef { Para = para, Name = nm, Num = num });
        }
    }

    // ── Центр: большой арт в бумажной рамке ──────────────────────────────
    private void BuildCenterFrame()
    {
        var frame = new PanelContainer();
        frame.AddThemeStyleboxOverride("panel",
            ComicTheme.PanelBox(ComicTheme.Paper, border: 8, skew: 0));
        // Левый якорь — ближе к колонке карточек (зазор 20 px), справа до
        // колонки блоков ~55 px.
        frame.AnchorLeft = 0f; frame.AnchorRight = 0f;
        frame.AnchorTop = 0f; frame.AnchorBottom = 1f;
        frame.OffsetLeft = 400; frame.OffsetRight = 1300;
        frame.OffsetTop = 126; frame.OffsetBottom = -126;
        AddChild(frame);

        var frameMargin = new MarginContainer();
        frameMargin.AddThemeConstantOverride("margin_left", 12);
        frameMargin.AddThemeConstantOverride("margin_right", 12);
        frameMargin.AddThemeConstantOverride("margin_top", 12);
        frameMargin.AddThemeConstantOverride("margin_bottom", 12);
        frame.AddChild(frameMargin);

        _portrait = new TextureRect
        {
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            // Покрываем рамку целиком — пустой бумаги не остаётся.
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
        };
        frameMargin.AddChild(_portrait);
    }

    // ── Справа: имя, статы, специализация, описание ──────────────────────
    private void BuildRightColumn()
    {
        var right = new VBoxContainer();
        right.AddThemeConstantOverride("separation", 14);
        right.AnchorLeft = 1f; right.AnchorRight = 1f;
        right.AnchorTop = 0f; right.AnchorBottom = 1f;
        // Ближе к центральному изображению (зазор 30 px), правый край с
        // полем 60 px — с запасом от обрезки (26.11).
        right.OffsetLeft = -590; right.OffsetRight = -60;
        right.OffsetTop = 126; right.OffsetBottom = -126;
        AddChild(right);

        // Красный скошенный баннер имени: строка 1 — имя, строка 2 — роль.
        var nameWrap = new Control { CustomMinimumSize = new Vector2(0, 88) };
        _namePara = new ComicParallelogram { Fill = ComicTheme.Red, Skew = 14f };
        ComicTheme.FullRect(_namePara);
        _namePara.MouseFilter = MouseFilterEnum.Ignore;
        nameWrap.AddChild(_namePara);
        var nameBox = new VBoxContainer();
        nameBox.SetAnchorsPreset(LayoutPreset.FullRect);
        nameBox.Alignment = BoxContainer.AlignmentMode.Center;
        nameBox.AddThemeConstantOverride("separation", 2);
        nameBox.MouseFilter = MouseFilterEnum.Ignore;
        nameWrap.AddChild(nameBox);
        _nameLabel = new Label
        {
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        _nameLabel.AddThemeFontOverride("font", ComicTheme.Russo());
        _nameLabel.AddThemeFontSizeOverride("font_size", 30);
        _nameLabel.AddThemeColorOverride("font_color", ComicTheme.Ink);
        nameBox.AddChild(_nameLabel);
        _roleLabel = new Label
        {
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        _roleLabel.AddThemeFontOverride("font", ComicTheme.Russo());
        _roleLabel.AddThemeFontSizeOverride("font_size", 18);
        _roleLabel.AddThemeColorOverride("font_color", ComicTheme.Ink);
        nameBox.AddChild(_roleLabel);
        right.AddChild(nameWrap);

        // Панель статов двумя колонками (прямоугольная, как в мокапе).
        _statsPanel = BuildStatsPanel();
        right.AddChild(_statsPanel);

        // Панель специализации — скошенная, эффекты зелёным/красным.
        right.AddChild(BuildSpecPanel());

        // Описание — бумажная карточка внизу.
        var descPanel = new PanelContainer
        {
            CustomMinimumSize = new Vector2(0, 140),
        };
        descPanel.AddThemeStyleboxOverride("panel",
            ComicTheme.PanelBox(ComicTheme.Paper, border: 5, skew: 0));
        var descMargin = new MarginContainer();
        descMargin.AddThemeConstantOverride("margin_left", 16);
        descMargin.AddThemeConstantOverride("margin_right", 16);
        descMargin.AddThemeConstantOverride("margin_top", 12);
        descMargin.AddThemeConstantOverride("margin_bottom", 12);
        descPanel.AddChild(descMargin);
        var descLabel = ComicTheme.Body("", 16, ComicTheme.Ink);
        descLabel.VerticalAlignment = VerticalAlignment.Center;
        _descLabel = descLabel;
        descMargin.AddChild(descLabel);
        right.AddChild(descPanel);
    }

    private PanelContainer BuildStatsPanel()
    {
        var panel = new PanelContainer();
        panel.AddThemeStyleboxOverride("panel",
            ComicTheme.PanelBox(ComicTheme.DarkPanel, border: 4, skew: 0));
        var margins = new MarginContainer();
        margins.AddThemeConstantOverride("margin_left", 14);
        margins.AddThemeConstantOverride("margin_right", 14);
        margins.AddThemeConstantOverride("margin_top", 12);
        margins.AddThemeConstantOverride("margin_bottom", 12);
        panel.AddChild(margins);

        var cols = new HBoxContainer();
        cols.AddThemeConstantOverride("separation", 22);
        margins.AddChild(cols);

        // Левая колонка: ОЗ, БРОНЯ, РЕГЕН; правая: СКОРОСТЬ, УКЛОНЕНИЕ.
        // Компактные строки, чтобы минимальная ширина панели (~500 px)
        // не раздвигала колонку за край экрана (26.11 — было обрезано).
        var leftCol = new VBoxContainer();
        leftCol.AddThemeConstantOverride("separation", 8);
        var rightCol = new VBoxContainer();
        rightCol.AddThemeConstantOverride("separation", 8);
        cols.AddChild(leftCol);
        cols.AddChild(rightCol);

        for (int i = 0; i < BarNames.Length; i++)
        {
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 3);
            // Подпись не уже текста («УКЛОНЕНИЕ» на 15 px ≈ 95 px).
            var label = new Label { Text = BarNames[i], CustomMinimumSize = new Vector2(96, 0) };
            label.AddThemeFontOverride("font", ComicTheme.Russo());
            label.AddThemeFontSizeOverride("font_size", 15);
            label.AddThemeColorOverride("font_color", ComicTheme.Paper);
            row.AddChild(label);
            int filled = Heroes[_selected].Bars[i];
            for (int seg = 0; seg < 10; seg++)
            {
                var cell = new ColorRect
                {
                    Color = seg < filled ? ComicTheme.Yellow : new Color(0.3f, 0.31f, 0.37f),
                    CustomMinimumSize = new Vector2(11, 16),
                };
                row.AddChild(cell);
            }
            (i < 3 ? leftCol : rightCol).AddChild(row);
        }

        return panel;
    }

    private Control BuildSpecPanel()
    {
        var wrap = new Control();
        wrap.SizeFlagsVertical = SizeFlags.ExpandFill;
        wrap.CustomMinimumSize = new Vector2(0, 260);
        var para = new ComicParallelogram
        {
            Fill = ComicTheme.DarkPanel,
            Skew = 10f,
            OuterBorder = 5f,
        };
        ComicTheme.FullRect(para);
        para.MouseFilter = MouseFilterEnum.Ignore;
        wrap.AddChild(para);

        var margins = new MarginContainer();
        margins.AddThemeConstantOverride("margin_left", 20);
        margins.AddThemeConstantOverride("margin_right", 20);
        margins.AddThemeConstantOverride("margin_top", 14);
        margins.AddThemeConstantOverride("margin_bottom", 14);
        margins.SetAnchorsPreset(LayoutPreset.FullRect);
        margins.MouseFilter = MouseFilterEnum.Ignore;
        wrap.AddChild(margins);

        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 10);
        margins.AddChild(box);

        box.AddChild(ComicTheme.Section("СПЕЦИАЛИЗАЦИЯ", 22));

        _specRow = new HBoxContainer();
        _specRow.AddThemeConstantOverride("separation", 18);
        _specRow.Alignment = BoxContainer.AlignmentMode.Center;
        box.AddChild(_specRow);

        _specNameLabel = new Label
        {
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        _specNameLabel.AddThemeFontOverride("font", ComicTheme.Russo());
        _specNameLabel.AddThemeFontSizeOverride("font_size", 24);
        _specNameLabel.AddThemeColorOverride("font_color", ComicTheme.Yellow);
        box.AddChild(_specNameLabel);

        // Эффекты: плюсы зелёным, минусы красным, по строкам (26.11).
        var effectsScroll = new ScrollContainer
        {
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            SizeFlagsVertical = SizeFlags.ExpandFill,
        };
        box.AddChild(effectsScroll);
        _effectsBox = new VBoxContainer();
        _effectsBox.AddThemeConstantOverride("separation", 4);
        _effectsBox.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        effectsScroll.AddChild(_effectsBox);

        return wrap;
    }

    private static StyleBoxFlat CircleStyle(Color fill)
    {
        var s = new StyleBoxFlat
        {
            BgColor = fill,
            BorderColor = ComicTheme.Ink,
            CornerRadiusTopLeft = 32,
            CornerRadiusTopRight = 32,
            CornerRadiusBottomRight = 32,
            CornerRadiusBottomLeft = 32,
            CornerDetail = 12,
            ShadowColor = new Color(0, 0, 0, 0.35f),
            ShadowSize = 3,
        };
        s.SetBorderWidthAll(3);
        return s;
    }

    /// Пересобрать круглые иконки специализаций под выбранного героя
    /// (пер-геройские наборы, 15.12). Зовётся из Select.
    private void RebuildSpecs()
    {
        _specs = HeroSpec.For(_selected);
        foreach (var child in _specRow.GetChildren())
        {
            _specRow.RemoveChild(child);
            child.QueueFree();
        }
        _specIcons.Clear();
        for (int i = 0; i < _specs.Length; i++)
        {
            int captured = i;
            var sp = _specs[i];
            var b = new Button { Text = sp.Icon, ClipText = true };
            b.CustomMinimumSize = new Vector2(64, 64);
            b.AddThemeFontOverride("font", ComicTheme.Russo());
            b.AddThemeFontSizeOverride("font_size", 30);
            b.AddThemeStyleboxOverride("normal", CircleStyle(new Color(0.45f, 0.46f, 0.52f)));
            b.AddThemeStyleboxOverride("hover", CircleStyle(new Color(0.6f, 0.61f, 0.66f)));
            b.AddThemeStyleboxOverride("pressed", CircleStyle(new Color(0.35f, 0.36f, 0.4f)));
            b.AddThemeColorOverride("font_color", ComicTheme.Paper);
            b.TooltipText = sp.Name;
            b.Pressed += () => SelectSpec(captured);
            _specRow.AddChild(b);
            _specIcons.Add(b);
        }
        SelectSpec(Mathf.Clamp(_spec, 0, _specs.Length - 1));
    }

    private void Select(int index)
    {
        if (index < 0 || index >= Heroes.Length) return;
        _selected = index;
        for (int i = 0; i < _cardRefs.Count; i++)
        {
            bool sel = i == _selected;
            _cardRefs[i].Para.Fill = sel ? ComicTheme.Yellow : new Color(0.24f, 0.25f, 0.33f);
            var textColor = sel ? ComicTheme.Ink : ComicTheme.Paper;
            _cardRefs[i].Name.AddThemeColorOverride("font_color", textColor);
            _cardRefs[i].Num.AddThemeColorOverride("font_color", textColor);
        }
        Refresh();
        RebuildSpecs();
    }

    private void SelectSpec(int index)
    {
        _spec = index;
        for (int i = 0; i < _specIcons.Count; i++)
        {
            var fill = i == _spec ? ComicTheme.Yellow : new Color(0.45f, 0.46f, 0.52f);
            _specIcons[i].AddThemeStyleboxOverride("normal", CircleStyle(fill));
        }
        var sp = _specs[Mathf.Clamp(index, 0, _specs.Length - 1)];
        _specNameLabel.Text = sp.Name.ToUpper();

        foreach (var child in _effectsBox.GetChildren())
        {
            _effectsBox.RemoveChild(child);
            child.QueueFree();
        }
        foreach (var line in FormatSpecEffects(sp))
        {
            var label = ComicTheme.Body(line.text, 16, line.positive ? ComicTheme.Buff : ComicTheme.Debuff);
            _effectsBox.AddChild(label);
        }
    }

    /// Модификаторы специализации → строки «+N броня» / «−10 % скорость…».
    private static System.Collections.Generic.IEnumerable<(string text, bool positive)>
        FormatSpecEffects(HeroSpec.Spec sp)
    {
        foreach (var (stat, add, mul) in sp.Mods)
        {
            // Процентные статы хранятся дробью (0.10 = +10 %).
            bool percent = IsPercentStat(stat);
            if (add != 0)
            {
                if (percent)
                    yield return ((add > 0 ? "+" : "−") +
                        $"{Mathf.Abs(Mathf.RoundToInt(add * 100f))} % {StatName(stat)}", add > 0);
                else
                    yield return ((add > 0 ? "+" : "−") +
                        $"{Mathf.Abs(Mathf.RoundToInt(add))} {StatName(stat)}", add > 0);
            }
            if (mul != 1f)
            {
                int pct = Mathf.RoundToInt((mul - 1f) * 100f);
                if (pct == 0) continue;
                yield return ((pct > 0 ? "+" : "−") +
                    $"{Mathf.Abs(pct)} % {StatName(stat)}", pct > 0);
            }
        }
    }

    private static bool IsPercentStat(StatType s) => s is
        StatType.Damage or StatType.Dodge or StatType.Lifesteal or
        StatType.ExperiencePercent or StatType.DurationPercent or
        StatType.RangePercent or StatType.ExplosionDamage or
        StatType.ExplosionRadius or StatType.CritChance;

    private static string StatName(StatType s) => s switch
    {
        StatType.Armor => "броня",
        StatType.MaxHealth => "здоровье",
        StatType.Dodge => "уклонение",
        StatType.ExplosionDamage => "взрывной урон",
        StatType.ExplosionRadius => "радиус взрыва",
        StatType.MoveSpeed or StatType.SpeedPercent => "скорость передвижения",
        StatType.Damage => "весь урон",
        StatType.MeleeDamage => "ближний урон",
        StatType.RangedDamage => "дальний урон",
        StatType.ElementalDamage => "стихийный урон",
        StatType.CommandDamage => "командование",
        StatType.AttackSpeed => "скорость атаки",
        StatType.HealthRegen => "регенерация",
        StatType.RangePercent => "дальность атаки",
        StatType.CritChance => "шанс крита",
        StatType.CritMultiplier => "крит. урон",
        StatType.ExperiencePercent => "опыт",
        StatType.PickupRadius => "дальность сбора",
        StatType.DurationPercent => "длительность эффектов",
        StatType.PierceBonus => "пробивание",
        _ => s.ToString(),
    };

    private void Refresh()
    {
        var h = Heroes[_selected];
        _portrait.Texture = GD.Load<Texture2D>(h.Art);
        _nameLabel.Text = h.Name;
        _roleLabel.Text = h.Role;
        _descLabel.Text = h.Desc;
        RefreshBars();

        bool playable = h.Playable;
        _fight.Disabled = !playable;
        _fightPara.Fill = playable ? ComicTheme.Orange : ComicTheme.Gray;
        _fight.GetChild<Label>(1).Text = playable ? "ДАЛЕЕ" : "СКОРО 🔒";
        // Красный баннер имени чуть приглушаем для неиграбельных.
        _namePara.Fill = playable ? ComicTheme.Red : new Color(0.55f, 0.3f, 0.3f);
    }

    private void RefreshBars()
    {
        if (_statsPanel == null) return;
        var cols = _statsPanel.GetChild(0).GetChild(0) as HBoxContainer;
        if (cols == null) return;
        int idx = 0;
        foreach (var col in cols.GetChildren())
        {
            foreach (var row in (col as VBoxContainer).GetChildren())
            {
                var cells = (row as HBoxContainer).GetChildren();
                int filled = Heroes[_selected].Bars[idx];
                for (int seg = 0; seg < 10; seg++)
                {
                    (cells[seg + 1] as ColorRect).Color =
                        seg < filled ? ComicTheme.Yellow : new Color(0.3f, 0.31f, 0.37f);
                }
                idx++;
            }
        }
    }

    private void OnFight()
    {
        if (!Heroes[_selected].Playable) return;
        RunState.HeroIndex = _selected;
        RunState.SpecializationIndex = _spec;
        RunState.HeroPicked = true;
        // Дальше — экран сложности и стартового оружия (до загрузки арены).
        GetTree().ChangeSceneToFile("res://Scenes/start_weapon.tscn");
    }
}
