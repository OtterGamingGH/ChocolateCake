#include "profile.h"
#if defined(__vita__) || defined(CC_DESKTOP)
#include "scenarios.inc"
#endif
#include "platform.h"
#include "vm.h"
#if !defined(__vita__) && !defined(CC_AOT)
#include "../plugin/register.h"
#endif
#include "name_input.h"
#include <stddef.h>
#include <stdbool.h>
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
static int key(int code){return !!(cc_buttons & key_mask(code));}
static int down(int code){return !!(cc_buttons & ~cc_previous & key_mask(code));}
static int up(int code){return !!(cc_previous & ~cc_buttons & key_mask(code));}
static void status(CcString *value) {
    char *s=cc_vm_utf8(value);
    if(s)cc_status(s);
    cc_vm_free(s);
}
extern void cc_map(const unsigned char *,int,int,int);
static void map(CcArray *ids,int x,int y,int selected){
    if(!ids)cc_map(NULL,x,y,selected);
    else if(cc_vm_length(ids)==920u*365u)cc_map(cc_vm_items(ids,unsigned char),x,y,selected);
}
static void campaign(CcArray *ids,CcArray *colors,CcArray *markers,int count,int x,int y,int selected){
    if(!ids){cc_campaign(NULL,NULL,NULL,0,0,0,0);return;}
    if(!colors || !markers || cc_vm_length(ids)!=920u*365u ||
       cc_vm_length(colors)!=256 || count<0 || count>CC_MAP_MARK_LIMIT ||
       cc_vm_length(markers)<(unsigned)count*3)return;
    cc_campaign(cc_vm_items(ids,unsigned char),(const uint32_t*)cc_vm_items(colors,uint32_t),
                (const int16_t*)cc_vm_items(markers,int16_t),count,x,y,selected);
}

static void ngui(int id,int revision,CcArray *pixels,int w,int h,CcArray *xyuv,CcArray *tint,int count){
    if(!pixels || !xyuv || !tint || w<1 || h<1 || w>4096 || h>4096 ||
       count<4 || count>32768 || count%4!=0)return;
    const unsigned components=(unsigned)count*4;
    if(cc_vm_length(pixels)!=(unsigned)w*h*4 ||
       cc_vm_length(xyuv)<components || cc_vm_length(tint)<components)return;
#if defined(__vita__) || defined(CC_GL_HOST)
    extern void cc_choose_texture(int,int);
    cc_choose_texture(id,revision);
#endif
    cc_ngui(cc_vm_items(pixels,unsigned char),w,h,
            (const float *)cc_vm_items(xyuv,float),
            cc_vm_items(tint,unsigned char),count);
}

static int glyph(CcArray *font,int size,int code,CcArray *info,CcArray *bitmap){
    if(!font || !info || !bitmap || cc_vm_length(font)>1024*1024 ||
       cc_vm_length(info)<6 || cc_vm_length(bitmap)!=96*96)return 0;
    cc_profile_glyph();
    return cc_glyph(cc_vm_items(font,unsigned char),cc_vm_length(font),size,code,
                    (int *)cc_vm_items(info,int),cc_vm_items(bitmap,unsigned char),96*96);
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
extern void cc_camera(float,float,float,int,float,float,float);
#else
static void cc_camera(float z,float x,float y,int c,float a,float b,float length){}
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
#ifdef CC_AOT
static bool aot_glyph(CcArray *font,int size,int code,CcArray *info,CcArray *bitmap){
    return glyph(font,size,code,info,bitmap)!=0;
}
static void aot_camera(float zoom,float x,float y,bool clouds,float a,float b,float period){
    cc_camera(zoom,x,y,clouds,a,b,period);
}
#ifdef CC_RADICAL
static bool aot_key(int code){return cc_key(code)!=0;}
static bool aot_down(int code){return cc_down(code)!=0;}
static bool aot_up(int code){return cc_up(code)!=0;}
static bool aot_any(void){return cc_any()!=0;}
static bool aot_any_down(void){return cc_any_down()!=0;}
#endif
#endif
void cc_register(void) {
    cc_vm_register("ChocolateCake.Trophies::QueueNative",cc_trophy_enqueue);
#if defined(__vita__) || defined(CC_DESKTOP)
    extern void cc_overview(int,int);
    cc_vm_register("ChocolateCake.Platform::Overview",cc_overview);
    cc_vm_register("ChocolateCake.Platform::BeginName",cc_begin_name);
    cc_vm_register("ChocolateCake.Platform::ReadName",cc_read_name);
#endif
    cc_vm_register("ChocolateCake.Platform::Score",cc_audio_game);
    cc_vm_register("ChocolateCake.Platform::Preview",cc_preview);
    cc_vm_register("ChocolateCake.Platform::Volume",cc_volume);
#ifdef CC_AOT
    cc_vm_register("ChocolateCake.Platform::Camera",aot_camera);
#else
    cc_vm_register("ChocolateCake.Platform::Camera",cc_camera);
#endif
    cc_vm_register("ChocolateCake.Platform::Pinch",cc_pinch);
    cc_vm_register("ChocolateCake.Platform::Touch",cc_touch);
#ifdef CC_PROFILE
    cc_vm_register("ChocolateCake.Platform::Phase",cc_phase);
#else
    cc_vm_register("ChocolateCake.Platform::Phase",cc_no_phase);
#endif
    cc_vm_register("ChocolateCake.Platform::OriginalTitle",cc_original_title);
    cc_vm_register("ChocolateCake.Platform::PlaySound",cc_audio_play);
    rng=(uint32_t)time(NULL)|1;
    cc_vm_register("UnityEngine.Random::get_seed",random_seed);
    cc_vm_register("UnityEngine.Random::set_seed",set_random_seed);
#ifdef CC_AOT
    cc_vm_register("UnityEngine.Random::Range(System.Single,System.Single)",random_float);
#else
    cc_vm_register("UnityEngine.Random::Range(single,single)",random_float);
#endif
    cc_vm_register("UnityEngine.Random::get_value",random_value);
    cc_vm_register("UnityEngine.Random::RandomRangeInt",random_range);
#if !defined(__vita__) && !defined(CC_AOT)
    mono_dl_fallback_register(plague_load,plague_symbol,plague_close,NULL);
#endif
    extern void cc_menu(int,int);
    cc_vm_register("ChocolateCake.Platform::Menu",cc_menu);
    cc_vm_register("ChocolateCake.Platform::UiLayer",cached_ui);
    cc_vm_register("ChocolateCake.Platform::DrawNgui",ngui);
#ifdef CC_AOT
    cc_vm_register("ChocolateCake.Platform::RasterGlyph",aot_glyph);
#else
    cc_vm_register("ChocolateCake.Platform::RasterGlyph",glyph);
#endif
#if defined(__vita__) || defined(CC_DESKTOP)
    cc_vm_register("ChocolateCake.Platform::WebBegin",scenario_begin);
    cc_vm_register("ChocolateCake.Platform::WebPoll",scenario_poll);
    cc_vm_register("ChocolateCake.Platform::WebCancel",scenario_cancel);
#endif
    cc_vm_register("ChocolateCake.Platform::PlayIntro",cc_play_intro);
    cc_vm_register("ChocolateCake.Platform::PresentNgui",cc_present_ngui);
    cc_vm_register("ChocolateCake.Platform::DrawMap",map);
    cc_vm_register("ChocolateCake.Platform::CampaignCanvas",campaign);
    cc_vm_register("UnityEngine.Object::GetOffsetOfInstanceIDInCPlusPlusObject",id_offset);
    cc_vm_register("UnityEngine.Screen::get_width",width);
    cc_vm_register("UnityEngine.Screen::get_height",height);
    cc_vm_register("UnityEngine.Time::get_frameCount",frames);
    cc_vm_register("UnityEngine.Time::get_time",scaled_time);
    cc_vm_register("UnityEngine.Time::get_timeScale",get_scale);
    cc_vm_register("UnityEngine.Time::set_timeScale",set_scale);
    cc_vm_register("UnityEngine.Time::get_realtimeSinceStartup",elapsed);
    cc_vm_register("UnityEngine.Time::get_unscaledTime",elapsed);
    cc_vm_register("UnityEngine.Time::get_deltaTime",scaled_delta);
    cc_vm_register("UnityEngine.Time::get_unscaledDeltaTime",delta);
#if defined(CC_RADICAL) && defined(CC_AOT)
    cc_vm_register("UnityEngine.Input::GetKeyInt",aot_key);
    cc_vm_register("UnityEngine.Input::GetKeyDownInt",aot_down);
    cc_vm_register("UnityEngine.Input::GetKeyUpInt",aot_up);
    cc_vm_register("UnityEngine.Input::get_anyKey",aot_any);
    cc_vm_register("UnityEngine.Input::get_anyKeyDown",aot_any_down);
#elif defined(CC_RADICAL)
    cc_vm_register("UnityEngine.Input::GetKeyInt",cc_key);
    cc_vm_register("UnityEngine.Input::GetKeyDownInt",cc_down);
    cc_vm_register("UnityEngine.Input::GetKeyUpInt",cc_up);
    cc_vm_register("UnityEngine.Input::get_anyKey",cc_any);
    cc_vm_register("UnityEngine.Input::get_anyKeyDown",cc_any_down);
#else
    cc_vm_register("UnityEngine.Input::GetKeyInt",key);
    cc_vm_register("UnityEngine.Input::GetKeyDownInt",down);
    cc_vm_register("UnityEngine.Input::GetKeyUpInt",up);
#endif
    cc_vm_register("ChocolateCake.Platform::Poll",cc_poll);
    cc_vm_register("ChocolateCake.Platform::Buttons",buttons);
    cc_vm_register("ChocolateCake.Platform::Stick",stick);
    cc_vm_register("ChocolateCake.Platform::Status",status);
}
