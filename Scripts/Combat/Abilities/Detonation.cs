using Godot;
using SuperheroSurvivors.Combat;
using SuperheroSurvivors.Core;

/// E — «Детонация»: взрыв по площади. По врагам со статусом Burning
/// (ComboSystem, определение «поджог → детонация» из каталога) урон
/// ×DamageMultiplier, статус сгорает. Тайминг-поощрение: есть хоть один
/// враг, подожжённый не старше WindowSec, — радиус каста увеличивается
/// на WindowAreaBonus. Промах ничего не срывает: кулдаун тратится
/// только по попаданию.
public partial class Detonation : Ability
{
    private const float RingLifeSec = 0.3f;
    private const float RingWidth = 0.25f;
    private static readonly Color RingColor = new(1f, 0.3f, 0.1f);
    private static readonly Color RingBonusColor = new(1f, 0.75f, 0.2f);

    protected override bool OnCast()
    {
        Vector3 center = Owner.GlobalPosition;
        float baseRadius = Config.Radius * Owner.Stats.Final(StatType.AreaScale);

        var windowDef = ComboSystem.FindWindowBonusDef(AbilityId, StatusType.Burning);
        float radius = baseRadius;
        bool windowBonus = windowDef != null
            && ComboSystem.AnyFreshInRadius(center, baseRadius, StatusType.Burning, windowDef.WindowSec);
        if (windowBonus) radius *= 1f + windowDef.WindowAreaBonus;

        var targets = EnemiesInRadius(center, radius);
        if (targets.Count == 0) return false;

        // Приоритеты: сортировка строит боссов первыми; боссы/мини-боссы
        // дополнительно вне лимита MaxTargets (см. IsComboLimitExempt).
        SortComboTargets(targets, center);

        ComboDefinition comboDef = null;
        int comboLeft = -1; // -1 = лимит не задан, > 0 — остаток лимита
        foreach (var enemy in targets)
        {
            var mult = ComboSystem.MatchMultiplier(enemy, AbilityId);
            // Боссы/мини-боссы вне лимита: комбо бьёт по ним всегда,
            // MaxTargets считает только орду (решение владельца).
            bool limitExempt = enemy.IsComboLimitExempt;
            if (mult == null || (comboLeft == 0 && !limitExempt))
            {
                // Без статуса или лимит множителя исчерпан — базовый урон
                DealDamage(enemy, Config.Damage);
                continue;
            }

            if (comboDef == null)
            {
                comboDef = mult; // для имени всплывашки
                comboLeft = mult.MaxTargets == 0 ? -1 : mult.MaxTargets;
            }
            DealDamage(enemy, Config.Damage * mult.DamageMultiplier);
            if (mult.ConsumeStatus) enemy.ConsumeStatus(mult.RequiredStatus);
            if (!limitExempt && comboLeft > 0) comboLeft--;
        }

        if (comboDef != null)
            GameEvents.RaiseComboTriggered(
                windowBonus ? $"{comboDef.DisplayName}!" : comboDef.DisplayName, center);

        FxRibbon.Ring(this, center, radius, RingWidth,
            windowBonus ? RingBonusColor : RingColor, RingLifeSec);
        return true;
    }
}
