using Godot;
using SuperheroSurvivors.Combat;
using SuperheroSurvivors.Core;

/// Авто-оружие (M6, «Эгида»): генератор щита — каждые CooldownSec секунд
/// полностью перезаряжает щит героя до величины Damage уровня (реестр:
/// «каждые n сек поглощает m урона»). Щит поглощает урон до обнуления
/// (логика — в Player.TakeDamages), между уровнями не переносится.
/// Визуал — полупрозрачная сфера вокруг героя, пока щит не ноль.
public partial class AegisShield : AutoWeapon
{
    private MeshInstance3D _bubble;

    public override void _Ready()
    {
        _bubble = new MeshInstance3D
        {
            Mesh = new SphereMesh { Radius = 1.1f, Height = 2.2f },
            Position = new Vector3(0, 1f, 0),
            Visible = false,
            MaterialOverride = new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                AlbedoColor = new Color(Config != null ? Config.Tint : new Color(0.4f, 0.7f, 1f), 0.25f),
                EmissionEnabled = true,
                Emission = Config != null ? Config.Tint : new Color(0.4f, 0.7f, 1f),
            },
        };
        AddChild(_bubble);
    }

    protected override void OnTick(double delta)
    {
        if (_bubble == null || Owner == null) return;
        _bubble.Visible = Owner.ShieldPoints > 0.05f;
        // Слабая пульсация, пока щит держится.
        if (_bubble.Visible)
            _bubble.Scale = Vector3.One * (1f + 0.03f * Mathf.Sin((float)Time.GetTicksMsec() / 200f));

        // Грейд-эффект (4в): при пробитии щита — волна отброса вокруг
        // героя (Param1 — радиус, Param2 — импульс); с оранжевого волна
        // ещё и наносит урон щита уровня.
        bool up = Owner.ShieldPoints > 0.05f;
        if (_shieldUp && !up)
            Nova();
        _shieldUp = up;
    }

    private bool _shieldUp;

    private void Nova()
    {
        if (!HasGradeEffect(WeaponGradeEffect.ShieldNova)) return;

        float radius = Mathf.Max(Config.GradeEffectParam1, 0.1f);
        float radiusSq = radius * radius;
        float knock = Config.GradeEffectParam2;
        Vector3 origin = GlobalPosition;

        foreach (var enemy in GameManager.Instance.Enemies)
        {
            if (!GodotObject.IsInstanceValid(enemy)) continue;
            Vector3 to = enemy.GlobalPosition - origin;
            to.Y = 0;
            if (to.LengthSquared() > radiusSq) continue;
            if (to.LengthSquared() > 0.0001f)
                enemy.ApplyKnockback(to.Normalized() * knock);
            if (GradeEffectEnhanced)
                DealDamage(enemy, Current.Damage);
        }

        FxRibbon.Ring(this, origin, radius, 0.4f, Config.Tint, 0.3f);
    }

    protected override void OnAttackReady()
    {
        if (Owner == null) return;
        Owner.SetShield(Current.Damage);
    }
}
