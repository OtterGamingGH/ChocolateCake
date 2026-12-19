#include "graphics.h"
#include "platform.h"
#include <GL/gl.h>
#include <EGL/egl.h>
#include <mono/jit/jit.h>
#include <mono/metadata/assembly.h>
#include <mono/metadata/mono-config.h>
#include <assert.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

void cc_audio_game(int active){}
void cc_audio_play(int clip){}
#ifdef CC_TOUCH_TEST
static int picker_virus,picker_return,began,saved_day=-1,loaded_day=-1;
void cc_status(const char *s){
    if(strstr(s,"Picker Plague 1 Virus"))picker_virus++;
    if(picker_virus && strstr(s,"Picker Plague 0 Bacteria"))picker_return++;
    if(strstr(s,"Campaign began in "))began++;
    sscanf(s,"Saved on day %d",&saved_day);
    sscanf(s,"Restored Classic campaign on day %d",&loaded_day);
    puts(s);
}
#else
void cc_status(const char *s){puts(s);}
#endif
static void capture(const char *path){
    static uint32_t rgba[960*544];
    glReadPixels(0,0,960,544,GL_RGBA,GL_UNSIGNED_BYTE,rgba);
    assert(glGetError()==GL_NO_ERROR);
    FILE *f=fopen(path,"wb");assert(f);fwrite(rgba,sizeof(rgba),1,f);fclose(f);
}
static int last_page;
extern void __real_cc_menu(int,int);
void __wrap_cc_menu(int page,int row){last_page=page;__real_cc_menu(page,row);}
extern void __real_cc_campaign(const unsigned char*,const uint32_t*,const int16_t*,int,int,int,int);
void __wrap_cc_campaign(const unsigned char *ids,const uint32_t *c,const int16_t *m,int n,int x,int y,int sel){
    last_page=6;__real_cc_campaign(ids,c,m,n,x,y,sel);
}
extern void __real_cc_present_ngui(void);
void __wrap_cc_present_ngui(void){
 __real_cc_present_ngui();
#ifndef CC_BENCHMARK
 if(last_page==0)capture("title.raw");
 if(last_page==1)capture("single.raw");
 if(last_page==6 && (cc_frame<25 || cc_frame%60==0))capture("map.raw");
#endif
}
#ifdef CC_TOUCH_TEST
static int tick;
int cc_touch(int *x,int *y){
    static const struct {int tick,x,y;} trace[]={
        {2,90,255},{4,365,171},{5,798,354},{6,798,186},{7,836,501},{8,836,501},{10,159,195},{11,836,501},{12,836,501},{14,480,297},
        {55,699,304},{100,945,20},{102,440,230},{104,220,150},{106,440,398},{108,550,324},
        {114,90,291},{116,159,148},{120,830,503},{122,900,28},{124,55,503},{126,900,28}
    };
    for(unsigned i=0;i<sizeof(trace)/sizeof(trace[0]);i++)if(trace[i].tick==tick){
        *x=trace[i].x;*y=trace[i].y;return 1;
    }
    return 0;
}
int cc_poll(void){
    if(++tick>140)return 0;
    unsigned button=(tick==110 || tick==112)?2:0;
    cc_tick(1000000ull+tick*250000ull,button);return 1;
}
#elif defined(CC_BENCHMARK)
int cc_poll(void){
    // Press and release Cross through the original controller action sets.
    static int tick;
    unsigned button=0;
    if(tick==1 || tick==181 || tick==183 || tick==187 || tick==189 || tick==191)button=1;
    if(tick==185)button=4;
    if(tick==195 || tick==197)button=32768;
    if(tick==420)return 0;
    cc_tick(1000000ull+tick*50000ull,button);
    tick++;return 1;
}
#else
int cc_poll(void){
    // Press and release Cross through the original controller action sets.
    static int tick;
    unsigned seq[]={0,1,0,1,0,1,0,4,0,4096,0,1,0,1,0,128,0,1,0};
    if(tick>=245)return 0;
    cc_tick(1000000ull+tick*250000ull,tick<sizeof(seq)/sizeof(seq[0])?seq[tick]:0);
    tick++;return 1;
}
#endif
int main(int argc,char**argv){
 EGLDisplay d=eglGetPlatformDisplay(0x31DD,NULL,NULL);assert(eglInitialize(d,NULL,NULL));
 assert(eglBindAPI(EGL_OPENGL_API));EGLint n, cfg[]={EGL_SURFACE_TYPE,EGL_PBUFFER_BIT,EGL_RENDERABLE_TYPE,EGL_OPENGL_BIT,EGL_RED_SIZE,8,EGL_GREEN_SIZE,8,EGL_BLUE_SIZE,8,EGL_NONE};EGLConfig c;assert(eglChooseConfig(d,cfg,&c,1,&n)&&n);
 EGLint size[]={EGL_WIDTH,960,EGL_HEIGHT,544,EGL_NONE};EGLSurface surface=eglCreatePbufferSurface(d,c,size);EGLContext ctx=eglCreateContext(d,c,EGL_NO_CONTEXT,NULL);assert(eglMakeCurrent(d,surface,surface,ctx));
 cc_graphics_start();assert(cc_world_load("app0:/sce_sys/media/world.gz"));
 mono_set_dirs(argv[1],argv[2]);mono_config_parse(NULL);
 MonoDomain *domain=mono_jit_init_version("ChocolateCake","v4.0.30319");cc_register();
 MonoAssembly *app=mono_domain_assembly_open(domain,argv[3]);assert(app);
 char *args[]={argv[3],"ux0:data/Evolved","app0:/sce_sys/frontend/ngui.bin"};
 int result=mono_jit_exec(domain,app,3,args);
 mono_jit_cleanup(domain);
#ifdef CC_TOUCH_TEST
 assert(picker_virus==1 && picker_return>0);
 assert(began==1 && saved_day>0 && saved_day==loaded_day);
 printf("Touch input started Classic and restored day %d.\n",loaded_day);
#endif
 return result;
}
