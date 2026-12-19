// Keep previous-boot breadcrumbs even if the player is relaunched after a crash.
// One kernel write per event, independent of the Mono/stdio locks and PCM reader.
#include <psp2/io/fcntl.h>
#include <psp2/kernel/threadmgr.h>
#include <psp2/kernel/sysmem.h>
#include <stdarg.h>
#define LOG_DIR "ux0:data/ChocolateCake/"
static int log_fd=-1;
static unsigned log_frame;
static uint64_t boot_us;
static void trace_record(const char *domain,const char *level,const char *text){
    if(log_fd<0 || !text)return;
    char line[1152];
    do{
        int head=snprintf(line,sizeof(line),"[%9lu ms f=%u tid=%08x] %.32s %.16s ",
            (unsigned long)((sceKernelGetProcessTimeWide()-boot_us)/1000),
            __atomic_load_n(&log_frame,__ATOMIC_RELAXED),(unsigned)sceKernelGetThreadId(),
            domain?domain:"Mono",level?level:"info");
        if(head<=0 || head>=(int)sizeof(line)-1)return;
        size_t n=strnlen(text,sizeof(line)-head-1);
        memcpy(line+head,text,n);text+=n;
        if(!n || line[head+n-1]!='\n')line[head+n++]='\n';
        if(sceIoWrite(log_fd,line,head+n)<0)break;
    }while(*text);
}
void cc_status(const char *s){trace_record("Cake","info",s);}
static void log_line(const char *s){cc_status(s);}
static void tracef(const char *fmt,...){
    char msg[512];va_list ap;va_start(ap,fmt);vsnprintf(msg,sizeof(msg),fmt,ap);va_end(ap);
    cc_status(msg);
}
static void memory_sample(const char *stage){
    SceKernelFreeMemorySizeInfo mem={.size=sizeof(mem)};
    int rc=sceKernelGetFreeMemorySize(&mem);
    tracef("memory stage=%s rc=%08x freeKiB user=%d cdram=%d phycont=%d",
        stage,(unsigned)rc,mem.size_user/1024,mem.size_cdram/1024,mem.size_phycont/1024);
}
static void trace_open(void){
    boot_us=sceKernelGetProcessTimeWide();
    SceIoStat st;
    if(sceIoGetstat(LOG_DIR "runtime.log",&st)>=0 && st.st_size>0){
        sceIoRemove(LOG_DIR "runtime.previous.log");
        sceIoRename(LOG_DIR "runtime.log",LOG_DIR "runtime.previous.log");
    }
    log_fd=sceIoOpen(LOG_DIR "runtime.log",SCE_O_WRONLY|SCE_O_CREAT|SCE_O_APPEND,0666);
    tracef("boot version=%s content=%s heapMiB=%u",CC_PACK_VERSION,CC_CONTENT,_newlib_heap_size_user>>20);
    memory_sample("boot");
}
#ifndef CC_AOT
static void mono_log(const char *domain,const char *level,const char *msg,mono_bool fatal,void *user){
    (void)user;trace_record(domain,fatal?"FATAL":level,msg);
}
static void print_log(const char *s,mono_bool out){trace_record("Mono",out?"stdout":"stderr",s);}
#endif
static void frame_sample(void){
    static uint64_t before,start,last_stall;
    static unsigned frames,slow,worst;
    uint64_t now=sceKernelGetProcessTimeWide();
    __atomic_store_n(&log_frame,(unsigned)cc_frame,__ATOMIC_RELAXED);
    if(!before){before=start=now;return;}
    uint64_t dt=now-before;before=now;
    frames++;if(dt>50000)slow++;
    if(dt>worst)worst=(unsigned)dt;
    if(dt>150000 && now-last_stall>1000000){
        tracef("stall gap_us=%llu dialog=%d",(unsigned long long)dt,cc_dialog_active());last_stall=now;
    }
    if(now-start>=10000000){
        tracef("frame window frames=%u fps_x100=%u slow_over_50ms=%u worst_us=%u",
               frames,(unsigned)(100000000ULL*frames/(now-start)),slow,worst);
        memory_sample("frame");cc_audio_report();start=now;frames=slow=worst=0;
    }
}
