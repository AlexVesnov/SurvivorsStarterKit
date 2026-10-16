using Godot;
using System.Collections.Generic;
using SuperheroSurvivors.Combat;
using SuperheroSurvivors.Core;

/// Авто-оружие (M6, Титановые клинки / «Нагината»): мгновенный удар
/// сектором ArcAngle перед героем — урон всем врагам в радиусе AttackRange
/// внутри сектора, отброс из конфига. Мгновенное оружие (без снарядов):
/// дистанция поиска цели = дистанция удара, никакого EffectiveRange.
/// Визуал — лента FxRibbon по дуге сектора (цвет Tint конфига).
public partial class MeleeSweep : AutoWeapon
{
    private const float ArcSec = 0.15f;
    private const int ArcSegments = 10;

    protected override void OnAttackReady()
    {
        var first = FindTarget();
        if (first == null) return;

        var level = Current;
        Vector3 origin = GlobalPosition;
        Vector3 facing = first.GlobalPosition - origin;
        facing.Y = 0;
        facing = facing.Normalized();

        float range = EffectiveRange(); // M8.2: + флэт-бонус дальности (мили ×0,5)
        float halfArc = Mathf.DegToRad(level.ArcAngle) * 0.5f;

        foreach (var enemy in GameManager.Instance.Enemies)
        {
            if (!GodotObject.IsInstanceValid(enemy)) continue;
            Vector3 to = enemy.GlobalPosition - origin;
            to.Y = 0;
            float dist = to.Length();
            if (dist > range) continue;
            // Враг на герое (dist≈0) бьётся всегда; иначе — проверка сектора.
            if (dist > 0.01f && facing.AngleTo(to / dist) > halfArc) continue;
            DealDamage(enemy, level.Damage);
        }

        DrawArc(origin, facing, Mathf.Min(range, 3.5f), halfArc);
    }

    private void DrawArc(Vector3 origin, Vector3 facing, float radius, float halfArc)
    {
        float baseAngle = Mathf.Atan2(facing.X, facing.Z);
        var points = new List<Vector3>(ArcSegments + 1);
        for (int i = 0; i <= ArcSegments; i++)
        {
            float angle = baseAngle - halfArc + halfArc * 2f * i / ArcSegments;
            points.Add(origin + new Vector3(Mathf.Sin(angle) * radius, 0.4f, Mathf.Cos(angle) * radius));
        }
        FxRibbon.Stroke(this, points, 0.25f, Config.Tint, ArcSec);
    }
}
