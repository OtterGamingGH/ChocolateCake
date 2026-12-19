#pragma once
#include <stdint.h>

enum { CC_OPEN_LAND_LIMIT=100000, CC_OPEN_LAND_BATCH_LIMIT=49152 };
struct cc_open_land{
    unsigned mesh,color,vao;
    uint32_t tint;
    unsigned count;
    float *lambert;
    int valid_tint;
};
int cc_open_land_ready(void (*log)(const char *));
/* render thread only, with the original application's default VAO and unit 0.
 * Source: packed XYZ, UV, world normal, as uploaded by cc_world_load. */
int cc_open_land_prepare(struct cc_open_land *,const float *vertices,unsigned count);
void cc_open_land_free(struct cc_open_land *);
void cc_open_land_release_scratch(void);
int cc_open_land_begin(const float projection[16]);
/* 0 means no draw was attempted and caller may use stock; 1 means don't replay. */
int cc_open_land_draw(struct cc_open_land *,uint32_t opaque_tint);
unsigned cc_open_land_draws(void);
unsigned cc_open_land_color_uploads(void);
