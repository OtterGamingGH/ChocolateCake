#!/usr/bin/env python3
"""Verify distinct positions/UVs and blend restoration for simultaneous bursts."""
from pathlib import Path
import subprocess
from tempfile import TemporaryDirectory

source = (Path(__file__).resolve().parents[1]/"vita/graphics.c").read_text()
draw = source[source.index("static void draw_spread("):source.index("void cc_load_marks(")]
stubs = r'''
#include <assert.h>
#include <stdint.h>
enum {GL_FLOAT, GL_TEXTURE_2D, GL_ONE, GL_ONE_MINUS_SRC_ALPHA, GL_SRC_ALPHA, GL_QUADS};
static unsigned spread_sheet=1;
static unsigned char burst_colors[29][4]={{0},{158,0,0,255},{255,192,0,255}};
static float zoom_level=2.0f;
static const float *points,*uvs;
static int draws,profile,source_factor,binds,vert_binds;
static unsigned char tint[4];
static void glBindTexture(int target,unsigned name){assert(target==GL_TEXTURE_2D && name==1);++binds;}
static void glBlendFunc(int src,int dst){assert(dst==GL_ONE_MINUS_SRC_ALPHA);source_factor=src;}
static void glVertexPointer(int n,int format,int stride,const float *p){
    assert(n==2 && format==GL_FLOAT && stride==16);points=p;++vert_binds;
}
static void glTexCoordPointer(int n,int format,int stride,const float *p){
    assert(n==2 && format==GL_FLOAT && stride==16);uvs=p;
}
static void glColor4ub(unsigned char r,unsigned char g,unsigned char b,unsigned char a){
    tint[0]=r;tint[1]=g;tint[2]=b;tint[3]=a;
}
static void cc_profile_draw(void){++profile;}
static void glDrawArrays(int kind,int first,int count){
    assert(kind==GL_QUADS && count==4 && source_factor==GL_ONE);
    if(!draws){
        assert(points[first*4]==80.0f && uvs[first*4]==(128.5f/1024.f));
        assert(tint[0]==158 && !tint[1]);
    }else{
        assert(points[first*4]==280.0f && uvs[first*4]==(256.5f/1024.f));
        assert(tint[0]==255 && tint[1]==192);
    }
    ++draws;
}
'''
main = r'''
int main(void){
    enum{base=1024+202*32};
    int16_t marker[]={17,30,600,100,200,base+32+1,19,40,base+30,300,400,base+64+2};
    float vertices[64];
    draw_spread(marker,4,vertices);
    assert(draws==2 && profile==2 && binds==1 && vert_binds==1);
    assert(source_factor==GL_SRC_ALPHA);
    for(int i=0;i<4;i++)assert(tint[i]==255);
}
'''
with TemporaryDirectory() as work:
    src=Path(work)/"probe.c"
    out=src.with_suffix("")
    src.write_text(stubs+draw+main)
    subprocess.run(["cc","-Wall","-Wextra","-Werror",src,"-o",out],check=True)
    subprocess.run([out],check=True)
print("Two overlapping-lifetime bursts retain separate positions, UVs and tint; GL state restored")
