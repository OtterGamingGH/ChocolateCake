#include "open_launch_draw.h"
#include <vitaGL.h>
#include <psp2/io/stat.h>
#include <psp2/kernel/processmgr.h>
#include <stdint.h>
#include <stdio.h>
#include <string.h>

#ifndef CC_LAUNCH_PIXEL_TEST
#define CC_LAUNCH_PIXEL_TEST 0
#endif

static FILE *status;
static void record(const char *message){fprintf(status,"%s\n",message);fflush(status);}
int main(void){
    const char *path="ux0:data/cc-open-launch-fixture";
    sceIoMkdir(path,0777);
    status=fopen("ux0:data/cc-open-launch-fixture/run.log","w");
    if(!status){sceKernelExitProcess(7);return 7;}
    vglInitWithCustomSizes(4<<20,960,544,16<<20,48<<20,2<<20,0,SCE_GXM_MULTISAMPLE_NONE);
    int result=1;
    if(cc_open_launch_init("ux0:data/cc-open-launch-fixture/cache",record)){
#if CC_LAUNCH_PIXEL_TEST
        static const uint8_t atlas[]={220,11,22,32, 13,230,25,96, 17,18,240,160, 224,222,21,255};
        static const float quad[]={0,0,0,0,960,0,1,0,960,544,1,1,0,544,0,1};
        GLuint tex=0, target=0, framebuffer=0;
        glGenTextures(1,&target);glBindTexture(GL_TEXTURE_2D,target);
        glTexImage2D(GL_TEXTURE_2D,0,GL_RGBA,960,544,0,GL_RGBA,GL_UNSIGNED_BYTE,NULL);
        glGenFramebuffers(1,&framebuffer);glBindFramebuffer(GL_FRAMEBUFFER,framebuffer);
        glFramebufferTexture2D(GL_FRAMEBUFFER,GL_COLOR_ATTACHMENT0,GL_TEXTURE_2D,target,0);
        if(glCheckFramebufferStatus(GL_FRAMEBUFFER)!=GL_FRAMEBUFFER_COMPLETE)record("FBO incomplete");
        glDisable(GL_CULL_FACE);glDisable(GL_DEPTH_TEST);glDisable(GL_BLEND);
        glViewport(0,0,960,544);
        glGenTextures(1,&tex);glBindTexture(GL_TEXTURE_2D,tex);
        glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_MIN_FILTER,GL_NEAREST);
        glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_MAG_FILTER,GL_NEAREST);
        glTexImage2D(GL_TEXTURE_2D,0,GL_RGBA,2,2,0,GL_RGBA,GL_UNSIGNED_BYTE,atlas);
        glClearColor(0,0,0,1);glClear(GL_COLOR_BUFFER_BIT);
        cc_open_launch_draw(quad);
        GLenum error=glGetError();
        glFinish();
        uint8_t samples[4][4];
        memset(samples,0,sizeof(samples));
        glBindTexture(GL_TEXTURE_2D,target);
        volatile const uint8_t *pixels=vglGetTexDataPointer(GL_TEXTURE_2D);
        if(pixels){
            static const unsigned offsets[]={(136*960+240)*4,(136*960+720)*4,(408*960+240)*4,(408*960+720)*4};
            for(int i=0;i<4;i++)for(int j=0;j<4;j++)samples[i][j]=pixels[offsets[i]+j];
        }
        // Account for OpenGL readback's bottom-left origin. Each quadrant must
        // equal a distinct atlas texel with its original alpha.
        static const int expected[]={2,3,0,1};
        result=error!=GL_NO_ERROR || glGetError()!=GL_NO_ERROR;
        for(int i=0;i<4;i++){
            char detail[96];
            snprintf(detail,sizeof(detail),"Readback %d: %u,%u,%u,%u",i,samples[i][0],samples[i][1],samples[i][2],samples[i][3]);
            record(detail);
            if(memcmp(samples[i],atlas+4*expected[i],4))result=1;
        }
        glBindFramebuffer(GL_FRAMEBUFFER,0);
        glDeleteFramebuffers(1,&framebuffer);
        glDeleteTextures(1,&target);glDeleteTextures(1,&tex);
#else
        result=0;
#endif
    }
    record(result?"CC_OPEN_LAUNCH_FAIL":(CC_LAUNCH_PIXEL_TEST?"CC_OPEN_LAUNCH_PIXELS_PASS":"CC_OPEN_LAUNCH_CACHE_PASS"));
    fclose(status);
    sceKernelExitProcess(result);
    return result;
}
