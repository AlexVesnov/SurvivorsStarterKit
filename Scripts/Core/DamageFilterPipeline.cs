using System;
using System.Collections.Generic;

namespace SuperheroSurvivors.Core;

/// Упорядоченный pre-damage pipeline. В отличие от multicast delegate,
/// применяет ВСЕ фильтры в порядке priority, затем регистрации. Регистрация
/// удаляется через IDisposable, поэтому узлы не оставляют обработчиков после сцены.
public sealed class DamageFilterPipeline<TWeapon, TTarget>
{
    private sealed class Entry
    {
        public int Priority;
        public long Sequence;
        public Func<TWeapon, TTarget, DamageInfo, DamageInfo> Filter;
    }

    public sealed class Registration : IDisposable
    {
        private Action _dispose;
        internal Registration(Action dispose) => _dispose = dispose;
        public void Dispose()
        {
            _dispose?.Invoke();
            _dispose = null;
        }
    }

    private readonly List<Entry> _entries = new();
    private long _sequence;

    public IDisposable Register(Func<TWeapon, TTarget, DamageInfo, DamageInfo> filter, int priority = 0)
    {
        if (filter == null) throw new ArgumentNullException(nameof(filter));
        var entry = new Entry { Priority = priority, Sequence = _sequence++, Filter = filter };
        _entries.Add(entry);
        _entries.Sort((a, b) => a.Priority != b.Priority
            ? a.Priority.CompareTo(b.Priority)
            : a.Sequence.CompareTo(b.Sequence));
        return new Registration(() => _entries.Remove(entry));
    }

    public DamageInfo Apply(TWeapon weapon, TTarget target, DamageInfo info)
    {
        // Снимок: одноразовый фильтр может удалить свою регистрацию во время Apply.
        var entries = _entries.ToArray();
        foreach (var entry in entries)
            info = entry.Filter(weapon, target, info) ?? info;
        return info;
    }

    public void Clear() => _entries.Clear();
}
