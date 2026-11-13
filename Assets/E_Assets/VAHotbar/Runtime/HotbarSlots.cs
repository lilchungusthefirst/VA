using System;

namespace VAHotbar
{
    // Four world objects = four slots. Items intentionally do not stack.
    public sealed class HotbarSlots<T> where T : class
    {
        public const int Capacity = 4;
        private readonly T[] items = new T[Capacity];
        public int SelectedIndex { get; private set; }
        public T SelectedItem => items[SelectedIndex];
        public event Action Changed;
        public T Get(int index) => index >= 0 && index < Capacity ? items[index] : null;
        public bool IsFull => Array.IndexOf(items, null) < 0;

        public bool TryAdd(T item)
        {
            if (item == null) return false;
            int index = Array.IndexOf(items, null);
            if (index < 0) return false;
            items[index] = item;
            SelectedIndex = index;
            Changed?.Invoke();
            return true;
        }

        public void Select(int index)
        {
            if (index < 0 || index >= Capacity || index == SelectedIndex) return;
            SelectedIndex = index;
            Changed?.Invoke();
        }

        // Inventory commits both sides before notifying item-selection listeners.
        public bool SetAt(int index, T item, bool notify = true)
        {
            if (index < 0 || index >= Capacity) return false;
            items[index] = item;
            if (notify) NotifyChanged();
            return true;
        }

        public void NotifyChanged() => Changed?.Invoke();

        public T RemoveSelected()
        {
            T result = SelectedItem;
            items[SelectedIndex] = null;
            if (result != null) Changed?.Invoke();
            return result;
        }
    }
}
