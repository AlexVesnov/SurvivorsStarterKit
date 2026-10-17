using Godot;
using System.Collections.Generic;
using SuperheroSurvivors.Core;

namespace SuperheroSurvivors.Combat;

/// Активный удар авто-оружия (M6.2) — способность, которую оружие само
/// спавнит в _Ready и садит на кнопку своего слота (ЛКМ/ПКМ/Q/E; спина —
/// без своей кнопки, её удар исполняет рывок). Одна общая сцена
/// Prefabs/Powerups/combo_strike.tscn на все 12 оружий; конфиг
/// подставляется из WeaponConfig.AbilityConfigPath.
///
/// Каждый каст — удар комбо-ряда: малый урон 0.5×база цели + сплеш по
/// Radius вокруг неё, затем регистрация в ComboRow. Ударом, закрывшим
/// связку (окно 1.5 с от первого удара или 5 ударов), исполняется
/// финишер (ComboFinisher). Нет цели в досягаемости — кулдаун не тратится.
public partial class ComboStrike : Ability
{
    /// Оружие-владелец. Ставит AutoWeapon._Ready до AddChild способности.
    public AutoWeapon Weapon { get; set; }

    protected override bool OnCast() => StrikeNow();

    /// Каст рывком спины (M6.2, правило владельца): Dash двигает героя,
    /// удар спинного оружия бьёт в конечной точке рывка. Кулдаун общий —
    /// при попадании способность тратит свой кулдаун, Dash подхватывает
    /// его же (ForceCooldown у рывка). Без цели — рывок всё равно состоялся,
    /// но кулдаун не тратится (промах ничего не срывает).
    public bool CastAsBackDash()
    {
        bool hit = StrikeNow();
        if (hit) ForceCooldown(Config.CooldownSec);
        return hit;
    }

    private bool StrikeNow()
    {
        var gm = GameManager.Instance;
        var tuning = gm?.ComboTuning;
        if (gm == null || Weapon == null || tuning == null) return false;

        // Цель — по приоритету класса (17.10): супербосс > мини-босс >
        // элита > орда — комбо бьёт в старшую цель в рендже, а не в
        // ближайшего миньона («босс тонет в орде»).
        var target = gm.NearestEnemyForCombo(Weapon.GlobalPosition);
        float range = Weapon.AbilityRange;
        if (target == null
            || target.GlobalPosition.DistanceSquaredTo(Weapon.GlobalPosition) > range * range)
            return false;

        float smallBase = Weapon.Current.Damage * (float)tuning.SmallFactor;
        DealDamage(target, smallBase);

        // Визуал удара (плейтест 14.10: без него кастов не видно вообще):
        // трейсер от героя к цели + кольцо радиуса сплеша, цвет оружия.
        var tint = Weapon.Config.Tint;
        Vector3 from = Weapon.GlobalPosition + Vector3.Up * 0.7f;
        Vector3 to = target.GlobalPosition + Vector3.Up * 0.7f;
        FxRibbon.Stroke(GetParent(), new List<Vector3> { from, to }, 0.14f, tint, 0.18f);
        FxRibbon.Ring(GetParent(), target.GlobalPosition, Config.Radius, 0.12f, tint, 0.22f);

        // Сплеш малого удара вокруг цели — связка должна ощущаться даже
        // против плотной орды, а не только один на один.
        float splashSq = Config.Radius * Config.Radius;
        foreach (var enemy in gm.Enemies)
        {
            if (!GodotObject.IsInstanceValid(enemy) || enemy == target) continue;
            if (enemy.GlobalPosition.DistanceSquaredTo(target.GlobalPosition) <= splashSq)
                DealDamage(enemy, smallBase);
        }

        if (gm.Row.TryRegisterHit(
                Weapon.Config.Branch, Weapon.WeaponId, FirstSymbol(Weapon.Config.Symbol),
                gm.GameTime, out var resolution)
            && resolution != null)
        {
            ComboFinisher.Execute(resolution);
        }
        return true;
    }

    private static char FirstSymbol(string symbol)
        => string.IsNullOrEmpty(symbol) ? '?' : symbol[0];
}
