#include <mono/utils/mono-dl-fallback.h>
#include <string.h>
extern void *cc_plague_symbol(const char*);
static char plague_handle;
static void *plague_load(const char *name,int flags,char **err,void *user){
 if(!name)return NULL;
 const char *base=strrchr(name,'/');base=base?base+1:name;
 if(!strncmp(base,"lib",3))base+=3;
 if(!strcmp(base,"PlagueExternal") || !strcmp(base,"PlagueExternal.dll") || !strcmp(base,"PlagueExternal.so"))return &plague_handle;
 return NULL;
}
static void *plague_symbol(void *handle,const char *name,char **err,void *user){
 return handle==&plague_handle?cc_plague_symbol(name):NULL;
}
static void *plague_close(void *handle,void *user){return NULL;}
