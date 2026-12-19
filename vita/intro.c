#include "cc_paths.h"
#include "graphics.h"
#include "platform.h"
#include <vitaGL.h>
#include <psp2/avplayer.h>
#include <psp2/audioout.h>
#include <psp2/ctrl.h>
#include <psp2/io/stat.h>
#include <psp2/kernel/processmgr.h>
#include <psp2/kernel/sysmem.h>
#include <psp2/kernel/threadmgr.h>
#include <psp2/sysmodule.h>
#include <malloc.h>
#include <stdio.h>
#include <string.h>

static void *allocate(void *arg,uint32_t align,uint32_t bytes){(void)arg;return memalign(align,bytes);}
static void release(void *arg,void *p){(void)arg;free(p);}
static void *frame_alloc(void *arg,uint32_t align,uint32_t bytes){
    (void)arg;(void)align;
    uint32_t size=(bytes+0xfffff)&~0xfffff;
    SceUID id=sceKernelAllocMemBlock("CakeMovie",SCE_KERNEL_MEMBLOCK_TYPE_USER_MAIN_PHYCONT_NC_RW,size,NULL);
    void *p=NULL;
    if(id>=0 && (sceKernelGetMemBlockBase(id,&p)<0 || sceGxmMapMemory(p,size,SCE_GXM_MEMORY_ATTRIB_RW)<0)){sceKernelFreeMemBlock(id);p=NULL;}
    return p;
}
static void frame_free(void *arg,void *p){
    (void)arg;if(p){sceGxmUnmapMemory(p);sceKernelFreeMemBlock(sceKernelFindMemBlockByAddr(p,0));}
}
// Keep decoder audio independent from render, shader and vblank stalls.
struct movie_sound { SceAvPlayerHandle player; unsigned stop; };
static int movie_audio(SceSize size,void *arg){
    (void)size;
    struct movie_sound *s=*(struct movie_sound **)arg;
    int port=sceAudioOutOpenPort(SCE_AUDIO_OUT_PORT_TYPE_MAIN,1024,48000,SCE_AUDIO_OUT_MODE_STEREO);
    // AVPlayer owns each frame until the next GetAudioData. Alternate staging
    // buffers so the previous submission is never edited during playback.
    static int16_t pcm[2][2048*2] __attribute__((aligned(64)));
    unsigned slot=0,configured=1024;
    if(port<0)cc_status("Intro: audio port unavailable");
    while(!__atomic_load_n(&s->stop,__ATOMIC_ACQUIRE)){
        SceAvPlayerFrameInfo frame={0};
        if(!sceAvPlayerGetAudioData(s->player,&frame)){
            sceKernelDelayThread(1000);continue;
        }
        unsigned n=frame.details.audio.size/4;
        if(port<0 || !frame.pData || !n || n>2048 || (n&63) ||
           frame.details.audio.channelCount!=2 || frame.details.audio.sampleRate!=48000)continue;
        if(n!=configured){
            if(sceAudioOutSetConfig(port,n,48000,SCE_AUDIO_OUT_MODE_STEREO)<0)continue;
            configured=n;
        }
        memcpy(pcm[slot],frame.pData,n*4);
        sceAudioOutOutput(port,pcm[slot]);
        slot^=1;
    }
    if(port>=0){sceAudioOutOutput(port,NULL);sceAudioOutReleasePort(port);}
    return 0;
}
static void movie_error(const char *step,int code){
    char msg[100];
    snprintf(msg,sizeof(msg),"Intro: %s failed 0x%08x",step,(unsigned)code);cc_status(msg);
}
void cc_intro(void){
    static const char source[]=CC_MEDIA "/intro.mp4";
    SceIoStat file;
    int rc=sceIoGetstat(source,&file);
    if(rc<0){movie_error("media stat",rc);return;}
    if(!SCE_S_ISREG(file.st_mode) || file.st_size<=0){cc_status("Intro: media is not a nonempty regular file");return;}
    char diagnostic[160];
    snprintf(diagnostic,sizeof(diagnostic),"Intro: media %s (%llu bytes)",source,(unsigned long long)file.st_size);
    cc_status(diagnostic);
    int loaded=sceSysmoduleIsLoaded(SCE_SYSMODULE_AVPLAYER)==SCE_SYSMODULE_LOADED;
    rc=loaded?0:sceSysmoduleLoadModule(SCE_SYSMODULE_AVPLAYER);
    if(rc<0){movie_error("AVPlayer module",rc);return;}
    SceAvPlayerInitData init={0};
    init.memoryReplacement.allocate=allocate;init.memoryReplacement.deallocate=release;
    init.memoryReplacement.allocateTexture=frame_alloc;init.memoryReplacement.deallocateTexture=frame_free;
    init.autoStart=1;init.basePriority=0xa0;init.numOutputVideoFrameBuffers=3;
    SceAvPlayerHandle player=sceAvPlayerInit(&init);
    if(player<0){movie_error("initialization",player);goto unload;}
    rc=sceAvPlayerAddSource(player,source);
    if(rc<0){movie_error("open",rc);goto close;}
    GLuint texture=0;glGenTextures(1,&texture);
    if(!texture){cc_status("Intro: video texture unavailable");sceAvPlayerStop(player);goto close;}
    glBindTexture(GL_TEXTURE_2D,texture);
    struct movie_sound sound={player,0},*ctx=&sound;
    SceUID th=sceKernelCreateThread("CakeIntroAudio",movie_audio,112,0x10000,0,0,NULL);
    if(th>=0 && sceKernelStartThread(th,sizeof(ctx),&ctx)<0){sceKernelDeleteThread(th);th=-1;}
    if(th<0)cc_status("Intro: silent playback");
    glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_MIN_FILTER,GL_LINEAR);
    glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_MAG_FILTER,GL_LINEAR);
    glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_WRAP_S,GL_CLAMP_TO_EDGE);
    glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_WRAP_T,GL_CLAMP_TO_EDGE);
    uint64_t start=sceKernelGetProcessTimeWide(),last=start;
    unsigned seen=0,skip=0;
    const unsigned buttons=SCE_CTRL_CROSS|SCE_CTRL_SQUARE|SCE_CTRL_TRIANGLE|SCE_CTRL_CIRCLE|
        SCE_CTRL_START|SCE_CTRL_SELECT|SCE_CTRL_LTRIGGER|SCE_CTRL_RTRIGGER|
        SCE_CTRL_UP|SCE_CTRL_DOWN|SCE_CTRL_LEFT|SCE_CTRL_RIGHT;
    SceCtrlData pad={0};sceCtrlPeekBufferPositive(0,&pad,1);
    unsigned old=pad.buttons;
    cc_status("Intro: playing " CC_MEDIA "/intro.mp4");
    for(;;){
        uint64_t now=sceKernelGetProcessTimeWide();
        if(now-last>5000000 || now-start>110000000){cc_status(seen?"Intro: decoder stalled":"Intro: no video frame before deadline");break;}
        sceCtrlPeekBufferPositive(0,&pad,1);
        if(pad.buttons&~old&buttons){skip=1;break;}
        old=pad.buttons;
        if(th<0){SceAvPlayerFrameInfo drop;sceAvPlayerGetAudioData(player,&drop);}
        SceAvPlayerFrameInfo frame={0};
        if(sceAvPlayerGetVideoData(player,&frame)){
            unsigned w=frame.details.video.width,h=frame.details.video.height;
            if(!frame.pData || !w || !h || w>960 || h>544 || ((w|h)&1)){
                snprintf(diagnostic,sizeof(diagnostic),"Intro: unsupported frame %ux%u data=%d",w,h,frame.pData!=NULL);
                cc_status(diagnostic);break;
            }
            glCompressedTexImage2D(GL_TEXTURE_2D,0,VGL_YUV420P_NV12_BT601,w,h,0,w*h*3/2,frame.pData);
            if(!vglGetTexDataPointer(GL_TEXTURE_2D)){cc_status("Intro: NV12 video texture unbacked");break;}
            cc_video_quad();cc_swap();
            if(!seen){
                snprintf(diagnostic,sizeof(diagnostic),"Intro: first video frame submitted %ux%u",w,h);
                cc_status(diagnostic);
            }
            last=now;seen++;
        }else if(seen && !sceAvPlayerIsActive(player))break;
        else sceKernelDelayThread(1000);
    }
    if(th>=0){
        __atomic_store_n(&sound.stop,1,__ATOMIC_RELEASE);
        sceKernelWaitThreadEnd(th,NULL,NULL);sceKernelDeleteThread(th);
    }
    glFinish();glDeleteTextures(1,&texture);sceAvPlayerStop(player);
    char summary[96];snprintf(summary,sizeof(summary),"Intro: %u frames%s",seen,skip?" (skipped)":"");cc_status(summary);
close:
    sceAvPlayerClose(player);
unload:
    if(!loaded)sceSysmoduleUnloadModule(SCE_SYSMODULE_AVPLAYER);
}
