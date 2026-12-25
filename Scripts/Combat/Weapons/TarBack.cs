using Godot;
using System;
using System.Collections.Generic;
using SuperheroSurvivors.Combat;
using SuperheroSurvivors.Core;

/// «Спина» Тарантула (15.12) — активные спинные предметы (сцены TarBack):
/// — tar_back_web_bomb: навесная паутинная бомба (парабола, AoE + замедление
///   из конфига уровня, модель wpn_tarantul_web_bomb.glb как снаряд,
///   анимация броска Tarantul_Throw);
/// — tar_back_web_trap: периодическое ловушечное кольцо у ног — враги в
///   радиусе притягиваются к герою и замедляются (визуал web_trap.glb);
/// — tar_back_incubator: трупы с ядом взрываются, заражая соседей;
/// — tar_back_plague: до N зон чумы у случайных врагов — тикающий урон
///   + стак яда (визуал — цилиндр-зона в цвете Tint);
/// — tar_back_jump: «Паучий прыжок» — нова вокруг героя (урон, отброс,
///   замедление из конфига) с полнотелой анимацией прыжка.
///
/// Гейт ветки (решение владельца 06.12, как у Рикошета): предмет не
/// запрещается — он молчит, пока в руках нет оружия своей ветки.
public partial class TarBack : AutoWeapon
{
    private static readonly string[] MeleeIds = { "tar_claws", "tar_chitin_blades" };
    private static readonly string[] RangeIds = { "tar_web_launcher", "tar_thread" };
    private static readonly string[] ToxinIds = { "tar_sting", "tar_poison_spit" };

    /// Частота перепроверки веточного гейта.
    private const float GateRecheckSec = 0.5f;
    /// Фолбэк радиуса зон, если в данных 0.
    private const float DefaultZoneRadius = 3f;
    /// Ритм тика чумной зоны (если TickInterval в данных 0).
    private const float PlagueTickSec = 0.5f;
    /// Радиус взрыва «Инкубатора» (если AreaRadius в данных 0).
    private const float IncubatorRadius = 3f;

    private class Bomb
    {
        public Node3D Node;
        public Vector3 From;
        public Vector3 To;
        public float FlightSec;
        public float Elapsed;
        public float PeakY;
    }

    private class PlagueZone
    {
        public MeshInstance3D Node;
        public Vector3 Pos;
        public double Until;
        public float TickLeft;
    }

    private readonly List<Bomb> _bombs = new();
    private readonly List<PlagueZone> _zones = new();
    private readonly List<(Node3D Node, double Until)> _traps = new();

    private PackedScene _bombScene;
    private PackedScene _trapScene;
    private MeshInstance3D _zoneVisual;
    private float _gateTimer;
    private bool _gateOpen = true;

    public override void _Ready()
    {
        base._Ready();
        if (WeaponId == "tar_back_incubator")
            GameEvents.EnemyDied += OnEnemyDied;
    }

    public override void _ExitTree()
    {
        if (WeaponId == "tar_back_incubator")
            GameEvents.EnemyDied -= OnEnemyDied;
    }

    /// Ветка спинного предмета: пустая строка — без гейта.
    private string BranchGate => WeaponId switch
    {
        "tar_back_web_bomb" or "tar_back_web_trap" => "range",
        "tar_back_incubator" or "tar_back_plague" => "toxin",
        "tar_back_jump" => "melee",
        _ => "",
    };

    private bool HasBranchWeapon(string branch)
    {
        var ids = branch switch
        {
            "range" => RangeIds,
            "toxin" => ToxinIds,
            "melee" => MeleeIds,
            _ => null,
        };
        if (ids == null || Owner == null) return true;
        foreach (var child in Owner.GetChildren())
        {
            if (child is AutoWeapon w && Array.IndexOf(ids, w.WeaponId) >= 0)
                return true;
        }
        return false;
    }

    protected override void OnTick(double delta)
    {
        // Гейт перепроверяем раз в 0,5 с; полёт бомб и зоны крутим всегда
        // (начатые эффекты не обрываем при смене оружия в руках).
        _gateTimer -= (float)delta;
        if (_gateTimer <= 0f)
        {
            _gateTimer = GateRecheckSec;
            _gateOpen = BranchGate.Length == 0 || HasBranchWeapon(BranchGate);
        }

        TickBombs(delta);
        TickTraps(delta);
        TickZones(delta);
    }

    protected override void OnAttackReady()
    {
        if (!_gateOpen) return;
        switch (WeaponId)
        {
            case "tar_back_web_bomb": ThrowBomb(); break;
            case "tar_back_web_trap": DropTrap(); break;
            case "tar_back_plague": CastPlague(); break;
            case "tar_back_jump": JumpNova(); break;
        }
    }

    // ---- Паутинная бомба ----

    private void ThrowBomb()
    {
        var target = FindTarget();
        if (target == null) return;

        var level = Current;
        float speed = Mathf.Max(level.ProjectileSpeed, 1f);
        float distance = GlobalPosition.DistanceTo(target.GlobalPosition);
        float flight = Mathf.Clamp(distance / speed, 0.35f, 1.2f);

        _bombScene ??= GD.Load<PackedScene>(
            "res://Objects/Models/Heroes/Tarantul/weapon/wpn_tarantul_web_bomb.glb");
        Node3D node;
        if (_bombScene != null)
        {
            node = _bombScene.Instantiate<Node3D>();
            GetTree().CurrentScene.AddChild(node);
        }
        else
        {
            node = new MeshInstance3D
            {
                Mesh = new SphereMesh { Radius = 0.18f, Height = 0.36f },
                MaterialOverride = new StandardMaterial3D
                {
                    ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                    AlbedoColor = Config.Tint,
                    EmissionEnabled = true,
                    Emission = Config.Tint,
                },
            };
            GetTree().CurrentScene.AddChild(node);
        }
        node.GlobalPosition = GlobalPosition + Vector3.Up * 1.2f;
        Fx.Flash(this, node.GlobalPosition, Config.Tint, 0.8f, 0.1f);

        // Анимация броска: контроллер — ребёнок ноды Visual (патtern MeleeSweep).
        if (Owner?.GetNodeOrNull("Visual") is Node3D visualNode)
        {
            if (visualNode is SuperheroSurvivors.Players.IHeroCombatFx fx)
                fx.PlayThrow();
            else
                foreach (var child in visualNode.GetChildren())
                    if (child is SuperheroSurvivors.Players.IHeroCombatFx fxc)
                    {
                        fxc.PlayThrow();
                        break;
                    }
        }

        _bombs.Add(new Bomb
        {
            Node = node,
            From = node.GlobalPosition,
            To = Targeting.LeadPosition(node.GlobalPosition, target, speed),
            FlightSec = flight,
            Elapsed = 0f,
            PeakY = 2.0f + distance * 0.12f,
        });
    }

    private void TickBombs(double delta)
    {
        for (int i = _bombs.Count - 1; i >= 0; i--)
        {
            var bomb = _bombs[i];
            bomb.Elapsed += (float)delta;
            float t = bomb.Elapsed / bomb.FlightSec;
            if (t >= 1f)
            {
                ExplodeBomb(bomb.To);
                bomb.Node.QueueFree();
                _bombs.RemoveAt(i);
                continue;
            }
            Vector3 pos = bomb.From.Lerp(bomb.To, t);
            pos.Y += Mathf.Sin(t * Mathf.Pi) * bomb.PeakY;
            bomb.Node.GlobalPosition = pos;
        }
    }

    private void ExplodeBomb(Vector3 blastPos)
    {
        var level = Current;
        float radius = Mathf.Max(level.AreaRadius * AreaScale(), DefaultZoneRadius * 0.7f);
        float radiusSq = radius * radius;
        foreach (var enemy in GameManager.Instance.Enemies)
        {
            if (!GodotObject.IsInstanceValid(enemy)) continue;
            Vector3 to = enemy.GlobalPosition - blastPos;
            to.Y = 0f;
            if (to.LengthSquared() > radiusSq) continue;
            DealDamage(enemy, level.Damage); // Slowed — из конфига уровня
        }
        Fx.Explosion(this, blastPos, radius, Config.Tint, life: 0.35f, withLight: false);
    }

    // ---- Паучья ловушка ----

    private void DropTrap()
    {
        var level = Current;
        float radius = Mathf.Max(level.AreaRadius * AreaScale(), 0.1f);

        // Притяжение к герою: импульс в направлении центра + замедление.
        Vector3 origin = GlobalPosition;
        float radiusSq = radius * radius;
        foreach (var enemy in GameManager.Instance.Enemies)
        {
            if (!GodotObject.IsInstanceValid(enemy)) continue;
            Vector3 to = origin - enemy.GlobalPosition;
            to.Y = 0f;
            if (to.LengthSquared() > radiusSq) continue;
            enemy.ApplyKnockback(to.Normalized() * 6f);
            enemy.ApplyStatus(new StatusApplication(StatusType.Slowed, 2f, 2));
        }

        // Визуал ловушки у ног на время жизни (Lifetime из данных, мин. 1 с).
        _trapScene ??= GD.Load<PackedScene>(
            "res://Objects/Models/Heroes/Tarantul/weapon/wpn_tarantul_web_trap.glb");
        if (_trapScene != null)
        {
            var node = _trapScene.Instantiate<Node3D>();
            GetTree().CurrentScene.AddChild(node);
            node.GlobalPosition = origin;
            float s = radius / 2f;
            node.Scale = new Vector3(s, 1f, s);
            _traps.Add((node, GameManager.Instance.GameTime
                + Mathf.Max(level.Lifetime, 1f)));
        }
        Fx.Shockwave(this, origin, radius, Config.Tint, 0.4f);
    }

    private void TickTraps(double delta)
    {
        double now = GameManager.Instance.GameTime;
        for (int i = _traps.Count - 1; i >= 0; i--)
        {
            if (now < _traps[i].Until) continue;
            _traps[i].Node.QueueFree();
            _traps.RemoveAt(i);
        }
    }

    // ---- Инкубатор ----

    /// Труп с ядом взрывается: урон и 1 стак яда соседям.
    private void OnEnemyDied(Enemy enemy, DamageResult result)
    {
        if (!_gateOpen || !GodotObject.IsInstanceValid(enemy)) return;
        if (!enemy.HasStatus(StatusType.Poisoned)) return;

        var level = Current;
        float radius = level.AreaRadius > 0f ? level.AreaRadius : IncubatorRadius;
        float radiusSq = radius * radius;
        Vector3 pos = enemy.GlobalPosition;
        foreach (var other in GameManager.Instance.Enemies)
        {
            if (!GodotObject.IsInstanceValid(other) || other == enemy) continue;
            Vector3 to = other.GlobalPosition - pos;
            to.Y = 0f;
            if (to.LengthSquared() > radiusSq) continue;
            DealDamage(other, level.Damage);
            other.ApplyStatus(new StatusApplication(StatusType.Poisoned, 3f, 1));
        }
        Fx.Explosion(this, pos, radius, Config.Tint, life: 0.3f, withLight: false);
    }

    // ---- Чумная зона ----

    private void CastPlague()
    {
        var level = Current;
        int want = Mathf.Max(level.Amount, 1);

        // Кандидаты — враги в дальности атаки; зоны ставим у случайных.
        var candidates = new List<Enemy>();
        float rangeSq = level.AttackRange * level.AttackRange;
        foreach (var enemy in GameManager.Instance.Enemies)
        {
            if (!GodotObject.IsInstanceValid(enemy) || enemy.IsDead) continue;
            if (enemy.GlobalPosition.DistanceSquaredTo(GlobalPosition) > rangeSq) continue;
            candidates.Add(enemy);
        }
        if (candidates.Count == 0) return;

        _zoneVisual ??= CreateZoneVisual();
        double until = GameManager.Instance.GameTime + Mathf.Max(level.Lifetime, 1f);
        float tick = level.TickInterval > 0f ? level.TickInterval : PlagueTickSec;
        for (int i = 0; i < want && candidates.Count > 0; i++)
        {
            var target = candidates[(int)GD.Randi() % candidates.Count];
            candidates.Remove(target);
            var node = _zoneVisual.Duplicate() as MeshInstance3D;
            GetTree().CurrentScene.AddChild(node);
            node.GlobalPosition = target.GlobalPosition;
            _zones.Add(new PlagueZone
            {
                Node = node,
                Pos = target.GlobalPosition,
                Until = until,
                TickLeft = 0f,
            });
        }
    }

    private void TickZones(double delta)
    {
        if (_zones.Count == 0) return;
        var level = Current;
        float radius = Mathf.Max(level.AreaRadius * 0.5f * AreaScale(), 0.1f);
        float radiusSq = radius * radius;
        double now = GameManager.Instance.GameTime;

        for (int i = _zones.Count - 1; i >= 0; i--)
        {
            var zone = _zones[i];
            if (now >= zone.Until)
            {
                zone.Node.QueueFree();
                _zones.RemoveAt(i);
                continue;
            }
            zone.TickLeft -= (float)delta;
            if (zone.TickLeft > 0f) continue;
            zone.TickLeft += level.TickInterval > 0f ? level.TickInterval : PlagueTickSec;

            foreach (var enemy in GameManager.Instance.Enemies)
            {
                if (!GodotObject.IsInstanceValid(enemy) || enemy.IsDead) continue;
                Vector3 to = enemy.GlobalPosition - zone.Pos;
                to.Y = 0f;
                if (to.LengthSquared() > radiusSq) continue;
                DealDamage(enemy, level.Damage);
                enemy.ApplyStatus(new StatusApplication(StatusType.Poisoned, 3f, 1));
            }
        }
    }

    private MeshInstance3D CreateZoneVisual()
    {
        float radius = Mathf.Max(Current.AreaRadius * 0.5f * AreaScale(), 0.1f);
        return new MeshInstance3D
        {
            Mesh = new CylinderMesh
            {
                TopRadius = radius,
                BottomRadius = radius,
                Height = 0.12f,
            },
            MaterialOverride = new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                AlbedoColor = new Color(Config.Tint, 0.35f),
                EmissionEnabled = true,
                Emission = Config.Tint,
            },
        };
    }

    // ---- Паучий прыжок ----

    /// Нова вокруг героя: урон всем в радиусе, отброс от героя, замедление
    /// из конфига уровня. Полнотелая анимация прыжка через IHeroCombatFx.
    private void JumpNova()
    {
        var level = Current;
        float radius = Mathf.Max(level.AreaRadius * AreaScale(), 0.1f);
        float radiusSq = radius * radius;
        Vector3 origin = GlobalPosition;

        if (Owner?.GetNodeOrNull("Visual") is Node3D visualNode)
        {
            if (visualNode is SuperheroSurvivors.Players.IHeroCombatFx fx)
                fx.PlayJump();
            else
                foreach (var child in visualNode.GetChildren())
                    if (child is SuperheroSurvivors.Players.IHeroCombatFx fxc)
                    {
                        fxc.PlayJump();
                        break;
                    }
        }

        foreach (var enemy in GameManager.Instance.Enemies)
        {
            if (!GodotObject.IsInstanceValid(enemy)) continue;
            Vector3 to = enemy.GlobalPosition - origin;
            to.Y = 0f;
            if (to.LengthSquared() > radiusSq) continue;
            DealDamage(enemy, level.Damage); // отброс — из конфига, статусы тоже
        }
        Fx.Shockwave(this, origin, radius, Config.Tint, 0.4f);
    }
}
