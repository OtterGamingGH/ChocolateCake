#pragma once
#include <stddef.h>
#include <stdint.h>

// Callbacks run on the decoding thread. Returning nonzero stops immediately.
// Capture/presentation and buffering belong to the caller.
typedef struct {
    void *user;
    int (*video)(void *,const uint8_t *,unsigned,unsigned,int64_t);
    int (*audio)(void *,const int16_t *,unsigned,int64_t);
    int (*stop)(void *);
} CakeMovieOutput;
int cake_software_movie(const char *file_url,const CakeMovieOutput *output);
