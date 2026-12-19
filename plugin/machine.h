/* Arithmetic helpers for the fixed PlagueExternal single-player image. */
#include <stdint.h>
#include <string.h>
#include <math.h>
#include <stdio.h>
#include <stdlib.h>
typedef struct {uint64_t lo,hi;} W;
#define RW(n,T) static inline T read##n(const void*p){T x;memcpy(&x,p,sizeof x);return x;} \
 static inline void put##n(void*p,T x){memcpy(p,&x,sizeof x);}
RW(1,uint8_t) RW(2,uint16_t) RW(4,uint32_t) RW(8,uint64_t) RW(16,W) RW(f,float) RW(d,double)
typedef struct {uint8_t r[8192];} Cpu;
static inline W wide(uint64_t lo,uint64_t hi){return (W){lo,hi};}
static inline W wor(W a,W b){return wide(a.lo|b.lo,a.hi|b.hi);}
static inline W wshl(W a,unsigned n){
 if(!n)return a;
 if(n<64)return wide(a.lo<<n,(a.hi<<n)|(a.lo>>(64-n)));
 return wide(0,n<128?a.lo<<(n-64):0);
}
static inline W wmul(W a,W b){
 uint64_t a0=(uint32_t)a.lo,a1=a.lo>>32,b0=(uint32_t)b.lo,b1=b.lo>>32;
 uint64_t t=a1*b0+(a0*b0>>32), mid=(uint32_t)t+a0*b1;
 return wide(a.lo*b.lo,a.hi*b.lo+a.lo*b.hi+a1*b1+(t>>32)+(mid>>32));
}
static inline W wneg(W a){return wide(-a.lo,~a.hi+(a.lo==0));}
static inline W wdiv(W a,W b,int remainder){
 int negA=(int64_t)a.hi<0,negB=(int64_t)b.hi<0;
 if(negA)a=wneg(a);
 if(negB)b=wneg(b);
 if(!b.lo || b.hi)abort(); /* All translated IDIV divisors are signed 64-bit. */
 uint64_t q=0,r=a.hi;
 if(r>=b.lo)abort();
 for(int i=63;i>=0;i--){int carry=r>>63;r=(r<<1)|((a.lo>>i)&1);if(carry||r>=b.lo){r-=b.lo;q|=UINT64_C(1)<<i;}}
 W ans=wide(remainder?r:q,0);return (remainder?negA:negA!=negB)?wneg(ans):ans;
}
static inline uint64_t truncbits(double x,int n){
 double limit=ldexp(1.,8*n-1);
 return !isfinite(x)||x>=limit||x< -limit ? UINT64_C(1)<<(8*n-1):(uint64_t)(int64_t)x;
}
