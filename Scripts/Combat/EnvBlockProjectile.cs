using Godot;
using SuperheroSurvivors.Combat;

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

    public override void _PhysicsProcess(double delta)
    {
        var to = GlobalPosition;
        if (_hasPrev)
        {
            var query = PhysicsRayQueryParameters3D.Create(_prevPos, to, TallEnvMask);
            query.CollideWithAreas = false;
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
