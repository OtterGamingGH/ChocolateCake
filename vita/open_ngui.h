#pragma once

/* Exact pinned single-texture / vertex tint pair. Main game requirements and
   unsupported draws still belong to the stock vitaGL route. */
int cc_open_ngui_ready(void (*log)(const char *));
/* Returns nonzero only if submitted; failed validation before submission may
   use the old path. A partial failed draw must not be replayed over itself. */
int cc_open_ngui_draw(const float *xyuv,const unsigned char *rgba,int count);
unsigned cc_open_ngui_batches(void);
