#include "graphics.h"
#include <vitaGL.h>
#include <psp2/io/stat.h>
#include <psp2/kernel/processmgr.h>
#include <stdint.h>
#include <stdio.h>
#include <zlib.h>

static FILE *status;
void cc_status(const char *msg) { fprintf(status,"%s\n",msg);fflush(status); }
int cc_dialog_active(void) { return 0; }

enum { W=128,H=64 };
static uint8_t video[W*H*3/2] __attribute__((aligned(64)));
static uint32_t launch[960*544];

static void fill_nv12(void){
    // BT.601 limited-range red, green, blue and neutral gray; wide blocks
    // are intentionally robust against linear chroma filtering at borders.
    static const uint8_t yuv[4][3]={{81,90,240},{145,54,34},{41,240,110},{100,128,128}};
    for(unsigned y=0;y<H;y++)for(unsigned x=0;x<W;x++)
        video[y*W+x]=yuv[2*(y>=H/2)+(x>=W/2)][0];
    for(unsigned y=0;y<H/2;y++)for(unsigned x=0;x<W/2;x++){
        unsigned uv=W*H+y*W+2*x;
        unsigned q=2*(y>=H/4)+(x>=W/4);
        video[uv]=yuv[q][1];video[uv+1]=yuv[q][2];
    }
}
int main(void){
    sceIoMkdir("ux0:data/cc-open-launch-fixture",0777);
    status=fopen("ux0:data/cc-open-launch-fixture/run.log","w");
    if(!status)return 2;
    gzFile input=gzopen("ux0:data/cc-open-launch-fixture/launch.gz","wb");
    if(!input || gzwrite(input,launch,sizeof(launch))!=sizeof(launch) || gzclose(input)!=Z_OK)return 3;
    cc_graphics_start();
    if(!cc_launch_prepare())return 4;
    cc_launch_release();
    fill_nv12();
    GLuint tid=0;glGenTextures(1,&tid);glBindTexture(GL_TEXTURE_2D,tid);
    glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_MIN_FILTER,GL_LINEAR);
    glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_MAG_FILTER,GL_LINEAR);
    glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_WRAP_S,GL_CLAMP_TO_EDGE);
    glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_WRAP_T,GL_CLAMP_TO_EDGE);
    glCompressedTexImage2D(GL_TEXTURE_2D,0,VGL_YUV420P_NV12_BT601,W,H,0,sizeof(video),video);
    if(glGetError()!=GL_NO_ERROR)return 5;
    cc_video_quad();
    if(glGetError()!=GL_NO_ERROR)return 6;
    cc_status("CC_OPEN_NV12_DRAW_DISPATCHED");
    cc_swap();
    if(glGetError()!=GL_NO_ERROR)return 7;
    cc_status("CC_OPEN_NV12_RUNTIME_PASS");
    fclose(status);
    sceKernelExitProcess(0);
    return 0;
}
