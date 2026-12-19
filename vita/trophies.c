#include "platform.h"
#include "trophy_queue.h"
#ifndef CC_TROPHY_MOCK
#include <vitaGL.h>
#include "graphics.h"
#include <psp2/common_dialog.h>
#include <psp2/np/common.h>
#include <psp2/sysmodule.h>
#include <psp2/kernel/processmgr.h>
#include <psp2/kernel/threadmgr.h>
#endif
#include <stdio.h>
#include <string.h>

// The VitaSDK distribution has stubs but no np/trophy.h.
typedef struct {
    int sdk;
    SceCommonDialogParam common;
    int context,options;
    uint8_t reserved[128];
} CakeTrophyDialog;
_Static_assert(sizeof(CakeTrophyDialog)==216,"dialog ABI");
extern int sceNpTrophyInit(void *);
extern int sceNpTrophyTerm(void);
extern int sceNpTrophyCreateContext(int*,const SceNpCommunicationId*,const SceNpCommunicationSignature*,uint64_t);
extern int sceNpTrophyDestroyContext(int);
extern int sceNpTrophyCreateHandle(int*);
extern int sceNpTrophyDestroyHandle(int);
extern int sceNpTrophySetupDialogInit(CakeTrophyDialog*);
extern SceCommonDialogStatus sceNpTrophySetupDialogGetStatus(void);
extern int sceNpTrophySetupDialogAbort(void);
extern int sceNpTrophySetupDialogTerm(void);
extern int sceNpTrophyGetTrophyUnlockState(int,int,uint32_t*,uint32_t*);
extern int sceNpTrophyUnlockTrophy(int,int,int,int*);

static int contexts[2]={-1,-1},init,loaded;
// NP-confirmed flags belong to the worker after setup. An offered award
// in queue.known might still fail, so it cannot satisfy a prerequisite.
static uint32_t confirmed[2][4];
static SceUID wake=-1,worker=-1;
static unsigned stopping;
static struct cc_trophy_queue queue;
static void report(const char *where,int code){
    char line[116];
    snprintf(line,sizeof(line),"NP Trophy: %s 0x%08x",where,(unsigned)code);cc_status(line);
}
static int read_flags(int pack){
    int h=-1,rc=sceNpTrophyCreateHandle(&h);
    if(rc<0)return rc;
    uint32_t count=0,mask[4]={0};
    rc=sceNpTrophyGetTrophyUnlockState(contexts[pack],h,mask,&count);
    sceNpTrophyDestroyHandle(h);
    if(rc<0)return rc;
    if(count!=(pack?CC_SECOND_COUNT:CC_FIRST_COUNT))return -1;
    memcpy(confirmed[pack],mask,sizeof(mask));
    return 0;
}
static int pack1_done(void){
    for(int i=0;i<4;i++)if(confirmed[0][i]!=UINT32_MAX)return 0;
    return 1;
}
static void submit(int pack,int id){
    if(contexts[pack]<0 || (pack && id==0))return; // System awards the platinum.
    int platinum=-1,h=-1,rc=sceNpTrophyCreateHandle(&h);
    if(rc>=0){
        rc=sceNpTrophyUnlockTrophy(contexts[pack],h,id,&platinum);
        sceNpTrophyDestroyHandle(h);
    }
    char line[116];
    snprintf(line,sizeof(line),"NP Trophy: pack %d award %d -> %03d, result 0x%08x platinum %d",
        pack+1,cc_award_ids[pack*CC_FIRST_COUNT+id],id,(unsigned)rc,platinum);
    cc_status(line);
    if(rc>=0)confirmed[pack][id/32]|=UINT32_C(1)<<(id&31);
}
static void check_gate(void){
    if(contexts[0]<0 || contexts[1]<0 || (confirmed[1][0]&2u) || !pack1_done())return;
    // Re-read the complete first set just before releasing the second set's
    // last prerequisite, including when returning from another installation.
    int rc=read_flags(0);
    if(rc<0)report("pack 1 verification",rc);
    else if(pack1_done())submit(1,1);
}
static int service(SceSize size,void *arg){
    (void)size;(void)arg;
    check_gate();
    for(;;){
        int id;
        while((id=cc_trophy_take(&queue))>=0){
            int pack=id>=CC_FIRST_COUNT;
            submit(pack,id-pack*CC_FIRST_COUNT);
            if(!pack)check_gate();
        }
        if(__atomic_load_n(&stopping,__ATOMIC_ACQUIRE))break;
        if(sceKernelWaitSema(wake,1,NULL)<0)break;
    }
    return 0;
}
void cc_trophy_enqueue(int award){
    if(worker>=0 && cc_trophy_offer(&queue,award))sceKernelSignalSema(wake,1);
}
void cc_trophies_stop(void){
    if(worker>=0){
        __atomic_store_n(&stopping,1,__ATOMIC_RELEASE);
        sceKernelSignalSema(wake,1);sceKernelWaitThreadEnd(worker,NULL,NULL);
        sceKernelDeleteThread(worker);worker=-1;
    }
    if(wake>=0){sceKernelDeleteSema(wake);wake=-1;}
    for(int i=1;i>=0;i--)if(contexts[i]>=0){sceNpTrophyDestroyContext(contexts[i]);contexts[i]=-1;}
    if(init){sceNpTrophyTerm();init=0;}
    if(loaded){sceSysmoduleUnloadModule(SCE_SYSMODULE_NP_TROPHY);loaded=0;}
}
static int setup(int context){
    CakeTrophyDialog dialog={.sdk=PSP2_SDK_VERSION,.context=context};
    _sceCommonDialogSetMagicNumber(&dialog.common);
    int rc=sceNpTrophySetupDialogInit(&dialog);
    if(rc<0)return rc;
    uint64_t start=sceKernelGetProcessTimeWide();
    SceCommonDialogStatus status;
    int aborted=0;
    while((status=sceNpTrophySetupDialogGetStatus())==SCE_COMMON_DIALOG_STATUS_RUNNING){
        // This dialog advances the same swap chain as the game. Paint the
        // approved startup art on each new target before the system overlays
        // the dialog; the previously displayed target is not the next one.
        cc_launch_draw();
        vglSwapBuffers(GL_TRUE);
        uint64_t elapsed=sceKernelGetProcessTimeWide()-start;
        if(elapsed>30000000 && !aborted){sceNpTrophySetupDialogAbort();aborted=1;}
        if(elapsed>32000000)break;
    }
    rc=sceNpTrophySetupDialogTerm();
    if(rc<0)return rc;
    return !aborted && status==SCE_COMMON_DIALOG_STATUS_FINISHED?0:-1;
}

static void open_pack(int pack){
    const SceNpCommunicationId id={.data="CHOC00001",.num=pack+1};
    static const SceNpCommunicationSignature signature={{0xb9,0xdd,0xe1,0x3b,0x01,0x00}};
    int temp=-1,rc=sceNpTrophyCreateContext(&temp,&id,&signature,0);
    const char *step="context";
    if(rc<0)goto failed;
    contexts[pack]=temp;
    step="setup";
    if((rc=setup(temp))<0)goto failed;
    step="read state/count";
    if((rc=read_flags(pack))<0)goto failed;
    memcpy(queue.known+pack*4,confirmed[pack],sizeof(confirmed[pack]));
    cc_status(pack?"NP Trophy: ready, CHOC00001_02":"NP Trophy: ready, CHOC00001_01");
    return;
failed:
    if(contexts[pack]>=0){sceNpTrophyDestroyContext(contexts[pack]);contexts[pack]=-1;}
    memset(queue.known+pack*4,0xff,sizeof(confirmed[pack]));
    cc_status(pack?"NP Trophy: pack 2 unavailable":"NP Trophy: pack 1 unavailable");
    report(step,rc);
}
void cc_trophies_start(void){
    if(worker>=0)return;
    int rc=0,temp=-1;
    memset(confirmed,0,sizeof(confirmed));
    const char *step="load";
    memset(&queue,0,sizeof(queue));stopping=0;
    if(sceSysmoduleIsLoaded(SCE_SYSMODULE_NP_TROPHY)!=SCE_SYSMODULE_LOADED){
        if((rc=sceSysmoduleLoadModule(SCE_SYSMODULE_NP_TROPHY))<0)goto failed;
        loaded=1;
    }
    step="init";
    if((rc=sceNpTrophyInit(NULL))<0)goto failed;
    init=1;
    open_pack(0);
    open_pack(1);
    step="both packs failed";
    if(contexts[0]<0 && contexts[1]<0){rc=-1;goto failed;}
    step="semaphore";
    if((rc=sceKernelCreateSema("CakeTrophyEvents",0,0,CC_TROPHY_COUNT+1,NULL))<0)goto failed;
    wake=rc;
    step="worker";
    if((rc=sceKernelCreateThread("CakeTrophies",service,0x10000100,0x10000,0,0,NULL))<0)goto failed;
    temp=rc;
    if((rc=sceKernelStartThread(temp,0,NULL))<0){sceKernelDeleteThread(temp);goto failed;}
    worker=temp;
    return;
failed:
    report(step,rc);cc_trophies_stop();
    cc_status("NP Trophy: local awards only. Check NoTrpDrm under *main.");
}
