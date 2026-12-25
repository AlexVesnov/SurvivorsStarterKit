using Godot;

namespace SuperheroSurvivors.Core;

/// Пресеты качества (этап A плана производительности, 05.12): переключение
/// Environment, теней солнца, MSAA и resolution scale кодом при старте.
/// Пресет выбирается так: override из командной строки (--quality=low|
/// medium|high), иначе авто-детект по типу видеоадаптера (встройка → Low,
/// дискретка → High). Ручной выбор на экране настроек — отдельным шагом,
/// QualityManager.Current меняется до загрузки сцены.
/// Тени/MSAA/scale применяются один раз и идемпотентны; Environment
/// подставляется в WorldEnvironment найденного в дереве пресета.
public partial class QualityManager : Node
{
    public enum QualityPreset { Low, Medium, High }

    public static QualityManager Instance { get; private set; }

    private QualityPreset _current = QualityPreset.High;

    /// Активный пресет. Менять можно до загрузки сцены — применение
    /// повторится автоматически (см. _PhysicsProcess). VFX-профиль меняется
    /// синхронно, чтобы новые эффекты не ждали следующий поиск Environment.
    public QualityPreset Current
    {
        get => _current;
        set
        {
            _current = value;
            VfxBudget.Current = value switch
            {
                QualityPreset.Low => VfxQualityLevel.Low,
                QualityPreset.Medium => VfxQualityLevel.Medium,
                _ => VfxQualityLevel.High,
            };
        }
    }

    private const string HighPath = "res://Resources/Quality/quality_high.tres";
    private const string MediumPath = "res://Resources/Quality/quality_medium.tres";
    private const string LowPath = "res://Resources/Quality/quality_low.tres";

    // Ретрай поиска WorldEnvironment: сцена может грузиться позже автолоада
    // (и бенч добавляет её через add_child, без change_scene — сигнала нет).
    private int _pollLeftTicks = 600; // ~10 с после старта
    private int _pollEveryTicks = 30;   // раз в 0.5 с
    private int _tick;
    private bool _sceneApplied;
    private QualityPreset _appliedToScene;
    private Environment _envHigh;
    private Environment _envMedium;
    private Environment _envLow;

    public override void _Ready()
    {
        Instance = this;
        Current = ResolvePreset();
        GD.Print($"[Quality] preset={Current} adapter={RenderingServer.GetVideoAdapterType()} ({RenderingServer.GetVideoAdapterName()})");
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_sceneApplied && _appliedToScene == Current)
            return;
        if (_pollLeftTicks <= 0 && _sceneApplied)
            return;
        if (--_tick % _pollEveryTicks != 0)
            return;
        if (_pollLeftTicks > 0)
            _pollLeftTicks--;
        TryApplyToScene();
    }

    private static QualityPreset ResolvePreset()
    {
        foreach (var arg in OS.GetCmdlineUserArgs())
        {
            if (arg.StartsWith("--quality="))
            {
                var v = arg.Substring("--quality=".Length).ToLower();
                if (v == "low") return QualityPreset.Low;
                if (v == "medium") return QualityPreset.Medium;
                if (v == "high") return QualityPreset.High;
                GD.PushWarning($"[Quality] неизвестный --quality={v}, использую авто-детект");
            }
        }
        var adapter = RenderingServer.GetVideoAdapterType();
        return adapter == RenderingDevice.DeviceType.DiscreteGpu
            ? QualityPreset.High
            : QualityPreset.Low;
    }

    private void TryApplyToScene()
    {
        var root = GetTree()?.Root;
        if (root == null)
            return;
        var worldEnv = root.FindChild("WorldEnvironment", true, false) as WorldEnvironment;
        ApplyToViewport(root);
        ApplyToLights(root);
        if (worldEnv == null)
            return; // меню и пр. — ждём сцену с WorldEnvironment
        worldEnv.Environment = GetEnvironment(Current);
        _sceneApplied = true;
        _appliedToScene = Current;
        GD.Print($"[Quality] scene applied: env={Current}");
    }

    private void ApplyToViewport(Viewport root)
    {
        switch (Current)
        {
            case QualityPreset.Low:
                root.Msaa3D = Viewport.Msaa.Disabled;
                root.Scaling3DMode = Viewport.Scaling3DModeEnum.Fsr2;
                root.Scaling3DScale = 0.75f;
                break;
            case QualityPreset.Medium:
                root.Msaa3D = Viewport.Msaa.Msaa4X;
                root.Scaling3DMode = Viewport.Scaling3DModeEnum.Bilinear;
                root.Scaling3DScale = 1.0f;
                break;
            default:
                root.Msaa3D = Viewport.Msaa.Msaa4X;
                root.Scaling3DMode = Viewport.Scaling3DModeEnum.Bilinear;
                root.Scaling3DScale = 1.0f;
                break;
        }
    }

    private void ApplyToLights(Node root)
    {
        // Размер атласа направленных теней — глобальная настройка
        // рендер-сервера, не свойство света.
        int atlasSize = Current switch
        {
            QualityPreset.Low => 1024,
            QualityPreset.Medium => 2048,
            _ => 4096,
        };
        RenderingServer.DirectionalShadowAtlasSetSize(atlasSize, false);
        var mode = Current == QualityPreset.Low
            ? DirectionalLight3D.ShadowMode.Orthogonal
            : DirectionalLight3D.ShadowMode.Parallel4Splits;
        foreach (var node in root.FindChildren("*", "DirectionalLight3D", true, false))
        {
            var light = (DirectionalLight3D)node;
            if (!light.ShadowEnabled)
                continue; // FillLight и пр. без теней не трогаем
            light.DirectionalShadowMode = mode;
        }
    }

    private Environment GetEnvironment(QualityPreset preset) => preset switch
    {
        QualityPreset.Low => _envLow ??= GD.Load<Environment>(LowPath),
        QualityPreset.Medium => _envMedium ??= GD.Load<Environment>(MediumPath),
        _ => _envHigh ??= GD.Load<Environment>(HighPath),
    };
}
