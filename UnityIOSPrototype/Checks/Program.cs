using System;
using Nightshift.UnityYard;

int states = 0;
for (int capacity = 1; capacity <= 6; capacity++)
for (int filters = 0; filters <= capacity; filters++)
for (int cells = 0; cells <= capacity - filters; cells++)
{
    var bag = new YardInventory(capacity);
    if (filters > 0 && !bag.TryAdd(Supply.Filter, filters)) throw new Exception("Valid filter rejected.");
    if (cells > 0 && !bag.TryAdd(Supply.Cell, cells)) throw new Exception("Valid cell rejected.");
    if (bag.TryAdd(Supply.Filter, 0) || bag.TryAdd(Supply.Cell, int.MaxValue))
        throw new Exception("Invalid add accepted.");
    bool expected = filters > 0 && cells > 0;
    if (bag.TryDeliverKit() != expected) throw new Exception("Invalid delivery result.");
    int used = expected ? 1 : 0;
    if (bag.Quantity(Supply.Filter) != filters - used ||
        bag.Quantity(Supply.Cell) != cells - used ||
        bag.Count != filters + cells - 2 * used)
        throw new Exception("Delivery was not atomic.");
    if (bag.TryAdd(Supply.Filter, capacity + 1 - bag.Count))
        throw new Exception("Inventory exceeded its capacity.");
    states++;
}
Console.WriteLine($"Verified {states} inventory states, including capacity limits and atomic delivery.");
