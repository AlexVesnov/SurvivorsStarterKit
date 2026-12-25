using Godot;
using SuperheroSurvivors.Combat;
using SuperheroSurvivors.Core;

/// «Единение» Элементалиста — пассивные эффекты средних слотов (15.12),
/// всегда активны (решение владельца: без гейта по стихии оружия в руках),
/// один класс, эффект по WeaponId:
/// — elem_ice_armor «Ледяная броня»: +броня (Current.Damage) и ближние
///   враги (радиус IceArmorRadius) получают замедление;
/// — elem_ice_mist «Ледяной туман»: замедленные враги в радиусе
///   AttackRange получают Marked (+MarkBonus % к получаемому урону);
/// — elem_thorny_vine «Колючая лоза»: +2 брони, ближние враги
///   (радиус ThornsRadius) получают колючий урон Current.Damage раз
///   в 0.5 с;
/// — elem_tailwind «Попутный ветер»: +Current.Damage % к скорости
///   передвижения.
/// Стат-модификаторы висят со стабильным SourceId (как TarSense),
/// снимаются при освобождении предмета.
public partial class ElemUnity : AutoWeapon
{
    /// Радиус замедления от «Ледяной брони».
    private const float IceArmorRadius = 2.5f;
    /// Радиус колючек «Колючей лозы».
    private const float ThornsRadius = 2.2f;
    /// Бонус брони «Колючей лозы».
    private const float VineArmorBonus = 2f;
    /// Бонус урона по метке «Ледяного тумана».
    private const float MarkBonus = 0.15f;
    /// Длительность метки/замедления от пассивов.
    private const float StatusSec = 1.5f;
    /// Ритм переналожения аур.
    private const float RefreshSec = 0.5f;

    private float _refreshLeft;

    private string ModSource => $"elemunity_{WeaponId}";

    public override void _ExitTree()
    {
        Owner?.Stats.RemoveModifiersFrom(ModSource);
    }

    /// Пассивы не атакуют — кулдаун уходит в никуда.
    protected override void OnAttackReady() { }

    protected override void OnTick(double delta)
    {
        _refreshLeft -= (float)delta;
        if (_refreshLeft > 0f) return;
        _refreshLeft = RefreshSec;

        ApplyStat();
        switch (WeaponId)
        {
            case "elem_ice_armor": IceArmorAura(); break;
            case "elem_ice_mist": IceMistAura(); break;
            case "elem_thorny_vine": ThornsAura(); break;
        }
    }

    protected override void OnLeveledUp() => ApplyStat();

    /// Пересобираем модификатор из текущего уровня. Remove + Add важны:
    /// StatModifier неизменяем, а старый _statApplied навсегда фиксировал базу.
    private void ApplyStat()
    {
        if (Owner == null) return;
        Owner.Stats.RemoveModifiersFrom(ModSource);
        switch (WeaponId)
        {
            case "elem_ice_armor":
                Owner.Stats.AddModifier(StatType.Armor,
                    new StatModifier(ModSource, Current.Damage, 1f));
                break;
            case "elem_thorny_vine":
                Owner.Stats.AddModifier(StatType.Armor,
                    new StatModifier(ModSource, VineArmorBonus, 1f));
                break;
            case "elem_tailwind":
                Owner.Stats.AddModifier(StatType.SpeedPercent,
                    new StatModifier(ModSource, Current.Damage / 100f, 1f));
                break;
        }
    }

    private void IceArmorAura()
    {
        float rSq = IceArmorRadius * IceArmorRadius;
        foreach (var enemy in GameManager.Instance.Enemies)
        {
            if (!GodotObject.IsInstanceValid(enemy) || enemy.IsDead) continue;
            if (enemy.GlobalPosition.DistanceSquaredTo(GlobalPosition) > rSq) continue;
            enemy.ApplyStatus(new StatusApplication(StatusType.Slowed, StatusSec, 1));
        }
    }

    private void IceMistAura()
    {
        float rSq = Current.AttackRange * Current.AttackRange;
        foreach (var enemy in GameManager.Instance.Enemies)
        {
            if (!GodotObject.IsInstanceValid(enemy) || enemy.IsDead) continue;
            if (!enemy.HasStatus(StatusType.Slowed)) continue;
            if (enemy.GlobalPosition.DistanceSquaredTo(GlobalPosition) > rSq) continue;
            enemy.ApplyMarked(MarkBonus, StatusSec);
        }
    }

    private void ThornsAura()
    {
        float rSq = ThornsRadius * ThornsRadius;
        foreach (var enemy in GameManager.Instance.Enemies)
        {
            if (!GodotObject.IsInstanceValid(enemy) || enemy.IsDead) continue;
            if (enemy.GlobalPosition.DistanceSquaredTo(GlobalPosition) > rSq) continue;
            DealDamage(enemy, Current.Damage);
        }
    }
}
