// Check paths and sizes before loading Mono or allocating graphics buffers.
// The pack fingerprint checks that the two halves belong together. Bulk
// verification is performed by the packager, never in the gameplay loop.
#include "cc_paths.h"
#include <stdio.h>
#include <string.h>
#include <stdint.h>
#ifdef __vita__
#include <psp2/io/stat.h>
#include "platform.h"
#else
#include <sys/stat.h>
#endif

struct cc_entry { const char *path; uint32_t size; };
#include "cc_data_list.h"

const char *cc_check_data(void) {
    char actual[sizeof(cc_pack_id)];
    const char *id=CC_CONTENT "/pack.id";
    FILE *f=fopen(id,"rb");
    if(!f)return id;
    size_t n=fread(actual,1,sizeof(actual),f);
    fclose(f);
    if(n!=sizeof(cc_pack_id)-1 || memcmp(actual,cc_pack_id,n)!=0)return id;
    for(size_t i=0;i<sizeof(cc_data)/sizeof(cc_data[0]);i++){
        const struct cc_entry *entry=&cc_data[i];
#ifdef __vita__
        SceIoStat s;
        int rc=sceIoGetstat(entry->path,&s);
        if(rc<0 || s.st_size!=entry->size){
            char reason[320];snprintf(reason,sizeof(reason),"data check item=%u path=%s rc=%08x expected=%u actual=%lld",
                (unsigned)i,entry->path,(unsigned)rc,(unsigned)entry->size,rc<0?-1LL:(long long)s.st_size);
            cc_status(reason);return entry->path;
        }
#else
        struct stat s;
        if(stat(entry->path,&s)<0 || !S_ISREG(s.st_mode) || s.st_size!=entry->size)return entry->path;
#endif
    }
    return NULL;
}
