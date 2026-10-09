using Godot;
using System.Collections.Generic;
using SuperheroSurvivors.Combat;
using SuperheroSurvivors.Core;

/// Авто-оружие: разряд в ближайшего врага, затем цепочка переходов
/// (Bounces) к следующим целям в SeekRadius. Одна цель не бьётся дважды
/// за разряд. Урон по глубине цепи падает по DamageFalloff (у молнии 0,9,
/// пол FalloffFloor) — рещение владельца: падение минимальное.
/// Механика общая с отскоком: переход к цели = «отскок со скоростью
/// мгновенно» (Targeting.NextTarget).
public partial class ChainLightning : AutoWeapon
{
    private const float BoltSec = 0.15f;   // как долго видна молния
    private const float BoltJag = 0.35f;   // амплитуда излома сегмента

    private MeshInstance3D _bolt;
    private ImmediateMesh _mesh;

    public override void _Ready()
    {
        _mesh = new ImmediateMesh();
        _bolt = new MeshInstance3D { Mesh = _mesh };
        var material = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            AlbedoColor = new Color(1f, 0.95f, 0.4f),
            EmissionEnabled = true,
            Emission = new Color(1f, 0.9f, 0.3f),
        };
        _bolt.MaterialOverride = material;
        AddChild(_bolt);
    }

    protected override void OnAttackReady()
    {
        var first = FindTarget();
        if (first == null) return;

        var level = Current;
        int jumps = 1 + level.Bounces; // L1: Bounces=0 — один целевой удар
        float seekRadius = Mathf.Max(level.SeekRadius * AreaScale(), 0.01f);

        var exclude = new HashSet<Enemy> { first };
        var points = new List<Vector3> { Muzzle() };
        var current = first;

        for (int i = 0; i < jumps; i++)
        {
            points.Add(current.GlobalPosition + Vector3.Up * 0.5f);
            float damage = level.Damage * TargetingMath.ChainMultiplier(
                level.DamageFalloff, level.FalloffFloor, i);
            DealDamage(current, damage);

            var next = Targeting.NextTarget(current.GlobalPosition, exclude, seekRadius);
            if (next == null) break;
            exclude.Add(next);
            current = next;
        }

        DrawBolt(points);
    }

    private Vector3 Muzzle() => GlobalPosition + new Vector3(0, 0.6f, 0);

    private void DrawBolt(List<Vector3> points)
    {
        _mesh.ClearSurfaces();
        if (points.Count < 2) return;

        _mesh.SurfaceBegin(Mesh.PrimitiveType.Lines);
        for (int i = 0; i < points.Count - 1; i++)
        {
            // Каждый сегмент — 4 звена с поперечным изломом (зигзаг молнии).
            Vector3 a = points[i];
            Vector3 b = points[i + 1];
            for (int k = 0; k < 4; k++)
            {
                Vector3 p0 = a.Lerp(b, k / 4f);
                Vector3 p1 = a.Lerp(b, (k + 1) / 4f);
                if (k > 0 || k < 3)
                {
                    Vector3 mid = (p0 + p1) * 0.5f;
                    Vector3 dir = (b - a).Normalized();
                    Vector3 side = new(-dir.Z, 0, dir.X);
                    mid += side * (float)GD.RandRange(-BoltJag, BoltJag);
                    _mesh.SurfaceAddVertex(p0);
                    _mesh.SurfaceAddVertex(mid);
                    _mesh.SurfaceAddVertex(mid);
                    _mesh.SurfaceAddVertex(p1);
                }
                else
                {
                    _mesh.SurfaceAddVertex(p0);
                    _mesh.SurfaceAddVertex(p1);
                }
            }
        }
        _mesh.SurfaceEnd();
        HideBoltAfter(BoltSec);
    }

    private async void HideBoltAfter(float seconds)
    {
        await ToSignal(GetTree().CreateTimer(seconds), SceneTreeTimer.SignalName.Timeout);
        _mesh.ClearSurfaces();
    }
}
