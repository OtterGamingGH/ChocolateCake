#pragma once
#include <stdint.h>
#include <stdlib.h>

enum { CC_PROFILE_WINDOW = 60 };
struct cc_profile_summary {
    uint64_t median, p95, worst;
    unsigned over_33ms;
};

static inline int cc_profile_compare_us(const void *pa,const void *pb) {
    const uint64_t a=*(const uint64_t *)pa,b=*(const uint64_t *)pb;
    return (a>b)-(a<b);
}

/* Mutates only the completed, bounded capture window. No per-poll allocations.
 * p95 uses nearest rank; the budget is one 30 Hz update (1,000,000/30 us). */
static inline struct cc_profile_summary cc_profile_summarize(uint64_t samples[CC_PROFILE_WINDOW]) {
    qsort(samples,CC_PROFILE_WINDOW,sizeof samples[0],cc_profile_compare_us);
    const unsigned mid=CC_PROFILE_WINDOW/2,rank=(95*CC_PROFILE_WINDOW+99)/100;
    struct cc_profile_summary out={0,0,0,0};
    out.median=samples[mid-1]+(samples[mid]-samples[mid-1])/2;
    out.p95=samples[rank-1];
    out.worst=samples[CC_PROFILE_WINDOW-1];
    for(unsigned i=CC_PROFILE_WINDOW;i && samples[i-1]>33333u;--i)++out.over_33ms;
    return out;
}
