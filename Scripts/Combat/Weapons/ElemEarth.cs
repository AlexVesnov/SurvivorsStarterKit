using Godot;
using System.Collections.Generic;
using SuperheroSurvivors.Combat;
using SuperheroSurvivors.Core;
using SuperheroSurvivors.Players;

/// Руки стихии Земля Элементалиста (15.12) — призывы с анимацией Summon
/// (хук PlayThrow), один класс, режим по WeaponId:
/// — elem_stalks «Стебли»: удар по короткой линии в сторону цели —
///   все враги в прямоугольнике (длина AttackRange, ширина AreaRadius)
///   получают урон; вдоль линии на 0.7 с вылезают модели стеблей
///   (Config.ModelPath, фолбэк — конусы в цвете Tint);
/// — elem_stone_spikes «Шип»: зона шипов под целью (Lifetime сек, тик
///   TickInterval — по дизайну 0.5 с, урон при появлении НЕ наносится);
///   модель шипов стоит в центре зоны. Замедление — статус из конфига.
public partial class ElemEarth : AutoWeapon
{
    /// Ширина линии стеблей, если AreaRadius в данных 0.
    private const float DefaultLineWidth = 1.6f;
    /// Время жизни визуала вылезших стеблей.
    private const float StalkVisualSec = 0.7f;
    /// Радиус зоны шипов, если AreaRadius в данных 0.
    private const float DefaultSpikeRadius = 2.2f;
    /// Ритм тика зоны шипов, если TickInterval в данных 0.
    private const float SpikeTickSec = 0.5f;

    private class SpikeZone
    {
        public Node3D Node;
        public Vector3 Pos;
        public double Until;
        public float TickLeft; // первый тик через TickInterval (урона при появлении нет)
    }

    private readonly List<SpikeZone> _zones = new();
    private readonly List<(Node3D Node, double Until)> _visuals = new();

    protected override void OnAttackReady()
    {
        var target = FindTarget();
        if (target == null) return;
        switch (WeaponId)
        {
            case "elem_stalks":
                StalkLine(target);
                PlayHeroFx(fx => fx.PlayThrow());
                break;
            case "elem_stone_spikes":
                RaiseSpikes(target);
                PlayHeroFx(fx => fx.PlayThrow());
                break;
        }
    }

    // ---- Стебли ----

    private void StalkLine(Enemy target)
    {
        var level = Current;
        Vector3 origin = GlobalPosition;
        Vector3 dir = target.GlobalPosition - origin;
        dir.Y = 0f;
        dir = dir.Normalized();
        float length = Mathf.Max(level.AttackRange, 1f);
        float width = Mathf.Max(
            (level.AreaRadius > 0f ? level.AreaRadius : DefaultLineWidth) * AreaScale(), 0.2f);
        float halfW = width * 0.5f;

        foreach (var enemy in GameManager.Instance.Enemies)
        {
            if (!GodotObject.IsInstanceValid(enemy) || enemy.IsDead) continue;
            Vector3 to = enemy.GlobalPosition - origin;
            to.Y = 0f;
            float along = to.Dot(dir);
            if (along < 0f || along > length) continue;
            Vector3 perp = to - dir * along;
            if (perp.Length() > halfW + 0.4f) continue;
            DealDamage(enemy, level.Damage);
        }

        SpawnStalkVisuals(origin, dir, length);
        Fx.Shockwave(this, origin + dir * (length * 0.5f), width * 0.8f, Config.Tint, 0.3f);
    }

    /// Модели стеблей вдоль линии — на StalkVisualSec, потом освобождаются.
    private void SpawnStalkVisuals(Vector3 origin, Vector3 dir, float length)
    {
        int count = 3;
        for (int i = 0; i < count; i++)
        {
            float t = (i + 0.5f) / count;
            Node3D node = null;
            if (!string.IsNullOrEmpty(Config.ModelPath))
            {
                var scene = GD.Load<PackedScene>(Config.ModelPath);
                if (scene != null)
                {
                    node = scene.Instantiate<Node3D>();
                    GetTree().CurrentScene.AddChild(node);
                }
            }
            if (node == null)
            {
                node = new MeshInstance3D
                {
                    Mesh = new CylinderMesh { TopRadius = 0.06f, BottomRadius = 0.12f, Height = 1.2f },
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
            node.GlobalPosition = origin + dir * (length * t);
            _visuals.Add((node, GameManager.Instance.GameTime + StalkVisualSec));
        }
    }

    // ---- Шип ----

    private void RaiseSpikes(Enemy target)
    {
        var level = Current;
        float radius = Mathf.Max(
            (level.AreaRadius > 0f ? level.AreaRadius : DefaultSpikeRadius) * AreaScale(), 0.3f);
        float tick = level.TickInterval > 0f ? level.TickInterval : SpikeTickSec;
        double until = GameManager.Instance.GameTime + Mathf.Max(level.Lifetime, 1f);

        Node3D node = null;
        if (!string.IsNullOrEmpty(Config.ModelPath))
        {
            var scene = GD.Load<PackedScene>(Config.ModelPath);
            if (scene != null)
            {
                node = scene.Instantiate<Node3D>();
                GetTree().CurrentScene.AddChild(node);
                node.GlobalPosition = target.GlobalPosition;
                float s = radius / 2f;
                node.Scale = new Vector3(s, 1f, s);
            }
        }
        if (node == null)
        {
            node = new MeshInstance3D
            {
                Mesh = new CylinderMesh
                {
                    TopRadius = radius, BottomRadius = radius, Height = 0.14f,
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
            GetTree().CurrentScene.AddChild(node);
            node.GlobalPosition = target.GlobalPosition;
        }

        // Урон при появлении не наносится (дизайн) — первый тик через `tick`.
        _zones.Add(new SpikeZone
        {
            Node = node,
            Pos = target.GlobalPosition,
            Until = until,
            TickLeft = tick,
        });
    }

    protected override void OnTick(double delta)
    {
        double now = GameManager.Instance.GameTime;

        for (int i = _visuals.Count - 1; i >= 0; i--)
        {
            if (now < _visuals[i].Until) continue;
            _visuals[i].Node.QueueFree();
            _visuals.RemoveAt(i);
        }

        var level = Current;
        float radius = Mathf.Max(
            (level.AreaRadius > 0f ? level.AreaRadius : DefaultSpikeRadius) * AreaScale(), 0.3f);
        float rSq = radius * radius;
        float tick = level.TickInterval > 0f ? level.TickInterval : SpikeTickSec;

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
            zone.TickLeft += tick;

            foreach (var enemy in GameManager.Instance.Enemies)
            {
                if (!GodotObject.IsInstanceValid(enemy) || enemy.IsDead) continue;
                Vector3 to = enemy.GlobalPosition - zone.Pos;
                to.Y = 0f;
                if (to.LengthSquared() > rSq) continue;
                DealDamage(enemy, level.Damage); // замедление — из конфига
            }
        }
    }
}
