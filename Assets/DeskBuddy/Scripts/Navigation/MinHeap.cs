using System.Collections.Generic;

namespace DeskBuddy.Navigation
{
    /// <summary>
    /// Binary min-heap of (int item, float priority) for A*. Unity's .NET profile has no
    /// PriorityQueue, and duplicates are fine here (stale entries are skipped by the caller).
    /// </summary>
    public class MinHeap
    {
        readonly List<int> _items = new List<int>();
        readonly List<float> _keys = new List<float>();

        /// <summary>Number of entries.</summary>
        public int Count => _items.Count;

        /// <summary>Remove everything.</summary>
        public void Clear()
        {
            _items.Clear();
            _keys.Clear();
        }

        /// <summary>Add an item with a priority.</summary>
        public void Push(int item, float key)
        {
            _items.Add(item);
            _keys.Add(key);
            int i = _items.Count - 1;
            while (i > 0)
            {
                int parent = (i - 1) / 2;
                if (_keys[parent] <= _keys[i]) break;
                Swap(i, parent);
                i = parent;
            }
        }

        /// <summary>Remove and return the item with the smallest priority.</summary>
        public int Pop(out float key)
        {
            int top = _items[0];
            key = _keys[0];
            int last = _items.Count - 1;
            _items[0] = _items[last];
            _keys[0] = _keys[last];
            _items.RemoveAt(last);
            _keys.RemoveAt(last);
            int i = 0;
            while (true)
            {
                int l = 2 * i + 1, r = l + 1, m = i;
                if (l < _items.Count && _keys[l] < _keys[m]) m = l;
                if (r < _items.Count && _keys[r] < _keys[m]) m = r;
                if (m == i) break;
                Swap(i, m);
                i = m;
            }
            return top;
        }

        void Swap(int a, int b)
        {
            (_items[a], _items[b]) = (_items[b], _items[a]);
            (_keys[a], _keys[b]) = (_keys[b], _keys[a]);
        }
    }
}
