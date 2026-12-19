#include "open_terrain.h"
#include "terrain_light.h"
#include <psp2/io/stat.h>
#include <psp2/kernel/processmgr.h>
#include <psp2/kernel/threadmgr.h>
#include <stdio.h>
#include <stdlib.h>
#include <vitaGL.h>

static FILE *status;
static void record(const char *text){fprintf(status,"%s\n",text);fflush(status);}
static void rect(float v[48],float z,float nx,float ny,float nz){
    const float pts[6][2]={{-1,-1},{1,-1},{1,1},{-1,-1},{1,1},{-1,1}};
    for(unsigned i=0;i<6;i++){
        float *a=v+8*i;
        a[0]=pts[i][0];a[1]=pts[i][1];a[2]=z;
        a[3]=(a[0]+1.f)*.5f;a[4]=(a[1]+1.f)*.5f;
        a[5]=nx;a[6]=ny;a[7]=nz;
    }
}
static int probe(void){
    vglInitWithCustomSizes(4<<20,960,544,16<<20,48<<20,2<<20,0,SCE_GXM_MULTISAMPLE_NONE);
    if(!cc_open_land_ready(record))return 2;
    const unsigned char solid[4]={255,255,255,255},half[4]={255,255,255,128};
    GLuint textures[2];glGenTextures(2,textures);
    for(unsigned i=0;i<2;i++){
        glBindTexture(GL_TEXTURE_2D,textures[i]);
        glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_MIN_FILTER,GL_NEAREST);
        glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_MAG_FILTER,GL_NEAREST);
        glTexImage2D(GL_TEXTURE_2D,0,GL_RGBA,1,1,0,GL_RGBA,GL_UNSIGNED_BYTE,i?half:solid);
    }
    glViewport(0,0,960,544);
    glDisable(GL_CULL_FACE);
    const float matrix[]={.75,0,0,0,0,.8,0,0,0,0,1,0,.12,0,0,1};
    float v[48]; struct cc_open_land opaque={0},behind={0},front={0};
    rect(v,.45f,0,0,-1);
    if(!cc_open_land_prepare(&opaque,v,6))return 3;
    rect(v,.75f,0,0,-1);
    if(!cc_open_land_prepare(&behind,v,6))return 4;
    rect(v,.2f,0,0,1);
    if(!cc_open_land_prepare(&front,v,6))return 5;
    for(unsigned frame=0;frame<24;frame++){
        glDisable(GL_SCISSOR_TEST);glEnable(GL_DEPTH_TEST);glDepthFunc(GL_LEQUAL);
        glDisable(GL_BLEND);glClearColor(0,0,0,1);glClearDepthf(1);
        glClear(GL_COLOR_BUFFER_BIT|GL_DEPTH_BUFFER_BIT);
        if(!cc_open_land_begin(matrix))return 6;
        glBindTexture(GL_TEXTURE_2D,textures[0]);
        uint32_t tint=frame?0xff004080u:0xff000080u;
        if(!cc_open_land_draw(&opaque,tint) || !cc_open_land_draw(&behind,0xff00ff00u))return 7;
        glEnable(GL_SCISSOR_TEST);glScissor(0,0,480,544);
        glEnable(GL_BLEND);glBlendFunc(GL_SRC_ALPHA,GL_ONE_MINUS_SRC_ALPHA);
        glBindTexture(GL_TEXTURE_2D,textures[1]);
        if(!cc_open_land_draw(&front,0xffff0000u))return 8;
        if(!glIsEnabled(GL_SCISSOR_TEST) || !glIsEnabled(GL_DEPTH_TEST) || !glIsEnabled(GL_BLEND))return 9;
        if(cc_open_land_draws()!=3*(frame+1) || cc_open_land_color_uploads()!=(frame?4:3))return 10;
        if(glGetError()!=GL_NO_ERROR)return 12;
    }
    vglSwapBuffers(GL_FALSE);
    if(glGetError()!=GL_NO_ERROR)return 13;
    record("CC_OPEN_TERRAIN_FRAME_READY");
#ifdef CC_TERRAIN_CAPTURE
    // Keeps the single genuine frame visible for a separate host observer.
    sceKernelDelayThread(2500000);
#endif
    cc_open_land_free(&opaque);cc_open_land_free(&behind);cc_open_land_free(&front);
    cc_open_land_release_scratch();
    record("Depth, scissor and blend state preserved; 72 draws and 4 color uploads");
    return 0;
}
int main(void){
    sceIoMkdir("ux0:data/cc-open-terrain-integration",0777);
    status=fopen("ux0:data/cc-open-terrain-integration/run.log","w");
    if(!status){sceKernelExitProcess(1);return 1;}
    int rc=probe();
    if(!rc)record("CC_OPEN_TERRAIN_INTEGRATION_PASS");
    else{fprintf(status,"CC_OPEN_TERRAIN_INTEGRATION_FAIL %d\n",rc);fflush(status);}
    fclose(status);sceKernelExitProcess(rc);return rc;
}
