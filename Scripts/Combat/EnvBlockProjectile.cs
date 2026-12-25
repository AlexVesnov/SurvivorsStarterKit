using Godot;
using SuperheroSurvivors.Combat;
using SuperheroSurvivors.Diagnostics;

/// Блокировка снаряда высокими объектами окружения (решение 22.11):
/// автобус, пикап, минивэн, киоск сидят на слое 5 (mask 16) — снаряд
/// каждый физтик прокидывает луч от позиции прошлого тика к текущей
/// и гасится о высокий объект. Низкие объекты (седаны, фонари, баки,
/// остановка) снаряд пролетает НАД — по дизайну, чтобы припаркованные
/// машины не «съедали» автоатаки. Симметрично для пуль героя и
/// снарядов врагов (у врагов — тот же рейкаст инлайн в коде).
public partial class EnvBlockProjectile : RigidBody3D
{
    /// Слой 5: высокие объекты окружения.
    public const uint TallEnvMask = 16;

    private Vector3 _prevPos;
    private bool _hasPrev;

    /// Сброс межтикового состояния при повторном выпуске из пула
    /// (баг плейтеста 06.12: «огнестрел молчит с первых секунд уровня»).
    /// Без сброса первый физ-тик новой жизни прокидывает луч от точки
    /// гашения ПРОШЛОГО выпуска к новой позиции у дула — отрезок через
    /// весь участок боя, и любой высокий объект на нём гасит пулю
    /// мгновенно и невидимо. Пул статический и переживает перезапуск
    /// уровня — после первой такой гибели сломан каждый заход.
    /// Тот же сброс делает EnemyProjectile.Launch для снарядов врагов.
    public void ResetTracking()
    {
        _prevPos = default;
        _hasPrev = false;
    }

    public override void _PhysicsProcess(double delta)
    {
        var to = GlobalPosition;
        if (_hasPrev)
        {
            var query = PhysicsRayQueryParameters3D.Create(_prevPos, to, TallEnvMask);
            query.CollideWithAreas = false;
            if (PerfCounters.Enabled) PerfCounters.Raycasts++;
            var hit = GetWorld3D().DirectSpaceState.IntersectRay(query);
            if (hit.Count > 0)
            {
                // Пулинг (этап C): пулевой снаряд — в пул, чужой — QueueFree
                // (Release сам различает по метке pool_key).
                ProjectilePool.Release(this);
                return;
            }
        }
        _prevPos = to;
        _hasPrev = true;
    }
}
