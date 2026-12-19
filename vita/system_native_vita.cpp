// Vita implementation of the reachable dn2cpp SystemNative ABI. PAL errno
// table and stat layout adapted from dn2cpp's POSIX implementation (MIT).
// Copyright (c) 2026 Takuma Komatsu; see dn2cpp-PAL-LICENSE.
#include "dn2cpp_core.h"
#include <cerrno>
#include <climits>
#include <cstddef>
#include <cstdint>
#include <cstdio>
#include <cstdlib>
#include <cstring>
#include <ctime>
#include <limits>
#include <dirent.h>
#include <fcntl.h>
#include <sys/stat.h>
#include <sys/time.h>
#include <unistd.h>
#include <psp2/kernel/processmgr.h>
#include <psp2/kernel/rng.h>

namespace {
// System.IO's Unix parser needs a leading slash for absolute path handling.
// Strip it only on a real Vita device form, never on a Unix-like relative path.
const char* vita_path(const char* p) {
    if(p && p[0]=='/' && ((p[1]>='a'&&p[1]<='z')||(p[1]>='A'&&p[1]<='Z'))){
        size_t n=1;
        while(n<=8 && ((p[n]>='a'&&p[n]<='z')||(p[n]>='A'&&p[n]<='Z')||(p[n]>='0'&&p[n]<='9'))) ++n;
        if(n<=8 && p[n]==':')return p+1;
    }
    return p;
}
int unsupported() { errno=ENOTSUP; return -1; }
bool offset_ok(int64_t n) {
    if(n<std::numeric_limits<off_t>::min() || n>std::numeric_limits<off_t>::max()){
        errno=EOVERFLOW; return false;
    }
    return true;
}
template<class Op> auto retry(Op op) {
    decltype(op()) n;
    do { n=op(); } while(n<0 && errno==EINTR);
    return n;
}
template<class Read> int32_t read_into(void* dst,int32_t count,Read read) {
    if(count<0 || (count && !dst)){ errno=EINVAL; return -1; }
    if(count==0 || !dn2cpp_gc_kernel_write_unsafe(dst))return static_cast<int32_t>(retry([&]{return read(dst,size_t(count));}));
    void* temp=std::malloc(size_t(count));
    if(!temp){ errno=ENOMEM; return -1; }
    auto got=retry([&]{return read(temp,size_t(count));});
    int saved=errno;
    if(got>0)std::memcpy(dst,temp,size_t(got));
    std::free(temp); errno=saved;
    return static_cast<int32_t>(got);
}
}
extern "C" {

// Used also by the Unix-CoreLib System.IO intrinsics at their native boundary.
const char* cc_aot_vita_native_path(const char* path) { return vita_path(path); }

#define DN2CPP_PAL_ENONSTANDARD 0x1FFFF

int32_t SystemNative_ConvertErrorPlatformToPal(int32_t platformErrno)
{
    switch (platformErrno)
    {
        case 0: return 0x0;
        case E2BIG: return 0x10001;
        case EACCES: return 0x10002;
        case EADDRINUSE: return 0x10003;
        case EADDRNOTAVAIL: return 0x10004;
        case EAFNOSUPPORT: return 0x10005;
        case EWOULDBLOCK: return 0x10006; // == EAGAIN
        case EALREADY: return 0x10007;
        case EBADF: return 0x10008;
        case EBADMSG: return 0x10009;
        case EBUSY: return 0x1000A;
        case ECANCELED: return 0x1000B;
        case ECHILD: return 0x1000C;
        case ECONNABORTED: return 0x1000D;
        case ECONNREFUSED: return 0x1000E;
        case ECONNRESET: return 0x1000F;
        case EDEADLK: return 0x10010;
        case EDESTADDRREQ: return 0x10011;
        case EDOM: return 0x10012;
        case EDQUOT: return 0x10013;
        case EEXIST: return 0x10014;
        case EFAULT: return 0x10015;
        case EFBIG: return 0x10016;
        case EHOSTUNREACH: return 0x10017;
        case EIDRM: return 0x10018;
        case EILSEQ: return 0x10019;
        case EINPROGRESS: return 0x1001A;
        case EINTR: return 0x1001B;
        case EINVAL: return 0x1001C;
        case EIO: return 0x1001D;
        case EISCONN: return 0x1001E;
        case EISDIR: return 0x1001F;
        case ELOOP: return 0x10020;
        case EMFILE: return 0x10021;
        case EMLINK: return 0x10022;
        case EMSGSIZE: return 0x10023;
        case EMULTIHOP: return 0x10024;
        case ENAMETOOLONG: return 0x10025;
        case ENETDOWN: return 0x10026;
        case ENETRESET: return 0x10027;
        case ENETUNREACH: return 0x10028;
        case ENFILE: return 0x10029;
        case ENOBUFS: return 0x1002A;
        case ENODEV: return 0x1002C;
        case ENOENT: return 0x1002D;
        case ENOEXEC: return 0x1002E;
        case ENOLCK: return 0x1002F;
        case ENOLINK: return 0x10030;
        case ENOMEM: return 0x10031;
        case ENOMSG: return 0x10032;
        case ENOPROTOOPT: return 0x10033;
        case ENOSPC: return 0x10034;
        case ENOSYS: return 0x10037;
        case ENOTCONN: return 0x10038;
        case ENOTDIR: return 0x10039;
#if ENOTEMPTY != EEXIST // identical on some SysV-descended platforms
        case ENOTEMPTY: return 0x1003A;
#endif
#ifdef ENOTRECOVERABLE
        case ENOTRECOVERABLE: return 0x1003B;
#endif
        case ENOTSOCK: return 0x1003C;
#if EOPNOTSUPP != ENOTSUP
        case EOPNOTSUPP:
#endif
        case ENOTSUP: return 0x1003D;
        case ENOTTY: return 0x1003E;
        case ENXIO: return 0x1003F;
        case EOVERFLOW: return 0x10040;
#ifdef EOWNERDEAD
        case EOWNERDEAD: return 0x10041;
#endif
        case EPERM: return 0x10042;
        case EPIPE: return 0x10043;
        case EPROTO: return 0x10044;
        case EPROTONOSUPPORT: return 0x10045;
        case EPROTOTYPE: return 0x10046;
        case ERANGE: return 0x10047;
        case EROFS: return 0x10048;
        case ESPIPE: return 0x10049;
        case ESRCH: return 0x1004A;
        case ESTALE: return 0x1004B;
        case ETIMEDOUT: return 0x1004D;
        case ETXTBSY: return 0x1004E;
        case EXDEV: return 0x1004F;
#ifdef ESOCKTNOSUPPORT
        case ESOCKTNOSUPPORT: return 0x1005E;
#endif
        case EPFNOSUPPORT: return 0x10060;
        case ESHUTDOWN: return 0x1006C;
        case EHOSTDOWN: return 0x10070;
#ifdef ENODATA
        case ENODATA: return 0x10071;
#endif
        default: return DN2CPP_PAL_ENONSTANDARD;
    }
}

int32_t SystemNative_ConvertErrorPalToPlatform(int32_t palError)
{
    switch (palError)
    {
        case 0x0: return 0;
        case 0x10001: return E2BIG;
        case 0x10002: return EACCES;
        case 0x10003: return EADDRINUSE;
        case 0x10004: return EADDRNOTAVAIL;
        case 0x10005: return EAFNOSUPPORT;
        case 0x10006: return EWOULDBLOCK;
        case 0x10007: return EALREADY;
        case 0x10008: return EBADF;
        case 0x10009: return EBADMSG;
        case 0x1000A: return EBUSY;
        case 0x1000B: return ECANCELED;
        case 0x1000C: return ECHILD;
        case 0x1000D: return ECONNABORTED;
        case 0x1000E: return ECONNREFUSED;
        case 0x1000F: return ECONNRESET;
        case 0x10010: return EDEADLK;
        case 0x10011: return EDESTADDRREQ;
        case 0x10012: return EDOM;
        case 0x10013: return EDQUOT;
        case 0x10014: return EEXIST;
        case 0x10015: return EFAULT;
        case 0x10016: return EFBIG;
        case 0x10017: return EHOSTUNREACH;
        case 0x10018: return EIDRM;
        case 0x10019: return EILSEQ;
        case 0x1001A: return EINPROGRESS;
        case 0x1001B: return EINTR;
        case 0x1001C: return EINVAL;
        case 0x1001D: return EIO;
        case 0x1001E: return EISCONN;
        case 0x1001F: return EISDIR;
        case 0x10020: return ELOOP;
        case 0x10021: return EMFILE;
        case 0x10022: return EMLINK;
        case 0x10023: return EMSGSIZE;
        case 0x10024: return EMULTIHOP;
        case 0x10025: return ENAMETOOLONG;
        case 0x10026: return ENETDOWN;
        case 0x10027: return ENETRESET;
        case 0x10028: return ENETUNREACH;
        case 0x10029: return ENFILE;
        case 0x1002A: return ENOBUFS;
        case 0x1002C: return ENODEV;
        case 0x1002D: return ENOENT;
        case 0x1002E: return ENOEXEC;
        case 0x1002F: return ENOLCK;
        case 0x10030: return ENOLINK;
        case 0x10031: return ENOMEM;
        case 0x10032: return ENOMSG;
        case 0x10033: return ENOPROTOOPT;
        case 0x10034: return ENOSPC;
        case 0x10037: return ENOSYS;
        case 0x10038: return ENOTCONN;
        case 0x10039: return ENOTDIR;
        case 0x1003A: return ENOTEMPTY;
#ifdef ENOTRECOVERABLE
        case 0x1003B: return ENOTRECOVERABLE;
#endif
        case 0x1003C: return ENOTSOCK;
        case 0x1003D: return ENOTSUP;
        case 0x1003E: return ENOTTY;
        case 0x1003F: return ENXIO;
        case 0x10040: return EOVERFLOW;
#ifdef EOWNERDEAD
        case 0x10041: return EOWNERDEAD;
#endif
        case 0x10042: return EPERM;
        case 0x10043: return EPIPE;
        case 0x10044: return EPROTO;
        case 0x10045: return EPROTONOSUPPORT;
        case 0x10046: return EPROTOTYPE;
        case 0x10047: return ERANGE;
        case 0x10048: return EROFS;
        case 0x10049: return ESPIPE;
        case 0x1004A: return ESRCH;
        case 0x1004B: return ESTALE;
        case 0x1004D: return ETIMEDOUT;
        case 0x1004E: return ETXTBSY;
        case 0x1004F: return EXDEV;
        default: return -1; // ENONSTANDARD / unknown: no platform equivalent
    }
}

int32_t SystemNative_GetErrNo(void)
{
    return errno;
}

void SystemNative_SetErrNo(int32_t error)
{
    errno = error;
}

const char* SystemNative_StrErrorR(int32_t value,char* buffer,int32_t size) {
    if(!buffer || size<=0) return nullptr;
    const int r=::strerror_r(value,buffer,size_t(size));
    if(r==0)return buffer;
    if(r==ERANGE)return nullptr;
    const int count=std::snprintf(buffer,size_t(size),"Unknown error %d",value);
    return count>=0 && count<size ? buffer : nullptr;
}
void* SystemNative_Malloc(uintptr_t n) { return std::malloc(n ? n : 1); }
void SystemNative_Free(void* p) { std::free(p); }

intptr_t SystemNative_Open(const char* path,int32_t flags,int32_t mode) {
    if((flags&~0x3f3) || (flags&3)==3) { errno=EINVAL; return -1; }
    int f=(flags&3)==0 ? O_RDONLY : ((flags&3)==1 ? O_WRONLY : O_RDWR);
    if(flags&0x10)f|=O_CLOEXEC;
    if(flags&0x20)f|=O_CREAT;
    if(flags&0x40)f|=O_EXCL;
    if(flags&0x80)f|=O_TRUNC;
    if(flags&0x100)f|=O_SYNC;
    if(flags&0x200) { return unsupported(); } // do not disregard a no-follow request
    return retry([&]{return ::open(vita_path(path),f,mode_t(mode));});
}
int32_t SystemNative_Close(intptr_t fd) { return ::close(int(fd)); }
int32_t SystemNative_FcntlGetIsNonBlocking(intptr_t fd,int32_t* nonblocking) {
    if(!nonblocking)return SystemNative_ConvertErrorPlatformToPal(EFAULT);
    const int flags=::fcntl(int(fd),F_GETFL);
    *nonblocking=flags>=0 && (flags&O_NONBLOCK)!=0;
    return flags<0 ? -1 : 0;
}
int32_t SystemNative_Read(intptr_t fd,void* buffer,int32_t n) {
    return read_into(buffer,n,[&](void* p,size_t c){return ::read(int(fd),p,c);});
}
int32_t SystemNative_Write(intptr_t fd,const void* buffer,int32_t n) {
    if(n<0 || (n && !buffer)){errno=EINVAL;return -1;}
    return int32_t(retry([&]{return ::write(int(fd),buffer,size_t(n));}));
}
// There is no POSIX poll adapter for local Vita descriptors. Preserve the
// real transfer and return its EAGAIN instead of pretending it completed.
int32_t SystemNative_ReadFromNonblocking(intptr_t fd,void* b,int32_t n){return SystemNative_Read(fd,b,n);}
int32_t SystemNative_WriteToNonblocking(intptr_t fd,const void* b,int32_t n){return SystemNative_Write(fd,b,n);}
int32_t SystemNative_PRead(intptr_t fd,void* b,int32_t n,int64_t p) {
    if(!offset_ok(p)) return -1;
    return read_into(b,n,[&](void* b,size_t n){return ::pread(int(fd),b,n,off_t(p));});
}
int32_t SystemNative_PWrite(intptr_t fd,const void* b,int32_t n,int64_t p) {
    if(!offset_ok(p))return -1;
    if(n<0 || (n && !b)){errno=EINVAL;return -1;}
    return int32_t(retry([&]{return ::pwrite(int(fd),b,size_t(n),off_t(p));}));
}
int64_t SystemNative_LSeek(intptr_t fd,int64_t p,int32_t whence){return offset_ok(p) ? int64_t(::lseek(int(fd),off_t(p),whence)) : -1;}
int32_t SystemNative_FSync(intptr_t fd){return retry([&]{return ::fsync(int(fd));});}
int32_t SystemNative_FTruncate(intptr_t fd,int64_t n){return offset_ok(n) ? retry([&]{return ::ftruncate(int(fd),off_t(n));}) : -1;}
int32_t SystemNative_FLock(intptr_t,int32_t){return unsupported();}
int32_t SystemNative_FileSystemSupportsLocking(intptr_t,int32_t,int32_t){return 0;}
int32_t SystemNative_PosixFAdvise(intptr_t,int64_t,int64_t,int32_t){return ENOTSUP;} // fadvise returns errno directly
int32_t SystemNative_FAllocate(intptr_t,int64_t,int64_t){return unsupported();} // don't extend length to mimic preallocation

struct Dn2CppPalFileStatus {
    int32_t Flags,Mode;
    uint32_t Uid,Gid;
    int64_t Size,ATime,ATimeNsec,MTime,MTimeNsec,CTime,CTimeNsec,BirthTime,BirthTimeNsec,Dev,RDev,Ino;
    uint32_t UserFlags;
    int32_t HardLinkCount;
};
static_assert(sizeof(Dn2CppPalFileStatus)==120);
static void fill_stat(const struct stat& st,Dn2CppPalFileStatus* v) {
    *v={};
    v->Mode=st.st_mode; v->Uid=st.st_uid;v->Gid=st.st_gid;v->Size=st.st_size;
    v->ATime=st.st_atime;
    v->MTime=st.st_mtime;
    v->CTime=st.st_ctime;
    v->Dev=st.st_dev;v->RDev=st.st_rdev;v->Ino=st.st_ino;v->HardLinkCount=st.st_nlink;
}
int32_t SystemNative_Stat(const char* path,Dn2CppPalFileStatus* v){struct stat s;int n=retry([&]{return ::stat(vita_path(path),&s);});if(!n)fill_stat(s,v);return n;}
int32_t SystemNative_LStat(const char* path,Dn2CppPalFileStatus* v){struct stat s;int n=retry([&]{return ::lstat(vita_path(path),&s);});if(!n)fill_stat(s,v);return n;}
int32_t SystemNative_FStat(intptr_t fd,Dn2CppPalFileStatus* v){struct stat s;int n=retry([&]{return ::fstat(int(fd),&s);});if(!n)fill_stat(s,v);return n;}
int32_t SystemNative_Access(const char* path,int32_t mode){return ::access(vita_path(path),mode);}
int32_t SystemNative_Unlink(const char* path){return retry([&]{return ::unlink(vita_path(path));});}
int32_t SystemNative_Rename(const char* a,const char* b){return ::rename(vita_path(a),vita_path(b));}
int32_t SystemNative_Link(const char* a,const char* b){return retry([&]{return ::link(vita_path(a),vita_path(b));});}
int32_t SystemNative_ReadLink(const char*,char*,int32_t){return unsupported();}
int32_t SystemNative_MkDir(const char* path,int32_t mode){return retry([&]{return ::mkdir(vita_path(path),mode_t(mode));});}
int32_t SystemNative_RmDir(const char* path){return retry([&]{return ::rmdir(vita_path(path));});}

char* SystemNative_GetCwd(char* buffer,int32_t size){
    if(!buffer || size<2){errno=ERANGE;return nullptr;}
    char* st=static_cast<char*>(std::malloc(size_t(size)));
    if(!st){errno=ENOMEM;return nullptr;}
    if(!::getcwd(st,size_t(size))){int e=errno;std::free(st);errno=e;return nullptr;}
    const size_t n=std::strlen(st)+1;
    const size_t prepend=st[0]!='/' ? 1 : 0;
    if(n+prepend>size_t(size)){std::free(st);errno=ERANGE;return nullptr;}
    if(prepend)buffer[0]='/';
    std::memcpy(buffer+prepend,st,n);
    std::free(st);
    return buffer;
}

struct Dn2CppPalDirectoryEntry {const char* Name;int32_t NameLength,InodeType;};
static_assert(sizeof(Dn2CppPalDirectoryEntry)==sizeof(void*)+8);
static_assert(offsetof(Dn2CppPalDirectoryEntry,NameLength)==sizeof(void*));
DIR* SystemNative_OpenDir(const char* path){DIR* d;do{d=::opendir(vita_path(path));}while(!d&&errno==EINTR);return d;}
int32_t SystemNative_CloseDir(DIR* d){return ::closedir(d);}
int32_t SystemNative_ReadDir(DIR* d,Dn2CppPalDirectoryEntry* v){
    errno=0;struct dirent* e=::readdir(d);
    *v={};
    if(!e)return errno ? errno : -1;
    v->Name=e->d_name;v->NameLength=-1; // no d_type assumption: managed code stats when unknown
    return 0;
}

struct Dn2CppPalTimeSpec {int64_t tv_sec,tv_nsec;};
static_assert(sizeof(Dn2CppPalTimeSpec)==16);
int32_t SystemNative_UTimensat(const char*,Dn2CppPalTimeSpec*){return unsupported();} // no atomic no-follow timestamp setter
int32_t SystemNative_FUTimens(intptr_t fd,Dn2CppPalTimeSpec* t){
    struct timespec v[2];
    if(!t){errno=EINVAL;return -1;}
    for(int i=0;i<2;++i){
        if(t[i].tv_sec<std::numeric_limits<time_t>::min() || t[i].tv_sec>std::numeric_limits<time_t>::max() ||
            t[i].tv_nsec<std::numeric_limits<long>::min() || t[i].tv_nsec>std::numeric_limits<long>::max()){errno=EOVERFLOW;return -1;}
        v[i].tv_sec=time_t(t[i].tv_sec);v[i].tv_nsec=long(t[i].tv_nsec);
    }
    return retry([&]{return ::futimens(int(fd),v);});
}
int32_t SystemNative_CanGetHiddenFlag(){return 0;}
int32_t SystemNative_LChflagsCanSetHiddenFlag(){return 0;}
int32_t SystemNative_CopyFile(intptr_t src,intptr_t dst,int64_t n){
    if(n<0){errno=EINVAL;return -1;}
    struct stat s;if(::fstat(int(src),&s)<0)return -1;
    char b[8192];
    while(n>0){
        auto count=retry([&]{return ::read(int(src),b,n>int64_t(sizeof(b))?sizeof(b):size_t(n));});
        if(count<0)return -1;
        if(!count){errno=EIO;return -1;}
        for(ssize_t p=0;p<count;){
            auto wrote=retry([&]{return ::write(int(dst),b+p,size_t(count-p));});
            if(wrote<0)return -1;
            if(!wrote){errno=EIO;return -1;}
            p+=wrote;
        }
        n-=count;
    }
    // Vita mounts without POSIX mode fields can still copy bytes; any other
    // real metadata error remains visible. Times are best-effort as in PAL.
    if(::fchmod(int(dst),s.st_mode&07777)<0 && errno!=ENOSYS && errno!=ENOTSUP)return -1;
    struct timespec t[2]={{s.st_atime,0},{s.st_mtime,0}};(void)::futimens(int(dst),t);
    return 0;
}

uint32_t SystemNative_GetEUid(){return uint32_t(::geteuid());}
uint32_t SystemNative_GetEGid(){return uint32_t(::getegid());}
int32_t SystemNative_GetGroups(int32_t n,uint32_t* groups){
    if(n<0 || (n && !groups)){errno=EINVAL;return -1;}
    if(!n)return ::getgroups(0,nullptr);
    if(size_t(n)>SIZE_MAX/sizeof(gid_t)){errno=EOVERFLOW;return -1;}
    auto* p=static_cast<gid_t*>(std::malloc(size_t(n)*sizeof(gid_t)));
    if(!p){errno=ENOMEM;return -1;}
    const int count=::getgroups(n,p),e=errno;
    for(int i=0;i<count && i<n;++i)groups[i]=uint32_t(p[i]);
    std::free(p);errno=e;return count;
}
struct Dn2CppPalPasswd {const char* Name;const char* Password;uint32_t UserId,GroupId;const char* UserInfo;const char* HomeDirectory;const char* Shell;};
static_assert(sizeof(Dn2CppPalPasswd)==5*sizeof(void*)+8);
int32_t SystemNative_GetPwUidR(uint32_t,Dn2CppPalPasswd* pwd,char* buf,int32_t n){
    if(!pwd || !buf || n<0)return EINVAL;
    *pwd={};return -1; // Vita has no UNIX password database entry
}
uint64_t SystemNative_GetTimestamp(){return uint64_t(sceKernelGetProcessTimeWide())*1000;}
int64_t SystemNative_GetLowResolutionTimestamp(){return int64_t(sceKernelGetProcessTimeWide()/1000);}
int32_t SystemNative_GetCryptographicallySecureRandomBytes(uint8_t* dst,int32_t n){
    if(n<0 || (!dst && n)){errno=EINVAL;return -1;}
    uint8_t bytes[64]; // SDK maximum; stack avoids kernel writes to GC pages
    for(int32_t rem=n;rem;){
        SceSize take=rem>int32_t(sizeof(bytes))?sizeof(bytes):SceSize(rem);
        if(sceKernelGetRandomNumber(bytes,take)<0){errno=EIO;return -1;}
        std::memcpy(dst,bytes,take);dst+=take;rem-=int32_t(take);
    }
    return 0;
}
} // extern "C"
