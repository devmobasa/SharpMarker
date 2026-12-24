#include <stdint.h>
/* Logical coordinates multiplied by protocol 120ths, rounded half away from zero. */
static inline int buffer_dimension(int logical, uint32_t units) {
    int64_t product=(int64_t)logical*units;
    return product>=0 ? (int)((product+60)/120) : -(int)((-product+60)/120);
}
