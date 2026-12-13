// Roda addition (13 Dec 2026, ROADMAP 1643A). Licensed under the Apache License 2.0.
// Bounded LRU preview cache modeled on Jeric-X/SyncClipboard ImageCache
// (Copyright (c) 2022 JericX, MIT License; see THIRD-PARTY-NOTICES.md).
using System;
using System.Collections.Generic;

namespace Roda.Clipboard
{
    public sealed class PreviewImageCache<TKey, TValue> where TKey : notnull
    {
        private readonly int _capacity;
        private readonly Action<TValue>? _onEvict;
        private readonly object _gate = new object();
        private readonly Dictionary<TKey, LinkedListNode<(TKey Key, TValue Value)>> _map;
        private readonly LinkedList<(TKey Key, TValue Value)> _lru = new LinkedList<(TKey Key, TValue Value)>();

        public PreviewImageCache(int capacity = 64, Action<TValue>? onEvict = null)
        {
            if (capacity < 1) throw new ArgumentOutOfRangeException(nameof(capacity));
            _capacity = capacity;
            _onEvict = onEvict;
            _map = new Dictionary<TKey, LinkedListNode<(TKey, TValue)>>(capacity);
        }

        public int Count
        {
            get { lock (_gate) return _map.Count; }
        }

        public bool TryGet(TKey key, out TValue value)
        {
            lock (_gate)
            {
                if (_map.TryGetValue(key, out var node))
                {
                    _lru.Remove(node);
                    _lru.AddFirst(node);
                    value = node.Value.Value;
                    return true;
                }
            }
            value = default!;
            return false;
        }

        public void Set(TKey key, TValue value)
        {
            TValue? evicted = default;
            bool hasEvicted = false;

            lock (_gate)
            {
                if (_map.TryGetValue(key, out var existing))
                {
                    _lru.Remove(existing);
                    evicted = existing.Value.Value;
                    hasEvicted = !EqualityComparer<TValue>.Default.Equals(evicted, value);
                    existing.Value = (key, value);
                    _lru.AddFirst(existing);
                }
                else
                {
                    var node = new LinkedListNode<(TKey, TValue)>((key, value));
                    _lru.AddFirst(node);
                    _map[key] = node;
                    if (_map.Count > _capacity && _lru.Last != null)
                    {
                        var last = _lru.Last;
                        _lru.RemoveLast();
                        _map.Remove(last.Value.Key);
                        evicted = last.Value.Value;
                        hasEvicted = true;
                    }
                }
            }

            if (hasEvicted && evicted is not null)
            {
                _onEvict?.Invoke(evicted);
            }
        }

        public void Clear()
        {
            List<TValue> values;
            lock (_gate)
            {
                values = new List<TValue>(_map.Count);
                foreach (var item in _lru) values.Add(item.Value);
                _lru.Clear();
                _map.Clear();
            }
            if (_onEvict != null)
            {
                foreach (var v in values) _onEvict(v);
            }
        }
    }
}
