using Godot;

namespace SuperheroSurvivors.Enemies;

/// Осадник: базовый залп из пяти гранат, ниже 40% HP — семь гранат
/// с собственным коротким интервалом. Общий рывок префаба сохраняется.
public partial class SiegeEnemy : RangedEnemy
{
    [Export] public int BaseFanCount { get; set; } = 5;
    [Export] public float BaseFanSpreadDegrees { get; set; } = 45f;
    [Export] public float EnragedHpFraction { get; set; } = 0.4f;
    [Export] public int EnragedFanCount { get; set; } = 7;
    [Export] public float EnragedFanSpreadDegrees { get; set; } = 65f;
    [Export] public float EnragedAttackIntervalSec { get; set; } = 1.8f;

    private bool _enraged;

    public override void _Ready()
    {
        base._Ready();
        FanCount = BaseFanCount;
        FanSpreadDegrees = BaseFanSpreadDegrees;
    }

    public override void _PhysicsProcess(double delta)
    {
        if (!_enraged && HealthFraction < EnragedHpFraction)
        {
            _enraged = true;
            FanCount = EnragedFanCount;
            FanSpreadDegrees = EnragedFanSpreadDegrees;
            SpecialAttackIntervalSec = EnragedAttackIntervalSec;
        }
        base._PhysicsProcess(delta);
    }
}
