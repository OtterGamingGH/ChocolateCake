#include "graphics.h"
#include <vitaGL.h>
#include <psp2/io/stat.h>
#include <psp2/kernel/processmgr.h>
#include <stdint.h>
#include <stdio.h>
#include <zlib.h>
static FILE *status;
void cc_status(const char *msg) { fprintf(status,"%s\n",msg);fflush(status); }
static uint32_t rgba[960*544];
static void load_pattern(unsigned seed) {
    for(unsigned y=0;y<544;y++) for(unsigned x=0;x<960;x++)
        rgba[y*960+x]=0xff000000|(x*seed%256)|(y*seed%256)<<8;
}
int main(void) {
    sceIoMkdir("ux0:data/cc-open-launch-fixture",0777);
    status=fopen("ux0:data/cc-open-launch-fixture/run.log","w");
    if(!status) return 7;
    load_pattern(3);
    gzFile input=gzopen("ux0:data/cc-open-launch-fixture/launch.gz","wb");
    if(!input || gzwrite(input,rgba,sizeof(rgba))!=sizeof(rgba) || gzclose(input)!=Z_OK) return 8;
    cc_graphics_start();
    if(!cc_launch_prepare() || !cc_launch_draw()) return 9;
    cc_status("launch drawn");
    cc_launch_release();
    load_pattern(5);cc_title_background(rgba);
    cc_status("title drawn");
    load_pattern(7);cc_cached_background(rgba);cc_cached_background(NULL);
    cc_status("cached menu drawn");
    load_pattern(9);cc_background(rgba);
    cc_status("immediate background drawn");
    GLenum rc=glGetError();
    if(rc==GL_NO_ERROR) cc_status("CC_OPEN_RGBA_ROUTES_PASS");
    else cc_status("OpenGL error");
    fclose(status);sceKernelExitProcess(rc==GL_NO_ERROR?0:10);
    return rc==GL_NO_ERROR?0:10;
}
