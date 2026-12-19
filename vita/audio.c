#include "cc_paths.h"
#include "audio.h"
#include "profile.h"
#include <psp2/audioout.h>
#include <pthread.h>
#include <stdint.h>
#include <stdlib.h>
#include <stdio.h>
#include <string.h>
#include <unistd.h>
#ifdef __vita__
#include <psp2/kernel/cpu.h>
#include <psp2/io/fcntl.h>
#include <psp2/kernel/processmgr.h>
#include <psp2/kernel/threadmgr.h>
#endif
#ifndef CC_REQUIRE_CAPUNLOCKER
#define CC_REQUIRE_CAPUNLOCKER 1
#endif
enum { FRAMES=1024, CHANNELS=2, SAMPLES=FRAMES*CHANNELS, SLOTS=64, READ_BLOCK=8, COMMANDS=64, VOICES=32 };
static const char *scores[]={"menu_music","standard_music","neurax_music","necroa_music","simian_music","vampire_music","xenolith_music","cure_music"};
static const char *paths[]={NULL,"menu","evolve","devolve","dna","infect","cure","start","dna_spawn","infect_spawn","cure_spawn"};
struct sample {int16_t *data; unsigned frames;};
struct voice {const struct sample *sample; unsigned pos;};
struct block {int16_t samples[SAMPLES]; unsigned mode;};
static struct sample cues[CC_CLIP_COUNT];
static struct voice voices[VOICES];
static struct block ring[SLOTS];
static unsigned read_at,write_at,cmd_head,cmd_tail,commands[COMMANDS],mode,stop;
static int port,started;
static unsigned music_volume=100,effect_volume=100;
void cc_volume(int music,int effects){
    if(music<0)music=0;
    if(music>100)music=100;
    if(effects<0)effects=0;
    if(effects>100)effects=100;
    __atomic_store_n(&music_volume,(unsigned)music,__ATOMIC_RELAXED);
    __atomic_store_n(&effect_volume,(unsigned)effects,__ATOMIC_RELAXED);
}
#ifdef __vita__
extern void cc_status(const char*);
static void audio_error(const char *where,int code){
    char msg[128];snprintf(msg,sizeof(msg),"Audio %s: 0x%08x",where,(unsigned)code);cc_status(msg);
}
#else
#define audio_error(where,code) ((void)0)
#endif
static pthread_t reader;
#ifdef __vita__
static SceUID output_id=-1;
#ifdef CC_PROFILE
size_t __real_fread(void *,size_t,size_t,FILE*);
size_t __wrap_fread(void *ptr,size_t size,size_t count,FILE *file){
    size_t result=__real_fread(ptr,size,count,file);
    SceUID id=__atomic_load_n(&output_id,__ATOMIC_RELAXED);
    if(id>0 && sceKernelGetThreadId()==id)cc_profile_output_read(result*size);
    return result;
}
#endif
static int affinity;
static int probe(SceSize args,void *arg){
    (void)args;(void)arg;
    return sceKernelGetThreadCpuAffinityMask(sceKernelGetThreadId());
}
int cc_audio_check_core(void){
    SceUID id=sceKernelCreateThread("CakeCPU3Check",probe,0x10000100,0x4000,0,SCE_KERNEL_CPU_MASK_SYSTEM,NULL);
    int result=-1;
    if(id>=0){
        if(sceKernelStartThread(id,0,NULL)>=0)sceKernelWaitThreadEnd(id,&result,NULL);
        sceKernelDeleteThread(id);
    }
    affinity=result==SCE_KERNEL_CPU_MASK_SYSTEM?SCE_KERNEL_CPU_MASK_SYSTEM:0;
    return affinity || !CC_REQUIRE_CAPUNLOCKER;
}
#else
static pthread_t output_id;
int cc_audio_check_core(void){return 1;}
#endif

static FILE *open_clip(const char *name){
    char path[96];
    snprintf(path,sizeof(path),CC_MEDIA "/%s.pcm",name);
    return fopen(path,"rb");
}
static unsigned load(unsigned *v){return __atomic_load_n(v,__ATOMIC_ACQUIRE);}
static void store(unsigned *v,unsigned n){__atomic_store_n(v,n,__ATOMIC_RELEASE);}

static int preload(void){
    for(unsigned i=1;i<CC_CLIP_COUNT;i++){
        FILE *f=open_clip(paths[i]);
        if(!f){audio_error(paths[i],-1);continue;}
        if(fseek(f,0,SEEK_END)){fclose(f);return 0;}
        long bytes=ftell(f);
        if(bytes<=0 || bytes>2*1024*1024 || bytes%4){fclose(f);audio_error(paths[i],-2);continue;}
        rewind(f);
        cues[i].data=malloc(bytes);
        int ok=cues[i].data && fread(cues[i].data,1,bytes,f)==(size_t)bytes;
        fclose(f);
        if(!ok){free(cues[i].data);cues[i].data=NULL;audio_error(paths[i],-3);continue;}
        cues[i].frames=(unsigned)bytes/4;
        // Precompute clip-edge ramps once instead of for every voice.
        for(unsigned j=0;j<cues[i].frames;j++){
            unsigned edge=j;
            if(cues[i].frames-1-j<edge)edge=cues[i].frames-1-j;
            if(edge>=64)continue;
            for(int c=0;c<2;c++)cues[i].data[2*j+c]=cues[i].data[2*j+c]*(int)edge/64;
        }
    }
    return 1;
}

#include "audio_device.inc"
#include "audio_stream.inc"
void cc_audio_play(int clip){
    if(clip<1 || clip>=CC_CLIP_COUNT)return;
    unsigned head=load(&cmd_head);
    if(head-load(&cmd_tail)>=COMMANDS)return;
    commands[head%COMMANDS]=(unsigned)clip;
    store(&cmd_head,head+1);
}
void cc_audio_game(int active){store(&mode,(unsigned)active<sizeof(scores)/sizeof(scores[0])?(unsigned)active:0);}
static void start_voices(void){
    unsigned tail=load(&cmd_tail),head=load(&cmd_head);
    while(tail!=head){
        const struct sample *source=&cues[commands[tail++%COMMANDS]];
        for(unsigned v=0;v<VOICES;v++)if(!voices[v].sample){
            voices[v]=(struct voice){source,0};break;
        }
    }
    store(&cmd_tail,tail);
}
static int16_t limit(int32_t s){
    int sign=s<0?-1:1;
    int a=s*sign;
    if(a<=24576)return s;
    int over=a-24576;
    return sign*(24576+(int)((int64_t)8191*over/(8191+over)));
}
static void *mix_blocks(void *unused){
    (void)unused;
    unsigned waiting=1,ramp=0;
    int old_mv=0,old_ev=0;
    unsigned gain=0,previous=~0u;
    int32_t last_music[2]={0};
    while(!load(&stop)){
        if(!reserve() || load(&stop))break;
        uint64_t begin=audio_now();
        unsigned next=load(&prepared);
        int16_t *pcm=ready_pcm[next%READY];
        unsigned requested=load(&mode);
        int changed=previous!=requested;
        int mv=(int)load(&music_volume),ev=(int)load(&effect_volume);
        if(changed){previous=requested;gain=0;waiting=1;ramp=0;}
        unsigned r=load(&read_at),w=load(&write_at);
        while(r!=w && ring[r%SLOTS].mode!=requested)r++;
        int32_t mix[SAMPLES]={0};
        // A full read publishes eight blocks together. Never block effects
        // while refilling after a seek or a slow memory card read.
        if(waiting && w-r>=READ_BLOCK)waiting=0;
        int lost=!waiting && r==w;
        if(lost){increment(&starved);waiting=1;ramp=0;cc_profile_audio(0,1,0);}
        if(!waiting){
            const int16_t *music=ring[r++%SLOTS].samples;
            if(gain==48000 && ramp==128 && mv==old_mv){
                if(mv==100)for(unsigned i=0;i<SAMPLES;i++)mix[i]=music[i];
                else if(mv)for(unsigned i=0;i<SAMPLES;i++)mix[i]=music[i]*mv/100;
            }else for(unsigned i=0;i<FRAMES;i++){
                if(gain<48000)gain++;
                if(ramp<128)ramp++;
                int volume=mv==old_mv || i>=128?mv:old_mv+(mv-old_mv)*(int)i/128;
                int g=(int)(gain*ramp/128);
                for(unsigned c=0;c<2;c++)mix[2*i+c]=(music[2*i+c]*g/48000)*volume/100;
            }
        }
        if(changed || lost){
            for(unsigned i=0;i<128;i++)
                for(unsigned c=0;c<2;c++)mix[2*i+c]+=last_music[c]*(127-(int)i)/128;
        }
        last_music[0]=mix[SAMPLES-2];last_music[1]=mix[SAMPLES-1];
        store(&read_at,r);
        start_voices();
        int32_t effects[SAMPLES];
        unsigned count=0;
        for(unsigned v=0;v<VOICES;v++){
            struct voice *voice=voices+v;
            if(!voice->sample)continue;
            const struct sample *clip=voice->sample;
            unsigned n=clip->frames-voice->pos;
            if(n>FRAMES)n=FRAMES;
            const int16_t *samples=clip->data+2*voice->pos;
            if(!count){
                for(unsigned j=0;j<2*n;j++)effects[j]=samples[j];
                if(n<FRAMES)memset(effects+2*n,0,(SAMPLES-2*n)*sizeof(*effects));
            }else for(unsigned j=0;j<2*n;j++)effects[j]+=samples[j];
            count++;
            voice->pos+=n;
            if(voice->pos==clip->frames)voice->sample=NULL;
        }
        // Sum voices at 32 bits and apply the shared 2/3 effects gain once.
        if(count)for(unsigned i=0;i<FRAMES;i++){
            int volume=ev==old_ev || i>=128?ev:old_ev+(ev-old_ev)*(int)i/128;
            mix[2*i]+=effects[2*i]*volume/150;
            mix[2*i+1]+=effects[2*i+1]*volume/150;
        }
        old_mv=mv;old_ev=ev;
        for(unsigned i=0;i<SAMPLES;i++)pcm[i]=limit(mix[i]);
        store(&prepared,next+1);
        unsigned elapsed=(unsigned)(audio_now()-begin);
        maximum(&worst_mix,elapsed);
        cc_profile_audio(0,0,elapsed);
    }
    return NULL;
}
#ifdef __vita__
static int pump_entry(SceSize n,void *p){(void)n;pump(p);return 0;}
static int mixer_entry(SceSize n,void *p){(void)n;mix_blocks(p);return 0;}
static SceUID spawn_audio(const char *name,SceKernelThreadEntry fn,int priority,int mask){
    for(int attempt=0;attempt<3;attempt++){
        int prio=attempt==2?0x10000100:priority;
        int cores=attempt==0?mask:0;
        SceUID id=sceKernelCreateThread(name,fn,prio,0x10000,0,cores,NULL);
        if(id<0)continue;
        if(sceKernelStartThread(id,0,NULL)>=0)return id;
        sceKernelDeleteThread(id);
    }
    return -1;
}
static void join_audio(SceUID *id){
    if(*id>=0){sceKernelWaitThreadEnd(*id,NULL,NULL);sceKernelDeleteThread(*id);*id=-1;}
}
#else
static void join_audio(pthread_t *id){pthread_join(*id,NULL);}
#endif
static void free_cues(void){for(int i=1;i<CC_CLIP_COUNT;i++){free(cues[i].data);cues[i].data=NULL;}}
int cc_audio_start(void){
    if(started)return 1;
    prepared=consumed=empty=starved=late=worst_gap=worst_mix=submitted=output_errors=read_errors=0;
    read_at=write_at=cmd_head=cmd_tail=mode=stop=0;
    memset(voices,0,sizeof(voices));
    if(!preload()){free_cues();return 0;}
    port=open_device();
    for(int attempt=0;port<0 && attempt<5;attempt++){
        pause_us(50000);port=open_device();
    }
    if(port<0){audio_error("open port",port);free_cues();return 0;}
    if(!create_spaces())goto fail_port;
    if(pthread_create(&reader,NULL,read_music,NULL))goto fail_space;
    for(int i=0;i<250 && load(&write_at)<READ_BLOCK*3;i++)pause_us(1000);
#ifdef __vita__
    // Keep the output runnable on the normal user CPUs. A system-core-only
    // pump can be delayed by other services even with spare user CPU time.
    mixer_id=spawn_audio("CakeMix",mixer_entry,120,affinity?SCE_KERNEL_CPU_MASK_USER_ALL|affinity:0);
    if(mixer_id<0)goto fail_reader;
#else
    if(pthread_create(&mixer_id,NULL,mix_blocks,NULL))goto fail_reader;
#endif
    for(int i=0;i<100 && load(&prepared)<READY;i++)pause_us(1000);
#ifdef __vita__
    output_id=spawn_audio("CakeAudio",pump_entry,112,0);
    if(output_id<0)goto fail_mix;
    char line[180];
    SceKernelThreadInfo info={0};info.size=sizeof(info);
    int priority=sceKernelGetThreadInfo(output_id,&info)>=0?info.currentPriority:-1;
    snprintf(line,sizeof(line),"Audio: 48000 stereo, %d frames, ready=%u, pump priority=%d mask=0x%x, mixer mask=0x%x",
        FRAMES,load(&prepared)-load(&consumed),priority,sceKernelGetThreadCpuAffinityMask(output_id),
        sceKernelGetThreadCpuAffinityMask(mixer_id));
    cc_status(line);
#else
    if(pthread_create(&output_id,NULL,pump,NULL))goto fail_mix;
#endif
    started=1;return 1;
fail_mix:
    store(&stop,1);give_space();join_audio(&mixer_id);
fail_reader:
    store(&stop,1);pthread_join(reader,NULL);
fail_space:
    free_spaces();
fail_port:
    sceAudioOutReleasePort(port);free_cues();return 0;
}
void cc_audio_stop(void){
    if(!started)return;
    store(&stop,1);give_space();
    join_audio(&output_id);join_audio(&mixer_id);pthread_join(reader,NULL);
    if(port>=0){
#ifdef __vita__
        sceAudioOutOutput(port,NULL);
#endif
        sceAudioOutReleasePort(port);
    }
    cc_audio_report();free_spaces();free_cues();started=0;
}
