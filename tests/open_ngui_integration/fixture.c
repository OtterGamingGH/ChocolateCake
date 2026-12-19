// Exercise the real Vita cc_widgets entry, without launching the game.
#include "graphics.h"
#include "open_ngui.h"
#include <psp2/io/stat.h>
#include <psp2/kernel/processmgr.h>
#include <psp2/kernel/threadmgr.h>
#include <vitaGL.h>
#include <stdio.h>
#include <string.h>

#ifndef CC_NGUI_FIXTURE_FRAMES
#define CC_NGUI_FIXTURE_FRAMES 1
#endif
static FILE *status;
void cc_status(const char *text){if(status){fprintf(status,"%s\n",text);fflush(status);}}

static const unsigned char color[]={
    255, 164, 129, 233, 131, 224, 255, 225,
    170, 234, 187, 200, 255, 216, 162, 240,
    140, 212, 255, 210, 255, 192, 139, 236,
    203, 164, 245, 220, 148, 237, 197, 194
};
static void build_atlas(unsigned char *rgba,int pm){
    for(int y=0;y<32;y++)for(int x=0;x<32;x++){
        int stripe=((x/4+y/4)&1)!=0, a=stripe?217:118;
        int rgb[]={x<16?255:105,y<16?221:179,(x<16)==(y<16)?188:255};
        if(x==0 || x==31 || y==0 || y==31){rgb[0]=255;rgb[1]=248;rgb[2]=232;a=255;}
        for(int i=0;i<3;i++)rgba[(y*32+x)*4+i]=(unsigned char)(pm?((rgb[i]*a+127)/255):rgb[i]);
        rgba[(y*32+x)*4+3]=(unsigned char)a;
    }
}
static int test(void){
    static const float left[]={
        73,93,0,0, 438,93,1,0, 438,238,1,1, 73,238,0,1,
        73,260,1,0, 438,260,0,0, 438,415,0,1, 73,415,1,1,
    };
    static const float right[]={
        521,93,0,0, 886,93,1,0, 886,238,1,1, 521,238,0,1,
        521,260,0,1, 886,260,1,1, 886,415,1,0, 521,415,0,0,
    };
    unsigned char straight[32*32*4],premultiplied[32*32*4];
    build_atlas(straight,0);build_atlas(premultiplied,1);
    cc_graphics_start();
    if(!cc_open_ngui_ready(cc_status))return 2;
    GLfloat matrix[16];
    glGetFloatv(GL_MODELVIEW_MATRIX,matrix);glGetFloatv(GL_TEXTURE_MATRIX,matrix);
    glGetFloatv(GL_PROJECTION_MATRIX,matrix);
    if(glGetError()!=GL_NO_ERROR)return 3;
    glClearColor(.055f,.095f,.16f,1);
    glEnable(GL_BLEND);glBlendFunc(GL_SRC_ALPHA,GL_ONE_MINUS_SRC_ALPHA);
    for(unsigned frame=0;frame<CC_NGUI_FIXTURE_FRAMES;frame++){
        glClear(GL_COLOR_BUFFER_BIT);
        cc_choose_texture(71,1);cc_widgets(straight,32,32,left,color,8);
        cc_choose_texture(72,0x40000002);cc_widgets(premultiplied,32,32,right,color,8);
        if(cc_open_ngui_batches()!=2*(frame+1) || glGetError()!=GL_NO_ERROR)return 4;
        vglSwapBuffers(GL_FALSE);
        if(glGetError()!=GL_NO_ERROR)return 5;
        if(!frame)cc_status("CC_OPEN_NGUI_FRAME_READY");
        if(CC_NGUI_FIXTURE_FRAMES>1)sceKernelDelayThread(175000);
    }
    cc_status("Real cc_widgets: two tinted quads per blend mode submitted successfully");
    return 0;
}

int main(void){
    sceIoMkdir("ux0:data/cc-open-ngui-integration",0777);
    status=fopen("ux0:data/cc-open-ngui-integration/run.log","w");
    if(!status){sceKernelExitProcess(1);return 1;}
    int rc=test();
    if(!rc){
        cc_status("CC_OPEN_NGUI_INTEGRATION_PASS");
    }else{
        fprintf(status,"CC_OPEN_NGUI_INTEGRATION_FAIL %d\n",rc);fflush(status);
    }
    fclose(status);sceKernelExitProcess(rc);return rc;
}
