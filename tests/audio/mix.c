/* Differential reference uses the prior full-width accumulation and limiter. */
#include <assert.h>
#include <limits.h>
#include <stdint.h>
#include <stdio.h>
#include <string.h>
#include "../../vita/audio_mix.inc"

enum { FRAMES=1024, SAMPLES=2*FRAMES, VOICES=32 };
static uint32_t rng=0x5c20125u;
static uint32_t random_value(void){
    rng^=rng<<13;rng^=rng>>17;rng^=rng<<5;
    return rng;
}

static int16_t old_limit(int32_t value){
    int64_t magnitude=value;
    if(magnitude<0)magnitude=-magnitude;
    if(magnitude<=24576)return (int16_t)value;
    int64_t over=magnitude-24576;
    int16_t result=(int16_t)(24576 + 8191*over/(8191+over));
    return value<0?-result:result;
}

int main(void){
    // Larger than the maximum 32-voice + music accumulation in the player.
    for(int s=-900000;s<=900000;s++)assert(limit_sample(s)==old_limit(s));
    assert(limit_sample(INT32_MIN)==old_limit(INT32_MIN));
    assert(limit_sample(INT32_MAX)==old_limit(INT32_MAX));
    for(unsigned t=0;t<2048;t++){
        int32_t baseline[SAMPLES],current[SAMPLES],all[SAMPLES]={0},partial[SAMPLES];
        int16_t samples[SAMPLES];
        unsigned count=t%33, used=0;
        int previous=t%7==0?0:(int)(random_value()%101);
        int volume=t%7==0?0:t%3==0?previous:(int)(random_value()%101);
        for(unsigned j=0;j<SAMPLES;j++){
            baseline[j]=current[j]=(int)(random_value()%65536)-32768;
            partial[j]=INT32_MIN; // expose undefined-tail reads
        }
        for(unsigned v=0;v<count;v++){
            unsigned n=random_value()%(FRAMES+1);
            if(t%11==0)n=v%2?128:127;
            for(unsigned j=0;j<2*n;j++){
                samples[j]=(int16_t)((int)(random_value()%65536)-32768);
                all[j]+=samples[j];
            }
            if(previous || volume)used=accumulate_effect(partial,used,samples,n);
        }
        for(unsigned i=0;i<FRAMES;i++){
            int gain=volume==previous || i>=128?volume:previous+(volume-previous)*(int)i/128;
            baseline[2*i]+=all[2*i]*gain/150;
            baseline[2*i+1]+=all[2*i+1]*gain/150;
        }
        apply_effects(current,partial,used,previous,volume);
        assert(!memcmp(baseline,current,sizeof(current)));
        for(unsigned i=0;i<SAMPLES;i++)assert(limit_sample(current[i])==old_limit(baseline[i]));
    }
    puts("PCM match: 1,800,003 limiter inputs; 2,048 mixer fixtures (0–32 voices, volume changes and partial blocks)");
    return 0;
}
