#pragma once
#include <stdint.h>
extern unsigned cc_buttons, cc_previous;
extern int cc_frame;
extern float cc_time, cc_delta, cc_sticks[4];
int cc_poll(void);
void cc_status(const char *message);
void cc_register(void);
void cc_tick(uint64_t micros,unsigned buttons);
unsigned cc_rear(int x,int y,int xmin,int ymin,int xmax,int ymax);

void cc_ngui(const unsigned char *pixels,int width,int height,const float *xyuv,
             const unsigned char *tint,int count);
void cc_present_ngui(void);
int cc_glyph(const unsigned char *font,int length,int size,int code,int *metrics,
             unsigned char *bitmap,int capacity);

#define CC_SPREAD_DOT_LIMIT 1536
#define CC_MAP_MARK_LIMIT (256+CC_SPREAD_DOT_LIMIT)
void cc_campaign(const unsigned char *ids,const uint32_t *colors,const int16_t *markers,
                 int count,int x,int y,int selected);
