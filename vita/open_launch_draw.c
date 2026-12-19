#include "open_launch_draw.h"
#include "open_launch_cache.h"
#include <vitaGL.h>
#include <psp2/gxm.h>

static GLuint launch_program;
static GLint launch_matrix;

int cc_open_launch_init(const char *cache_directory,void (*log)(const char *)){
    if(launch_program)return 1;
    struct cc_open_launch_binary bin[2];
    if(!cc_open_launch_cached(cache_directory,&bin[0],&bin[1],log))return 0;
    GLuint prog=glCreateProgram();
    if(!prog)return 0;
    const GLenum types[]={GL_VERTEX_SHADER,GL_FRAGMENT_SHADER};
    GLuint stages[2]={0,0};
    for(int i=0;i<2;++i){
        if(sceGxmProgramCheck((const SceGxmProgram *)bin[i].bytes)<0)goto fail;
        stages[i]=glCreateShader(types[i]);
        if(!stages[i])goto fail;
        vglShaderGxpBinary(1,&stages[i],bin[i].bytes,(GLsizei)bin[i].size);
        GLint ready=0;
        glGetShaderiv(stages[i],GL_COMPILE_STATUS,&ready);
        if(!ready)goto fail;
        glAttachShader(prog,stages[i]);
    }
    glBindAttribLocation(prog,0,"aPosition");
    glBindAttribLocation(prog,1,"aTexcoord");
    glLinkProgram(prog);
    GLint linked=0;
    glGetProgramiv(prog,GL_LINK_STATUS,&linked);
    if(!linked)goto fail;
    launch_matrix=glGetUniformLocation(prog,"wvp");
    if(launch_matrix<0 || glGetAttribLocation(prog,"aPosition")!=0 ||
       glGetAttribLocation(prog,"aTexcoord")!=1)goto fail;
    glDeleteShader(stages[0]);glDeleteShader(stages[1]);
    launch_program=prog;
    if(log)log("Open launch shader: GXM program ready");
    return 1;
fail:
    if(stages[0])glDeleteShader(stages[0]);
    if(stages[1])glDeleteShader(stages[1]);
    glDeleteProgram(prog);
    if(log)log("Open launch shader: GXM validation or link failed");
    return 0;
}

void cc_open_launch_draw(const float *xyuv){
    // Same 960x544 upper-left logical origin as cc_graphics_start.
    static const GLfloat wvp[]={2.0f/960,0,0,0, 0,-2.0f/544,0,0, 0,0,-1.0f/8192,0, -1,1,0,1};
    // The pinned vertex profile expects xyz. Copy four input positions to a
    // small stack array without changing any of the port's geometry sources.
    GLfloat verts[4][8];
    for(int i=0;i<4;i++){
        verts[i][0]=xyuv[i*4];verts[i][1]=xyuv[i*4+1];verts[i][2]=0;verts[i][3]=1;
        verts[i][4]=xyuv[i*4+2];verts[i][5]=xyuv[i*4+3];verts[i][6]=0;verts[i][7]=0;
    }
    glUseProgram(launch_program);
    glUniformMatrix4fv(launch_matrix,1,GL_FALSE,wvp);
    glEnableVertexAttribArray(0);glEnableVertexAttribArray(1);
    glVertexAttribPointer(0,4,GL_FLOAT,GL_FALSE,sizeof(verts[0]),&verts[0][0]);
    glVertexAttribPointer(1,4,GL_FLOAT,GL_FALSE,sizeof(verts[0]),&verts[0][4]);
    glDrawArrays(GL_TRIANGLE_FAN,0,4);
    glDisableVertexAttribArray(0);glDisableVertexAttribArray(1);
    glUseProgram(0);
}
