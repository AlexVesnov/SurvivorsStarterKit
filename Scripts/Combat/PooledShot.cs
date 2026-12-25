using Godot;
using System.Collections.Generic;
using SuperheroSurvivors.Diagnostics;

namespace SuperheroSurvivors.Combat;

/// Жизненный цикл пуль одного оружия (этап C) — обёртка над ProjectilePool
/// под паттерн «выстрел → HitBox.BodyEntered → пробития/смерть → таймер
/// жизни». Оружие держит экземпляр, Spawn вызывает на каждый выстрел,
/// обработчик попаданий оружие задаёт сама (отскоки/пробития/статусы).
///
/// Две гонки закрыты явно:
/// — повторная подписка: прежний обработчик пули из пула снимается,
///   иначе дубли урона;
/// — таймер жизни против переиспользования: у каждого выпуска токен
///   поколения, старый таймер пулю новой жизни не убьёт.
public sealed class PooledShot
{
    private readonly Node _owner;
    private readonly PackedScene _prefab;

    private readonly Dictionary<RigidBody3D, Area3D.BodyEnteredEventHandler> _handlers = new();
    private readonly HashSet<RigidBody3D> _active = new();
    private readonly Dictionary<RigidBody3D, int> _generation = new();

    public PooledShot(Node owner, PackedScene prefab)
    {
        _owner = owner;
        _prefab = prefab;
    }

    /// Выстрел: пуля из пула, позиция/скорость, обработчик попаданий,
    /// таймер жизни. Возврат пули в пул — из обработчика через Return.
    public RigidBody3D Spawn(Vector3 startPos, Vector3 velocity,
        Area3D.BodyEnteredEventHandler onBodyEntered, float lifetime)
    {
        var tree = _owner.GetTree();
        var parent = tree.CurrentScene ?? (Node)tree.Root;
        var bullet = ProjectilePool.Get<RigidBody3D>(tree, _prefab, parent);
        bullet.GlobalPosition = startPos;
        bullet.LinearVelocity = velocity;
        // Пуля из пула: сбросить межтиковый рейкаст блока объектов, иначе
        // первый тик новой жизни гасит её лучом от точки гибели прошлой
        // (баг «огнестрел молчит», см. EnvBlockProjectile.ResetTracking).
        if (bullet is EnvBlockProjectile envBlock) envBlock.ResetTracking();

        // Обработчик подписываем ПОСЛЕ входа в дерево (в Acquire): совпадение
        // с врагом в кадр спавна теряется — как и в допулной версии.
        var hitBox = bullet.GetNode<Area3D>("HitBox");
        if (_handlers.TryGetValue(bullet, out var old))
        {
            hitBox.BodyEntered -= old;
            _handlers.Remove(bullet);
        }
        _active.Add(bullet);
        int gen = NextGen(bullet);
        _handlers[bullet] = onBodyEntered;
        hitBox.BodyEntered += onBodyEntered;

        DespawnAfter(bullet, lifetime, gen);
        return bullet;
    }

    /// Вернуть пулю в пул (после последнего пробития, немедленно или по
    /// таймеру жизни). Повторный вызов за выпуск безопасен: первый
    /// возврат «закрывает» выпуск, остальные — мимо.
    public void Return(RigidBody3D bullet)
    {
        if (!_active.Remove(bullet)) return;
        if (_handlers.TryGetValue(bullet, out var h))
        {
            bullet.GetNode<Area3D>("HitBox").BodyEntered -= h;
            _handlers.Remove(bullet);
        }
        ProjectilePool.Release(bullet);
    }

    private int NextGen(RigidBody3D bullet)
    {
        int g = _generation.TryGetValue(bullet, out var cur) ? cur + 1 : 1;
        _generation[bullet] = g;
        return g;
    }

    private async void DespawnAfter(RigidBody3D bullet, float seconds, int gen)
    {
        if (PerfCounters.Enabled) PerfCounters.PooledShotTimers++;
        await _owner.ToSignal(_owner.GetTree().CreateTimer(seconds), SceneTreeTimer.SignalName.Timeout);
        // Пуля жива, токен совпал (не переиспользована) и не возвращена
        // раньше (попадание/гащение) — таймер жизни истёк, возвращаем в пул.
        if (!GodotObject.IsInstanceValid(bullet)) return;
        if (_generation.TryGetValue(bullet, out var cur) && cur == gen && _active.Contains(bullet))
            Return(bullet);
    }
}
