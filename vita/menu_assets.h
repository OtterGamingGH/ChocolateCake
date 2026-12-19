#pragma once
#include <stdint.h>

enum { CC_COVER_WIDTH=434, CC_COVER_HEIGHT=182 };
/* Read the original streamed texture and atlas rows into one frame-sized cover. */
int cc_read_title_cover(const char *stream_path,uint32_t *cover);
