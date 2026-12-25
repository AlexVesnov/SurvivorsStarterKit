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
    private const float BoltWidth = 0.12f; // толщина ленты молнии, м
    private const int BoltLinks = 4;       // звеньев зигзага на сегмент цепи

    private MeshInstance3D _bolt;
    private ImmediateMesh _mesh;

    public override void _Ready()
    {
        base._Ready();
        _mesh = new ImmediateMesh();
        // Вершины меша строятся в МИРОВЫХ координатах (Muzzle() и позиции
        // врагов), а нода оружия — ребёнок игрока с его трансформом. Без
        // TopLevel к мировым координатам вершин прибавлялся трансформ игрока:
        // молния рисовалась со смещением на позицию героя — отсюда «бьёт из
        // рандомного места в рандомное». TopLevel = лента живёт в мировом
        // пространстве; она всё равно перерисовывается каждым выстрелом.
        _bolt = new MeshInstance3D { Mesh = _mesh, TopLevel = true };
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

    private Vector3 Muzzle() => MuzzleWorldPosition();

    private void DrawBolt(List<Vector3> points)
    {
        _mesh.ClearSurfaces();
        if (points.Count < 2) return;

        // PrimitiveType.Lines рисует ровно 1 px — сверху с расстояния молния
        // невидима. Рисуем треугольной лентой заданной толщины: собираем
        // зигзаг-полилинию по всем сегментам цепи, затем на каждом звене
        // строим пару треугольников шириной BoltWidth в горизонтальной
        // плоскости (камера смотрит сверху, лента видна всегда).
        var line = new List<Vector3>();
        for (int i = 0; i < points.Count - 1; i++)
        {
            Vector3 a = points[i];
            Vector3 b = points[i + 1];
            if (line.Count == 0) line.Add(a);
            for (int k = 0; k < BoltLinks; k++)
            {
                Vector3 p0 = a.Lerp(b, k / (float)BoltLinks);
                Vector3 p1 = a.Lerp(b, (k + 1) / (float)BoltLinks);
                // Прямые крайние звенья, изломанные средние (&&, не ||).
                if (k > 0 && k < BoltLinks - 1)
                {
                    Vector3 mid = (p0 + p1) * 0.5f;
                    Vector3 dir = (b - a).Normalized();
                    Vector3 side = new(-dir.Z, 0, dir.X);
                    line.Add(mid + side * (float)GD.RandRange(-BoltJag, BoltJag));
                }
                line.Add(p1);
            }
        }

        // FX-2: два слоя ленты — широкое аддитивное свечение + узкое белое
        // ядро. Сверху читается яркая молния с мягким ореолом, а не линия.
        _mesh.SurfaceBegin(Mesh.PrimitiveType.Triangles);
        EmitRibbon(line, BoltWidth * 2.6f);
        _mesh.SurfaceEnd();
        _mesh.SurfaceSetMaterial(0, MakeBoltMat(new Color(1f, 0.9f, 0.3f, 0.4f), additive: true));

        _mesh.SurfaceBegin(Mesh.PrimitiveType.Triangles);
        EmitRibbon(line, BoltWidth);
        _mesh.SurfaceEnd();
        _mesh.SurfaceSetMaterial(1, MakeBoltMat(new Color(1f, 1f, 0.9f), additive: false));

        // Вспышки на точках цепи (дульный срез + каждая поражённая цель).
        for (int i = 1; i < points.Count; i++)
            Fx.Flash(this, points[i], new Color(1f, 0.9f, 0.35f), 0.6f, 0.12f);

        HideBoltAfter(BoltSec);
    }

    private static StandardMaterial3D MakeBoltMat(Color color, bool additive)
    {
        return new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            AlbedoColor = color,
            EmissionEnabled = true,
            Emission = color,
            EmissionEnergyMultiplier = additive ? 1.8f : 1.2f,
            Transparency = additive ? BaseMaterial3D.TransparencyEnum.Alpha : BaseMaterial3D.TransparencyEnum.Disabled,
            BlendMode = additive ? BaseMaterial3D.BlendModeEnum.Add : BaseMaterial3D.BlendModeEnum.Mix,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled, // лента видна с любой стороны
        };
    }

    /// Заливка зигзаг-полилинии треугольной лентой заданной ширины.
    private void EmitRibbon(List<Vector3> line, float width)
    {
        float half = width * 0.5f;
        for (int i = 0; i < line.Count - 1; i++)
        {
            Vector3 a = line[i];
            Vector3 b = line[i + 1];
            Vector3 dir = (b - a);
            dir.Y = 0;
            if (dir.LengthSquared() < 1e-8f) continue; // вырожденное звено
            dir = dir.Normalized();
            Vector3 side = new(-dir.Z, 0, dir.X);
            side *= half;
            EmitQuad(a - side, a + side, b - side, b + side);
        }
    }

    private void EmitQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
    {
        // Два треугольника: a-b-c и a-c-d. Отключённый backface-culling
        // у материала не обязателен, но порядок вершин держим стрелочным.
        _mesh.SurfaceAddVertex(a);
        _mesh.SurfaceAddVertex(b);
        _mesh.SurfaceAddVertex(c);
        _mesh.SurfaceAddVertex(a);
        _mesh.SurfaceAddVertex(c);
        _mesh.SurfaceAddVertex(d);
    }

    private async void HideBoltAfter(float seconds)
    {
        await ToSignal(GetTree().CreateTimer(seconds), SceneTreeTimer.SignalName.Timeout);
        if (!IsInstanceValid(_mesh)) return; // оружие могли освободить до таймаута
        _mesh.ClearSurfaces();
    }
}
