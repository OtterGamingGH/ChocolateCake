static inline void *address(uint64_t p){
 if(p>=UINT64_C(0x18002c000) && p<UINT64_C(0x18003c000))return data+(p-UINT64_C(0x18002c000));
 return (void*)(uintptr_t)p;
}
#define G(n) read8(c->r+OFF_##n)
#define X(n) (c->r+OFF_XMM##n)
static void popret(Cpu*c){put8(c->r+OFF_RSP,G(RSP)+8);}
#define MATH1(name,rd,wr) static void crt_##name(Cpu*c){wr(X(0),name(rd(X(0))));}
MATH1(round,readd,putd) MATH1(floor,readd,putd) MATH1(ceil,readd,putd)
MATH1(floorf,readf,putf) MATH1(logf,readf,putf) MATH1(log10f,readf,putf)
static void crt_pow(Cpu*c){putd(X(0),pow(readd(X(0)),readd(X(1))));}
static void crt_powf(Cpu*c){putf(X(0),powf(readf(X(0)),readf(X(1))));}
static void crt_cookie(Cpu*c){if(G(RCX)!=read8(data+0x8008))abort();}
static void crt_format(Cpu*c){
 char *out=address(G(RCX));size_t cap=G(RDX),used=0;const char *s=address(G(R8));int arg=0;
 while(*s && used+1<cap){
  if(*s!='%'){out[used++]=*s++;continue;}
  const char *e=s+1;while(*e && !strchr("df",*e))e++;
  if(!*e || e-s>12)break;
  char fmt[16]={0};memcpy(fmt,s,e-s+1);
  uint64_t v=arg?read8(address(G(RSP)+32+arg*8)):G(R9);arg++;
  int n=*e=='f'?snprintf(out+used,cap-used,fmt,readd(&v)):strstr(fmt,"ll")?snprintf(out+used,cap-used,fmt,(long long)v):snprintf(out+used,cap-used,fmt,(int)v);
  if(n<0)break;
  used+=(size_t)n<cap-used?(size_t)n:cap-used-1;s=e+1;
 }
 if(cap)out[used]=0;
 put4(c->r+OFF_RAX,used);
}
static void callback(Cpu*c,uint64_t target){
 uintptr_t fn=(uintptr_t)target;
 if(target && target==read8(data+0x9b70))putf(X(0),((float(*)(float,float))fn)(readf(X(0)),readf(X(1))));
 else if(target && target==read8(data+0x9b68))put4(c->r+OFF_RAX,((int(*)(int,int))fn)(G(RCX),G(RDX)));
 else if(target && target==read8(data+0x9b60))put4(c->r+OFF_RAX,((int(*)(float,int))fn)(readf(X(0)),G(RDX)));
 else if(target && target==read8(data+0x9b78))((void(*)(const char*))fn)(address(G(RCX)));
}
