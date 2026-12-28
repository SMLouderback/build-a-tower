using System.Collections.Generic;

namespace BuildATower
{
    public sealed class TrackedList<T> : List<T>
    {
        public int Revision { get; private set; }

        public new void Add(T item) { base.Add(item); Revision++; }
        public new void AddRange(IEnumerable<T> items) { base.AddRange(items); Revision++; }
        public new void Insert(int index, T item) { base.Insert(index, item); Revision++; }
        public new bool Remove(T item)
        {
            var removed = base.Remove(item);
            if (removed) Revision++;
            return removed;
        }
        public new void RemoveAt(int index) { base.RemoveAt(index); Revision++; }
        public new int RemoveAll(System.Predicate<T> match)
        {
            var count = base.RemoveAll(match);
            if (count > 0) Revision++;
            return count;
        }
        public new void Clear() { base.Clear(); Revision++; }
        public new T this[int index]
        {
            get => base[index];
            set { base[index] = value; Revision++; }
        }
    }
}
