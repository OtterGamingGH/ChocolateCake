#pragma once
#include <stdint.h>

// The LiveArea Start press may still be down (or bounce) as the movie opens.
// Require a neutral interval, then a short deliberate hold of Cross/Start.
typedef struct {
    uint64_t since;
    enum { CC_INTRO_WAIT_RELEASE, CC_INTRO_QUIET, CC_INTRO_ARMED, CC_INTRO_DOWN } phase;
} CcIntroInput;

static inline int cc_intro_skip(CcIntroInput *input, uint64_t now, unsigned pressed){
    switch(input->phase){
    case CC_INTRO_WAIT_RELEASE:
        if(!pressed){input->since=now;input->phase=CC_INTRO_QUIET;}
        break;
    case CC_INTRO_QUIET:
        if(pressed)input->phase=CC_INTRO_WAIT_RELEASE;
        else if(now-input->since>=350000)input->phase=CC_INTRO_ARMED;
        break;
    case CC_INTRO_ARMED:
        if(pressed){input->since=now;input->phase=CC_INTRO_DOWN;}
        break;
    case CC_INTRO_DOWN:
        if(!pressed)input->phase=CC_INTRO_ARMED;
        else if(now-input->since>=120000)return 1;
        break;
    }
    return 0;
}
