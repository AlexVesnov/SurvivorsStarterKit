using Godot;
using System;
using System.Collections.Generic;
using SuperheroSurvivors.Core;
using SuperheroSurvivors.Diagnostics;

namespace SuperheroSurvivors.Combat;

/// Контракт только для эффектов с доказанным полным reset. Gameplay-телеграфы
/// и опасные зоны сюда не входят и никогда не отсекаются декоративным пулом.
public interface IVfxPooledNode
{
    void PrepareForPool();
}

/// VFX-02: единая точка acquire/release для декоративных burst и ribbon.
/// Idle-узлы живут вне SceneTree; active-реестр не содержит ссылок на сцену.
/// Отложенный detach захватывает generation сцены и экземпляра: старый callback
/// не может вернуть в pool уже переиспользованный узел.
public static class VfxRouter
{
    public const int BurstPerKeyLimit = 24;
    public const int RibbonPerKeyLimit = 16;
    public const int BurstTotalLimit = 96;
    public const int RibbonTotalLimit = 64;

    private sealed class ActiveEntry
    {
        public string Key;
        public ulong Generation;
        public ulong SceneGeneration;
        public bool ReleaseRequested;
        public bool IsRibbon;
    }

    private static readonly Dictionary<ulong, ActiveEntry> Active = new();
    private static readonly Dictionary<string, Stack<Node3D>> Idle = new();
    private static int _idleBursts;
    private static int _idleRibbons;
    private static ulong _nextGeneration = 1;
    private static ulong _sceneGeneration = 1;

    public static int DebugActiveCount => Active.Count;
    public static int DebugCachedCount => _idleBursts + _idleRibbons;
    public static ulong DebugSceneGeneration => _sceneGeneration;

    public static T Acquire<T>(Node caller, string key, bool isRibbon, Func<T> factory)
        where T : Node3D, IVfxPooledNode
    {
        if (caller == null) throw new ArgumentNullException(nameof(caller));
        T node = null;
        if (Idle.TryGetValue(key, out var stack))
        {
            while (stack.Count > 0 && node == null)
            {
                var candidate = stack.Pop();
                if (GodotObject.IsInstanceValid(candidate)) node = candidate as T;
            }
            if (node != null)
            {
                if (isRibbon) _idleRibbons--; else _idleBursts--;
            }
        }
        if (node == null)
        {
            node = factory();
            if (PerfCounters.Enabled) PerfCounters.VfxPoolCreated++;
        }

        ulong id = node.GetInstanceId();
        var entry = new ActiveEntry
        {
            Key = key,
            Generation = _nextGeneration++,
            SceneGeneration = _sceneGeneration,
            IsRibbon = isRibbon,
        };
        Active[id] = entry;
        TrackNode(node, entry.Generation);
        var world = caller.GetTree()?.CurrentScene ?? caller;
        world.AddChild(node);
        node.Visible = true;
        node.SetProcess(true);
        if (PerfCounters.Enabled) PerfCounters.VfxPoolAcquires++;
        return node;
    }

    public static void Release(Node3D node)
    {
        if (node == null || !GodotObject.IsInstanceValid(node)) return;
        ulong id = node.GetInstanceId();
        if (!Active.TryGetValue(id, out var entry) || entry.ReleaseRequested) return;
        entry.ReleaseRequested = true;
        (node as IVfxPooledNode)?.PrepareForPool();
        if (PerfCounters.Enabled)
        {
            PerfCounters.VfxPoolReleases++;
            if (entry.IsRibbon) PerfCounters.FxRibbonsFreed++;
            else PerfCounters.FxBurstsFreed++;
        }
        ulong generation = entry.Generation;
        ulong sceneGeneration = entry.SceneGeneration;
        Callable.From(() => CompleteRelease(id, generation, sceneGeneration)).CallDeferred();
    }

    private static void CompleteRelease(ulong id, ulong generation, ulong sceneGeneration)
    {
        if (!Active.TryGetValue(id, out var entry))
        {
            if (PerfCounters.Enabled) PerfCounters.VfxPoolGenerationRejects++;
            return;
        }
        if (!entry.ReleaseRequested || !VfxLifecycleMath.IsCurrentGeneration(
                entry.Generation, generation, entry.SceneGeneration, sceneGeneration))
        {
            if (PerfCounters.Enabled) PerfCounters.VfxPoolGenerationRejects++;
            return;
        }

        Active.Remove(id);
        // По id найти Godot-объект нельзя: ссылку хранит отдельная pending-таблица
        // только до deferred detach. Она очищается вместе с active при reload.
        if (!Pending.TryGetValue(id, out var pending) || pending.Generation != generation)
        {
            if (PerfCounters.Enabled) PerfCounters.VfxPoolGenerationRejects++;
            return;
        }
        Pending.Remove(id);
        var node = pending.Node;
        if (!GodotObject.IsInstanceValid(node)) return;
        node.GetParent()?.RemoveChild(node);
        Store(node, entry.Key, entry.IsRibbon);
    }

    private sealed class PendingEntry
    {
        public Node3D Node;
        public ulong Generation;
    }

    private static readonly Dictionary<ulong, PendingEntry> Pending = new();

    private static void Store(Node3D node, string key, bool isRibbon)
    {
        int keyCount = Idle.TryGetValue(key, out var existing) ? existing.Count : 0;
        int total = isRibbon ? _idleRibbons : _idleBursts;
        int keyLimit = isRibbon ? RibbonPerKeyLimit : BurstPerKeyLimit;
        int totalLimit = isRibbon ? RibbonTotalLimit : BurstTotalLimit;
        if (!VfxLifecycleMath.CanStore(keyCount, total, keyLimit, totalLimit))
        {
            if (PerfCounters.Enabled) PerfCounters.VfxPoolDropped++;
            node.QueueFree();
            return;
        }
        if (!Idle.TryGetValue(key, out var stack))
        {
            stack = new Stack<Node3D>();
            Idle[key] = stack;
        }
        stack.Push(node);
        if (isRibbon) _idleRibbons++; else _idleBursts++;
        if (PerfCounters.Enabled) PerfCounters.VfxPoolStored++;
    }

    /// Внешнее удаление старой сцены: не считать запланированный pool-detach
    /// настоящим уничтожением, но обязательно снять аренды и реестр.
    public static void HandleTreeExit(Node3D node)
    {
        ulong id = node.GetInstanceId();
        if (!Active.TryGetValue(id, out var entry)) return;
        Active.Remove(id);
        Pending.Remove(id);
        (node as IVfxPooledNode)?.PrepareForPool();
        if (!entry.ReleaseRequested && PerfCounters.Enabled)
        {
            if (entry.IsRibbon) PerfCounters.FxRibbonsFreed++;
            else PerfCounters.FxBurstsFreed++;
        }
    }

    public static void ResetForSceneChange()
    {
        _sceneGeneration++;
        foreach (var pair in Active)
        {
            ulong id = pair.Key;
            if (!Pending.TryGetValue(id, out var pending))
            {
                // Для активного узла pending-запись создаётся в TrackNode.
                continue;
            }
            var node = pending.Node;
            if (!GodotObject.IsInstanceValid(node)) continue;
            (node as IVfxPooledNode)?.PrepareForPool();
            node.QueueFree();
        }
        Active.Clear();
        Pending.Clear();
        foreach (var stack in Idle.Values)
            foreach (var node in stack)
                if (GodotObject.IsInstanceValid(node)) node.QueueFree();
        Idle.Clear();
        _idleBursts = 0;
        _idleRibbons = 0;
    }

    private static void TrackNode(Node3D node, ulong generation)
        => Pending[node.GetInstanceId()] = new PendingEntry { Node = node, Generation = generation };

    public static IEnumerable<KeyValuePair<string, int>> DebugPoolSnapshot()
    {
        foreach (var pair in Idle) yield return new KeyValuePair<string, int>(pair.Key, pair.Value.Count);
    }
}
