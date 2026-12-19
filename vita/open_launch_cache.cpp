#include "open_launch_cache.h"
#include <cstdint>
#include <cstdio>
#include <cstdlib>
#include <cstring>
#include <unistd.h>
#include <sys/stat.h>
#include "openshacccg/compiler.h"
#ifdef __vita__
#include <mbedtls/sha256.h>
#else
#include <openssl/sha.h>
#endif
#include "open_launch_spv.inc"

namespace {
struct Profile {
    VscStage stage;
    const uint32_t *words;
    size_t count, bytes;
    const char *key;
    const unsigned char *sha;
    const char *name;
};
constexpr Profile vertex{VSC_STAGE_VERTEX,vert_spv,sizeof(vert_spv)/sizeof(*vert_spv),vert_size,vert_key,vert_sha,"vertex"};
constexpr Profile fragment{VSC_STAGE_FRAGMENT,frag_spv,sizeof(frag_spv)/sizeof(*frag_spv),frag_size,frag_key,frag_sha,"fragment"};
static_assert(vert_size<=CC_OPEN_LAUNCH_GXP_MAX && frag_size<=CC_OPEN_LAUNCH_GXP_MAX);

bool matches(const Profile &p,const void *data,size_t size){
    if(size!=p.bytes || !data || std::memcmp(data,"GXP\0",4))return false;
    unsigned char hash[32];
    auto in=static_cast<const unsigned char *>(data);
#ifdef __vita__
    if(mbedtls_sha256(in,size,hash,0)!=0)return false;
#else
    if(!SHA256(in,size,hash))return false;
#endif
    return !std::memcmp(hash,p.sha,sizeof(hash));
}
void notice(void (*log)(const char *),const Profile &p,const char *status){
    if(!log)return;
    char text[96];
    std::snprintf(text,sizeof(text),"Open launch shader %s: %s",p.name,status);
    log(text);
}
bool publish(const char *path,const void *buffer,size_t size){
    char temp[536];
    int n=std::snprintf(temp,sizeof(temp),"%s.tmp.XXXXXX",path);
    if(n<0 || static_cast<size_t>(n)>=sizeof(temp))return false;
    int fd=mkstemp(temp);
    if(fd<0)return false;
    FILE *f=fdopen(fd,"wb");
    if(!f){close(fd);unlink(temp);return false;}
    bool ok=std::fwrite(buffer,1,size,f)==size;
    if(std::fclose(f)!=0)ok=false;
    // Never let an incomplete write replace a good cache entry. A second
    // process can verify a complete entry even as another replaces it.
    if(ok && std::rename(temp,path)==0)return true;
    unlink(temp);
    return false;
}
bool load(const char *dir,const Profile &p,cc_open_launch_binary &out,void (*log)(const char *)){
    out.size=0;
    char path[512];
    int n=std::snprintf(path,sizeof(path),"%s/v1-%.64s.gxp",dir,p.key);
    if(n<0 || static_cast<size_t>(n)>=sizeof(path))return false;
    if(FILE *f=std::fopen(path,"rb")){
        const size_t got=std::fread(out.bytes,1,p.bytes,f);
        const bool extra=std::fgetc(f)!=EOF;
        const bool readable=!std::ferror(f);
        std::fclose(f);
        if(readable && !extra && matches(p,out.bytes,got)){
            out.size=got; notice(log,p,"cache hit"); return true;
        }
        notice(log,p,"invalid cache ignored");
    }
    VscSpirvRequest req{};
    req.words=p.words; req.word_count=p.count; req.stage=p.stage; req.entrypoint="main";
    VscCompileResult res{};
    const int code=vsc_compile_spirv(&req,&res);
    const bool ok=!code && matches(p,res.gxp_data,res.gxp_size);
    if(ok){std::memcpy(out.bytes,res.gxp_data,res.gxp_size);out.size=res.gxp_size;}
    vsc_destroy_result(&req.allocator,&res);
    if(!ok){notice(log,p,"compile failed or output did not match pin");return false;}
    notice(log,p,publish(path,out.bytes,out.size)?"compiled and cached":"compiled; cache not writable");
    return true;
}
}

int cc_open_launch_cached(const char *directory,cc_open_launch_binary *vert,cc_open_launch_binary *frag,
                          void (*log)(const char *)){
    if(!directory || !vert || !frag)return 0;
    // This cache is independent of vitaGL's fixed-function entries.
    (void)mkdir(directory,0700);
    return load(directory,vertex,*vert,log) && load(directory,fragment,*frag,log);
}
