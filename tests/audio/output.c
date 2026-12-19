#include "audio.h"
#include <assert.h>
#include <stdint.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <time.h>
#include <unistd.h>
static _Thread_local int is_mixer;
static unsigned blocks,bytes,worst,peak,step,clipped,loop_step,retrigger_step;
static int previous,stall,silent,recovered;
static const void *pending;
static int16_t saved[2048];
static uint64_t last;
static uint64_t micros(void){
    struct timespec t;clock_gettime(CLOCK_MONOTONIC,&t);
    return (uint64_t)t.tv_sec*1000000+t.tv_nsec/1000;
}
size_t __real_fread(void*,size_t,size_t,FILE*);
size_t __wrap_fread(void *ptr,size_t size,size_t count,FILE *f){
    if(stall && size==4 && __atomic_load_n(&blocks,__ATOMIC_ACQUIRE)>=6){
        while(__atomic_load_n(&blocks,__ATOMIC_ACQUIRE)<73)usleep(1000);
    }
    size_t n=__real_fread(ptr,size,count,f);
    if(is_mixer)bytes+=n*size;
    return n;
}
int sceAudioOutOpenPort(int type,int len,int rate,int mode){assert(len==1024 && rate==48000 && mode==1);return 2;}
int sceAudioOutReleasePort(int port){assert(port==2);return 0;}
int sceAudioOutOutput(int port,const void *data){
    assert(port==2);
    uint64_t now=micros();
    unsigned block=__atomic_load_n(&blocks,__ATOMIC_RELAXED);
    if(last && now-last>worst)worst=now-last;
    is_mixer=1;
    const int16_t *pcm=data;
    assert(!pending || (pending!=data && !memcmp(saved,pending,sizeof(saved))));
    pending=data;memcpy(saved,data,sizeof(saved));
    if(stall && block>=66 && block<72 && !pcm[1000])silent++;
    if(stall && block>=80 && pcm[1000])recovered++;
    if(stall && block==87)cc_audio_game(1);
    if(stall && block==90)cc_volume(0,20);
    if(stall && block==94)cc_volume(100,100);
    for(unsigned i=0;i<1024;i++){
        unsigned pos=block*1024+i,amplitude=abs(pcm[2*i]),difference=abs(pcm[2*i]-previous);
        assert(pcm[2*i]==pcm[2*i+1]);
        if(amplitude>peak)peak=amplitude;
        if(amplitude>=32767)clipped++;
        if(difference>step)step=difference;
        if(pos && pos%5003==0 && difference>loop_step)loop_step=difference;
        if(i==0 && block>=56 && block<=58 && difference>retrigger_step)retrigger_step=difference;
        previous=pcm[2*i];
    }
    if(block==54 || block==55 || block==56){
        cc_audio_play(CC_DNA);cc_audio_play(CC_CURE);cc_audio_play(CC_INFECT);
    }
    usleep(2000); // Simulate blocking output without requiring a sound device.
    last=micros();
    __atomic_store_n(&blocks,block+1,__ATOMIC_RELEASE);
    return block==100?-1:0;
}
int main(int argc,char **argv){
    stall=argc>1 && !strcmp(argv[1],"stall");
    assert(cc_audio_start());
    while(__atomic_load_n(&blocks,__ATOMIC_ACQUIRE)<101)usleep(1000);
    cc_audio_stop();
    printf("blocks=%u output_read_bytes_after_first=%u worst_mix_us=%u peak=%u clipped=%u max_step=%u loop_step=%u retrigger_step=%u\n",blocks,bytes,worst,peak,clipped,step,loop_step,retrigger_step);
    if(stall)assert(silent && recovered && !bytes && !clipped && step<3500);
    if(argc==1){assert(!bytes && !clipped && peak>24000 && peak<32767 && loop_step<500 && retrigger_step<1500 && step<3500);}
    return 0;
}
