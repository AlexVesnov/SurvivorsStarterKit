using Godot;
using SuperheroSurvivors.Combat;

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
    }

    protected override void OnAttackReady()
    {
        if (Owner == null) return;
        Owner.SetShield(Current.Damage);
    }
}
