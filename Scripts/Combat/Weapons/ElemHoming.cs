using SuperheroSurvivors.Players;

/// Самонаводящийся каст Элементалиста (15.12): залп HomingRockets (Жар-птица)
/// с верхним кастом Magic_Attack по стороне слота, как у ElemShooting.
public partial class ElemHoming : HomingRockets
{
    protected override void OnAttackReady()
    {
        if (FindTarget() == null) return;
        base.OnAttackReady();
        PlayHeroFx(fx => fx.PlayMeleeSwing(WeaponId, SlotInstance));
    }
}
