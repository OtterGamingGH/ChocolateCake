#pragma once

// A narrow equivalent of ChocolateCake's unlit launch-picture quad. The
// existing fixed-function path stays available if this optional pair fails.
int cc_open_launch_init(const char *cache_directory,void (*log)(const char *));
void cc_open_launch_draw(const float *xyuv);
