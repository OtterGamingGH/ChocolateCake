#pragma once
#include <stdint.h>
#include "cc_trophies.h"
// A bit is reserved on acceptance, including during an in-flight system call.
// Only the worker touches NP after setup. File-based awards remain authoritative.
_Static_assert(CC_TROPHY_COUNT<=256 && CC_FIRST_COUNT==128,"trophy bitmap overflow");
struct cc_trophy_queue { uint32_t known[8],pending[8]; };
static inline int cc_trophy_offer(struct cc_trophy_queue *q,int award){
    for(unsigned i=0;i<CC_TROPHY_COUNT;i++){
        if(i==CC_PLATINUM || i==CC_GATE || cc_award_ids[i]!=award)continue;
        uint32_t bit=UINT32_C(1)<<(i&31);
        if(__atomic_fetch_or(&q->known[i/32],bit,__ATOMIC_ACQ_REL)&bit)return 0;
        __atomic_fetch_or(&q->pending[i/32],bit,__ATOMIC_RELEASE);
        return 1;
    }
    return 0;
}
static inline int cc_trophy_take(struct cc_trophy_queue *q){
    for(unsigned word=0;word<8;word++){
        uint32_t bits=__atomic_load_n(&q->pending[word],__ATOMIC_ACQUIRE);
        if(bits){
            unsigned index=__builtin_ctz(bits);
            __atomic_fetch_and(&q->pending[word],~(UINT32_C(1)<<index),__ATOMIC_ACQ_REL);
            return (int)(word*32+index);
        }
    }
    return -1;
}
