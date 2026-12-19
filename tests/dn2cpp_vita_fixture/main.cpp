#include "generated.h"
#include <psp2/io/fcntl.h>
#include <psp2/io/stat.h>
#include <psp2/kernel/processmgr.h>
#include <psp2/kernel/threadmgr.h>
#include <cstring>
extern "C" int il2cpp_init(const char*);
extern "C" { void* __stack_base__ = nullptr; }
int main(){
    SceKernelThreadInfo info{}; info.size=sizeof(info);
    if(sceKernelGetThreadInfo(sceKernelGetThreadId(),&info)<0 || !info.stack) return 2;
    __stack_base__=static_cast<char*>(info.stack)+info.stackSize;
    sceIoMkdir("ux0:data/cc-aot-fixture",0777);
    int status=il2cpp_init("ChocolateCakeAOTFixture")?CC_AOT_ENTRY():1;
    const char* text=status?"CC_AOT_FIXTURE_FAIL\n":"CC_AOT_FIXTURE_PASS\n";
    int fd=sceIoOpen("ux0:data/cc-aot-fixture/log.txt",SCE_O_WRONLY|SCE_O_CREAT|SCE_O_TRUNC,0666);
    if(fd>=0){sceIoWrite(fd,text,std::strlen(text));sceIoClose(fd);}
    sceKernelExitProcess(status);
    return status;
}
