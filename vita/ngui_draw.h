#pragma once
#include <stdint.h>

void cc_ngui_raster(uint32_t *frame,int width,int height,int pitch,
                    const unsigned char *texture,int tw,int th,const float *xyuv,
                    const unsigned char *tint,int count);
