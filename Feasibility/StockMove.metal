#include <metal_stdlib>
using namespace metal;

struct StockInput { int source, destination, quantity, capacity; };
struct StockResult { int accepted, source, destination; };

kernel void stock_moves(device const StockInput *inputs [[buffer(0)]],
                        device StockResult *results [[buffer(1)]],
                        constant uint &count [[buffer(2)]],
                        uint id [[thread_position_in_grid]])
{
    if (id >= count) return;
    StockInput input = inputs[id];
    StockResult out = {0, input.source, input.destination};
    if (input.quantity > 0 && input.source >= input.quantity && input.destination >= 0
            && input.capacity >= input.destination && input.quantity <= input.capacity - input.destination) {
        out.accepted = 1;
        out.source -= input.quantity;
        out.destination += input.quantity;
    }
    results[id] = out;
}
