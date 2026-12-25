using Godot;
using System;
using System.Collections.Generic;
using SuperheroSurvivors.Diagnostics;

namespace SuperheroSurvivors.Combat;

/// Глобальный пул узлов снарядов (этап C плана производительности):
/// пули/ракеты/гранаты/вражеские снаряды переиспользуются вместо связки
/// Instantiate+QueueFree на каждый выстрел — убираем пики создания и
/// уничтожения нод (и сопутствующий GC) в плотном бою. Ключ пула —
/// сцена префаба (или шаблонная нода, собранная в коде: визуалы ракет
/// «Залпа» и гранат «Кувалды» префабом не являются).
///
/// Возвращённые узлы держим ВНЕ ДЕРЕВА СЦЕН (в статическом стеке): у узла
/// вне дерева ни обработки, ни физики, ни мониторинга Area — «пауза»
/// бесплатная, а пересоздание поддерева (меши/материалы трассера)
/// не тратится. Узел помечен метой pool_key — Release находит по ней
/// свой стек, поэтому снаряд может вернуть себя в пул из собственного
/// скрипта (гашение о высокие объекты, таймер жизни, попадание).
public static class ProjectilePool
{
    public const string PoolKeyMeta = "pool_key";
    private const string ActiveMeta = "pool_active";

    private static readonly Dictionary<long, Stack<Node3D>> Pools = new();

    /// PERF-01: gauges вычисляются только по запросу харнесса. ActiveMeta
    /// закрывает и обычный Release, и удаление старой сцены без Release.
    public static int DebugActiveCount { get; private set; }
    public static int DebugCachedCount
    {
        get
        {
            int count = 0;
            foreach (var stack in Pools.Values) count += stack.Count;
            return count;
        }
    }

    public static IReadOnlyDictionary<string, int> DebugPoolSnapshot()
    {
        var result = new Dictionary<string, int>();
        foreach (var pair in Pools) result[pair.Key.ToString()] = pair.Value.Count;
        return result;
    }

    /// Взять узел из пула (или инстанцировать префаб) и добавить в parent.
    public static T Get<T>(SceneTree tree, PackedScene prefab, Node parent) where T : Node3D
        => Acquire(tree, prefab, parent, () => prefab.Instantiate<T>());

    /// Взять дубликат шаблонной ноды: визуалы «Залпа»/«Кувалды» собираются
    /// в коде, префаба-сцены нет — ключ пула сама шаблонная нода.
    public static T GetTemplate<T>(SceneTree tree, T template, Node parent) where T : Node3D
        => Acquire(tree, template, parent, () => (T)template.Duplicate());

    private static T Acquire<T>(SceneTree tree, GodotObject key, Node parent, Func<T> factory) where T : Node3D
    {
        long id = (long)key.GetInstanceId();
        T node = null;
        if (Pools.TryGetValue(id, out var stack))
        {
            // Страховка: невалидный узел (был уничтожен мимо пула) пропускаем.
            while (node == null && stack.Count > 0)
            {
                var candidate = stack.Pop();
                if (GodotObject.IsInstanceValid(candidate)) node = (T)candidate;
            }
        }
        if (node != null)
        {
            // Повторный вход в дерево: _Ready не повторяется, состояние
            // сбрасываем сами (Freeze/скорость — ниже, остальное — владельцем).
            parent.AddChild(node);
        }
        else
        {
            node = factory();
            node.SetMeta(PoolKeyMeta, id);
            node.TreeExiting += () => OnNodeExiting(node);
            parent.AddChild(node);
            if (PerfCounters.Enabled) PerfCounters.PoolCreated++;
        }
        if (PerfCounters.Enabled) PerfCounters.PoolAcquires++;
        if (!node.HasMeta(ActiveMeta))
        {
            node.SetMeta(ActiveMeta, true);
            DebugActiveCount++;
        }
        node.Visible = true;
        // Возврат в пул завершается отложенно — метку запроса снимаем
        // при каждой выдаче (уже лежащим в стеке она не мешает, но чисто).
        if (node.HasMeta(ReleasingMeta)) node.RemoveMeta(ReleasingMeta);
        if (node is RigidBody3D rb)
        {
            rb.Freeze = false;
            rb.LinearVelocity = Vector3.Zero;
            rb.AngularVelocity = Vector3.Zero;
        }
        return node;
    }

    /// Мета «возврат в пул запрошен»: стоит между запросом и фактическим
    /// отцеплением (отложенным, см. ниже) — повторные Release в окне
    /// игнорируем, чтобы узел не лёг в стек дважды.
    private static readonly StringName ReleasingMeta = "pool_releasing";

    /// Вернуть узел в пул. Безопасна к повторному вызову: узел вне дерева
    /// (уже возвращён) — второй вызов ничего не делает. Не-пулевой узел
    /// уничтожается QueueFree как раньше — страховка для чужих сцен.
    ///
    /// Отцепление — ОТЛОЖЕННОЕ (CallDeferred): Return зовётся из обработчика
    /// попадания (BodyEntered — физический колбэк), а немедленный RemoveChild
    /// там запрещён движком («Removing a CollisionObject node during a
    /// physics callback is not allowed») — пуля в упор возвращала пул в
    /// полусломанное состояние (баг плейтеста 06.12: «Гром в ближнем бою
    /// переставал работать», росло число зависших нод). Немедленно глушим
    /// только видимость/физику — снаряд перестаёт участвовать в игре ещё
    /// до фактического выхода из дерева.
    public static void Release(Node3D node)
    {
        if (!GodotObject.IsInstanceValid(node) || !node.IsInsideTree()) return;
        if (!node.HasMeta(PoolKeyMeta)) { node.QueueFree(); return; }
        if (node.HasMeta(ReleasingMeta)) return;
        node.SetMeta(ReleasingMeta, true);
        MarkInactive(node);
        if (PerfCounters.Enabled) PerfCounters.PoolReleaseRequests++;
        node.Visible = false;
        if (node is RigidBody3D rb) rb.Freeze = true;
        // Страховка: FX-вспышки, посаженные на снаряд старым кодом,
        // не должны ехать в пул (вне дерева они не догорят и не удалятся).
        foreach (var child in node.GetChildren())
            if (child is FxBurst burst) burst.QueueFree();
        Callable.From(() => DetachAndStore(node)).CallDeferred();
    }

    /// Фактический возврат: отцепить от родителя и уложить в стек пула.
    /// Мета ReleasingMeta с узла снимается при следующем Acquire.
    private static void DetachAndStore(Node3D node)
    {
        if (!GodotObject.IsInstanceValid(node)) return;
        if (!node.IsInsideTree()) { node.RemoveMeta(ReleasingMeta); return; }
        long id = (long)node.GetMeta(PoolKeyMeta);
        node.GetParent()?.RemoveChild(node);
        if (!Pools.TryGetValue(id, out var stack))
            { stack = new Stack<Node3D>(); Pools[id] = stack; }
        stack.Push(node);
        if (PerfCounters.Enabled) PerfCounters.PoolStored++;
    }

    private static void OnNodeExiting(Node3D node) => MarkInactive(node);

    private static void MarkInactive(Node3D node)
    {
        if (!node.HasMeta(ActiveMeta)) return;
        node.RemoveMeta(ActiveMeta);
        DebugActiveCount = Mathf.Max(0, DebugActiveCount - 1);
    }
}
