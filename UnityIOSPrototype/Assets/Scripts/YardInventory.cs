using System;

namespace Nightshift.UnityYard
{
    public enum Supply { Filter, Cell }

    [Serializable]
    public sealed class YardInventory
    {
        private readonly int[] quantities = new int[2];
        public int Capacity { get; }
        public int Count { get; private set; }

        public YardInventory(int capacity)
        {
            if (capacity < 1) throw new ArgumentOutOfRangeException(nameof(capacity));
            Capacity = capacity;
        }

        public int Quantity(Supply item)
        {
            Validate(item);
            return quantities[(int)item];
        }

        public bool TryAdd(Supply item, int amount)
        {
            Validate(item);
            if (amount <= 0 || amount > Capacity - Count) return false;
            quantities[(int)item] += amount;
            Count += amount;
            return true;
        }

        public bool TryDeliverKit()
        {
            if (Quantity(Supply.Filter) == 0 || Quantity(Supply.Cell) == 0) return false;
            quantities[(int)Supply.Filter]--;
            quantities[(int)Supply.Cell]--;
            Count -= 2;
            return true;
        }

        private static void Validate(Supply item)
        {
            if (item != Supply.Filter && item != Supply.Cell)
                throw new ArgumentOutOfRangeException(nameof(item));
        }
    }
}
