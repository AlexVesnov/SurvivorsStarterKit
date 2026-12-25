using Godot;
using System.Collections.Generic;
using SuperheroSurvivors.Combat;
using SuperheroSurvivors.Core;

/// Авто-оружие (M6, Титановые клинки / «Нагината»): мгновенный удар
/// сектором ArcAngle перед героем — урон всем врагам в радиусе AttackRange
/// внутри сектора, отброс из конфига. Мгновенное оружие (без снарядов):
/// дистанция поиска цели = дистанция удара, никакого EffectiveRange.
/// Визуал — лента FxRibbon по дуге сектора (цвет Tint конфига).
/// Грейд-эффекты (4в): Нагината — SlowVulnerability (замедление + уязвимость
/// замедлённых); Титановые клинки — HeavyStrike (усиленный удар раз в N с).
public partial class MeleeSweep : AutoWeapon
{
    private const float ArcSec = 0.15f;
    private const int ArcSegments = 10;
    /// Длительность замедления/уязвимости Нагинаты, с.
    private const float SlowVulnSec = 2f;
    /// Множитель урона усиленного удара Титановых клинков.
    private const float HeavyStrikeMult = 3f;

    /// Накопление времени к усиленному удару (Титановые клинки).
    private float _heavyCharge;

    protected override void OnAttackReady()
    {
        var first = FindTarget();
        if (first == null) return;

        var level = Current;

        // Титановые клинки (HeavyStrike): удар ×3 каждые Param с (фиол —
        // Param1, оранж — Param2). Накопление — по фактическому кулдауну.
        bool heavy = false;
        if (HasGradeEffect(WeaponGradeEffect.HeavyStrike))
        {
            float period = GradeEffectEnhanced
                ? Config.GradeEffectParam2
                : Config.GradeEffectParam1;
            _heavyCharge += CurrentCooldown();
            if (_heavyCharge >= period) { _heavyCharge = 0f; heavy = true; }
        }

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
            DealDamage(enemy, level.Damage * (heavy ? HeavyStrikeMult : 1f));

            // Нагината (SlowVulnerability): замедление Param1 (доля; стаки =
            // Param1 / 10% — шаг Slowed) и замедлённые получают +Param2 урона.
            if (HasGradeEffect(WeaponGradeEffect.SlowVulnerability))
            {
                int stacks = Mathf.Max(1, Mathf.RoundToInt(Config.GradeEffectParam1 / 0.1f));
                enemy.ApplyStatus(new StatusApplication(StatusType.Slowed, SlowVulnSec, stacks));
                if (enemy.HasStatus(StatusType.Slowed))
                    enemy.ApplyVulnerable(Config.GradeEffectParam2, SlowVulnSec);
            }
        }

        if (Config.MeleeBeam)
            DrawBeam(origin, facing, Mathf.Min(range, 4.5f));
        else
            DrawArc(origin, facing, Mathf.Min(range, 3.5f), halfArc);

        // Рикошет/Тарантул: взмах верхней части тела в такт удару.
        // Контроллер — ребёнок ноды Visual (FBX-инстанс), поэтому ищем
        // и среди детей; у OMA ноды с интерфейсом нет — вызов пропускается.
        if (Owner?.GetNodeOrNull("Visual") is Node3D visualNode)
        {
            if (visualNode is SuperheroSurvivors.Players.IHeroCombatFx fx)
                fx.PlayMeleeSwing(WeaponId, SlotInstance);
            else
                foreach (var child in visualNode.GetChildren())
                    if (child is SuperheroSurvivors.Players.IHeroCombatFx fxc)
                    {
                        fxc.PlayMeleeSwing(WeaponId, SlotInstance);
                        break;
                    }
        }
        if (heavy)
            Fx.Explosion(this, origin + facing * Mathf.Min(range, 3.5f),
                Mathf.Min(range, 3.5f) * 0.7f, Config.Tint, life: 0.3f, withLight: false);
    }

    /// Резак (24.11): короткий огненный луч ближней дистанции — широкий
    /// тёплый ореол + яркое ядро + вспышка в точке удара.
    private void DrawBeam(Vector3 origin, Vector3 facing, float length)
    {
        var a = origin + Vector3.Up * 0.6f;
        var b = a + facing * length;
        var line = new List<Vector3> { a, b };
        FxRibbon.Stroke(this, line, 0.4f, new Color(Config.Tint, 0.55f), ArcSec * 1.4f);
        FxRibbon.Stroke(this, line, 0.16f, Config.Tint, ArcSec * 1.4f);
        Fx.Flash(this, b, Config.Tint, 0.9f, 0.14f);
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
        // Взмах (24.11): широкий приглушённый «воздух» + яркое ядро лезвия
        FxRibbon.Stroke(this, points, 0.55f, new Color(Config.Tint, 0.5f), ArcSec);
        FxRibbon.Stroke(this, points, 0.22f, Config.Tint, ArcSec);
        // вспышка на гребне дуги — точка максимума взмаха
        float crest = baseAngle + halfArc * 0.4f;
        var crestPos = origin + new Vector3(Mathf.Sin(crest) * radius, 0.4f, Mathf.Cos(crest) * radius);
        Fx.Flash(this, crestPos, Config.Tint, 0.6f, 0.1f);
    }
}
