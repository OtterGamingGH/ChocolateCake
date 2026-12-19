#include "profile.h"
#ifdef CC_PROFILE
#include "platform.h"
#include <stdio.h>
#include <stdlib.h>
#include "profile_samples.h"
#include <string.h>
#ifdef CC_AOT
extern int cc_vm_collections(void);
extern long long cc_vm_heap_size(void);
#else
#include <mono/metadata/mono-gc.h>
#define cc_vm_collections() mono_gc_collection_count(0)
#define cc_vm_heap_size() ((long long)mono_gc_get_heap_size())
#endif
#ifdef __vita__
#include <vitaGL.h>
#include <psp2/kernel/processmgr.h>
uint64_t cc_now(void){return sceKernelGetProcessTimeWide();}
#else
#include <time.h>
uint64_t cc_now(void){struct timespec t;clock_gettime(CLOCK_MONOTONIC,&t);return (uint64_t)t.tv_sec*1000000+t.tv_nsec/1000;}
#endif
static int stack[16],depth;
static uint64_t change,phase[CC_PHASES],last,total;
static uint64_t poll_us[CC_PROFILE_WINDOW];
static uint64_t present_us[CC_PRESENT_WINDOW],last_present;
static unsigned present_count,present_samples,present_dropped;

static int clock_started;
static unsigned frames,draws,uploads,texture_bytes,vertices,ngui_vbo_draws,ngui_vbo_uploads,ngui_client_bytes,largest,over,glyphs;
static unsigned ngui_texture_checks,ngui_texture_hint_hits,ngui_texture_uploads;
static uint64_t ngui_texture_bytes;
#ifndef __vita__
static uint64_t ngui_probe_checks,ngui_probe_hint_hits,ngui_probe_uploads,ngui_probe_bytes;
static unsigned ngui_probe_peak;
#endif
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
void cc_profile_ngui_geometry(unsigned buffer,unsigned bytes){
    if(buffer)++ngui_vbo_draws;else ngui_client_bytes+=bytes;
}
void cc_profile_ngui_upload(void){++ngui_vbo_uploads;}
void cc_profile_ngui_texture(unsigned checks,unsigned hit){
    ngui_texture_checks+=checks;ngui_texture_hint_hits+=hit;
#ifndef __vita__
    ngui_probe_checks+=checks;ngui_probe_hint_hits+=hit;
#endif
}
void cc_profile_ngui_texture_upload(unsigned bytes,unsigned resident){
    ++ngui_texture_uploads;ngui_texture_bytes+=bytes;
#ifndef __vita__
    ++ngui_probe_uploads;ngui_probe_bytes+=bytes;
    if(resident>ngui_probe_peak)ngui_probe_peak=resident;
#else
    (void)resident;
#endif
}
void cc_profile_ngui_report(void){
#ifndef __vita__
    printf("NGUI texture totals checks=%llu hint_hits=%llu uploads=%llu tex_bytes=%llu peak_cache_bytes=%u\n",
        (unsigned long long)ngui_probe_checks,(unsigned long long)ngui_probe_hint_hits,
        (unsigned long long)ngui_probe_uploads,(unsigned long long)ngui_probe_bytes,ngui_probe_peak);
#endif
}

void cc_profile_draw(void){draws++;}
void cc_profile_glyph(void){glyphs++;}
void cc_profile_widget(unsigned bytes){if(bytes>largest)largest=bytes;if(bytes>8u<<20)over++;}
void cc_profile_present(void){
    if(!clock_started)return;
    const uint64_t now=cc_now();
    ++present_count;
    if(last_present){
        if(present_samples<CC_PRESENT_WINDOW)present_us[present_samples++]=now-last_present;
        else ++present_dropped;
    }
    last_present=now;
}
void cc_profile_frame(void){
    uint64_t now=cc_now();
    if(!clock_started){clock_started=1; last=now;return;}
    uint64_t dt=now-last;last=now;total+=dt;
    poll_us[frames++]=dt;
    if(frames<CC_PROFILE_WINDOW)return;
    const struct cc_profile_summary window=cc_profile_summarize(poll_us);
    const struct cc_profile_summary presented=cc_profile_summarize_n(present_us,present_samples);
    char line[1280];int ram=-1,vram=-1;
#ifdef __vita__
    ram=vglMemFree(VGL_MEM_RAM);vram=vglMemFree(VGL_MEM_VRAM);
#endif
    static int prior_gc;
    int gc=cc_vm_collections();
    snprintf(line,sizeof(line),"PROFILE frames=%u avg_us=%u worst_us=%llu median_us=%llu p95_us=%llu over_33ms=%u update_us=%u sim_us=%u ngui_us=%u gl_us=%u swap_us=%u draws=%u uploads=%u tex_bytes=%u client_mesh_bytes=%u ngui_vbo_draws=%u ngui_vbo_uploads=%u ngui_client_bytes=%u ngui_texture_checks=%u ngui_texture_hint_hits=%u ngui_texture_uploads=%u ngui_texture_bytes=%llu largest_widget=%u over_8m=%u glyphs=%u gc=%d heap=%lld ram_free=%d cdram_free=%d audio_starves=%u mix_worst_us=%u reader_bytes=%u output_read_bytes=%u window_us=%llu present_count=%u present_samples=%u present_dropped=%u present_p95_us=%llu",frames,(unsigned)(total/frames),(unsigned long long)window.worst,(unsigned long long)window.median,(unsigned long long)window.p95,window.over_33ms,(unsigned)(phase[0]/frames),(unsigned)(phase[1]/frames),(unsigned)(phase[2]/frames),(unsigned)(phase[3]/frames),(unsigned)(phase[4]/frames),draws,uploads,texture_bytes,vertices,ngui_vbo_draws,ngui_vbo_uploads,ngui_client_bytes,ngui_texture_checks,ngui_texture_hint_hits,ngui_texture_uploads,(unsigned long long)ngui_texture_bytes,largest,over,glyphs,gc-prior_gc,cc_vm_heap_size(),ram,vram,__atomic_exchange_n(&audio_misses,0,__ATOMIC_RELAXED),__atomic_exchange_n(&audio_worst,0,__ATOMIC_RELAXED),__atomic_exchange_n(&audio_bytes,0,__ATOMIC_RELAXED),__atomic_exchange_n(&output_reads,0,__ATOMIC_RELAXED),(unsigned long long)total,present_count,present_samples,present_dropped,(unsigned long long)presented.p95);
    cc_status(line);prior_gc=gc;memset(phase,0,sizeof(phase));
    ngui_texture_checks=ngui_texture_hint_hits=ngui_texture_uploads=0;
    ngui_texture_bytes=0;
    present_count=present_samples=present_dropped=0;
    frames=draws=uploads=texture_bytes=vertices=largest=over=glyphs=ngui_vbo_draws=ngui_vbo_uploads=ngui_client_bytes=0;total=0;
}
#endif
