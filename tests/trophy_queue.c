#include "trophy_queue.h"
#include <assert.h>
#include <stdio.h>
int main(void){
    struct cc_trophy_queue q={0};
    q.known[1]=1u;
    assert(!cc_trophy_offer(&q,-1));
    assert(!cc_trophy_offer(&q,65536+27));
    assert(!cc_trophy_offer(&q,133));
    assert(!cc_trophy_offer(&q,250));
    for(int i=CC_TROPHY_COUNT-1;i>=0;i--){
        assert(cc_trophy_offer(&q,cc_award_ids[i])==(i!=32 && i!=CC_PLATINUM && i!=CC_GATE));
        assert(!cc_trophy_offer(&q,cc_award_ids[i]));
    }
    for(int i=0;i<CC_TROPHY_COUNT;i++){
        if(i!=32 && i!=CC_PLATINUM && i!=CC_GATE)assert(cc_trophy_take(&q)==i);
        assert(!cc_trophy_offer(&q,cc_award_ids[i]));
    }
    assert(cc_trophy_take(&q)==-1);
    puts("Native queue, high bits, existing unlocks and duplicates passed");
    return 0;
}
