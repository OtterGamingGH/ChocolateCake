#include "open_launch_cache.h"
#include <cstdio>

int main(int argc,char **argv){
    if(argc!=2)return 2;
    cc_open_launch_binary vert{},frag{};
    return !cc_open_launch_cached(argv[1],&vert,&frag,[](const char *s){ std::puts(s); });
}
