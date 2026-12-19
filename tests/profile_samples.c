#include <assert.h>
#include <stdint.h>
#include <stdio.h>
#include "profile_samples.h"

int main(void) {
    uint64_t samples[CC_PROFILE_WINDOW];
    for(unsigned i=0;i<CC_PROFILE_WINDOW;++i)samples[i]=60000-1000*i;
    struct cc_profile_summary s=cc_profile_summarize(samples);
    assert(s.median==30500 && s.p95==57000 && s.worst==60000 && s.over_33ms==27);

    for(unsigned i=0;i<CC_PROFILE_WINDOW;++i)samples[i]=33333;
    samples[17]=33334;
    s=cc_profile_summarize(samples);
    assert(s.median==33333 && s.p95==33333 && s.worst==33334 && s.over_33ms==1);

    for(unsigned i=0;i<CC_PROFILE_WINDOW;++i)samples[i]=i%2 ? UINT64_MAX : UINT64_MAX-2;
    s=cc_profile_summarize(samples);
    assert(s.median==UINT64_MAX-1 && s.p95==UINT64_MAX && s.over_33ms==60);
    s=cc_profile_summarize_n(NULL,0);
    assert(s.median==0 && s.p95==0 && s.worst==0 && !s.over_33ms);
    uint64_t presents[]={42000,10000,16000};
    s=cc_profile_summarize_n(presents,3);
    assert(s.median==16000 && s.p95==42000 && s.worst==42000 && s.over_33ms==1);
    puts("PASS: poll and variable-length presentation percentiles, 30 Hz budget and overflow-safe median");
    return 0;
}
