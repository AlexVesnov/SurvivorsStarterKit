using Godot;
using SuperheroSurvivors.Combat;
using SuperheroSurvivors.Core;

/// Q — «Огненная волна»: AoE вокруг героя, урон + Burning.
/// Источник поджога для комбо «поджог → детонация»: без надёжного
/// источника статуса комбо не тестируется (кислота даёт Burning
/// только на 4-м уровне).
public partial class FireWave : Ability
{
    private const float RingLifeSec = 0.25f;
    private const float RingWidth = 0.18f;
    private static readonly Color RingColor = new(1f, 0.55f, 0.15f);

    protected override bool OnCast()
    {
        float radius = Config.Radius * Owner.Stats.Final(StatType.AreaScale);
        var targets = EnemiesInRadius(Owner.GlobalPosition, radius);
        if (targets.Count == 0) return false; // в пустоту не тратим кулдаун

        SortComboTargets(targets, Owner.GlobalPosition);
        foreach (var enemy in targets)
            DealDamage(enemy, Config.Damage);

        FxRibbon.Ring(this, Owner.GlobalPosition, radius, RingWidth, RingColor, RingLifeSec);
        return true;
    }
}
