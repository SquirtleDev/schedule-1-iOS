#include <stdint.h>

__attribute__((visibility("default"), noinline))
int try_move_units(int32_t *source, int32_t *target, int32_t count, int32_t capacity)
{
    if (source == target || count <= 0 || *source < count || *target < 0 || capacity < *target) {
        return 0;
    }

    if (count > capacity - *target) {
        return 0;
    }

    *source -= count;
    *target += count;
    return 1;
}
