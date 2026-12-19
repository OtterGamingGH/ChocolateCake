#!/usr/bin/env python3
"""Exercise the real picker loader with small local fixtures and a mock GL pool."""
import pathlib
import struct
import subprocess
import tempfile

repo = pathlib.Path(__file__).resolve().parents[1]
src = (repo/'vita/preview.inc').read_text().split('static void specimen_draw(', 1)[0]
mock = r'''
#include <assert.h>
#include <math.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#define CC_EXTERNAL_DATA
#define CC_FRONTEND "."
#define GL_REPEAT 1
#define GL_TEXTURE_2D 2
#define GL_TEXTURE_WIDTH 3
#define GL_TEXTURE_HEIGHT 4
typedef unsigned GLuint;
typedef int GLint;
static GLuint next=1,bound;
static unsigned live,limit=2,uploads;
static unsigned char backed[32],names[32];
static void glGenTextures(int n,GLuint *id){
    assert(n==1 && next<32);
    *id=next++;names[*id]=1;
}
static void glDeleteTextures(int n,const GLuint *id){
    assert(n==1 && names[*id]);
    names[*id]=0;live-=backed[*id];backed[*id]=0;
}
static void upload(GLuint id,int w,int h,const void *data,int wrap) {
    assert(names[id] && w==512 && h==512 && data && wrap==GL_REPEAT);
    bound=id;
    if(live<limit){backed[id]=1;live++;uploads++;}
}
static void glGetTexLevelParameteriv(int target,int layer,int query,GLint *size){
    assert(target==GL_TEXTURE_2D && layer==0 &&
           (query==GL_TEXTURE_WIDTH || query==GL_TEXTURE_HEIGHT));
    *size=backed[bound]?512:0;
}
static void cc_status(const char *msg){assert(msg && *msg);}
'''
main = r'''
int main(void){
    assert(specimen_load(0) && uploads==1 && live==1 && specimen.key==0);
    assert(specimen_load(1) && uploads==2 && live==2 && specimen.key==1);
    const GLuint b=specimen.relief;
    assert(specimen_load(0) && uploads==2 && live==2 && specimen.key==0);
    assert(specimen_load(1) && uploads==2 && specimen.relief==b);
    assert(specimen_load(2) && uploads==3 && live==2 && specimen.key==2);
    assert(specimen_load(1) && uploads==3 && specimen.relief==b);
    assert(!specimen_load(9) && live==1 && specimen.relief==b);
    assert(specimen_load(1) && uploads==3);
    limit=1;
    assert(specimen_load(0) && uploads==4 && live==1 && specimen.key==0);
    assert(!names[b]);  // Allocation pressure discarded the old live entry.
    limit=0;
    assert(!specimen_load(1) && live==0); // Nothing invalid was published.
    limit=1;
    assert(specimen_load(1) && uploads==5 && live==1);
    specimen_drop(&specimen);
    assert(live==0);
}
'''
with tempfile.TemporaryDirectory() as work:
    root = pathlib.Path(work)
    input_data = struct.pack('<48f', *([0, 0, 0, 0, 0, 1, .2, .4, 1, 0, 0, 1]*4))
    body = (struct.pack('<2I', 4, 3) + input_data + struct.pack('<3H', 0, 1, 2)
            + bytes(512*512*4) + struct.pack('<14f', *([1]*14)))
    for index in range(3):
        (root/f'preview{index}.bin').write_bytes(body)
    (root/'preview9.bin').write_bytes(b'invalid')
    (root/'test.c').write_text(mock + src + main)
    subprocess.run(['cc', '-std=c11', '-O2', '-Wall', '-Wextra', '-Werror',
                    'test.c', '-lm', '-o', 'test'], cwd=root, check=True)
    subprocess.run([root/'test'], cwd=root, check=True)
print('PASS: picker reuse, LRU eviction, malformed input, and one-slot allocation fallback')
