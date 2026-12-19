#include "profile.h"
#if defined(__vita__) || defined(CC_DESKTOP)
#include "scenarios.inc"
#endif
#include "platform.h"
#ifndef __vita__
#include "../plugin/register.h"
#endif
#include <mono/metadata/object.h>
#include <mono/metadata/mono-config.h>
#include "name_input.h"
#include <stddef.h>
#include <time.h>
#ifdef CC_RADICAL
extern unsigned cc_latch(int,float,unsigned);
extern int cc_key(int),cc_down(int),cc_up(int),cc_any(void),cc_any_down(void);
#endif
#if defined(__vita__) || defined(CC_DESKTOP)
extern int cc_play_intro(void);
#else
static int cc_play_intro(void){return 0;}
#endif
unsigned cc_buttons, cc_previous;
int cc_frame;
float cc_time, cc_delta, cc_sticks[4];
static float scale=1,game_delta;
static double game_time;
static float scaled_time(void){return game_time;}
static float scaled_delta(void){return game_delta;}
static float get_scale(void){return scale;}
static void set_scale(float s){if(s>=0 && s<=100)scale=s;}
static uint64_t start_us, last_us;
void cc_tick(uint64_t now,unsigned buttons) {
    cc_profile_frame();
    if (!cc_frame) last_us=start_us=now;
    cc_previous=cc_buttons;
#ifdef CC_RADICAL
    cc_buttons=cc_latch(cc_frame,(now-last_us)*0.000001f,buttons);
#else
    cc_buttons=buttons;
#endif
    cc_delta=(now-last_us)*0.000001;
    game_delta=cc_delta*scale;
    if(game_delta>1.0f/3)game_delta=1.0f/3;
    game_time+=game_delta;
    cc_time=(now-start_us)*0.000001;
    last_us=now;
    ++cc_frame;
}
unsigned cc_rear(int x,int y,int xmin,int ymin,int xmax,int ymax) {
    if(x<xmin || y<ymin || x>xmax || y>ymax) return 0;
    int right=(2*x>=xmin+xmax+1), lower=(2*y>=ymin+ymax+1);
    return 1u<<(6+right+2*lower);
}
static int width(void){return 960;}
static int height(void){return 544;}
static int id_offset(void){return 0;}
static int frames(void){return cc_frame;}
static float elapsed(void){return cc_time;}
static float delta(void){return cc_delta;}
static unsigned buttons(void){return cc_buttons;}
static float stick(int i){return (unsigned)i<4 ? cc_sticks[i] : 0;}
static unsigned key_mask(int key) {
    // Unity KeyCode.JoystickButton0 and Joystick1Button0.
    int index=key>=350 ? key-350 : key-330;
    return (unsigned)index<16 ? 1u<<index : 0;
}
static mono_bool key(int code){return !!(cc_buttons & key_mask(code));}
static mono_bool down(int code){return !!(cc_buttons & ~cc_previous & key_mask(code));}
static mono_bool up(int code){return !!(cc_previous & ~cc_buttons & key_mask(code));}
static void status(MonoString *value) {
    char *s=mono_string_to_utf8(value);
    cc_status(s);
    mono_free(s);
}
extern void cc_map(const unsigned char *,int,int,int);
static void map(MonoArray *ids,int x,int y,int selected){
    if(!ids)cc_map(NULL,x,y,selected);
    else if(mono_array_length(ids)==920u*365u)cc_map(mono_array_addr(ids,unsigned char,0),x,y,selected);
}
static void campaign(MonoArray *ids,MonoArray *colors,MonoArray *markers,int count,int x,int y,int selected){
    if(!ids){cc_campaign(NULL,NULL,NULL,0,0,0,0);return;}
    if(!colors || !markers || mono_array_length(ids)!=920u*365u ||
       mono_array_length(colors)!=256 || count<0 || count>256 ||
       mono_array_length(markers)<(unsigned)count*3)return;
    cc_campaign(mono_array_addr(ids,unsigned char,0),(const uint32_t*)mono_array_addr(colors,uint32_t,0),
                (const int16_t*)mono_array_addr(markers,int16_t,0),count,x,y,selected);
}

static void ngui(int id,int revision,MonoArray *pixels,int w,int h,MonoArray *xyuv,MonoArray *tint,int count){
    if(!pixels || !xyuv || !tint || w<1 || h<1 || w>4096 || h>4096 ||
       count<4 || count>32768 || count%4!=0)return;
    const unsigned components=(unsigned)count*4;
    if(mono_array_length(pixels)!=(unsigned)w*h*4 ||
       mono_array_length(xyuv)<components || mono_array_length(tint)<components)return;
#if defined(__vita__) || defined(CC_GL_HOST)
    extern void cc_choose_texture(int,int);
    cc_choose_texture(id,revision);
#endif
    cc_ngui(mono_array_addr(pixels,unsigned char,0),w,h,
            (const float *)mono_array_addr(xyuv,float,0),
            mono_array_addr(tint,unsigned char,0),count);
}

static mono_bool glyph(MonoArray *font,int size,int code,MonoArray *info,MonoArray *bitmap){
    if(!font || !info || !bitmap || mono_array_length(font)>1024*1024 ||
       mono_array_length(info)<6 || mono_array_length(bitmap)!=96*96)return 0;
    cc_profile_glyph();
    return cc_glyph(mono_array_addr(font,unsigned char,0),mono_array_length(font),size,code,
                    (int *)mono_array_addr(info,int,0),mono_array_addr(bitmap,unsigned char,0),96*96);
}

// The two ModelUtils random callbacks use these three Unity internal calls.
static uint32_t rng;
static void set_random_seed(int value){rng=value==0?0x6d2b79f5u:(uint32_t)value;}
static int random_seed(void){return (int)rng;}
static uint32_t random_bits(void){
    rng^=rng<<13;rng^=rng>>17;rng^=rng<<5;return rng;
}
static float random_value(void){return (random_bits()>>8)/16777215.f;}
static float random_float(float lo,float hi){return lo+random_value()*(hi-lo);}
static int random_range(int lo,int hi){
    if(lo==hi)return lo;
    int64_t span=(int64_t)hi-lo;
    uint32_t width=(uint32_t)(span<0?-span:span);
    uint32_t bits,threshold=(uint32_t)(-width)%width;
    do{bits=random_bits();}while(bits<threshold);
    return (int)((int64_t)lo+(span<0?-(int64_t)(bits%width):(int64_t)(bits%width)));
}
#if defined(__vita__) || defined(CC_DESKTOP)
#include "audio.h"
extern void cc_original_title(void);
#else
#ifdef CC_GL_HOST
extern void cc_original_title(void);
#else
static void cc_original_title(void){}
#endif
static void cc_audio_game(int track){(void)track;}
static void cc_audio_play(int clip){(void)clip;}
#endif
#ifndef CC_PROFILE
static void cc_no_phase(int phase){(void)phase;}
#endif
#if defined(__vita__) || defined(CC_TOUCH_TEST) || defined(CC_DESKTOP)
extern int cc_touch(int*,int*);
#else
static int cc_touch(int *x,int *y){*x=*y=0;return 0;}
#endif
#if defined(__vita__) || defined(CC_GL_HOST)
extern void cc_camera(float,float,float,mono_bool,float,float,float);
#else
static void cc_camera(float z,float x,float y,mono_bool c,float a,float b,float length){}
#endif
#if defined(__vita__) || defined(CC_DESKTOP)
extern float cc_pinch(void);
#else
static void cc_volume(int music,int effects){}
static float cc_pinch(void){return 1.f;}
#endif
#if defined(__vita__) || defined(CC_GL_HOST)
extern void cc_preview(int model,int blue);
#else
static void cc_preview(int model,int blue){}
#endif
#if defined(__vita__)
extern void cc_trophy_enqueue(int award);
#else
static void cc_trophy_enqueue(int award){
#ifdef CC_DESKTOP
    if(getenv("CC_TRACE_AWARDS"))fprintf(stderr,"Local award %d\n",award);
#else
    (void)award;
#endif
}
#endif
static int cached_ui(int op){
#if defined(__vita__) || defined(CC_DESKTOP)
    extern int cc_ui_layer(int);
    return cc_ui_layer(op);
#else
    return 0;
#endif
}
void cc_register(void) {
    mono_add_internal_call("ChocolateCake.Trophies::QueueNative",cc_trophy_enqueue);
#if defined(__vita__) || defined(CC_DESKTOP)
    extern void cc_overview(int,int);
    mono_add_internal_call("ChocolateCake.Platform::Overview",cc_overview);
    mono_add_internal_call("ChocolateCake.Platform::BeginName",cc_begin_name);
    mono_add_internal_call("ChocolateCake.Platform::ReadName",cc_read_name);
#endif
    mono_add_internal_call("ChocolateCake.Platform::Score",cc_audio_game);
    mono_add_internal_call("ChocolateCake.Platform::Preview",cc_preview);
    mono_add_internal_call("ChocolateCake.Platform::Volume",cc_volume);
    mono_add_internal_call("ChocolateCake.Platform::Camera",cc_camera);
    mono_add_internal_call("ChocolateCake.Platform::Pinch",cc_pinch);
    mono_add_internal_call("ChocolateCake.Platform::Touch",cc_touch);
#ifdef CC_PROFILE
    mono_add_internal_call("ChocolateCake.Platform::Phase",cc_phase);
#else
    mono_add_internal_call("ChocolateCake.Platform::Phase",cc_no_phase);
#endif
    mono_add_internal_call("ChocolateCake.Platform::OriginalTitle",cc_original_title);
    mono_add_internal_call("ChocolateCake.Platform::PlaySound",cc_audio_play);
    rng=(uint32_t)time(NULL)|1;
    mono_add_internal_call("UnityEngine.Random::get_seed",random_seed);
    mono_add_internal_call("UnityEngine.Random::set_seed",set_random_seed);
    mono_add_internal_call("UnityEngine.Random::Range(single,single)",random_float);
    mono_add_internal_call("UnityEngine.Random::get_value",random_value);
    mono_add_internal_call("UnityEngine.Random::RandomRangeInt",random_range);
#ifndef __vita__
    mono_dl_fallback_register(plague_load,plague_symbol,plague_close,NULL);
#endif
    extern void cc_menu(int,int);
    mono_add_internal_call("ChocolateCake.Platform::Menu",cc_menu);
    mono_add_internal_call("ChocolateCake.Platform::UiLayer",cached_ui);
    mono_add_internal_call("ChocolateCake.Platform::DrawNgui",ngui);
    mono_add_internal_call("ChocolateCake.Platform::RasterGlyph",glyph);
#if defined(__vita__) || defined(CC_DESKTOP)
    mono_add_internal_call("ChocolateCake.Platform::WebBegin",scenario_begin);
    mono_add_internal_call("ChocolateCake.Platform::WebPoll",scenario_poll);
    mono_add_internal_call("ChocolateCake.Platform::WebCancel",scenario_cancel);
#endif
    mono_add_internal_call("ChocolateCake.Platform::PlayIntro",cc_play_intro);
    mono_add_internal_call("ChocolateCake.Platform::PresentNgui",cc_present_ngui);
    mono_add_internal_call("ChocolateCake.Platform::DrawMap",map);
    mono_add_internal_call("ChocolateCake.Platform::CampaignCanvas",campaign);
    mono_add_internal_call("UnityEngine.Object::GetOffsetOfInstanceIDInCPlusPlusObject",id_offset);
    mono_add_internal_call("UnityEngine.Screen::get_width",width);
    mono_add_internal_call("UnityEngine.Screen::get_height",height);
    mono_add_internal_call("UnityEngine.Time::get_frameCount",frames);
    mono_add_internal_call("UnityEngine.Time::get_time",scaled_time);
    mono_add_internal_call("UnityEngine.Time::get_timeScale",get_scale);
    mono_add_internal_call("UnityEngine.Time::set_timeScale",set_scale);
    mono_add_internal_call("UnityEngine.Time::get_realtimeSinceStartup",elapsed);
    mono_add_internal_call("UnityEngine.Time::get_unscaledTime",elapsed);
    mono_add_internal_call("UnityEngine.Time::get_deltaTime",scaled_delta);
    mono_add_internal_call("UnityEngine.Time::get_unscaledDeltaTime",delta);
#ifdef CC_RADICAL
    mono_add_internal_call("UnityEngine.Input::GetKeyInt",cc_key);
    mono_add_internal_call("UnityEngine.Input::GetKeyDownInt",cc_down);
    mono_add_internal_call("UnityEngine.Input::GetKeyUpInt",cc_up);
    mono_add_internal_call("UnityEngine.Input::get_anyKey",cc_any);
    mono_add_internal_call("UnityEngine.Input::get_anyKeyDown",cc_any_down);
#else
    mono_add_internal_call("UnityEngine.Input::GetKeyInt",key);
    mono_add_internal_call("UnityEngine.Input::GetKeyDownInt",down);
    mono_add_internal_call("UnityEngine.Input::GetKeyUpInt",up);
#endif
    mono_add_internal_call("ChocolateCake.Platform::Poll",cc_poll);
    mono_add_internal_call("ChocolateCake.Platform::Buttons",buttons);
    mono_add_internal_call("ChocolateCake.Platform::Stick",stick);
    mono_add_internal_call("ChocolateCake.Platform::Status",status);
}
