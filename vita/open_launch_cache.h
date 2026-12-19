#pragma once
#include <stddef.h>

#ifdef __cplusplus
extern "C" {
#endif

// Bytes must be suitably aligned for the GXM header. Both shaders together
// are currently 604 bytes; keep each fixed-size output small and stack bounded.
enum { CC_OPEN_LAUNCH_GXP_MAX = 512 };
struct cc_open_launch_binary {
    unsigned int bytes[CC_OPEN_LAUNCH_GXP_MAX / sizeof(unsigned int)];
    size_t size;
};
// Returns 1 only when both binaries have the exact known digest, whether read
// from cache or compiled by open-shacccg. A failed write is nonfatal.
int cc_open_launch_cached(const char *directory, struct cc_open_launch_binary *vert,
                          struct cc_open_launch_binary *frag, void (*log)(const char *));
#ifdef __cplusplus
}
#endif
