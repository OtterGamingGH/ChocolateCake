#include "codec_abi.h"
#include <psp2/kernel/modulemgr.h>
#include <libavutil/log.h>

static CcOpenCodecBoot bridge;
// Shared objects do not enter VitaSDK's executable crt0. Initialize the
// identical newlib subsystems here for stdio/reentrant libc internals.
unsigned int _newlib_heap_size_user=4*1024*1024;
void _init_vita_heap(void),_init_vita_reent(void),_init_vita_malloc(void),_init_vita_io(void);
void _free_vita_io(void),_free_vita_malloc(void),_free_vita_reent(void),_free_vita_heap(void);
void _free_vita_newlib(void){
    _free_vita_io();_free_vita_malloc();_free_vita_reent();_free_vita_heap();
}
void *__wrap_malloc(size_t n){return bridge.alloc(n);}
void *__wrap_calloc(size_t n,size_t s){return bridge.zero(n,s);}
void *__wrap_realloc(void *p,size_t n){return bridge.resize(p,n);}
void *__wrap_memalign(size_t a,size_t n){return bridge.align(a,n);}
void __wrap_free(void *p){bridge.release(p);}

int module_start(SceSize size,void *arg){
    if(size!=sizeof(CcOpenCodecBoot) || !arg)return SCE_KERNEL_START_FAILED;
    const CcOpenCodecBoot *boot=arg;
    if(boot->abi!=CC_OPEN_CODEC_ABI || !boot->decoder || !boot->alloc ||
       !boot->zero || !boot->resize || !boot->align || !boot->release)
        return SCE_KERNEL_START_FAILED;
    bridge=*boot;
    _init_vita_heap();_init_vita_reent();_init_vita_malloc();_init_vita_io();
    *boot->decoder=cake_software_movie;
    av_log_set_level(AV_LOG_QUIET);
    return SCE_KERNEL_START_SUCCESS;
}
int module_stop(SceSize size,const void *arg){
    (void)size;(void)arg;
    _free_vita_newlib();
    return SCE_KERNEL_STOP_SUCCESS;
}
