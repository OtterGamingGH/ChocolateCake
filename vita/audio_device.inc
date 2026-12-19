// Feed the port from a bounded pair of fully mixed blocks. No decoder,
// stream I/O, allocation, per-voice work or logging runs on the pump.
enum { READY=2, OUTPUT_BUFFERS=3, BLOCK_US=(FRAMES*1000000+47999)/48000 };
static int16_t ready_pcm[READY][SAMPLES] __attribute__((aligned(64)));
static int16_t output_pcm[OUTPUT_BUFFERS][SAMPLES] __attribute__((aligned(64)));
static unsigned prepared,consumed,starved,empty,late,worst_gap,worst_mix,output_errors,read_errors,submitted;
#ifdef __vita__
static SceUID spaces=-1,mixer_id=-1;
static int create_spaces(void){
    spaces=sceKernelCreateSema("CakePCM",0,READY,READY+1,NULL);
    return spaces>=0;
}
static void free_spaces(void){sceKernelDeleteSema(spaces);spaces=-1;}
static int reserve(void){return sceKernelWaitSema(spaces,1,NULL)>=0;}
static void give_space(void){sceKernelSignalSema(spaces,1);}
static uint64_t audio_now(void){return sceKernelGetProcessTimeWide();}
static void pause_us(unsigned us){sceKernelDelayThread(us);}
#else
#include <semaphore.h>
#include <errno.h>
#include <time.h>
static sem_t spaces;
static pthread_t mixer_id;
static int create_spaces(void){return sem_init(&spaces,0,READY)==0;}
static void free_spaces(void){sem_destroy(&spaces);}
static int reserve(void){int rc;do rc=sem_wait(&spaces);while(rc && errno==EINTR);return rc==0;}
static void give_space(void){sem_post(&spaces);}
static uint64_t audio_now(void){
    struct timespec tv;clock_gettime(CLOCK_MONOTONIC,&tv);
    return (uint64_t)tv.tv_sec*1000000+tv.tv_nsec/1000;
}
static void pause_us(unsigned us){usleep(us);}
#endif
// Only one writer per counter. The game thread can snapshot them at any time.
static void increment(unsigned *v){__atomic_fetch_add(v,1,__ATOMIC_RELAXED);}
static void maximum(unsigned *v,unsigned n){if(n>load(v))store(v,n);}
static int open_device(void){
    int p=sceAudioOutOpenPort(SCE_AUDIO_OUT_PORT_TYPE_MAIN,FRAMES,48000,SCE_AUDIO_OUT_MODE_STEREO);
#ifdef __vita__
    if(p<0)p=sceAudioOutOpenPort(SCE_AUDIO_OUT_PORT_TYPE_BGM,FRAMES,48000,SCE_AUDIO_OUT_MODE_STEREO);
    if(p>=0){
        int volumes[2]={SCE_AUDIO_VOLUME_0DB,SCE_AUDIO_VOLUME_0DB};
        sceAudioOutSetVolume(p,SCE_AUDIO_VOLUME_FLAG_L_CH|SCE_AUDIO_VOLUME_FLAG_R_CH,volumes);
    }
#endif
    return p;
}
static void *pump(void *arg){
    (void)arg;
    unsigned slot=0;
    int16_t tail[2]={0};
    int fading=0;
    uint64_t prev=0;
    while(!load(&stop)){
        unsigned r=load(&consumed);
        int16_t *pcm=output_pcm[slot];
        slot=(slot+1)%OUTPUT_BUFFERS;
        if(r!=load(&prepared)){
            memcpy(pcm,ready_pcm[r%READY],SAMPLES*sizeof(*pcm));
            store(&consumed,r+1);
            give_space();
            if(fading){
                for(int i=0;i<128;i++)for(int c=0;c<2;c++)pcm[2*i+c]=pcm[2*i+c]*i/128;
                fading=0;
            }
        }else{
            // A stalled mixer must never stall sceAudioOutOutput or cause
            // stale samples to repeat. Ramp to silence and fade in once.
            increment(&empty);
            memset(pcm,0,SAMPLES*sizeof(*pcm));
            for(int i=0;i<128;i++)for(int c=0;c<2;c++)pcm[2*i+c]=tail[c]*(127-i)/128;
            fading=1;
        }
        tail[0]=pcm[SAMPLES-2];tail[1]=pcm[SAMPLES-1];
        uint64_t now=audio_now();
        if(prev){
            uint64_t gap=now-prev;
            maximum(&worst_gap,gap>UINT32_MAX?UINT32_MAX:(unsigned)gap);
            if(gap>BLOCK_US*3/2)increment(&late);
        }
        prev=now;
        int result=sceAudioOutOutput(port,pcm);
        if(result>=0){increment(&submitted);continue;}
        increment(&output_errors);
#if defined(__vita__) || defined(CC_TEST_RECOVERY)
        sceAudioOutReleasePort(port);port=-1;
        prev=0;fading=1;tail[0]=tail[1]=0;
        while(!load(&stop) && port<0){pause_us(100000);port=open_device();}
#else
        break;
#endif
    }
    return NULL;
}
void cc_audio_report(void){
#ifdef __vita__
    if(!started)return;
    char line[256];
    snprintf(line,sizeof(line),
        "Audio blocks=%u music_gaps=%u mixer_empty=%u late=%u max_gap_us=%u max_mix_us=%u read_errors=%u port_errors=%u",
        load(&submitted),load(&starved),load(&empty),load(&late),load(&worst_gap),load(&worst_mix),
        load(&read_errors),load(&output_errors));
    cc_status(line);
#endif
}
