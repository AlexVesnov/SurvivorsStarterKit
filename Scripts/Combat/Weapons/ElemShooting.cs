using SuperheroSurvivors.Players;

/// Ручной каст-стрелок Элементалиста (15.12): обычная стрельба Shooting,
/// но перед залпом играет верхний каст Magic_Attack_Left/Right_hand по
/// стороне слота (рука 1 — левый клип). Используется Огненной стрелой,
/// Сосулькой и Ветром.
public partial class ElemShooting : Shooting
{
    protected override void OnAttackReady()
    {
        if (FindTarget() == null) return;
        base.OnAttackReady();
        PlayHeroFx(fx => fx.PlayMeleeSwing(WeaponId, SlotInstance));
    }
}
