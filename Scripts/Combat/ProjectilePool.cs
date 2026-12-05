using Godot;
using System;
using System.Collections.Generic;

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

    private static readonly Dictionary<long, Stack<Node3D>> Pools = new();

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
            parent.AddChild(node);
        }
        node.Visible = true;
        if (node is RigidBody3D rb)
        {
            rb.Freeze = false;
            rb.LinearVelocity = Vector3.Zero;
            rb.AngularVelocity = Vector3.Zero;
        }
        return node;
    }

    /// Вернуть узел в пул. Безопасна к повторному вызову: узел вне дерева
    /// (уже возвращён) — второй вызов ничего не делает. Не-пулевой узел
    /// уничтожается QueueFree как раньше — страховка для чужих сцен.
    public static void Release(Node3D node)
    {
        if (!GodotObject.IsInstanceValid(node) || !node.IsInsideTree()) return;
        if (!node.HasMeta(PoolKeyMeta)) { node.QueueFree(); return; }
        long id = (long)node.GetMeta(PoolKeyMeta);
        if (!Pools.TryGetValue(id, out var stack)) { stack = new Stack<Node3D>(); Pools[id] = stack; }
        node.GetParent()?.RemoveChild(node);
        node.Visible = false;
        if (node is RigidBody3D rb) rb.Freeze = true;
        stack.Push(node);
    }
}
