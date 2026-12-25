using Godot;
using System.Linq;
using SuperheroSurvivors.Combat;
using SuperheroSurvivors.Core;
using SuperheroSurvivors.Enemies;

namespace SuperheroSurvivors.UI;

/// Экран «СЛОЖНОСТЬ И СТАРТОВОЕ ОРУЖИЕ» (правки владельца 26.11): идёт
/// ПОСЛЕ выбора героя и ДО загрузки арены (отдельная сцена start_weapon.tscn)
/// — арена на фоне не пробивается. Слева — 5 уровней сложности: выбранная
/// строка раскрывается по высоте и в несколько строк показывает, что эта
/// сложность меняет (множители HP/урона, эскалация — из ScalingModel).
/// Справа — карточки ручного оружия, как в магазине (мокап 26.11):
/// бумажная карта, ART-блок со значком, имя, статы 1-го уровня, примечание,
/// бейдж «ВЫБРАНО»; рамка выбранной жёлтая. Снизу — «НАЗАД» (к выбору
/// героя) и «В БОЙ!» (грузит арену). Выбор пишется в RunState — GameManager
/// применяет его в ResolveHud: сложность — в модель, оружие — первой руке.
/// Весь UI — параллелограммы с двойной обводкой (ComicParallelogram).
public partial class StartWeaponView : Control
{
    /// Пять уровней сложности (диздок 6.1): индекс = DifficultyIndex.
    private static readonly string[] DifficultyNames =
        { "НОВИЧОК", "ОПЫТНЫЙ", "ВЕТЕРАН", "ЭЛИТА", "ЛЕГЕНДА" };
    /// Флейвор-подпись к сложности (дополняет числа из ScalingModel).
    private static readonly string[] DifficultyHints =
    {
        "Мягкий старт: орда слабая, времени на сборку билда много.",
        "Стандартный баланс — как задумано.",
        "Орды появляются раньше, эскалация запускается на уровне.",
        "Элиты чаще и жёстче, награды щедрее.",
        "Предел выживания: всё сразу, пощады нет.",
    };

    private const float RowCollapsed = 84f;   // свёрнутая строка сложности
    private const float RowExpanded = 224f;   // раскрытая (с описанием)

    private class DiffRow
    {
        public Button Wrap;
        public ComicParallelogram Para;
        public Label Name, Glance;
        public VBoxContainer Desc; // виден только у выбранной строки
    }

    private class WeaponCard
    {
        public Button Wrap;
        public PanelContainer Frame; // бумажная карточка: рамка = состояние
        public Control Badge;        // «ВЫБРАНО» — только у выбранной
    }

    private GameManager _gm;
    private ScalingModel _model;
    private WeaponConfig _selectedWeapon;
    private readonly System.Collections.Generic.List<DiffRow> _diffRows = new();
    private readonly System.Collections.Generic.List<WeaponCard> _weaponCards = new();
    private readonly System.Collections.Generic.List<WeaponConfig> _handWeapons = new();

    public override void _Ready()
    {
        ComicTheme.FullRect(this);
        AddChild(ComicTheme.HalftoneBackground());

        _gm = GameManager.Instance;
        if (_gm?.Shop == null) { GetTree().ChangeSceneToFile("res://Scenes/main_menu.tscn"); return; }
        _model = _gm.Scaling;

        BuildUi();
    }

    private void BuildUi()
    {
        // ── Шапка — жёлтый скошенный баннер по центру ──
        var banner = ComicTheme.SkewBanner("СЛОЖНОСТЬ И СТАРТОВОЕ ОРУЖИЕ",
            ComicTheme.Yellow, new Vector2(900, 74), 36, skew: 22f);
        banner.AnchorLeft = 0.5f; banner.AnchorRight = 0.5f;
        banner.AnchorTop = 0f; banner.AnchorBottom = 0f;
        banner.OffsetLeft = -450; banner.OffsetRight = 450;
        banner.OffsetTop = 22; banner.OffsetBottom = 96;
        AddChild(banner);

        // ── Левая колонка: сложность ──
        var left = new VBoxContainer();
        left.AddThemeConstantOverride("separation", 12);
        left.AnchorLeft = 0f; left.AnchorRight = 0f;
        left.AnchorTop = 0f; left.AnchorBottom = 1f;
        left.OffsetLeft = 40; left.OffsetRight = 600;
        left.OffsetTop = 126; left.OffsetBottom = -150;
        AddChild(left);

        var diffBannerCenter = new CenterContainer();
        diffBannerCenter.AddChild(ComicTheme.SkewBanner("СЛОЖНОСТЬ",
            ComicTheme.Blue, new Vector2(400, 64), 30, skew: 18f));
        left.AddChild(diffBannerCenter);

        var rows = new VBoxContainer();
        rows.AddThemeConstantOverride("separation", 10);
        rows.SizeFlagsVertical = SizeFlags.ExpandFill;
        left.AddChild(rows);
        BuildDifficultyRows(rows);

        // ── Правая колонка: стартовое оружие ──
        var right = new VBoxContainer();
        right.AddThemeConstantOverride("separation", 12);
        right.AnchorLeft = 0f; right.AnchorRight = 0f;
        right.AnchorTop = 0f; right.AnchorBottom = 1f;
        right.OffsetLeft = 640; right.OffsetRight = 1880;
        right.OffsetTop = 126; right.OffsetBottom = -150;
        AddChild(right);

        var wBannerCenter = new CenterContainer();
        wBannerCenter.AddChild(ComicTheme.SkewBanner("СТАРТОВОЕ ОРУЖИЕ",
            ComicTheme.Orange, new Vector2(480, 64), 30, skew: 18f));
        right.AddChild(wBannerCenter);

        // Сетка карточек 2×3 — компактные карточки в пропорциях магазина.
        var grid = new VBoxContainer();
        grid.AddThemeConstantOverride("separation", 10);
        grid.SizeFlagsVertical = SizeFlags.ExpandFill;
        right.AddChild(grid);
        BuildWeaponCards(grid);

        // ── Снизу: «НАЗАД» и «В БОЙ!» (как на экране выбора героя) ──
        var fight = ComicTheme.SkewButton("В БОЙ!", ComicTheme.Orange, 30,
            minWidth: 330, skew: 16f);
        fight.AnchorLeft = 0.5f; fight.AnchorRight = 0.5f;
        fight.AnchorTop = 1f; fight.AnchorBottom = 1f;
        fight.OffsetLeft = -350; fight.OffsetRight = -20;
        fight.OffsetTop = -108; fight.OffsetBottom = -40;
        fight.Pressed += OnFight;
        AddChild(fight);

        var back = ComicTheme.SkewButton("НАЗАД", ComicTheme.Gray, 26,
            minWidth: 220, skew: 16f);
        back.AnchorLeft = 0.5f; back.AnchorRight = 0.5f;
        back.AnchorTop = 1f; back.AnchorBottom = 1f;
        back.OffsetLeft = 20; back.OffsetRight = 240;
        back.OffsetTop = -108; back.OffsetBottom = -40;
        back.Pressed += () => GetTree().ChangeSceneToFile("res://Scenes/hero_select.tscn");
        AddChild(back);

        RefreshDifficulty();
        RefreshWeapons();
    }

    // ── Сложность ────────────────────────────────────────────────────────

    private void BuildDifficultyRows(VBoxContainer rows)
    {
        int count = (int)System.Math.Min(DifficultyNames.Length,
            _model?.EnrageStartSecByDifficulty.Count ?? 0);
        for (int i = 0; i < count; i++)
        {
            int captured = i;
            var wrap = new Button { ClipText = true };
            wrap.CustomMinimumSize = new Vector2(0, RowCollapsed);
            wrap.SizeFlagsVertical = SizeFlags.ExpandFill;
            wrap.AddThemeStyleboxOverride("normal", new StyleBoxEmpty());
            wrap.AddThemeStyleboxOverride("hover", new StyleBoxEmpty());
            wrap.AddThemeStyleboxOverride("pressed", new StyleBoxEmpty());
            wrap.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
            wrap.Pressed += () => ChooseDifficulty(captured);

            var para = new ComicParallelogram { Skew = 12f };
            ComicTheme.FullRect(para);
            para.MouseFilter = MouseFilterEnum.Ignore;
            wrap.AddChild(para);

            var margins = new MarginContainer();
            margins.AddThemeConstantOverride("margin_left", 24);
            margins.AddThemeConstantOverride("margin_right", 24);
            margins.AddThemeConstantOverride("margin_top", 10);
            margins.AddThemeConstantOverride("margin_bottom", 10);
            margins.SetAnchorsPreset(LayoutPreset.FullRect);
            margins.MouseFilter = MouseFilterEnum.Ignore;
            wrap.AddChild(margins);

            var box = new VBoxContainer();
            box.AddThemeConstantOverride("separation", 6);
            box.MouseFilter = MouseFilterEnum.Ignore;
            margins.AddChild(box);

            var head = new HBoxContainer();
            head.AddThemeConstantOverride("separation", 14);
            head.MouseFilter = MouseFilterEnum.Ignore;
            box.AddChild(head);

            var name = new Label { Text = DifficultyNames[i] };
            name.AddThemeFontOverride("font", ComicTheme.Russo());
            name.AddThemeFontSizeOverride("font_size", 24);
            name.AddThemeColorOverride("font_color", ComicTheme.Paper);
            head.AddChild(name);

            var spacer = new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            spacer.MouseFilter = MouseFilterEnum.Ignore;
            head.AddChild(spacer);

            var glance = new Label { Text = $"×{HpMult(i):0.##}" };
            glance.AddThemeFontOverride("font", ComicTheme.Russo());
            glance.AddThemeFontSizeOverride("font_size", 18);
            glance.AddThemeColorOverride("font_color", new Color(0.75f, 0.76f, 0.82f));
            head.AddChild(glance);

            // Описание — только у раскрытой строки.
            var desc = new VBoxContainer();
            desc.AddThemeConstantOverride("separation", 3);
            desc.MouseFilter = MouseFilterEnum.Ignore;
            box.AddChild(desc);
            foreach (var line in DescribeDifficulty(i))
            {
                var l = ComicTheme.Body(line, 15,
                    line == DifficultyHints[i] ? new Color(0.8f, 0.85f, 0.95f) : ComicTheme.Paper);
                desc.AddChild(l);
            }

            rows.AddChild(wrap);
            _diffRows.Add(new DiffRow { Wrap = wrap, Para = para, Name = name, Glance = glance, Desc = desc });
        }
    }

    /// Что меняет сложность — из ScalingModel: множители HP/урона,
    /// старт эскалации (0 = без неё), плюс флейвор-строка.
    private System.Collections.Generic.IEnumerable<string> DescribeDifficulty(int i)
    {
        yield return $"HP врагов ×{HpMult(i):0.##} · урон врагов ×{DmgMult(i):0.##}";
        float start = EnrageStart(i);
        if (start <= 0f)
            yield return "Без эскалации — орда не разгоняется.";
        else
            yield return $"Эскалация с {Mathf.FloorToInt(start / 60f)}:{Mathf.FloorToInt(start % 60f):00} " +
                       "— орда ускоряется, появляются разносчики.";
        yield return DifficultyHints[i];
    }

    private float HpMult(int i) => At(_model?.DifficultyHpMultipliers, i, 1f);
    private float DmgMult(int i) => At(_model?.DifficultyDamageMultipliers, i, 1f);
    private float EnrageStart(int i) => At(_model?.EnrageStartSecByDifficulty, i, 0f);

    private static float At(Godot.Collections.Array<float> arr, int i, float fallback)
        => arr != null && i >= 0 && i < arr.Count ? arr[i] : fallback;

    private void ChooseDifficulty(int index)
    {
        if (index < 0 || index >= DifficultyNames.Length) return;
        RunState.DifficultyIndex = index;
        RefreshDifficulty();
    }

    private void RefreshDifficulty()
    {
        int sel = RunState.DifficultyIndex;
        for (int i = 0; i < _diffRows.Count; i++)
        {
            bool selected = i == sel;
            var row = _diffRows[i];
            // Раскрытие выбранной строки: контейнер перестраивает высоты.
            row.Wrap.CustomMinimumSize = new Vector2(0, selected ? RowExpanded : RowCollapsed);
            row.Para.Fill = selected ? ComicTheme.Blue : new Color(0.24f, 0.25f, 0.33f);
            row.Para.OuterBorder = selected ? 6f : 5f;
            row.Name.AddThemeColorOverride("font_color",
                selected ? ComicTheme.Ink : ComicTheme.Paper);
            row.Glance.Visible = !selected;
            row.Desc.Visible = selected;
        }
    }

    // ── Стартовое оружие ─────────────────────────────────────────────────

    /// Карточки — как в магазине (мокап «Магазин», 26.11): сетка 2×3
    /// компактных бумажных карт с двойной рамкой (толстая внешняя + тонкая
    /// внутренняя), ART-блок со значком в цвете оружия, имя, подпись
    /// «стиль · тип», строки статов и бейдж «ВЫБРАНО». Рамка выбранной —
    /// жёлтая (как цветные рамки редкости в магазине).
    private const int CardColumns = 3;
    /// Число колонок по размеру каталога: у Рикошета 12 ручных оружий —
    /// четыре колонки вместо трёх, иначе сетка не влезает по высоте.
    private int ColumnsFor(int count) => count > 6 ? 4 : CardColumns;

    private void BuildWeaponCards(VBoxContainer grid)
    {
        _handWeapons.Clear();
        foreach (var config in _gm.Shop.CatalogFor(RunState.HeroIndex))
            if (config != null && config.Slot == WeaponSlot.Hand)
                _handWeapons.Add(config);
        if (_handWeapons.Count == 0) return;
        int columns = ColumnsFor(_handWeapons.Count);

        // Восстанавливаем прошлый выбор, иначе — первое ручное.
        _selectedWeapon = _handWeapons.FirstOrDefault(c => c.WeaponId == RunState.StartWeaponId)
                          ?? _handWeapons[0];

        HBoxContainer row = null;
        for (int i = 0; i < _handWeapons.Count; i++)
        {
            if (i % columns == 0)
            {
                row = new HBoxContainer();
                row.AddThemeConstantOverride("separation", 12);
                row.SizeFlagsVertical = SizeFlags.ExpandFill;
                grid.AddChild(row);
            }
            row.AddChild(BuildWeaponCard(_handWeapons[i]));
        }
    }

    private Control BuildWeaponCard(WeaponConfig config)
    {
        var captured = config;
        var wrap = new Button { ClipText = true };
        wrap.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        wrap.SizeFlagsVertical = SizeFlags.ExpandFill;
        wrap.AddThemeStyleboxOverride("normal", new StyleBoxEmpty());
        wrap.AddThemeStyleboxOverride("hover", new StyleBoxEmpty());
        wrap.AddThemeStyleboxOverride("pressed", new StyleBoxEmpty());
        wrap.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
        wrap.Pressed += () => SelectWeapon(captured);

        // Внешняя рамка (состояние) → отступ → тонкая внутренняя рамка.
        var frame = new PanelContainer();
        ComicTheme.FullRect(frame);
        frame.MouseFilter = MouseFilterEnum.Ignore;
        wrap.AddChild(frame);

        var outerGap = new MarginContainer();
        outerGap.AddThemeConstantOverride("margin_left", 6);
        outerGap.AddThemeConstantOverride("margin_right", 6);
        outerGap.AddThemeConstantOverride("margin_top", 6);
        outerGap.AddThemeConstantOverride("margin_bottom", 6);
        frame.AddChild(outerGap);

        var inner = new PanelContainer();
        inner.AddThemeStyleboxOverride("panel", InnerFrameStyle());
        inner.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        inner.SizeFlagsVertical = SizeFlags.ExpandFill;
        outerGap.AddChild(inner);

        var margins = new MarginContainer();
        margins.AddThemeConstantOverride("margin_left", 12);
        margins.AddThemeConstantOverride("margin_right", 12);
        margins.AddThemeConstantOverride("margin_top", 10);
        margins.AddThemeConstantOverride("margin_bottom", 10);
        inner.AddChild(margins);

        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 5);
        box.MouseFilter = MouseFilterEnum.Ignore;
        margins.AddChild(box);

        // ART-блок: рендер 3D-модели оружия (UI/WeaponArt); фолбэк — значок
        // в акцентном цвете оружия (Tint), если рендера ещё нет.
        var art = new PanelContainer { CustomMinimumSize = new Vector2(0, 104), ClipContents = true };
        art.AddThemeStyleboxOverride("panel", ArtBoxStyle());
        var artTex = ShopView.WeaponArt(config.WeaponId);
        if (artTex != null)
        {
            var tr = new TextureRect
            {
                Texture = artTex,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspect,
            };
            tr.SetAnchorsPreset(LayoutPreset.FullRect);
            tr.OffsetLeft = 6; tr.OffsetRight = -6; tr.OffsetTop = 6; tr.OffsetBottom = -6;
            art.AddChild(tr);
        }
        else
        {
            var artCenter = new CenterContainer();
            art.AddChild(artCenter);
            var sym = new Label
            {
                Text = config.Symbol,
                HorizontalAlignment = HorizontalAlignment.Center,
            };
            sym.AddThemeFontOverride("font", ComicTheme.Russo());
            sym.AddThemeFontSizeOverride("font_size", 52);
            var tint = config.Tint;
            sym.AddThemeColorOverride("font_color",
                tint.R > 0.95f && tint.G > 0.95f && tint.B > 0.95f ? ComicTheme.Ink : tint.Darkened(0.05f));
            artCenter.AddChild(sym);
        }
        box.AddChild(art);

        var nm = new Label
        {
            Text = config.DisplayName.ToUpperInvariant(),
            HorizontalAlignment = HorizontalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.Word,
        };
        nm.AddThemeFontOverride("font", ComicTheme.Russo());
        nm.AddThemeFontSizeOverride("font_size", 20);
        nm.AddThemeColorOverride("font_color", ComicTheme.Ink);
        box.AddChild(nm);

        var slotLine = new Label
        {
            Text = $"{StyleName(config.Style)} · {DamageName(config.DamageType)}",
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        slotLine.AddThemeFontOverride("font", ComicTheme.Russo());
        slotLine.AddThemeFontSizeOverride("font_size", 13);
        slotLine.AddThemeColorOverride("font_color", ComicTheme.SubText);
        box.AddChild(slotLine);

        // Ключевые статы общей боеспособной базы 0; Levels[0] — временный
        // fallback для конфигов, у которых отдельная BaseLevel ещё не выгружена.
        var level = config.BaseLevel
            ?? (config.Levels != null && config.Levels.Count > 0 ? config.Levels[0] : null);
        if (level != null)
        {
            var stats = new VBoxContainer();
            stats.AddThemeConstantOverride("separation", 2);
            stats.MouseFilter = MouseFilterEnum.Ignore;
            box.AddChild(stats);
            AddStatLine(stats, "УРОН", $"{level.Damage}");
            AddStatLine(stats, "ПЕРЕЗАРЯДКА", $"{level.CooldownSec:0.#} с");
            float range = level.AttackRange;
            if (level.ProjectileSpeed > 0f)
                range = Mathf.Min(range, level.ProjectileSpeed * level.Lifetime);
            AddStatLine(stats, "ДАЛЬНОСТЬ", $"{range:0.#} м");
            if (level.Amount > 1) AddStatLine(stats, "СНАРЯДОВ", $"{level.Amount}");
        }

        if (!string.IsNullOrEmpty(level?.Note))
            box.AddChild(ComicTheme.Body(level.Note, 13,
                new Color(0.42f, 0.36f, 0.2f)));

        // Низ карточки: бейдж «ВЫБРАНО» (жёлтый параллелограмм) справа.
        var bottom = new HBoxContainer();
        bottom.MouseFilter = MouseFilterEnum.Ignore;
        var bs = new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        bs.MouseFilter = MouseFilterEnum.Ignore;
        bottom.AddChild(bs);
        var badge = ComicTheme.SkewBanner("ВЫБРАНО", ComicTheme.Yellow,
            new Vector2(150, 38), 16, skew: 10f);
        bottom.AddChild(badge);
        box.AddChild(bottom);

        // Баг владельца 06.12: клик по карточке не выбирал оружие — декоративные
        // дочерние контролы (PanelContainer/MarginContainer/Label) по умолчанию
        // MouseFilter=Stop и перекрывали кнопку, поглощая клик. Всех детей
        // переводим в Ignore — клик проходит на Wrap (как в hero_select).
        foreach (var node in wrap.FindChildren("*", "Control", true, false))
            ((Control)node).MouseFilter = MouseFilterEnum.Ignore;

        _weaponCards.Add(new WeaponCard { Wrap = wrap, Frame = frame, Badge = badge });
        return wrap;
    }

    private static string StyleName(AttackStyle style) => style switch
    {
        AttackStyle.Melee => "ближний бой",
        _ => "дальний бой",
    };

    private static string DamageName(DamageType type) => type switch
    {
        DamageType.Fire => "огонь",
        DamageType.Tech => "технологии",
        _ => "кинетика",
    };

    /// Внутренняя рамка карточки: прозрачная заливка, тонкая серая линия
    /// (двойная рамка вокруг карты, как в мокапе магазина).
    private static StyleBoxFlat InnerFrameStyle()
    {
        var s = new StyleBoxFlat
        {
            BgColor = new Color(0, 0, 0, 0),
            BorderColor = new Color(0.6f, 0.57f, 0.51f),
        };
        s.SetBorderWidthAll(2);
        s.SetCornerRadiusAll(0);
        s.ContentMarginLeft = 10;
        s.ContentMarginRight = 10;
        s.ContentMarginTop = 8;
        s.ContentMarginBottom = 8;
        return s;
    }

    /// Рамка ART-блока: почти белая заливка, тонкая серая обводка.
    private static StyleBoxFlat ArtBoxStyle()
    {
        var s = new StyleBoxFlat
        {
            BgColor = new Color(0.965f, 0.95f, 0.905f),
            BorderColor = new Color(0.62f, 0.59f, 0.53f),
        };
        s.SetBorderWidthAll(2);
        s.SetCornerRadiusAll(0);
        s.ContentMarginTop = 6;
        s.ContentMarginBottom = 6;
        return s;
    }

    /// Рамка карточки: бумага + обводка состояния (у выбранной — жёлтая).
    private static StyleBoxFlat CardFrameStyle(bool selected)
    {
        var s = new StyleBoxFlat
        {
            BgColor = ComicTheme.Paper,
            BorderColor = selected ? ComicTheme.Yellow : ComicTheme.Ink,
            ShadowColor = new Color(0, 0, 0, 0.4f),
            ShadowSize = 4,
            ShadowOffset = new Vector2(2, 3),
        };
        s.SetBorderWidthAll(selected ? 6 : 4);
        s.SetCornerRadiusAll(0);
        s.ContentMarginLeft = 4;
        s.ContentMarginRight = 4;
        s.ContentMarginTop = 4;
        s.ContentMarginBottom = 4;
        return s;
    }

    private static void AddStatLine(VBoxContainer parent, string name, string value)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 6);
        row.MouseFilter = MouseFilterEnum.Ignore;
        var n = new Label { Text = name, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        n.AddThemeFontOverride("font", ComicTheme.Russo());
        n.AddThemeFontSizeOverride("font_size", 14);
        n.AddThemeColorOverride("font_color", ComicTheme.Ink);
        var v = new Label { Text = value };
        v.AddThemeFontOverride("font", ComicTheme.Russo());
        v.AddThemeFontSizeOverride("font_size", 14);
        v.AddThemeColorOverride("font_color", ComicTheme.Ink);
        row.AddChild(n);
        row.AddChild(v);
        parent.AddChild(row);
    }

    private void SelectWeapon(WeaponConfig config)
    {
        _selectedWeapon = config;
        RefreshWeapons();
    }

    private void RefreshWeapons()
    {
        for (int i = 0; i < _weaponCards.Count; i++)
        {
            bool selected = _handWeapons[i] == _selectedWeapon;
            _weaponCards[i].Frame.AddThemeStyleboxOverride("panel",
                CardFrameStyle(selected));
            _weaponCards[i].Badge.Visible = selected;
        }
    }

    // ── Старт ────────────────────────────────────────────────────────────

    /// В БОЙ: выбор — в RunState, дальше GameManager применит его при
    /// загрузке арены (сложность — в модель, оружие — первой руке).
    private void OnFight()
    {
        RunState.DifficultyIndex = Mathf.Clamp(RunState.DifficultyIndex,
            0, DifficultyNames.Length - 1);
        if (_selectedWeapon != null)
            RunState.StartWeaponId = _selectedWeapon.WeaponId;
        GetTree().ChangeSceneToFile("res://Scenes/main_scene.tscn");
    }
}
