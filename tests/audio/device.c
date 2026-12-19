// Test the actual Vita C branches against a paced fake output device. No SD
// card is modified. Only the original external menu PCM is used as a fixture.
#define _DEFAULT_SOURCE
#include <assert.h>
#include <time.h>
#include <stdint.h>
#include <semaphore.h>
#include <pthread.h>
#include <stdio.h>
#include <stdlib.h>
#include <unistd.h>
#include <string.h>
#include <fcntl.h>
#include <stdatomic.h>
typedef unsigned SceSize;
typedef int SceUID;
typedef struct {int size,currentPriority;} SceKernelThreadInfo;
typedef int(*SceKernelThreadEntry)(SceSize,void*);
enum {SCE_KERNEL_CPU_MASK_SYSTEM=8,SCE_KERNEL_CPU_MASK_USER_ALL=7,SCE_O_RDONLY=O_RDONLY,
      SCE_SEEK_END=SEEK_END,SCE_SEEK_SET=SEEK_SET,SCE_AUDIO_OUT_PORT_TYPE_BGM=1,
      SCE_AUDIO_VOLUME_0DB=32768,SCE_AUDIO_VOLUME_FLAG_L_CH=1,SCE_AUDIO_VOLUME_FLAG_R_CH=2};
static _Thread_local int thread;
static struct {pthread_t th;int prio,mask;SceKernelThreadEntry fn;} jobs[4];
static _Atomic unsigned writes;
static sem_t slots;
static int opened,volumes,closed,read_no,wait_no;
static uint64_t sceKernelGetProcessTimeWide(void){
    struct timespec t;clock_gettime(CLOCK_MONOTONIC,&t);
    return (uint64_t)t.tv_sec*1000000+t.tv_nsec/1000;
}
static void sceKernelDelayThread(unsigned us){usleep(us);}
static int sceKernelGetThreadId(void){return thread;}
static int sceKernelGetThreadCpuAffinityMask(int t){return jobs[t].mask;}
static int sceKernelGetThreadInfo(int t,SceKernelThreadInfo *i){i->currentPriority=jobs[t].prio;return 0;}
static int sceKernelCreateThread(const char *n,SceKernelThreadEntry f,int priority,int stack,int a,int mask,void *opt){
    int i=!strcmp(n,"CakeAudio")?1:!strcmp(n,"CakeMix")?2:3;
    jobs[i].fn=f;jobs[i].prio=priority;jobs[i].mask=mask;return i;
}
static void *entry(void *p){thread=(int)(intptr_t)p;return (void*)(intptr_t)jobs[thread].fn(0,NULL);}
static int sceKernelStartThread(int t,int n,void *a){return -pthread_create(&jobs[t].th,NULL,entry,(void*)(intptr_t)t);}
static void sceKernelWaitThreadEnd(int t,int *out,void *opts){
    void *ret;pthread_join(jobs[t].th,&ret);if(out)*out=(int)(intptr_t)ret;
}
static void sceKernelDeleteThread(int t){}
static int sceKernelCreateSema(const char*n,int a,int v,int max,void *o){assert(!sem_init(&slots,0,v));return 1;}
static void sceKernelDeleteSema(int t){sem_destroy(&slots);}
static void sceKernelSignalSema(int t,int v){assert(!sem_post(&slots));}
static int sceKernelWaitSema(int t,int v,void *o){
    assert(thread==2);
    int rc=sem_wait(&slots);
    ++wait_no;
    if(wait_no==85)usleep(30000);
    if(wait_no==169)usleep(110000);
    return rc;
}
static int sceIoOpen(const char *p,int f,int mode){assert(!thread);return open(p,f);}
static long sceIoLseek32(int f,long d,int mode){assert(!thread);return lseek(f,d,mode);}
static int sceIoRead(int fd,void *buf,unsigned n){
    assert(!thread);
    read_no++;
    if(read_no==9)usleep(450000);
    if(read_no==11)return -1;
    return read(fd,buf,read_no==10?n/2:n);
}
static int sceIoClose(int fd){assert(!thread);return close(fd);}
static int sceAudioOutSetVolume(int port,int mask,int *v){assert(mask==3 && v[0]==32768 && v[1]==32768);volumes++;return 0;}
void cc_status(const char *s){assert(thread!=1 && thread!=2);puts(s);}
#define __vita__ 1
#include "audio.c"
static int16_t expected[130][SAMPLES];
static uint64_t due;
static int16_t saved[SAMPLES];
static const void *previous;
static int matches,seen_resume;
int sceAudioOutOpenPort(int type,int len,int rate,int mode){
    assert(len==FRAMES && rate==48000 && mode==1);
    opened++;due=0;return 50;
}
int sceAudioOutReleasePort(int p){assert(p==50);closed++;previous=NULL;return 0;}
int sceAudioOutOutput(int p,const void *data){
    assert(p==50);
    if(!data)return 0;
    assert(thread==1);
    if(previous)assert(data!=previous && !memcmp(previous,saved,sizeof(saved)));
    previous=data;memcpy(saved,data,sizeof(saved));
    unsigned i=atomic_load(&writes);
    if(i>=48 && i<130){
        assert(!memcmp(expected[i],data,sizeof(saved)));matches++;
    }
    if(i==130){
        assert(!load(&empty) && !load(&starved));
        for(unsigned j=0;j<32;j++)cc_audio_play(CC_MENU);
    }
    if(i==145)cc_audio_game(6);
    if(i>187 && memcmp(data,(int16_t[SAMPLES]){0},sizeof(saved)))seen_resume++;
    if(!due)due=audio_now();
    due+=BLOCK_US;
    uint64_t now=audio_now();if(now<due)usleep(due-now);
    atomic_fetch_add(&writes,1);
    return i==185?-4:0;
}
int main(void){
    FILE *f=fopen(CC_MEDIA "/menu_music.pcm","rb");assert(f);
    assert(fread(expected,sizeof(expected),1,f)==1);fclose(f);
    assert(cc_audio_check_core() && cc_audio_start());
    while(atomic_load(&writes)<221)usleep(1000);
    cc_audio_stop();
    assert(opened==2 && volumes==2 && closed==2 && seen_resume && matches==82);
    assert(load(&empty)>0 && load(&empty)<10 && !load(&starved));
    assert(load(&read_errors)==1 && load(&output_errors)==1);
    assert(jobs[1].prio<jobs[2].prio && jobs[1].mask==0);
    printf("PASS %d bit-exact blocks, partial read, 450ms I/O pause, one read retry, 30ms and 110ms mixer stalls, 32 cues, score switch, port reopen\n",matches);
}
