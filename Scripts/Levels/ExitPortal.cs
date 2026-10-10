using Godot;
using SuperheroSurvivors.Core;

namespace SuperheroSurvivors.Levels;

/// Портал выхода с уровня (M4, решение владельца): открывается ТОЛЬКО после
/// выполнения задачи этажа; уход = канал времени (10 с) в зоне — стоишь
/// в круге под давлением орды. Смерть во время канала = стандартный риск.
/// Спавнится недалеко от героя (не надо бежать через всю арену за выходом).
public partial class ExitPortal : Node3D
{
    private ChannelZone _zone;

    public void Setup(float channelSec, float radius, float decayFractionPerSec)
    {
        _zone = new ChannelZone();
        // Золотой цвет, не маяк: портал рядом, искать не надо.
        _zone.Setup(radius, channelSec, decayFractionPerSec, new Color(1f, 0.85f, 0.3f), isBeacon: false);
        _zone.Completed += OnChannelComplete;
        AddChild(_zone);
    }

    private void OnChannelComplete()
    {
        GameEvents.RaisePortalUsed();
        GameManager.Instance.LevelFlow.ExitLevel();
    }
}
