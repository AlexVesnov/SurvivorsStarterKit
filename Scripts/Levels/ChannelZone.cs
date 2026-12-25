using Godot;
using SuperheroSurvivors.Core;

namespace SuperheroSurvivors.Levels;

/// Канал времени в зоне (M4, общий код портала выхода и точек задачи).
/// Правила (решения владельца 10.10): внутри зоны можно ДВИГАТЬСЯ —
/// прогресс идёт, пока герой в радиусе; урон НЕ прерывает; вне зоны
/// прогресс медленно тает (доля шкалы в секунду). Смерть = конец забега
/// и так. Математика — ChannelMath (Core, тестируется).
///
/// Визуал из кода (урок дня 5: ручные .tscn с динамикой не пишем):
/// кольцо на земле + луч-столб; прогресс читается по диску, заливающему
/// кольцо из центра. Точки задачи — те же зоны, но со столбом побольше
/// (IsBeacon), чтобы искать по арене как в DRG.
public partial class ChannelZone : Node3D
{
    public float Radius { get; private set; }
    public float DurationSec { get; private set; }
    public float DecayFractionPerSec { get; private set; }

    /// Прогресс 0..1 — читают UI/телеметрия.
    public float Progress { get; private set; }
    public bool IsComplete { get; private set; }

    /// Событие завершения канала (одноразовое).
    public event System.Action Completed;

    private MeshInstance3D _fillDisc;
    private MeshInstance3D _beam;
    private StandardMaterial3D _fillMaterial;
    private StandardMaterial3D _beamMaterial;
    private Color _color;

    public void Setup(float radius, float durationSec, float decayFractionPerSec, Color color, bool isBeacon)
    {
        Radius = radius;
        DurationSec = durationSec;
        DecayFractionPerSec = decayFractionPerSec;
        _color = color;
        BuildVisual(color, isBeacon);
    }

    private void BuildVisual(Color color, bool isBeacon)
    {
        // Кольцо-ободок на земле.
        var ring = new MeshInstance3D
        {
            Mesh = new TorusMesh
            {
                InnerRadius = Radius * 0.92f,
                OuterRadius = Radius,
                Rings = 48,
                RingSegments = 8,
            },
            Position = new Vector3(0, 0.15f, 0),
        };
        var ringMat = new StandardMaterial3D
        {
            AlbedoColor = color,
            EmissionEnabled = true,
            Emission = color,
            EmissionEnergyMultiplier = 0.9f,
            NoDepthTest = true, // кольцо читается сквозь модели на полу (самолёт и пр.)
        };
        ring.SetSurfaceOverrideMaterial(0, ringMat);
        AddChild(ring);

        // Луч-столб (маркер «ищи это» для точек задачи — видно через арену).
        // Яркость/плотность луча — главный индикатор прогресса канала:
        // пустой канал еле светится, полный горит ярко и плотно.
        _beam = new MeshInstance3D
        {
            Mesh = new CylinderMesh
            {
                TopRadius = isBeacon ? 0.5f : 0.35f,
                BottomRadius = isBeacon ? 0.9f : 0.5f,
                Height = isBeacon ? 26f : 14f,
                RadialSegments = 12,
            },
            Position = new Vector3(0, (isBeacon ? 13f : 7f), 0),
        };
        _beamMaterial = new StandardMaterial3D
        {
            AlbedoColor = new Color(color, 0.2f),
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            EmissionEnabled = true,
            Emission = color,
            EmissionEnergyMultiplier = 0.4f,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            NoDepthTest = true, // читается сквозь врагов и стены арены
        };
        _beam.SetSurfaceOverrideMaterial(0, _beamMaterial);
        AddChild(_beam);

        // Диск прогресса: меш создаём ОДИН раз на полный радиус, дальше только
        // масштаб — раньше меш пересоздавался каждый тик (лишний мусор).
        _fillMaterial = new StandardMaterial3D
        {
            AlbedoColor = new Color(color, 0.5f),
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            EmissionEnabled = true,
            Emission = color,
            EmissionEnergyMultiplier = 1.4f,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            NoDepthTest = true, // диск прогресса читается поверх пола и моделей
        };
        _fillDisc = new MeshInstance3D
        {
            Mesh = new CylinderMesh
            {
                TopRadius = Radius,
                BottomRadius = Radius,
                Height = 0.06f,
                RadialSegments = 32,
            },
            Position = new Vector3(0, 0.12f, 0),
        };
        _fillDisc.SetSurfaceOverrideMaterial(0, _fillMaterial);
        AddChild(_fillDisc);
    }

    public override void _PhysicsProcess(double delta)
    {
        if (IsComplete) return;

        var player = GameManager.Instance?.Player;
        bool inside = player != null && GodotObject.IsInstanceValid(player)
            && player.GlobalPosition.DistanceSquaredTo(GlobalPosition) <= Radius * Radius;

        float progressSec = ChannelMath.Tick(Progress * DurationSec, inside, delta, DurationSec, DecayFractionPerSec)
            / Mathf.Max(DurationSec, 0.001f);
        Progress = progressSec;
        UpdateFillVisual();

        if (ChannelMath.IsComplete(progressSec * DurationSec, DurationSec))
        {
            IsComplete = true;
            Flash();
            Completed?.Invoke();
        }
    }

    private void UpdateFillVisual()
    {
        if (_fillDisc == null) return;
        float p = Mathf.Max(Progress, 0.001f);
        _fillDisc.Scale = new Vector3(p, 1f, p);
        // Ближе к завершению — плотнее цвет: читаемость без цифр.
        _fillMaterial.AlbedoColor = new Color(_color, 0.35f + 0.4f * Progress);

        // Луч — основной индикатор: снизу вверх канал «зажигается».
        if (_beamMaterial != null)
        {
            _beamMaterial.EmissionEnergyMultiplier = 0.4f + 1.6f * Progress;
            _beamMaterial.AlbedoColor = new Color(_color, 0.2f + 0.5f * Progress);
        }
    }

    private void Flash()
    {
        // Завершение: короткая вспышка луча, потом зона гаснет (нода остаётся —
        // убирает её владелец, точки задачи остаются гореть как «сделано»).
        if (_beam == null) return;
        if (_beam.GetSurfaceOverrideMaterial(0) is StandardMaterial3D mat)
        {
            mat.EmissionEnergyMultiplier = 3f;
            mat.AlbedoColor = new Color(1f, 1f, 1f, 0.8f);
        }
    }
}
