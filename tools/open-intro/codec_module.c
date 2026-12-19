#include "codec_abi.h"
#include <psp2/kernel/modulemgr.h>
#include <libavutil/log.h>
#include <reent.h>
#include <string.h>

static CcOpenCodecBoot bridge;
// FFmpeg uses this module synchronously on the host's calling thread.
// Keep libc conversion caches here, never in the app's Vita thread TLS.
static struct _reent codec_reent;

struct _reent *__wrap___getreent(void){return &codec_reent;}
void *__wrap_malloc(size_t n){return bridge.alloc(n);}
void *__wrap_calloc(size_t n,size_t s){return bridge.zero(n,s);}
void *__wrap_realloc(void *p,size_t n){return bridge.resize(p,n);}
void *__wrap_memalign(size_t a,size_t n){return bridge.align(a,n);}
void __wrap_free(void *p){bridge.release(p);}
void *__wrap__malloc_r(struct _reent *r,size_t n){(void)r;return bridge.alloc(n);}
void *__wrap__calloc_r(struct _reent *r,size_t n,size_t s){(void)r;return bridge.zero(n,s);}
void *__wrap__realloc_r(struct _reent *r,void *p,size_t n){(void)r;return bridge.resize(p,n);}
void *__wrap__memalign_r(struct _reent *r,size_t a,size_t n){(void)r;return bridge.align(a,n);}
void __wrap__free_r(struct _reent *r,void *p){(void)r;bridge.release(p);}

// The executable libc syscall shim references this from _exit. This module
// does not start a VitaSDK application heap, fd table, or global reent manager.
void _free_vita_newlib(void){}

int module_start(SceSize size,void *arg){
    if(size!=sizeof(CcOpenCodecBoot) || !arg)return SCE_KERNEL_START_FAILED;
    const CcOpenCodecBoot *boot=arg;
    if(boot->abi!=CC_OPEN_CODEC_ABI || !boot->decoder || !boot->alloc ||
       !boot->zero || !boot->resize || !boot->align || !boot->release)
        return SCE_KERNEL_START_FAILED;
    bridge=*boot;
    _REENT_INIT_PTR(&codec_reent);
    *boot->decoder=cake_software_movie;
    av_log_set_level(AV_LOG_QUIET);
    return SCE_KERNEL_START_SUCCESS;
}
int module_stop(SceSize size,const void *arg){
    (void)size;(void)arg;
    _reclaim_reent(&codec_reent);
    return SCE_KERNEL_STOP_SUCCESS;
}
