#include "graphics.h"
#include "open_solid_draw.h"
#include <vitaGL.h>
#include <psp2/io/stat.h>
#include <psp2/kernel/processmgr.h>
#include <stdio.h>

extern void cc_camera(float,float,float,int,float,float,float);
float cc_time;
static FILE *status;
void cc_status(const char *msg){fprintf(status,"%s\n",msg);fflush(status);}
int cc_dialog_active(void){return 0;}

int main(void){
    sceIoMkdir("ux0:data/cc-open-launch-fixture",0777);
    status=fopen("ux0:data/cc-open-launch-fixture/run.log","w");
    if(!status)return 2;
    cc_graphics_start();
    if(!cc_open_solid_init(cc_status))return 3;
    glClearColor(.15f,.09f,.23f,1);glClear(GL_COLOR_BUFFER_BIT);
    // Compare the map geometry route, then a large visible nonwhite rectangle
    // under nonidentity modelview, alpha blend, and a clipped scissor.
    cc_camera(1.05f,480,272,0,0,0,0);
    cc_map_marks(NULL,0,480,272);
    if(glGetError()!=GL_NO_ERROR)return 4;
    glEnable(GL_BLEND);
    glEnable(GL_SCISSOR_TEST);glScissor(200,100,560,344);
    glTranslatef(28,16,0);
    glColor4ub(96,182,242,178);
    const float xy[]={60,80,900,80,900,464,60,464};
    if(!cc_open_solid_draw(xy) || glGetError()!=GL_NO_ERROR)return 5;
    if(!glIsEnabled(GL_BLEND) || !glIsEnabled(GL_SCISSOR_TEST))return 6;
    cc_status("CC_OPEN_SOLID_DRAW_DISPATCHED");
    cc_swap();
    if(glGetError()!=GL_NO_ERROR)return 7;
    cc_status("CC_OPEN_SOLID_RUNTIME_PASS");
    fclose(status);
    sceKernelExitProcess(0);
    return 0;
}
