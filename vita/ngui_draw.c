#include "ngui_draw.h"

#include <math.h>
#include <stddef.h>

struct vertex {
    float x,y,u,v;
    const unsigned char *rgba;
};

struct target {
    uint32_t *pixels;
    int width,height,pitch;
    const unsigned char *texture;
    int tw,th;
};

static struct vertex vertex_at(const float *xyuv,const unsigned char *tint,int i){
    const float *v=xyuv+4*i;
    return (struct vertex){v[0],v[1],v[2],v[3],tint+4*i};
}

static float edge(struct vertex a,struct vertex b,float x,float y){
    return (b.x-a.x)*(y-a.y)-(b.y-a.y)*(x-a.x);
}

static int inclusive(struct vertex a,struct vertex b){
    return b.y<a.y || (b.y==a.y && b.x>a.x);
}

static int inside(float value,int inclusive_edge){
    return value>0 || (value==0 && inclusive_edge);
}

static int texel(float uv,int size){
    return (int)fminf(size-1,fmaxf(0,uv*size));
}

static void triangle(const struct target *dst,struct vertex a,struct vertex b,struct vertex c){
    float area=edge(a,b,c.x,c.y);
    if(!isfinite(area) || area==0)return;
    if(area<0) {
        struct vertex tmp=b;b=c;c=tmp;
        area=-area;
    }
    int x0=(int)fmaxf(0,fminf(dst->width,floorf(fminf(a.x,fminf(b.x,c.x)))));
    int y0=(int)fmaxf(0,fminf(dst->height,floorf(fminf(a.y,fminf(b.y,c.y)))));
    int x1=(int)fmaxf(0,fminf(dst->width,ceilf(fmaxf(a.x,fmaxf(b.x,c.x)))));
    int y1=(int)fmaxf(0,fminf(dst->height,ceilf(fmaxf(a.y,fmaxf(b.y,c.y)))));
    int include_a=inclusive(b,c),include_b=inclusive(c,a),include_c=inclusive(a,b);
    float inverse=1/area;
    for(int y=y0;y<y1;y++){
        uint32_t *line=dst->pixels+(size_t)y*dst->pitch;
        for(int x=x0;x<x1;x++){
            float ax=edge(b,c,x+0.5f,y+0.5f);
            float bx=edge(c,a,x+0.5f,y+0.5f);
            float cx=edge(a,b,x+0.5f,y+0.5f);
            if(!inside(ax,include_a) || !inside(bx,include_b) || !inside(cx,include_c))continue;
            ax*=inverse;bx*=inverse;cx*=inverse;
            int tx=texel(ax*a.u+bx*b.u+cx*c.u,dst->tw);
            int ty=texel(ax*a.v+bx*b.v+cx*c.v,dst->th);
            const unsigned char *tex=dst->texture+4*((size_t)ty*dst->tw+tx);
            if(tex[3]==0)continue;
            unsigned alpha=(unsigned)(tex[3]*(ax*a.rgba[3]+bx*b.rgba[3]+cx*c.rgba[3])/255+0.5f);
            if(!alpha)continue;
            if(alpha>255)alpha=255;
            uint32_t pixel=0xff000000;
            for(unsigned i=0;i<3;i++){
                unsigned src=(unsigned)(tex[i]*(ax*a.rgba[i]+bx*b.rgba[i]+cx*c.rgba[i])/255+0.5f);
                unsigned old=(line[x]>>(8*i))&255;
                pixel|=((src*alpha+old*(255-alpha)+127)/255)<<(8*i);
            }
            line[x]=pixel;
        }
    }
}

void cc_ngui_raster(uint32_t *frame,int width,int height,int pitch,
                    const unsigned char *texture,int tw,int th,const float *xyuv,
                    const unsigned char *tint,int count){
    struct target dst={frame,width,height,pitch,texture,tw,th};
    for(int i=0;i+3<count;i+=4) {
        struct vertex a=vertex_at(xyuv,tint,i),b=vertex_at(xyuv,tint,i+1);
        struct vertex c=vertex_at(xyuv,tint,i+2),d=vertex_at(xyuv,tint,i+3);
        triangle(&dst,a,b,c);
        triangle(&dst,a,c,d);
    }
}
