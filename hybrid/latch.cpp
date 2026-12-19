// Device acquisition stays in SDL / Vita. Both use the same Radical frame latch.
// ChocolateCake's game-specific action sets consume the latched legacy button mask.
#include "assets/assets.h"
#include "assets/settings.h"
#include "input/devices.h"
#include "input/input.h"
#include <cstdlib>
namespace radical::assets {
bool is_open(){return false;} // This adapter does not open a second Unity asset database.
const Settings& settings(){std::abort();}
}
namespace radical::input {
void platform_init(){joystick_connect(1,"PS Vita");}
void platform_poll(int){}
void script_init(){}
void script_poll(int){}
}
using namespace radical::input;
extern "C" unsigned cc_latch(int frame,float dt,unsigned pad){
    if (!frame) init();
    for(int i=0;i<16;++i) joystick_button(1,i,(pad>>i)&1);
    begin_frame(frame,dt);
    unsigned result=0;
    for(int i=0;i<16;++i)if(get_key(key::JoystickButton0+i)) result|=1u<<i;
    return result;
}
extern "C" int cc_key(int k){return get_key(k);}
extern "C" int cc_down(int k){return get_key_down(k);}
extern "C" int cc_up(int k){return get_key_up(k);}
extern "C" int cc_any(){return any_key();}
extern "C" int cc_any_down(){return any_key_down();}
