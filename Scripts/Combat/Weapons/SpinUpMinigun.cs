using Godot;
using System.Collections.Generic;
using SuperheroSurvivors.Combat;
using SuperheroSurvivors.Core;

/// Авто-оружие (M6, «Циклон»): миниган со спин-апом — идея владельца
/// (день 10): стоишь — темп стрельбы растёт до капа, двигаешься — падает
/// к базе, стрельба не останавливается никогда. Множитель темпа перекрытием
/// CurrentCooldown (базовый класс сделал метод virtual). Ствол визуально
/// раскручивается пропорционально спин-апу (меш из кода, визуал потом).
public partial class SpinUpMinigun : AutoWeapon
{
    [Export]
    public PackedScene BulletPrefab;

    /// Набор спин-апа в секунду стоя (полный — за 2 с), сброс при движении.
    private const float SpinUpRate = 0.5f;
    private const float SpinDownRate = 1.5f;
    /// Доля «лишнего» темпа на полном спин-апе: 2 = до ×3 к базовому.
    private const float MaxRateBonus = 2f;
    /// Скорость движения, ниже которой герой считается стоящим.
    private const float MovingThreshold = 0.5f;

    private float _spin; // 0..1
    private MeshInstance3D _barrel;

    public override void _Ready()
    {
        _barrel = new MeshInstance3D
        {
            Mesh = new CylinderMesh { TopRadius = 0.08f, BottomRadius = 0.08f, Height = 0.6f },
            Transform = new Transform3D(new Basis(Vector3.Up, Mathf.Pi / 2f), new Vector3(0, 0.7f, 0)),
            MaterialOverride = new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                AlbedoColor = Config != null ? Config.Tint : new Color(0.7f, 0.7f, 0.75f),
            },
        };
        AddChild(_barrel);
    }

    protected override void OnTick(double delta)
    {
        bool moving = Owner != null && Owner.Velocity.Length() > MovingThreshold;
        _spin = Mathf.Clamp(_spin + (moving ? -SpinDownRate : SpinUpRate) * (float)delta, 0f, 1f);
        _barrel?.RotateZ((float)delta * (4f + 24f * _spin));
    }

    protected override float CurrentCooldown()
        => base.CurrentCooldown() / (1f + MaxRateBonus * _spin);

    protected override void OnAttackReady()
    {
        var target = FindTarget();
        if (target == null) return;

        var level = Current;
        float speed = Mathf.Max(level.ProjectileSpeed, 0.1f);

        var bullet = BulletPrefab.Instantiate<RigidBody3D>();
        var startPos = MuzzleWorldPosition();
        GetTree().CurrentScene.AddChild(bullet);
        bullet.GlobalPosition = startPos;
        bullet.LinearVelocity = speed * (target.GlobalPosition - startPos).Normalized();
        // Циклон (24.11): короткие быстрые трассеры минигана.
        TracerFx.Attach(bullet, Config.Tint, length: 0.35f, radius: 0.028f);
        Fx.Flash(this, startPos, Config.Tint, 0.4f, 0.06f);

        var hit = new HashSet<Enemy>();
        // Грейд-эффект (4в): на полном спин-апе пули пробивают (Param1)
        // и с оранжевого наносят +Param2 к урону.
        int pierceLeft = 0;
        float damageMult = 1f;
        if (HasGradeEffect(WeaponGradeEffect.RampagePierce) && _spin >= 1f - 0.001f)
        {
            pierceLeft = (int)Config.GradeEffectParam1;
            if (GradeEffectEnhanced) damageMult = 1f + Config.GradeEffectParam2;
        }
        bullet.GetNode<Area3D>("HitBox").BodyEntered += body =>
        {
            if (body is not Enemy enemy || hit.Contains(enemy)) return;
            hit.Add(enemy);
            DealDamage(enemy, level.Damage * damageMult);
            if (pierceLeft > 0) { pierceLeft--; return; }
            bullet.QueueFree();
        };

        DespawnAfter(bullet, level.Lifetime);
    }

    private async void DespawnAfter(RigidBody3D bullet, float seconds)
    {
        await ToSignal(GetTree().CreateTimer(seconds), SceneTreeTimer.SignalName.Timeout);
        if (GodotObject.IsInstanceValid(bullet)) bullet.QueueFree();
    }
}
