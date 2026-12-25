using Godot;

namespace SuperheroSurvivors.Enemies;

/// Бастион: ниже порога HP навсегда ускоряется. Его таран остаётся общим
/// рывком Enemy с телеграфом, фиксацией цели на старте и запасом за героем.
public partial class BastionEnemy : Enemy
{
    [Export] public float EnragedHpFraction { get; set; } = 0.66f;
    [Export] public float EnragedSpeedMultiplier { get; set; } = 1.5f;

    private bool _enraged;

    public override void _PhysicsProcess(double delta)
    {
        if (!_enraged && HealthFraction < EnragedHpFraction)
        {
            _enraged = true;
            SpecialMoveSpeedMultiplier = EnragedSpeedMultiplier;
        }
        base._PhysicsProcess(delta);
    }
}
