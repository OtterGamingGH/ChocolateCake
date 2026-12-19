#pragma once
#include <stdint.h>
void cc_graphics_start(void);
void cc_prepare_programs(void);
int cc_world_load(const char *path);
void cc_choose_texture(int id,int revision);
void cc_game_background(int map);
int cc_launch_prepare(void);
int cc_launch_draw(void);
void cc_launch_release(void);
void cc_original_title(void);
void cc_video_quad(void);
void cc_load_marks(const char *path);
void cc_map_marks(const int16_t *markers,int count,int x,int y);
void cc_map_marks_colored(const int16_t *markers,int count,int x,int y,const uint32_t *colors);
int cc_title_background(const uint32_t *pixels);
void cc_cached_background(const uint32_t *pixels);
void cc_background(const uint32_t *pixels);
int cc_world_draw(const uint32_t *colors,int selected);
void cc_overlay(const uint32_t *pixels);
void cc_widgets(const unsigned char *pixels,int w,int h,const float *xyuv,const unsigned char *rgba,int count);
void cc_swap(void);
void cc_specimen(int model,int blue);

// Palette entry zero tags straight RGBA overlays; it is not a land color.
#define CC_COUNTRY_OVERLAY_TAG 0xfdu
