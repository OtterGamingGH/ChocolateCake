#include "cc_paths.h"
#include "graphics.h"
#include "intro_input.h"
#include "codec_abi.h"
#include <malloc.h>
#include <psp2/io/stat.h>
#include <psp2/kernel/modulemgr.h>
#include "platform.h"
#include <vitaGL.h>
#include <psp2/audioout.h>
#include <psp2/ctrl.h>
#include <psp2/kernel/processmgr.h>
#include <psp2/kernel/threadmgr.h>
#include <stdint.h>
#include <stdlib.h>
#include <string.h>
#include <stdio.h>

enum { BLOCK=1024, RING=16384 };
typedef struct {
    int16_t pcm[RING][2];
    unsigned tail,head,stop_audio,audio_submissions;
    uint64_t start,origin,last_draw;
    unsigned submitted,decoded,decoded_samples,skipped,failed;
    CcIntroInput input;
} SoftwareIntro;

static int stopping(void *arg){
    SoftwareIntro *movie=arg;
    uint64_t now=sceKernelGetProcessTimeWide();
    SceCtrlData pad={0};
    if(!movie->skipped && sceCtrlPeekBufferPositive(0,&pad,1)>0)
        movie->skipped=cc_intro_skip(&movie->input,now,pad.buttons&(SCE_CTRL_START|SCE_CTRL_CROSS));
    if((!movie->submitted && now-movie->start>10000000) ||
       (movie->submitted && now-movie->last_draw>5000000) ||
       now-movie->start>115000000)movie->failed=1;
    return movie->skipped || movie->failed;
}

static int audio_thread(SceSize size,void *arg){
    (void)size;
    SoftwareIntro *m=*(SoftwareIntro **)arg;
    int port=sceAudioOutOpenPort(SCE_AUDIO_OUT_PORT_TYPE_MAIN,BLOCK,48000,SCE_AUDIO_OUT_MODE_STEREO);
    if(port<0){__atomic_store_n(&m->stop_audio,1,__ATOMIC_RELEASE);return port;}
    int16_t stage[2][BLOCK][2] __attribute__((aligned(64)));
    unsigned slot=0;
    while(!__atomic_load_n(&m->stop_audio,__ATOMIC_ACQUIRE)){
        unsigned t=__atomic_load_n(&m->tail,__ATOMIC_RELAXED),h=__atomic_load_n(&m->head,__ATOMIC_ACQUIRE);
        uint64_t start=__atomic_load_n(&m->origin,__ATOMIC_ACQUIRE);
        if(h-t<BLOCK || !start || sceKernelGetProcessTimeWide()<start){
            sceKernelDelayThread(1000);continue;
        }
        memcpy(stage[slot],&m->pcm[t&(RING-1)],sizeof(stage[slot]));
        __atomic_store_n(&m->tail,t+BLOCK,__ATOMIC_RELEASE);
        if(sceAudioOutOutput(port,stage[slot])<0){__atomic_store_n(&m->stop_audio,1,__ATOMIC_RELEASE);break;}
        m->audio_submissions++;slot^=1;
    }
    sceAudioOutOutput(port,NULL);
    sceAudioOutReleasePort(port);
    return 0;
}

static int audio(void *arg,const int16_t *samples,unsigned count,int64_t pts_us){
    SoftwareIntro *m=arg;
    unsigned silence=m->decoded_samples==0 && pts_us>0 && pts_us<200000?(unsigned)pts_us*48/1000:0;
    m->decoded_samples+=count;
    if(__atomic_load_n(&m->stop_audio,__ATOMIC_ACQUIRE))return stopping(m);
    unsigned h=__atomic_load_n(&m->head,__ATOMIC_RELAXED);
    while(RING+__atomic_load_n(&m->tail,__ATOMIC_ACQUIRE)-h<silence+count){
        if(__atomic_load_n(&m->stop_audio,__ATOMIC_ACQUIRE))return stopping(m);
        if(stopping(m))return 1;
        sceKernelDelayThread(1000);
    }
    for(unsigned n=0;n<silence;n++){
        const unsigned p=(h+n)&(RING-1);
        m->pcm[p][0]=m->pcm[p][1]=0;
    }
    h+=silence;
    for(unsigned n=0;n<count;n++){
        const unsigned p=(h+n)&(RING-1);
        m->pcm[p][0]=samples[2*n];m->pcm[p][1]=samples[2*n+1];
    }
    __atomic_store_n(&m->head,h+count,__ATOMIC_RELEASE);
    return stopping(m);
}

static int video(void *arg,const uint8_t *pixels,unsigned w,unsigned h,int64_t pts){
    SoftwareIntro *m=arg;
    if(pts<0 || pts>110000000){m->failed=1;return 1;}
    m->decoded++;
    uint64_t now=sceKernelGetProcessTimeWide();
    uint64_t origin=__atomic_load_n(&m->origin,__ATOMIC_RELAXED);
    if(!origin){origin=now;__atomic_store_n(&m->origin,origin,__ATOMIC_RELEASE);}
    const uint64_t target=origin+(uint64_t)pts;
    while(now<target){
        if(stopping(m))return 1;
        sceKernelDelayThread(1000);
        now=sceKernelGetProcessTimeWide();
    }
    // When the emulator takes longer than 24 FPS, skip an overdue upload
    // but keep making progress through the actual sequential frames.
    if(m->submitted && now>target+120000 && now-m->last_draw<220000)return stopping(m);
    glCompressedTexImage2D(GL_TEXTURE_2D,0,VGL_YUV420P_NV12_BT601,w,h,0,w*h*3/2,pixels);
    if(!vglGetTexDataPointer(GL_TEXTURE_2D) || glGetError()!=GL_NO_ERROR){m->failed=1;return 1;}
    cc_video_quad();cc_swap();
    m->last_draw=sceKernelGetProcessTimeWide();
    if(++m->submitted==1)cc_status("Open intro: first frame submitted");
    return stopping(m);
}

static void play_open_intro(CcOpenDecode decoder){
    // Use the identical packed, already verified local MP4, not a second file.
    SoftwareIntro *m=calloc(1,sizeof(*m));
    if(!m){cc_status("Open intro: PCM queue unavailable");return;}
    SceUID th=sceKernelCreateThread("CakeOpenIntroAudio",audio_thread,112,0x10000,0,0,NULL);
    if(th>=0 && sceKernelStartThread(th,sizeof(m),&m)<0){sceKernelDeleteThread(th);th=-1;}
    if(th<0)__atomic_store_n(&m->stop_audio,1,__ATOMIC_RELEASE);
    GLuint texture=0;
    glGenTextures(1,&texture);
    if(texture){
        glBindTexture(GL_TEXTURE_2D,texture);
        glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_MIN_FILTER,GL_LINEAR);
        glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_MAG_FILTER,GL_LINEAR);
        glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_WRAP_S,GL_CLAMP_TO_EDGE);
        glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_WRAP_T,GL_CLAMP_TO_EDGE);
        cc_status("Open intro: using local software H.264/AAC decoder");
        m->start=sceKernelGetProcessTimeWide();
        const CakeMovieOutput out={.user=m,.video=video,.audio=audio,.stop=stopping};
        int rc=decoder("file:" CC_MEDIA "/intro.mp4",&out);
        // Briefly drain the last complete PCM blocks on natural video EOF.
        if(rc==0 && !m->failed){
            uint64_t drain=sceKernelGetProcessTimeWide();
            while(!__atomic_load_n(&m->stop_audio,__ATOMIC_ACQUIRE) &&
                    __atomic_load_n(&m->head,__ATOMIC_ACQUIRE)-__atomic_load_n(&m->tail,__ATOMIC_ACQUIRE)>=BLOCK &&
                    sceKernelGetProcessTimeWide()-drain<350000 && !stopping(m))sceKernelDelayThread(1000);
        }
        char line[162];
        const char *why=m->skipped?"skipped":rc==0 && !m->failed?"complete":"failed";
        __atomic_store_n(&m->stop_audio,1,__ATOMIC_RELEASE);
        if(th>=0){sceKernelWaitThreadEnd(th,NULL,NULL);sceKernelDeleteThread(th);th=-1;}
        snprintf(line,sizeof(line),"Open intro: %s (%d), %u/%u presented/decoded, %u PCM blocks",
            why,rc,m->submitted,m->decoded,m->audio_submissions);
        cc_status(line);
        glFinish();glDeleteTextures(1,&texture);
    }else cc_status("Open intro: video texture unavailable");
    __atomic_store_n(&m->stop_audio,1,__ATOMIC_RELEASE);
    if(th>=0){sceKernelWaitThreadEnd(th,NULL,NULL);sceKernelDeleteThread(th);}
    free(m);
}


void cc_open_intro(void){
    static const char module_path[]="app0:/modules/open_intro_codec.suprx";
    SceIoStat info;
    if(sceIoGetstat(module_path,&info)<0 || !SCE_S_ISREG(info.st_mode) || info.st_size<=0){
        cc_status("Open intro: app-local decoder not installed");
        return;
    }
    CcOpenDecode decoder=NULL;
    CcOpenCodecBoot boot={CC_OPEN_CODEC_ABI,&decoder,malloc,calloc,realloc,memalign,free};
    int loaded=-1;
    SceUID module=sceKernelLoadStartModule(module_path,sizeof(boot),&boot,0,NULL,&loaded);
    if(module<0 || loaded!=SCE_KERNEL_START_SUCCESS || !decoder){
        char line[96];
        snprintf(line,sizeof(line),"Open intro: app-local decoder load failed (0x%08x, status %d)",(unsigned)module,loaded);
        cc_status(line);
    }else{
        cc_status("Open intro: app-local decoder ready");
        play_open_intro(decoder);
    }
    if(module>=0){
        int stopped=-1;
        int rc=sceKernelStopUnloadModule(module,0,NULL,0,NULL,&stopped);
        cc_status(rc>=0 && stopped==SCE_KERNEL_STOP_SUCCESS?
            "Open intro: app-local decoder unloaded":"Open intro: decoder unload failed");
    }
}
