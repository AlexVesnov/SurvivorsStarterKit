using Godot;
using SuperheroSurvivors.Core;

namespace SuperheroSurvivors.Progression;

/// Тюнинг комбо-ряда (M6.2) — все калибруемые числа в данных, не в коде.
/// Зеркалит ComboTuningParams из ядра: GameManager строит ComboRow из него.
[GlobalClass]
public partial class ComboTuning : Resource
{
    [Export] public double WindowSec { get; set; } = 1.5;
    [Export] public int MaxHits { get; set; } = 4;
    [Export] public double GreenBonus { get; set; } = 0.075;
    [Export] public double YellowBonus { get; set; } = 0.0;
    [Export] public double RedBonus { get; set; } = -0.075;
    [Export] public double SmallFactor { get; set; } = 0.5;
    [Export] public double FinisherMult { get; set; } = 3.0;
    [Export] public double SingleComp { get; set; } = 0.5;
    /// Эффект короткой связки (заглушка M6.2): враг получает +Pct урона.
    [Export] public double VulnerablePct { get; set; } = 0.10;
    [Export] public double VulnerableSec { get; set; } = 5.0;
    /// Радиус финишера вокруг героя, м.
    [Export] public double FinisherRadius { get; set; } = 12.0;

    public ComboTuningParams ToParams() => new()
    {
        WindowSec = WindowSec, MaxHits = MaxHits,
        GreenBonus = GreenBonus, YellowBonus = YellowBonus, RedBonus = RedBonus,
        SmallFactor = SmallFactor, FinisherMult = FinisherMult, SingleComp = SingleComp,
    };
}
