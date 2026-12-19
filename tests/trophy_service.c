// Exercise the complete Vita adapter, with the system boundary stubbed out.
// No live trophy service, game saves or real identifiers are written.
#include <assert.h>
#include <stdint.h>
#include <string.h>
#include <stdio.h>
#define CC_TROPHY_MOCK
typedef unsigned SceSize;
typedef int SceUID,SceCommonDialogStatus;
typedef struct { char data[9],term,num,dummy; } SceNpCommunicationId;
typedef struct { uint8_t data[160]; } SceNpCommunicationSignature;
typedef struct { unsigned fields[19]; } SceCommonDialogParam;
enum { GL_TRUE=1, PSP2_SDK_VERSION=123, SCE_COMMON_DIALOG_STATUS_RUNNING=2,
    SCE_COMMON_DIALOG_STATUS_FINISHED=3,SCE_SYSMODULE_NP_TROPHY=37,SCE_SYSMODULE_LOADED=0 };
static int (*work)(SceSize,void *);
enum failure { OK,NO_MODULE,NO_CONTEXT,BAD_SETUP,BAD_MASK,BAD_COUNT,NO_THREAD,BAD_HANDLE,BAD_WRITE };
static enum failure error;
static int module,active,ctx,handle_open,total,calls,swaps,signals,seq;
static int drop=-1,gate,platinum,readcount,block_after_first;
static uint32_t flags[2][4];
static void _sceCommonDialogSetMagicNumber(SceCommonDialogParam *p){p->fields[18]=1;}
static void vglSwapBuffers(int yes){assert(yes);swaps++;}
static uint64_t sceKernelGetProcessTimeWide(void){return 1;}
static int sceSysmoduleIsLoaded(int mod){assert(mod==37);return -1;}
static int sceSysmoduleLoadModule(int mod){assert(mod==37);if(error==NO_MODULE)return -1;module++;return 0;}
static void sceSysmoduleUnloadModule(int mod){assert(mod==37);module--;}
static int sceKernelCreateSema(const char*n,int a,int b,int c,void*p){return 14;}
static void sceKernelDeleteSema(int sem){assert(sem==14);}
static void sceKernelSignalSema(int sem,int count){assert(sem==14);signals+=count;}
static int sceKernelWaitSema(int sem,int count,void*p){assert(sem==14);return -1;}
static int sceKernelCreateThread(const char*n,int(*fn)(SceSize,void*),int a,int b,int c,int d,void *p){
    if(error==NO_THREAD)return -1;
    work=fn;return 99;
}
static int sceKernelStartThread(int t,int n,void*p){assert(t==99);return 0;}
static void sceKernelWaitThreadEnd(int t,void*a,void*b){assert(t==99);work(0,NULL);}
static void sceKernelDeleteThread(int t){assert(t==99);work=NULL;}
#include "../vita/trophies.c"
void cc_status(const char *msg){assert(msg && *msg);}
int sceNpTrophyInit(void*x){assert(module);active++;return 0;}
int sceNpTrophyTerm(void){assert(!ctx);active--;return 0;}
int sceNpTrophyCreateContext(int*c,const SceNpCommunicationId*i,const SceNpCommunicationSignature*s,uint64_t opts){
    assert(active && !memcmp(i->data,"CHOC00001",9) && !i->term && (unsigned)(i->num-1)<2 && !opts);
    if(error==NO_CONTEXT || i->num-1==drop)return -1;
    ctx|=1<<(i->num-1);*c=i->num-1;return 0;
}
int sceNpTrophyDestroyContext(int c){assert((ctx&(1<<c)) && !handle_open);ctx&=~(1<<c);return 0;}
int sceNpTrophyCreateHandle(int *h){
    assert(!handle_open && ctx);
    if(error==BAD_HANDLE && seq==2){seq++;return -1;}
    *h=handle_open=++seq;total++;return 0;
}
int sceNpTrophyDestroyHandle(int h){assert(h==handle_open);handle_open=0;total--;return 0;}
int sceNpTrophySetupDialogInit(CakeTrophyDialog*d){
    assert((ctx&(1<<d->context)) && d->sdk==123 && d->common.fields[18]);
    return error==BAD_SETUP?-1:0;
}
int sceNpTrophySetupDialogGetStatus(void){return swaps?3:2;}
int sceNpTrophySetupDialogAbort(void){return -1;}
int sceNpTrophySetupDialogTerm(void){return 0;}
int sceNpTrophyGetTrophyUnlockState(int c,int h,uint32_t*m,uint32_t*n){
    assert((ctx&(1<<c)) && h==handle_open);
    if(error==BAD_MASK || (!c && ++readcount>1 && block_after_first))return -1;
    *n=error==BAD_COUNT?2:(c?CC_SECOND_COUNT:CC_FIRST_COUNT);
    memcpy(m,flags[c],16);return 0;
}
static int done(int c){
    for(int i=c;i<(c?CC_SECOND_COUNT:CC_FIRST_COUNT);i++)
        if(!(flags[c][i/32]&(1u<<(i%32))))return 0;
    return 1;
}
int sceNpTrophyUnlockTrophy(int c,int h,int id,int*p){
    assert((ctx&(1<<c)) && h==handle_open && id>=c && id<(c?CC_SECOND_COUNT:CC_FIRST_COUNT));
    assert(!(flags[c][id/32]&(1u<<(id%32))));
    if(++calls==1 && error==BAD_WRITE)return -1;
    if(c && id==1){assert(done(0) && readcount>=2);gate++;}
    flags[c][id/32]|=1u<<(id%32);
    if(c && done(1)){assert(done(0));flags[1][0]|=1;platinum++;*p=0;}
    return 0;
}
static void start(int mode,int missing){
    drop=missing;error=mode;seq=calls=swaps=signals=readcount=0;
    cc_trophies_start();cc_trophies_start();
    cc_trophy_enqueue(145);cc_trophy_enqueue(65535);
    assert(!signals);
}
static void stop(void){
    cc_trophies_stop();cc_trophies_stop();
    assert(!active && !module && !ctx && !total && !handle_open && !work);
}
static void offer(int begin,int end){
    for(int pass=0;pass<2;pass++)for(int i=begin;i<end;i++)cc_trophy_enqueue(cc_award_ids[i]);
    if(work)work(0,NULL);
}
static void reset(void){gate=platinum=block_after_first=0;memset(flags,0,sizeof(flags));}
int main(void){
    for(int t=NO_MODULE;t<=NO_THREAD;t++){
        start(t,-1);offer(0,CC_TROPHY_COUNT);assert(!calls && !signals && worker<0);stop();
    }
    for(int t=BAD_HANDLE;t<=BAD_WRITE;t++){
        reset();start(t,-1);offer(0,CC_TROPHY_COUNT);stop();
        assert(!platinum && !gate && !done(0));
        start(OK,-1);offer(0,CC_TROPHY_COUNT);stop();assert(platinum==1 && gate==1 && calls==2);
    }
    reset();start(OK,-1);offer(128,CC_TROPHY_COUNT);assert(!gate && !platinum);
    offer(0,127);assert(!gate && !platinum);offer(127,128);assert(gate==1 && platinum==1);stop();
    start(OK,-1);offer(0,CC_TROPHY_COUNT);assert(!calls && !signals);stop();
    reset();start(OK,-1);offer(0,128);assert(gate==1 && !platinum);
    offer(128,CC_TROPHY_COUNT-1);assert(!platinum);offer(CC_TROPHY_COUNT-1,CC_TROPHY_COUNT);
    assert(platinum==1);stop();
    for(int i=0;i<2;i++){
        reset();start(OK,i);offer(0,CC_TROPHY_COUNT);assert(!gate && !platinum && calls);stop();
        start(OK,-1);offer(0,CC_TROPHY_COUNT);stop();assert(gate==1 && platinum==1);
    }
    reset();block_after_first=1;start(OK,-1);offer(0,CC_TROPHY_COUNT);stop();
    assert(!gate && !platinum);block_after_first=0;
    start(OK,-1);stop();assert(platinum==1 && gate==1 && calls==1);
    puts("PASS two sets, both orders, missing contexts, failed grants and verification, high bits, duplicate replay, restart, no early platinum");
}
