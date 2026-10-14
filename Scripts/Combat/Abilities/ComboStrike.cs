using Godot;
using SuperheroSurvivors.Core;

namespace SuperheroSurvivors.Combat;

/// Активный удар авто-оружия (M6.2) — способность, которую оружие само
/// спавнит в _Ready и садит на кнопку своего слота (ЛКМ/ПКМ/Q/E/Пробел).
/// Одна общая сцена Prefabs/Powerups/combo_strike.tscn на все 12 оружий;
/// конфиг подставляется из WeaponConfig.AbilityConfigPath.
///
/// Каждый каст — удар комбо-ряда: малый урон 0.5×база цели + сплеш по
/// Radius вокруг неё, затем регистрация в ComboRow. Ударом, закрывшим
/// связку (окно 1.5 с от первого удара или 5 ударов), исполняется
/// финишер (ComboFinisher). Нет цели в досягаемости — кулдаун не тратится.
public partial class ComboStrike : Ability
{
    /// Оружие-владелец. Ставит AutoWeapon._Ready до AddChild способности.
    public AutoWeapon Weapon { get; set; }

    protected override bool OnCast()
    {
        var gm = GameManager.Instance;
        var tuning = gm?.ComboTuning;
        if (gm == null || Weapon == null || tuning == null) return false;

        var target = gm.NearestEnemy(Weapon.GlobalPosition);
        float range = Weapon.AbilityRange;
        if (target == null
            || target.GlobalPosition.DistanceSquaredTo(Weapon.GlobalPosition) > range * range)
            return false;

        float smallBase = Weapon.Current.Damage * (float)tuning.SmallFactor;
        DealDamage(target, smallBase);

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

    /// Есть ли цель в досягаемости малого удара — Dash уступает Пробел
    /// только когда спинная способность реально может сработать (иначе
    /// Пробел «мёртв»: способность не кастанёт без цели, Dash отказался).
    public bool HasReachableTarget()
    {
        var gm = GameManager.Instance;
        if (gm == null || Weapon == null) return false;
        var target = gm.NearestEnemy(Weapon.GlobalPosition);
        if (target == null) return false;
        float range = Weapon.AbilityRange;
        return target.GlobalPosition.DistanceSquaredTo(Weapon.GlobalPosition) <= range * range;
    }

    private static char FirstSymbol(string symbol)
        => string.IsNullOrEmpty(symbol) ? '?' : symbol[0];
}
