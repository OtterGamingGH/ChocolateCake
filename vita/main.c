#include "cc_paths.h"
#include "profile.h"
#include "debugScreen.h"
extern void cc_intro(void);
extern void cc_trophies_start(void),cc_trophies_stop(void);
extern void cc_original_title(void);
#include "platform.h"
#include "graphics.h"
#include <vitaGL.h>
#include "audio.h"
#include "../plugin/symbols.h"
extern int vita_native_register_library(const char*,const CakeSymbol*);
#include "vm.h"
#ifndef CC_AOT
#include <mono/jit/jit.h>
#include <mono/metadata/assembly.h>
#include <mono/metadata/mono-config.h>
#include <mono/utils/mono-logger.h>
#endif
#include "name_input.h"
#include <psp2/apputil.h>
#include <psp2/common_dialog.h>
#include <psp2/ctrl.h>
#include <psp2/display.h>
#include <psp2/touch.h>
#include <psp2/io/stat.h>
#include <psp2/kernel/processmgr.h>
#include <stdio.h>
#include <math.h>
#include <zlib.h>
#include <stdlib.h>
#include <string.h>

#ifdef CC_AOT
// The AOT GC has a separate memblock arena. Leave it physical RAM.
unsigned int _newlib_heap_size_user=64*1024*1024;
#else
unsigned int _newlib_heap_size_user=160*1024*1024;
#endif
#ifndef CC_AOT
extern void vita_native_install(void), vita_exec_shutdown(void);
extern void mono_set_assemblies_path_direct(char **paths);
extern void mono_threads_set_default_stacksize(unsigned int bytes);
#else
#include <psp2/kernel/threadmgr.h>
void *__stack_base__;
#define CC_AOT_PROFILE_ROOT "ux0:data/ChocolateCake/AOT"
static const char cc_aot_profile_root[]=CC_AOT_PROFILE_ROOT;
#endif

static int front_ready,front_down,front_x,front_y,tapped;
static SceTouchPanelInfo front_panel;
int cc_touch(int *x,int *y){
    *x=front_x;*y=front_y;int result=tapped;tapped=0;return result;
}
static float pinch=1,span;
static int gesture;
float cc_pinch(void){return pinch;}
static void front_input(void){
    SceTouchData t;
    tapped=0;pinch=1;
    if(!front_ready || sceTouchPeek(SCE_TOUCH_PORT_FRONT,&t,1)<=0)return;
    if(t.reportNum>=2){
        float dx=(float)t.report[1].x-t.report[0].x,dy=(float)t.report[1].y-t.report[0].y;
        float distance=hypotf(dx,dy);
        if(span>20 && distance>20)pinch=distance/span;
        span=distance;gesture=1;front_down=0;return;
    }
    span=0;
    if(gesture){if(!t.reportNum)gesture=0;return;}
    if(t.reportNum){
        front_x=(t.report[0].x-front_panel.minAaX)*959/(front_panel.maxAaX-front_panel.minAaX);
        front_y=(t.report[0].y-front_panel.minAaY)*543/(front_panel.maxAaY-front_panel.minAaY);
        front_down=1;
    }else if(front_down){tapped=1;front_down=0;}
}
#include "diagnostics.inc"
#include "startup_display.inc"
static float axis(unsigned v){
    int raw=(int)v-128;
    if(abs(raw)<18)return 0;
    return raw<0 ? (raw+17)/111.f : (raw-17)/110.f;
}
static unsigned held_at_intro_end;
int cc_play_intro(void){
    // The native intro finished before the managed scene and assets loaded.
    // The prepared title has not swapped yet.
    glFinish();
    SceCtrlData pad={0};
    sceCtrlPeekBufferPositive(0,&pad,1);
    held_at_intro_end=pad.buttons;
    // AVPlayer must release MAIN before starting the game mixer.
    if(!cc_audio_start())log_line("Vita audio output unavailable");
    return 0;
}
int cc_poll(void){
    if(startup_block>=0){
        static unsigned attempts;
        if(attempts++<3)startup_display_release();
    }
    sceDisplayWaitVblankStart();
    CC_SCOPE(CC_UPDATE);
    frame_sample();
    SceCtrlData pad={0};
    sceCtrlPeekBufferPositive(0,&pad,1);
    held_at_intro_end&=pad.buttons;
    pad.buttons&=~held_at_intro_end;
    static const unsigned bits[16]={SCE_CTRL_CROSS,SCE_CTRL_CIRCLE,SCE_CTRL_SQUARE,SCE_CTRL_TRIANGLE,
        SCE_CTRL_LTRIGGER|SCE_CTRL_L1,SCE_CTRL_RTRIGGER|SCE_CTRL_R1,0,0,0,0,SCE_CTRL_SELECT,SCE_CTRL_START,
        SCE_CTRL_UP,SCE_CTRL_DOWN,SCE_CTRL_LEFT,SCE_CTRL_RIGHT};
    unsigned b=0;
    for(int i=0;i<16;i++) if(pad.buttons & bits[i]) b|=1u<<i;
    static int wait_release=1;
    if(cc_dialog_active())wait_release=1;
    if(wait_release){
        SceTouchData t={0};
        int touching=front_ready && sceTouchPeek(SCE_TOUCH_PORT_FRONT,&t,1)>0 && t.reportNum;
        if(!cc_dialog_active() && !touching && !b)wait_release=0;
        tapped=front_down=gesture=0;pinch=1;span=0;
        memset(cc_sticks,0,sizeof(cc_sticks));cc_tick(sceKernelGetProcessTimeWide(),0);
        return 1;
    }
    front_input();
    cc_sticks[0]=axis(pad.lx);cc_sticks[1]=-axis(pad.ly);
    cc_sticks[2]=axis(pad.rx);cc_sticks[3]=-axis(pad.ry);
    cc_tick(sceKernelGetProcessTimeWide(),b);

    return (pad.buttons & (SCE_CTRL_START|SCE_CTRL_SELECT))!=(SCE_CTRL_START|SCE_CTRL_SELECT);
}
extern const char *cc_check_data(void);
int main(void){
    sceIoMkdir("ux0:data/ChocolateCake",0777);
    trace_open();
    const char *missing=cc_check_data();
    if(missing){
        char message[512];
        snprintf(message,sizeof(message),
            "Plague Inc : Evolved " CC_PACK_VERSION " needs its matching data files.\n"
            "Missing, incomplete or mismatched file\n%s\n\n"
            "Extract the data ZIP to ux0:data/ so Evolved contains Content and Runtime.\n"
            "Keep existing saves in place. Press Cross to exit.",missing);
        log_line(message);psvDebugScreenInit();psvDebugScreenPrintf("%s",message);
        for(int i=0;i<1800;i++){
            SceCtrlData pad={0};sceCtrlPeekBufferPositive(0,&pad,1);
            if(pad.buttons&SCE_CTRL_CROSS)break;
            sceDisplayWaitVblankStart();
        }
        sceKernelExitProcess(1);return 1;
    }
    log_line("matching data, all payload sizes verified");
    if(!cc_audio_check_core()){
        const char *message="Plague Inc : Evolved requires CapUnlocker. Install CapUnlocker.skprx under *KERNEL in ur0:tai/config.txt, then reboot. Press Cross to exit.";
        log_line(message);psvDebugScreenInit();psvDebugScreenPrintf("%s",message);
        for(int i=0;i<900;i++){SceCtrlData pad={0};sceCtrlPeekBufferPositive(0,&pad,1);if(pad.buttons&SCE_CTRL_CROSS)break;sceDisplayWaitVblankStart();}
        sceKernelExitProcess(1);return 1;
    }
    // vitaGL can compile a fixed-function variant on its first draw. Check
    // both paths probed by the pinned build before initializing graphics.
    SceIoStat compiler_stat={0};
    if(sceIoGetstat("ur0:/data/libshacccg.suprx",&compiler_stat)<0 &&
       sceIoGetstat("ur0:/data/external/libshacccg.suprx",&compiler_stat)<0){
        const char *message="Shader compiler module missing.\n"
            "Supply your own libshacccg.suprx in ur0:/data/ or ur0:/data/external/.\n"
            "ChocolateCake does not include this module. Press Cross to exit.";
        log_line(message);psvDebugScreenInit();psvDebugScreenPrintf("%s",message);
        for(int i=0;i<900;i++){
            SceCtrlData pad={0};sceCtrlPeekBufferPositive(0,&pad,1);
            if(pad.buttons&SCE_CTRL_CROSS)break;
            sceDisplayWaitVblankStart();
        }
        if(log_fd>=0)sceIoClose(log_fd);
        sceKernelExitProcess(1);return 1;
    }
#ifdef CC_AOT
    // Experimental AOT playtests must not replace Mono saves or settings.
    SceIoStat profile_stat={0};
    if(sceIoMkdir(cc_aot_profile_root,0777)<0 &&
       (sceIoGetstat(cc_aot_profile_root,&profile_stat)<0 || (profile_stat.st_mode&SCE_S_IFMT)!=SCE_S_IFDIR)){
        log_line("AOT profile directory unavailable");
        if(log_fd>=0)sceIoClose(log_fd);
        sceKernelExitProcess(1);return 1;
    }
#endif
    sceAppUtilInit(&(SceAppUtilInitParam){0},&(SceAppUtilBootParam){0});
    SceCommonDialogConfigParam config;
    sceCommonDialogConfigParamInit(&config);
    sceCommonDialogSetConfigParam(&config);
    int scanout=startup_display_begin();
    if(scanout)log_line("pic0 staged on startup display");
    log_line("begin vitaGL");cc_graphics_start();log_line("ready vitaGL");
    if(cc_launch_prepare()){
        if(!scanout && cc_launch_draw())cc_swap();
        log_line("pic0 loaded");
    }else if(!scanout)log_line("pic0 cache unavailable");
    cc_prepare_programs();
    log_line("begin trophies");cc_trophies_start();log_line("ready trophies");
    sceCtrlSetSamplingMode(SCE_CTRL_MODE_ANALOG_WIDE);
    memory_sample("before-intro");
    log_line("Starting intro before world and managed scene loads.");
    cc_intro();

#ifdef CC_AOT
    log_line("Starting Radical input and the experimental AOT player");
#else
    log_line("Starting Radical input and ChocolateCake Mono");
#endif
    front_ready=sceTouchGetPanelInfo(SCE_TOUCH_PORT_FRONT,&front_panel)>=0 &&
        front_panel.maxAaX>front_panel.minAaX && front_panel.maxAaY>front_panel.minAaY &&
        sceTouchSetSamplingState(SCE_TOUCH_PORT_FRONT,SCE_TOUCH_SAMPLING_STATE_START)>=0;
    log_line(cc_world_load(CC_MEDIA "/world.gz")?"Loaded original world mesh.":"World mesh unavailable. Using country outlines.");
#ifdef CC_AOT
    SceKernelThreadInfo thread={0};
    thread.size=sizeof(thread);
    if(sceKernelGetThreadInfo(sceKernelGetThreadId(),&thread)<0 || !thread.stack){
        cc_status("AOT stack boundary unavailable");
        return 1;
    }
    __stack_base__=(char *)thread.stack+thread.stackSize;
    memory_sample("before-aot");
    // Give the Unix CoreLib absolute paths. The Vita PAL maps the leading
    // slash in known mount-prefixed paths back to the platform's ux0: form.
    int result=cc_vm_execute("/" CC_CONTENT,"/" CC_FRONTEND "/ngui.bin","/" CC_AOT_PROFILE_ROOT);
#else
    log_line("begin native-runtime");vita_native_install();log_line("ready native-runtime");
    if(!vita_native_register_library("PlagueExternal",cc_plague_exports)){cc_status("Plugin registration failed");return 1;}
    setenv("MONO_DEBUG","explicit-null-checks",1);
    mono_threads_set_default_stacksize(1024*1024);
    mono_trace_set_log_handler(mono_log,NULL);
    mono_trace_set_print_handler(print_log);
    mono_trace_set_printerr_handler(print_log);
    mono_set_dirs(CC_RUNTIME "/lib",CC_RUNTIME "/etc");
    static char *paths[]={CC_RUNTIME "/lib/mono/4.5",CC_RUNTIME "/Managed",NULL};
    mono_set_assemblies_path_direct(paths);
    memory_sample("before-mono");
    MonoDomain *domain=mono_jit_init_version("ChocolateCake","v4.0.30319");
    int result=1;
    if(domain){
        log_line("begin bindings");cc_register();log_line("ready bindings");
        MonoAssembly *app=mono_domain_assembly_open(domain,CC_RUNTIME "/Managed/Player.exe");
        if(app){
            char *argv[]={"/" CC_RUNTIME "/Managed/Player.exe","/" CC_CONTENT,"/" CC_FRONTEND "/ngui.bin","/" EVOLVED_DATA};
            memory_sample("player");
            result=mono_jit_exec(domain,app,4,argv);
        }else cc_status("Failed to load managed player");
    }else cc_status("Mono initialization failed");
#endif
    tracef("player exit result=%d frames=%d",result,cc_frame);
    if(result!=0) for(int i=0;i<300;i++)sceDisplayWaitVblankStart();
    cc_trophies_stop();
    cc_audio_stop();
#ifndef CC_AOT
    vita_exec_shutdown();
#endif
    log_line("shutdown complete");if(log_fd>=0)sceIoClose(log_fd);
    sceKernelExitProcess(result);
    return result;
}
