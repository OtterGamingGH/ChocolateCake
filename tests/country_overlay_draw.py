#!/usr/bin/env python3
"""Exercise the actual separate land overlay draw on offscreen desktop GL."""
from pathlib import Path
import os
import shlex
import subprocess
from tempfile import TemporaryDirectory

source = (Path(__file__).resolve().parents[1] / "vita/graphics.c").read_text()
draw = source[source.index("static void draw_country_overlay("):source.index("static void draw_terrain(")]
prefix = r'''
#define GL_GLEXT_PROTOTYPES
#include <stdio.h>
#include <stdlib.h>
#include <stdint.h>
#include <math.h>
#include <GL/gl.h>
#include <SDL.h>

struct batch { unsigned country,count; GLuint buffer; };
static struct batch batches[4];
static unsigned batch_count=4, draws;
static void cc_profile_draw(void){++draws;}
#define CHECK(x) do{if (!(x)){fprintf(stderr,"%s at %d\n",#x,__LINE__);return 1;}}while(0)
'''
main = r'''
int main(void){
    CHECK(SDL_Init(SDL_INIT_VIDEO)==0);
    CHECK(SDL_GL_SetAttribute(SDL_GL_ALPHA_SIZE,8)==0);
    SDL_Window *window=SDL_CreateWindow("test",0,0,64,32,SDL_WINDOW_OPENGL|SDL_WINDOW_HIDDEN);
    CHECK(window!=NULL);
    SDL_GLContext ctx=SDL_GL_CreateContext(window);
    CHECK(ctx!=NULL);
    glViewport(0,0,64,32);glClearColor(.2f,.4f,.6f,1);glClear(GL_COLOR_BUFFER_BIT);
    glEnable(GL_TEXTURE_2D);glEnableClientState(GL_VERTEX_ARRAY);
    // One healthy triangle, one lit by the original classic alpha cap.
    for(unsigned i=2;i<4;i++){
        float x=i==2?-.9f:.1f;
        const float verts[24]={x,-.9f,0,0,0,0,0,1,x+.8f,-.9f,0,0,0,0,0,1,x,.9f,0,0,0,0,0,1};
        batches[i].country=i-1;batches[i].count=3;
        glGenBuffers(1,&batches[i].buffer);glBindBuffer(GL_ARRAY_BUFFER,batches[i].buffer);
        glBufferData(GL_ARRAY_BUFFER,sizeof(verts),verts,GL_STATIC_DRAW);
    }
    const uint32_t colors[3]={0xfd34271c,0,0x400000ff};
    draw_country_overlay(colors);
    CHECK(draws==1 && glGetError()==GL_NO_ERROR && glIsEnabled(GL_TEXTURE_2D));
    GLboolean depth;
    glGetBooleanv(GL_DEPTH_WRITEMASK,&depth);CHECK(depth==GL_TRUE);
    unsigned char left[4],right[4];
    glReadPixels(10,9,1,1,GL_RGBA,GL_UNSIGNED_BYTE,left);
    glReadPixels(40,9,1,1,GL_RGBA,GL_UNSIGNED_BYTE,right);
    CHECK(left[0]==51 && left[1]==102 && left[2]==153 && left[3]==255);
    CHECK(abs((int)right[0]-102)<=1 && abs((int)right[1]-76)<=1 &&
        abs((int)right[2]-115)<=1 && right[3]==255);
    SDL_GL_DeleteContext(ctx);SDL_DestroyWindow(window);SDL_Quit();
    return 0;
}
'''
with TemporaryDirectory() as work:
    src=Path(work)/"probe.c"
    out=src.with_suffix("")
    src.write_text(prefix+draw+main)
    libs=shlex.split(subprocess.check_output(["pkg-config","--cflags","--libs","sdl2","gl"],text=True))
    subprocess.run(["cc","-Wall","-Wextra","-Werror",src,*shlex.split(os.environ.get("LDFLAGS","")),*libs,"-o",out],check=True)
    env=dict(os.environ,SDL_VIDEODRIVER="offscreen",LIBGL_ALWAYS_SOFTWARE="1")
    subprocess.run([out],env=env,check=True)
print("Healthy land unchanged; affected land alpha-composites without losing framebuffer alpha")
