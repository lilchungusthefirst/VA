using System;
using VAHotbar;

namespace VAInventoryDragDrop
{
    // Backpack 0-19; hotbar 20-23. Each pickup occupies exactly one slot.
    public sealed class InventoryStore<T> : IDisposable where T : class
    {
        public const int BackpackSize = 20, TotalSize = 24;
        private readonly T[] backpack = new T[BackpackSize];
        private readonly HotbarSlots<T> hotbar;
        public event Action Changed;
        public int Revision { get; private set; }
        public bool BackpackFull => Array.IndexOf(backpack, null) < 0;
        public InventoryStore(HotbarSlots<T> hotbar)
        {
            this.hotbar = hotbar ?? throw new ArgumentNullException(nameof(hotbar));
            hotbar.Changed += Notify;
        }
        public T Get(int index) => !Valid(index) ? null : index < BackpackSize ? backpack[index] : hotbar.Get(index - BackpackSize);
        public bool TryAddToBackpack(T item)
        {
            if (item == null) return false;
            int index = Array.IndexOf(backpack, null);
            if (index < 0) return false;
            backpack[index] = item;
            Notify();
            return true;
        }
        public bool MoveOrSwap(int from, int to, int expectedRevision)
        {
            if (expectedRevision != Revision || !Valid(from) || !Valid(to) || from == to || Get(from) == null) return false;
            T source = Get(from), target = Get(to);
            Set(from, target);
            Set(to, source);
            // Observers see both committed slots, never a temporary missing/duplicate item.
            if (from >= BackpackSize || to >= BackpackSize) hotbar.NotifyChanged();
            else Notify();
            return true;
        }
        // Apply an already validated host inventory atomically before notifying views.
        public void ApplyNetworkSnapshot(T[] values)
        {
            if (values == null || values.Length != TotalSize) throw new ArgumentException("Expected 24 inventory slots.");
            for (int i = 0; i < TotalSize; i++) Set(i, values[i]);
            hotbar.NotifyChanged();
        }
        private static bool Valid(int i) => i >= 0 && i < TotalSize;
        private void Set(int i, T item)
        {
            if (i < BackpackSize) backpack[i] = item;
            else hotbar.SetAt(i - BackpackSize, item, false);
        }
        private void Notify() { Revision++; Changed?.Invoke(); }
        public void Dispose() { hotbar.Changed -= Notify; }
    }
}
