#include "profile.h"
#ifdef CC_PROFILE
#include "platform.h"
#include <stdio.h>
#include <string.h>
#include <mono/metadata/mono-gc.h>
#ifdef __vita__
#include <vitaGL.h>
#include <psp2/kernel/processmgr.h>
uint64_t cc_now(void){return sceKernelGetProcessTimeWide();}
#else
#include <time.h>
uint64_t cc_now(void){struct timespec t;clock_gettime(CLOCK_MONOTONIC,&t);return (uint64_t)t.tv_sec*1000000+t.tv_nsec/1000;}
#endif
static int stack[16],depth;
static uint64_t change,phase[CC_PHASES],last,total,worst;
static unsigned frames,draws,uploads,texture_bytes,vertices,largest,over,glyphs;
static unsigned audio_bytes,audio_misses,audio_worst,output_reads;
void cc_profile_output_read(unsigned bytes){__atomic_fetch_add(&output_reads,bytes,__ATOMIC_RELAXED);}
void cc_phase(int id){
    uint64_t now=cc_now();
    if(depth)phase[stack[depth-1]]+=now-change;
    if(id<0){if(depth)--depth;}else if(depth<16)stack[depth++]=id;
    change=now;
}
void cc_end_scope(int *unused){(void)unused;cc_phase(-1);}
void cc_profile_audio(unsigned bytes,unsigned missed,unsigned us){
    __atomic_fetch_add(&audio_bytes,bytes,__ATOMIC_RELAXED);
    __atomic_fetch_add(&audio_misses,missed,__ATOMIC_RELAXED);
    unsigned prev=__atomic_load_n(&audio_worst,__ATOMIC_RELAXED);
    while(prev<us && !__atomic_compare_exchange_n(&audio_worst,&prev,us,0,__ATOMIC_RELAXED,__ATOMIC_RELAXED)){}
}
void cc_profile_upload(unsigned bytes){uploads++;texture_bytes+=bytes;}
void cc_profile_vertex_bytes(unsigned bytes){vertices+=bytes;}
void cc_profile_draw(void){draws++;}
void cc_profile_glyph(void){glyphs++;}
void cc_profile_widget(unsigned bytes){if(bytes>largest)largest=bytes;if(bytes>8u<<20)over++;}
void cc_profile_frame(void){
    uint64_t now=cc_now();
    if(!last){last=now;return;}
    uint64_t dt=now-last;last=now;total+=dt;if(dt>worst)worst=dt;
    if(++frames<60)return;
    char line[640];int ram=-1,vram=-1;
#ifdef __vita__
    ram=vglMemFree(VGL_MEM_RAM);vram=vglMemFree(VGL_MEM_VRAM);
#endif
    static int prior_gc;
    int gc=mono_gc_collection_count(0);
    snprintf(line,sizeof(line),"PROFILE frames=%u avg_us=%u worst_us=%u update_us=%u sim_us=%u ngui_us=%u gl_us=%u swap_us=%u draws=%u uploads=%u tex_bytes=%u client_mesh_bytes=%u largest_widget=%u over_8m=%u glyphs=%u gc=%d heap=%lld ram_free=%d cdram_free=%d audio_starves=%u mix_worst_us=%u reader_bytes=%u output_read_bytes=%u",frames,(unsigned)(total/frames),(unsigned)worst,(unsigned)(phase[0]/frames),(unsigned)(phase[1]/frames),(unsigned)(phase[2]/frames),(unsigned)(phase[3]/frames),(unsigned)(phase[4]/frames),draws,uploads,texture_bytes,vertices,largest,over,glyphs,gc-prior_gc,(long long)mono_gc_get_heap_size(),ram,vram,__atomic_exchange_n(&audio_misses,0,__ATOMIC_RELAXED),__atomic_exchange_n(&audio_worst,0,__ATOMIC_RELAXED),__atomic_exchange_n(&audio_bytes,0,__ATOMIC_RELAXED),__atomic_exchange_n(&output_reads,0,__ATOMIC_RELAXED));
    cc_status(line);prior_gc=gc;memset(phase,0,sizeof(phase));
    frames=draws=uploads=texture_bytes=vertices=largest=over=glyphs=0;total=worst=0;
}
#endif
