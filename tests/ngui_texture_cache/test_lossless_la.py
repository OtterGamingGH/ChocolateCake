#!/usr/bin/env python3
"""Prove the compact texture path preserves every (L, A) byte pair and safely falls back."""
from pathlib import Path
import subprocess
from tempfile import TemporaryDirectory

vita = Path(__file__).resolve().parents[2] / "vita"
graphics = (vita / "graphics.c").read_text()
residency = graphics[graphics.index('#include "ngui_lossless_la.inc"'):
                    graphics.index('#include "ngui_geometry.inc"')]
stub = r'''
#include <assert.h>
#include <stdint.h>
#include <stdlib.h>
#include <string.h>
typedef unsigned GLenum;
typedef unsigned GLuint;
typedef int GLint;
#define GL_LUMINANCE_ALPHA 1
#define GL_LUMINANCE8_ALPHA8 2
#define GL_RGBA 3
#define GL_TEXTURE_2D 4
#define GL_TEXTURE_WIDTH 5
#define GL_TEXTURE_LUMINANCE_SIZE 6
#define GL_TEXTURE_ALPHA_SIZE 7
#define GL_UNSIGNED_BYTE 8
#define GL_CLAMP_TO_EDGE 9
#define GL_TEXTURE_HEIGHT 10
#define GL_NO_ERROR 0
#define GL_OUT_OF_MEMORY 11

struct cached_texture { int id,revision; unsigned bytes,used; GLuint name; unsigned char la; };
static struct cached_texture cache[128];
static unsigned clock_tick,cache_bytes,widget_budget=13<<20;
static unsigned char widget_hint[1024];
static int widget_hint_disabled,texture_id,texture_revision;
static GLuint widget=1, next=2, bound;
static int textures[128],fail_la,fail_rgba,fail_name;
static unsigned calls, transmitted, gl_error;
static GLenum glGetError(void){ GLenum value=gl_error; gl_error=GL_NO_ERROR; return value; }
static void cc_profile_widget(unsigned bytes){ assert(bytes); }
static void cc_profile_upload(unsigned bytes){ transmitted+=bytes; }
static void cc_profile_ngui_texture(unsigned checks, int hint) { (void)checks; (void)hint; }
static void cc_profile_ngui_texture_upload(unsigned bytes, unsigned active) { (void)bytes; assert(active<=widget_budget); }
static void glGenTextures(int count, GLuint *out){ assert(count==1); *out=fail_name?0:next++; }
static void glDeleteTextures(int count, const GLuint *name){ assert(count==1); textures[*name]=0; }
static void glBindTexture(GLenum target, GLuint name){ assert(target==GL_TEXTURE_2D); bound=name; }
static void glTexImage2D(GLenum t,int l,int i,int w,int h,int pad,GLenum f,GLenum ty,const void *p){
    assert(t==GL_TEXTURE_2D && !l && !pad && w==256 && h==256 && p && ty==GL_UNSIGNED_BYTE &&
           (i==GL_LUMINANCE8_ALPHA8?f==GL_LUMINANCE_ALPHA:i==GL_RGBA&&f==GL_RGBA));
    ++calls;
    if((i==GL_LUMINANCE8_ALPHA8 && fail_la) ||
        (i==GL_RGBA && fail_rgba && (bound!=widget || fail_rgba==2))){
        gl_error=GL_OUT_OF_MEMORY;  // Desktop GL leaves previous storage unchanged.
    }else textures[bound]=i;
}
static void glTexSubImage2D(GLenum t,int l,int x,int y,int w,int h,GLenum f,GLenum ty,const void *p){
    assert(!x && !y && f==GL_RGBA && textures[bound]==GL_RGBA);
    glTexImage2D(t,l,GL_RGBA,w,h,0,f,ty,p);
}
static void glGetTexLevelParameteriv(GLenum t,int l,GLenum query,GLint *out){
    assert(t==GL_TEXTURE_2D && !l);
    int present=textures[bound]!=0;
    *out=(query==GL_TEXTURE_WIDTH || query==GL_TEXTURE_HEIGHT)?(present?256:0):
         (textures[bound]==GL_LUMINANCE8_ALPHA8?8:0);
}
static void upload_format(GLuint n,unsigned w,unsigned h,const void *p,int wrap,GLenum i,GLenum f,unsigned bytes){
    assert(wrap==GL_CLAMP_TO_EDGE);
    glBindTexture(GL_TEXTURE_2D,n);cc_profile_upload(bytes);
    glTexImage2D(GL_TEXTURE_2D,0,i,w,h,0,f,GL_UNSIGNED_BYTE,p);
}
static void upload(GLuint n,unsigned w,unsigned h,const void *p,int wrap){
    upload_format(n,w,h,p,wrap,GL_RGBA,GL_RGBA,w*h*4);
}
'''
body = r'''
int main(void){
    enum { pixels=256*256, la=pixels*2, rgba=pixels*4 };
    static unsigned char page[rgba];
    for(unsigned i=0;i<pixels;i++){
        page[4*i]=page[4*i+1]=page[4*i+2]=i>>8;
        page[4*i+3]=i&255;
    }
    assert(!cc_widget_pack_la(page,255,256));
    assert(cc_widget_pack_la(page,256,256));
    for(unsigned i=0;i<pixels;i++){
        assert(cc_widget_la_pixels[2*i]==page[4*i]);
        assert(cc_widget_la_pixels[2*i+1]==page[4*i+3]);
    }

    cc_widget_la_enabled=1; texture_id=17; texture_revision=1;
    bind_widget(page,256,256);
    assert(cache_bytes==la && calls==1 && transmitted==la);
    bind_widget(page,256,256);
    assert(cache_bytes==la && calls==1 && transmitted==la);
    ++texture_revision; bind_widget(page,256,256);
    assert(cache_bytes==la && calls==2 && transmitted==2*la);

    // One colored byte, even in transparent padding, must prevent LA.
    page[1]=1; ++texture_revision; bind_widget(page,256,256);
    assert(cache_bytes==rgba && calls==3 && transmitted==2*la+rgba);
    bind_widget(page,256,256);
    assert(cache_bytes==rgba && calls==3 && transmitted==2*la+rgba);
    ++texture_revision; bind_widget(page,256,256);
    assert(cache_bytes==rgba && calls==4 && transmitted==2*la+2*rgba);

    page[1]=0; texture_id=18; fail_la=1;
    bind_widget(page,256,256);
    assert(cache_bytes==2*rgba && calls==6 && transmitted==3*la+3*rgba);
    fail_la=0;
    bind_widget(page,256,256);
    assert(cache_bytes==2*rgba && calls==6 && transmitted==3*la+3*rgba);
    // A failed GL name or full-sized allocation must not poison the cache.
    cc_widget_la_enabled=0; texture_id=19; fail_name=1;
    assert(bind_widget(page,256,256) && bound==widget && cache_bytes==2*rgba);
    fail_name=0; fail_rgba=1;
    assert(bind_widget(page,256,256) && bound==widget && cache_bytes==2*rgba);
    fail_rgba=2;
    assert(!bind_widget(page,256,256) && cache_bytes==2*rgba);
    fail_rgba=0;
    assert(bind_widget(page,256,256) && bound!=widget && cache_bytes==3*rgba);
    unsigned old=calls;
    assert(bind_widget(page,256,256) && calls==old && cache_bytes==3*rgba);
    free(cc_widget_la_pixels);
}
'''
with TemporaryDirectory() as root:
    source = Path(root) / "test.c"
    binary = Path(root) / "test"
    source.write_text(stub + residency + body)
    subprocess.run(["cc", "-std=c11", "-Wall", "-Wextra", "-Werror", "-I", vita, source, "-o", binary], check=True)
    subprocess.run([binary], check=True)
print("PASS: all 65,536 gray/alpha pairs, cache hits, revisions, colored demotion and first-upload failures")
