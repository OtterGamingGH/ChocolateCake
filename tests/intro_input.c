#include "intro_input.h"
#include <assert.h>

int main(void){
    CcIntroInput input={0};
    assert(!cc_intro_skip(&input,0,1));       // LiveArea Start held
    assert(!cc_intro_skip(&input,60000,0));   // transient release
    assert(!cc_intro_skip(&input,230000,1));  // old 230ms false skip
    assert(!cc_intro_skip(&input,245000,0));
    assert(!cc_intro_skip(&input,595000,0));  // arms after 350ms neutral
    assert(!cc_intro_skip(&input,600000,1));  // incidental brief bump
    assert(!cc_intro_skip(&input,620000,0));
    assert(!cc_intro_skip(&input,640000,1));  // deliberate skip
    assert(!cc_intro_skip(&input,759999,1));
    assert(cc_intro_skip(&input,760000,1));

    input=(CcIntroInput){0};
    assert(!cc_intro_skip(&input,0,0));       // normal release throughout
    assert(!cc_intro_skip(&input,360000,0));
    assert(!cc_intro_skip(&input,1200000,0));
    assert(!cc_intro_skip(&input,2500000,0));
    return 0;
}
