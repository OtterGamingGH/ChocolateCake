#pragma once
#include "movie_decode.h"

#define CC_OPEN_CODEC_ABI 1u
typedef int (*CcOpenDecode)(const char *,const CakeMovieOutput *);
typedef struct {
    unsigned abi;
    CcOpenDecode *decoder;
    void *(*alloc)(size_t);
    void *(*zero)(size_t,size_t);
    void *(*resize)(void *,size_t);
    void *(*align)(size_t,size_t);
    void (*release)(void *);
} CcOpenCodecBoot;
