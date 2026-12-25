using Godot;
using SuperheroSurvivors.Core;

namespace SuperheroSurvivors.Levels;

/// Портал выхода с уровня (M4, решение владельца): открывается ТОЛЬКО после
/// выполнения задачи этажа; уход = канал времени (10 с) в зоне — стоишь
/// в круге под давлением орды. Смерть во время канала = стандартный риск.
/// Спавнится недалеко от героя (не надо бежать через всю арену за выходом).
///
/// Визуал (20.12, решение владельца): приземлённый самолёт-эвакуатор
/// стоит в центре зоны канала — кольцо-зона остаётся: оно несёт геймплей
/// (площадка канала). Статичен: без зависания/кружения (правка владельца).
public partial class ExitPortal : Node3D
{
    private const string AircraftPath = "res://Objects/Models/Environment/Aircraft/sci-fi spacecraft 3d model.glb";
    private const float AircraftScale = 6.0f;   // подбор визуально (20.12): GLB из Tripo маленький — крутить здесь
    private const float AircraftGroundY = 0f;   // доводка посадки (у GLB пивот в центре — поднимем, если садится в пол)

    private ChannelZone _zone;
    private Node3D _aircraft;

    public override void _Ready() => AddToGroup("exit_portal"); // индикатор-стрелка HUD ищет портал по группе

    public void Setup(float channelSec, float radius, float decayFractionPerSec)
    {
        _zone = new ChannelZone();
        // Золотой цвет, не маяк: портал рядом, искать не надо.
        _zone.Setup(radius, channelSec, decayFractionPerSec, new Color(1f, 0.85f, 0.3f), isBeacon: false);
        _zone.Completed += OnChannelComplete;
        AddChild(_zone);
        SpawnAircraft();
    }

    /// Самолёт-эвакуатор (20.12): оборачиваем GLB в ноду-пивот, чтобы не
    /// трогать трансформ модели (у Tripo-GLB внутри своя иерархия/пивоты).
    /// Приземлён — статичен, без облёта и покачивания.
    private void SpawnAircraft()
    {
        var scene = GD.Load<PackedScene>(AircraftPath);
        if (scene == null)
        {
            GD.PushWarning($"ExitPortal: модель эвакуатора не найдена по {AircraftPath} — портал без самолёта.");
            return;
        }
        var model = scene.Instantiate<Node3D>();
        model.Scale = Vector3.One * AircraftScale;
        _aircraft = new Node3D { Name = "Aircraft", Position = new Vector3(0f, AircraftGroundY, 0f) };
        _aircraft.AddChild(model);
        AddChild(_aircraft);
    }

    private void OnChannelComplete()
    {
        GameEvents.RaisePortalUsed();
        GameManager.Instance.LevelFlow.ExitLevel();
    }
}
