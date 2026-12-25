using Godot;
using SuperheroSurvivors.Core;

namespace SuperheroSurvivors.Enemies;

/// Общая фаза пары Близнецов считается от суммы текущих и максимальных HP.
/// HP не выравниваются и не лечатся: смысл «интервала связи 3 с» в матрице
/// не раскрыт, поэтому скрытое восстановление здесь намеренно отсутствует.
public partial class TwinEnemy : Enemy
{
    [Export] public float SharedPhaseHpFraction { get; set; } = 0.5f;
    [Export] public float SharedPhaseAttackRateMultiplier { get; set; } = 1.3f;

    public TwinEnemy Partner { get; private set; }
    protected bool SharedPhaseActive { get; private set; }

    public void SetTwinPartner(TwinEnemy partner) => Partner = partner;

    protected float SharedHealthFraction()
    {
        bool valid = Partner != null && GodotObject.IsInstanceValid(Partner);
        float hp = Mathf.Max(0f, Lifepoints) + (valid ? Mathf.Max(0f, Partner.Lifepoints) : 0f);
        float max = MaxLifepoints + (valid ? Partner.MaxLifepoints : 0f);
        return EnemyAbilityMath.SharedHealthFraction(hp, max);
    }

    public override void _PhysicsProcess(double delta)
    {
        bool partnerDied = Partner != null
            && (!GodotObject.IsInstanceValid(Partner) || Partner.IsDead);
        if (!SharedPhaseActive
            && (SharedHealthFraction() < SharedPhaseHpFraction || partnerDied))
            ActivateSharedPhase();
        base._PhysicsProcess(delta);
    }

    private void ActivateSharedPhase()
    {
        SharedPhaseActive = true;
        SpecialAttackRateMultiplier = SharedPhaseAttackRateMultiplier;
        if (Partner != null && GodotObject.IsInstanceValid(Partner) && !Partner.SharedPhaseActive)
            Partner.ActivateSharedPhase();
    }
}
