// One job at a time. Only the main thread touches Mono objects. Neither the
// title screen nor the campaign initialises networking unless a tab requests it.
#include <mono/metadata/assembly.h>
#include <mono/jit/jit.h>
#include <pthread.h>
#include <stdlib.h>
#include <string.h>
#include <curl/curl.h>
#include "cc_paths.h"
#ifdef __vita__
#include <psp2/net/net.h>
#include <psp2/net/netctl.h>
#include <psp2/sysmodule.h>
#endif
static struct {
    char url[2048];
    unsigned char *data;
    size_t size,capacity,limit;
    int cancel,done,status,active;
    pthread_t thread;
} catalog;
static int scenario_progress(void *user,curl_off_t a,curl_off_t b,curl_off_t c,curl_off_t d){
    return __atomic_load_n(&catalog.cancel,__ATOMIC_ACQUIRE);
}
static size_t scenario_write(char *src,size_t w,size_t n,void *user){
    if(!w || n>(catalog.limit-catalog.size)/w)return 0;
    size_t bytes=w*n,need=catalog.size+bytes;
    if(need>catalog.capacity){
        size_t cap=need+65536;
        if(cap>catalog.limit)cap=catalog.limit;
        void *ptr=realloc(catalog.data,cap);
        if(!ptr)return 0;
        catalog.capacity=cap;catalog.data=ptr;
    }
    memcpy(catalog.data+catalog.size,src,bytes);catalog.size=need;
    return bytes;
}
static int scenario_init(void){
    static int loaded;
    if(loaded)return 1;
#ifdef __vita__
    static void *pool;
    if(sceSysmoduleIsLoaded(SCE_SYSMODULE_NET)!=SCE_SYSMODULE_LOADED &&
       sceSysmoduleLoadModule(SCE_SYSMODULE_NET)<0)return 0;
    SceNetStatisticsInfo info;
    if(sceNetGetStatisticsInfo(&info,0)<0){
        if(!pool)pool=malloc(512*1024);
        SceNetInitParam param={pool,512*1024,0};
        if(!pool || sceNetInit(&param)<0)return 0;
    }
    sceNetCtlInit();
#endif
    loaded=curl_global_init(CURL_GLOBAL_DEFAULT)==0;
    return loaded;
}
static void *scenario_transfer(void *unused){
    CURL *session=scenario_init()?curl_easy_init():NULL;
    catalog.status=-1;
    if(session){
        curl_easy_setopt(session,CURLOPT_URL,catalog.url);
        curl_easy_setopt(session,CURLOPT_NOSIGNAL,1L);
        curl_easy_setopt(session,CURLOPT_CONNECTTIMEOUT,30L);
        curl_easy_setopt(session,CURLOPT_TIMEOUT,55L);
        curl_easy_setopt(session,CURLOPT_WRITEFUNCTION,scenario_write);
        curl_easy_setopt(session,CURLOPT_XFERINFOFUNCTION,scenario_progress);
        curl_easy_setopt(session,CURLOPT_NOPROGRESS,0L);
        curl_easy_setopt(session,CURLOPT_USERAGENT,"ChocolateCake/01.25");
        curl_easy_setopt(session,CURLOPT_SSL_VERIFYPEER,1L);
        curl_easy_setopt(session,CURLOPT_SSL_VERIFYHOST,2L);
#ifdef __vita__
        curl_easy_setopt(session,CURLOPT_CAINFO,CC_MEDIA "/mozilla.pem");
#else
        const char *ca=getenv("SSL_CERT_FILE");
        if(ca && *ca)curl_easy_setopt(session,CURLOPT_CAINFO,ca);
#endif
        CURLcode result=curl_easy_perform(session);
        long code=0;curl_easy_getinfo(session,CURLINFO_RESPONSE_CODE,&code);
        catalog.status=result==CURLE_OK?(int)code:-(int)result;
        curl_easy_cleanup(session);
    }
    __atomic_store_n(&catalog.done,1,__ATOMIC_RELEASE);
    return NULL;
}
static int scenario_begin(MonoString *url){
    if(catalog.active || !url)return 0;
    char *value=mono_string_to_utf8(url);
    const char *api="https://s.ndemiccreations.com/plague/scenarios";
    const char *cdn="https://plague-scenario-data.b-cdn.net/";
    int zip=!strncmp(value,cdn,strlen(cdn));
    int valid=(zip || !strncmp(value,api,strlen(api))) && strlen(value)<sizeof(catalog.url)
             && !strpbrk(value,"\r\n\\");
    if(valid)strcpy(catalog.url,value);
    mono_free(value);
    if(!valid)return 0;
    catalog.limit=zip?8*1024*1024:512*1024;
    catalog.cancel=catalog.done=0;
    pthread_attr_t attr;pthread_attr_init(&attr);
    pthread_attr_setstacksize(&attr,512*1024);
    catalog.active=pthread_create(&catalog.thread,&attr,scenario_transfer,NULL)==0;
    pthread_attr_destroy(&attr);
    return catalog.active;
}
#ifdef CC_DESKTOP
int cc_waiting_for_server(void){return catalog.active;}
#endif
static void scenario_cancel(void){__atomic_store_n(&catalog.cancel,1,__ATOMIC_RELEASE);}
static MonoArray *scenario_poll(int *status){
    if(!catalog.active || !__atomic_load_n(&catalog.done,__ATOMIC_ACQUIRE))return NULL;
    pthread_join(catalog.thread,NULL);
    *status=catalog.status;
    size_t n=*status==200?catalog.size:0;
    MonoArray *data=mono_array_new(mono_domain_get(),mono_get_byte_class(),n);
    if(n)memcpy(mono_array_addr_with_size(data,1,0),catalog.data,n);
    free(catalog.data);catalog.data=NULL;catalog.size=catalog.capacity=catalog.active=0;
    return data;
}
