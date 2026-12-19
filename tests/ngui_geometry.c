// Build against EGL/GL runtime libraries, without SDL or the Vita SDK.
// These declarations cover the small Khronos API subset used by this fixture.
#include <assert.h>
#include <stddef.h>
#include <stdint.h>
#include <stdio.h>
#include <string.h>

typedef void *EGLDisplay,*EGLConfig,*EGLSurface,*EGLContext;
typedef int EGLint;
typedef unsigned int EGLBoolean,EGLenum,GLuint,GLenum;
extern EGLDisplay eglGetDisplay(void *);
extern EGLBoolean eglInitialize(EGLDisplay,EGLint *,EGLint *);
extern EGLBoolean eglBindAPI(EGLenum);
extern EGLBoolean eglChooseConfig(EGLDisplay,const EGLint *,EGLConfig *,EGLint,EGLint *);
extern EGLSurface eglCreatePbufferSurface(EGLDisplay,EGLConfig,const EGLint *);
extern EGLContext eglCreateContext(EGLDisplay,EGLConfig,EGLContext,const EGLint *);
extern EGLBoolean eglMakeCurrent(EGLDisplay,EGLSurface,EGLSurface,EGLContext);
extern EGLBoolean eglDestroyContext(EGLDisplay,EGLContext);
extern EGLBoolean eglDestroySurface(EGLDisplay,EGLSurface);
extern EGLBoolean eglTerminate(EGLDisplay);
#define EGL_NONE 0x3038
#define EGL_SURFACE_TYPE 0x3033
#define EGL_PBUFFER_BIT 0x0001
#define EGL_RENDERABLE_TYPE 0x3040
#define EGL_OPENGL_BIT 0x0008
#define EGL_OPENGL_API 0x30a2
#define EGL_WIDTH 0x3057
#define EGL_HEIGHT 0x3056
#define EGL_RED_SIZE 0x3024
#define EGL_GREEN_SIZE 0x3023
#define EGL_BLUE_SIZE 0x3022
#define EGL_ALPHA_SIZE 0x3021

extern void glGenBuffers(int,GLuint *);
extern void glBindBuffer(GLenum,GLuint);
extern void glBufferData(GLenum,ptrdiff_t,const void *,GLenum);
extern void glDeleteBuffers(int,const GLuint *);
extern GLenum glGetError(void);
extern void glEnableClientState(GLenum),glDisableClientState(GLenum);
extern void glVertexPointer(int,GLenum,int,const void *);
extern void glTexCoordPointer(int,GLenum,int,const void *);
extern void glColorPointer(int,GLenum,int,const void *);
extern void glDrawArrays(GLenum,int,int);
extern void glViewport(int,int,int,int);
extern void glClearColor(float,float,float,float),glClear(GLenum);
extern void glReadPixels(int,int,int,int,GLenum,GLenum,void *);
extern void glEnable(GLenum),glBlendFunc(GLenum,GLenum);
extern void glGenTextures(int,GLuint *),glBindTexture(GLenum,GLuint);
extern void glTexParameteri(GLenum,GLenum,int);
extern void glTexImage2D(GLenum,int,int,int,int,int,GLenum,GLenum,const void *);
extern void glGetIntegerv(GLenum,int *);
#define GL_NO_ERROR 0
#define GL_ARRAY_BUFFER 0x8892
#define GL_ARRAY_BUFFER_BINDING 0x8894
#define GL_STATIC_DRAW 0x88e4
#define GL_COLOR_ARRAY 0x8076
#define GL_VERTEX_ARRAY 0x8074
#define GL_TEXTURE_COORD_ARRAY 0x8078
#define GL_FLOAT 0x1406
#define GL_UNSIGNED_BYTE 0x1401
#define GL_QUADS 0x0007
#define GL_COLOR_BUFFER_BIT 0x4000
#define GL_RGBA 0x1908
#define GL_BLEND 0x0be2
#define GL_SRC_ALPHA 0x0302
#define GL_ONE_MINUS_SRC_ALPHA 0x0303
#define GL_TEXTURE_2D 0x0de1
#define GL_TEXTURE_MIN_FILTER 0x2801
#define GL_TEXTURE_MAG_FILTER 0x2800
#define GL_NEAREST 0x2600

static unsigned uploads;
static int fail_upload;
static void buffer_data(GLenum target,ptrdiff_t size,const void *data,GLenum usage){
    ++uploads;glBufferData(target,fail_upload?-1:size,data,usage);
}
#define glBufferData buffer_data
#define cc_profile_ngui_upload() ((void)0)
#include "../vita/ngui_geometry.inc"
#undef glBufferData

static void fill(float *v,unsigned char *c,int dark){
    static const float z[4][4]={{-0.8f,-0.8f,0,0},{0.6f,-0.8f,1,0},
                                {0.6f,0.6f,1,1},{-0.8f,0.6f,0,1}};
    for(int q=0;q<4;q++)for(int j=0;j<4;j++){
        int i=q*4+j;
        memcpy(v+4*i,z[j],sizeof z[j]);
        v[4*i]+=q*0.07f;v[4*i+1]+=q*0.05f;
        c[4*i]=dark?31:220;c[4*i+1]=dark?132:55;
        c[4*i+2]=72;c[4*i+3]=111+5*i;
    }
}

static void draw(float *a,unsigned char *ac,float *b,unsigned char *bc,int direct){
    glClear(GL_COLOR_BUFFER_BIT);
    // Shared texture and overlapping transparency: order is observable.
    GLuint x=direct?0:cc_ngui_geometry_lookup(10,16,a,ac);
    cc_ngui_geometry_draw(x,16,a,ac);
    x=direct?0:cc_ngui_geometry_lookup(10,16,b,bc);
    cc_ngui_geometry_draw(x,16,b,bc);
    int bind=-1;
    glGetIntegerv(GL_ARRAY_BUFFER_BINDING,&bind);
    assert(bind==0 && glGetError()==GL_NO_ERROR);
}

int main(void){
    EGLDisplay display=eglGetDisplay(NULL);
    assert(display && eglInitialize(display,NULL,NULL) && eglBindAPI(EGL_OPENGL_API));
    const EGLint request[]={EGL_SURFACE_TYPE,EGL_PBUFFER_BIT,EGL_RENDERABLE_TYPE,EGL_OPENGL_BIT,
        EGL_RED_SIZE,8,EGL_GREEN_SIZE,8,EGL_BLUE_SIZE,8,EGL_ALPHA_SIZE,8,EGL_NONE};
    EGLConfig config=NULL;EGLint n=0;
    assert(eglChooseConfig(display,request,&config,1,&n) && n==1);
    const EGLint size[]={EGL_WIDTH,32,EGL_HEIGHT,32,EGL_NONE};
    EGLSurface surface=eglCreatePbufferSurface(display,config,size);
    EGLContext context=eglCreateContext(display,config,NULL,NULL);
    assert(surface && context && eglMakeCurrent(display,surface,surface,context));

    glViewport(0,0,32,32);glClearColor(.12f,.09f,.17f,1);
    glEnable(GL_BLEND);glBlendFunc(GL_SRC_ALPHA,GL_ONE_MINUS_SRC_ALPHA);
    glEnable(GL_TEXTURE_2D);glEnableClientState(GL_VERTEX_ARRAY);
    glEnableClientState(GL_TEXTURE_COORD_ARRAY);
    GLuint tex=0;glGenTextures(1,&tex);glBindTexture(GL_TEXTURE_2D,tex);
    glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_MIN_FILTER,GL_NEAREST);
    glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_MAG_FILTER,GL_NEAREST);
    const unsigned char texture[]={255,200,30,255,255,0,200,222,
                                   124,220,70,200,200,255,255,250};
    glTexImage2D(GL_TEXTURE_2D,0,GL_RGBA,2,2,0,GL_RGBA,GL_UNSIGNED_BYTE,texture);

    float a[64],b[64];unsigned char ac[64],bc[64];
    unsigned char direct[4096],retained[4096];
    fill(a,ac,0);fill(b,bc,1);
    draw(a,ac,b,bc,1);glReadPixels(0,0,32,32,GL_RGBA,GL_UNSIGNED_BYTE,direct);
    assert(memcmp(direct,direct+(16*32+16)*4,4)!=0); // Some UI was actually rendered.
    draw(a,ac,b,bc,0);assert(uploads==0);
    draw(a,ac,b,bc,0);assert(uploads==2);
    for(int i=0;i<60;i++)draw(a,ac,b,bc,0);
    assert(uploads==2);glReadPixels(0,0,32,32,GL_RGBA,GL_UNSIGNED_BYTE,retained);
    assert(memcmp(direct,retained,sizeof direct)==0);

    // Check geometry, UV and color mutations are not served from stale data.
    for(int j=0;j<3;j++){
        if(j==0)b[0]+=.1f;
        if(j==1)b[2]=1;
        if(j==2)bc[3]=0;
        assert(cc_ngui_geometry_lookup(10,16,b,bc)==0);
        draw(a,ac,b,bc,0);
        glReadPixels(0,0,32,32,GL_RGBA,GL_UNSIGNED_BYTE,retained);
        draw(a,ac,b,bc,1);
        glReadPixels(0,0,32,32,GL_RGBA,GL_UNSIGNED_BYTE,direct);
        assert(memcmp(direct,retained,sizeof direct)==0);
    }
    for(int i=100;i<160;i++){
        assert(cc_ngui_geometry_lookup(i,16,a,ac)==0);
        assert(cc_ngui_geometry_lookup(i,16,a,ac)!=0);
    }
    assert(cc_ngui_geometry_lookup(10,4,a,ac)==0); // Tiny batch is bypassed.
    assert(cc_ngui_geometry_lookup(0,16,a,ac)==0); // Unidentified texture.
    assert(cc_ngui_geometry_lookup(200,16,a,ac)==0);
    fail_upload=1;
    unsigned before_failure=uploads;
    assert(cc_ngui_geometry_lookup(200,16,a,ac)==0);
    assert(ngui_geometry_disabled && uploads==before_failure+1);
    draw(a,ac,b,bc,0);
    glReadPixels(0,0,32,32,GL_RGBA,GL_UNSIGNED_BYTE,retained);
    assert(memcmp(direct,retained,sizeof direct)==0 && uploads==before_failure+1);
    assert(glGetError()==GL_NO_ERROR);
    for(unsigned i=0;i<CC_NGUI_GEOMETRY_SLOTS;i++)
        if(ngui_geometry[i].vbo)glDeleteBuffers(1,&ngui_geometry[i].vbo);
    eglMakeCurrent(display,NULL,NULL,NULL);
    eglDestroyContext(display,context);eglDestroySurface(display,surface);eglTerminate(display);
    puts("NGUI geometry: byte-identical Linux frames, 120 warm VBO draws / 0 new uploads; dynamic fallback and bounded eviction passed.");
    return 0;
}
