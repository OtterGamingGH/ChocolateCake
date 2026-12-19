#include "open_solid_draw.h"
#include "open_solid.inc"
#include <psp2/gxm.h>
#include <vitaGL.h>

static GLuint program;
static GLint matrix_slot,point_slot,color_slot;

int cc_open_solid_init(void (*log)(const char *)){
    if(program)return 1;
    const unsigned char *const bytes[]={solid_vertex,solid_fragment};
    const GLsizei sizes[]={sizeof(solid_vertex),sizeof(solid_fragment)};
    const GLenum types[]={GL_VERTEX_SHADER,GL_FRAGMENT_SHADER};
    GLuint candidate=glCreateProgram(), stages[2]={0,0};
    if(!candidate)return 0;
    for(unsigned i=0;i<2;i++){
        if(sceGxmProgramCheck((const SceGxmProgram*)bytes[i])<0)goto fail;
        stages[i]=glCreateShader(types[i]);
        if(!stages[i])goto fail;
        vglShaderGxpBinary(1,&stages[i],bytes[i],sizes[i]);
        GLint compiled=0;
        glGetShaderiv(stages[i],GL_COMPILE_STATUS,&compiled);
        if(!compiled)goto fail;
        glAttachShader(candidate,stages[i]);
    }
    glBindAttribLocation(candidate,0,"Nposition");
    glLinkProgram(candidate);
    GLint linked=0;
    glGetProgramiv(candidate,GL_LINK_STATUS,&linked);
    if(!linked || glGetAttribLocation(candidate,"Nposition")!=0)goto fail;
    matrix_slot=glGetUniformLocation(candidate,"Jwvp");
    point_slot=glGetUniformLocation(candidate,"Mpoint_size");
    color_slot=glGetUniformLocation(candidate,"LtintColor");
    if(matrix_slot<0 || point_slot<0 || color_slot<0)goto fail;
    for(unsigned i=0;i<2;i++)glDeleteShader(stages[i]);
    program=candidate;
    if(log)log("Open solid shader: GXM program ready");
    return 1;
fail:
    for(unsigned i=0;i<2;i++)if(stages[i])glDeleteShader(stages[i]);
    glDeleteProgram(candidate);
    if(log)log("Open solid shader: GXM validation or link failed");
    return 0;
}

int cc_open_solid_draw(const float xy[8]){
    if(!program)return 0;
    GLfloat projection[16],model[16],wvp[16],color[4],verts[4][4];
    // The map crosshair inherits the current camera; don't substitute a
    // fixed UI projection or alter either matrix stack.
    glGetFloatv(GL_PROJECTION_MATRIX,projection);
    glGetFloatv(GL_MODELVIEW_MATRIX,model);
    glGetFloatv(GL_CURRENT_COLOR,color);
    for(unsigned c=0;c<4;c++)for(unsigned r=0;r<4;r++)
        wvp[c*4+r]=projection[r]*model[c*4]+projection[4+r]*model[c*4+1]+
                   projection[8+r]*model[c*4+2]+projection[12+r]*model[c*4+3];
    for(unsigned i=0;i<4;i++){
        verts[i][0]=xy[i*2];verts[i][1]=xy[i*2+1];verts[i][2]=0;verts[i][3]=1;
    }
    // Same geometry as the fixed-function rectangle, with no change to
    // scissor, blend factors, texture state, depth, or viewport.
    glUseProgram(program);
    glUniformMatrix4fv(matrix_slot,1,GL_FALSE,wvp);
    glUniform1f(point_slot,1);
    glUniform4fv(color_slot,1,color);
    glEnableVertexAttribArray(0);
    glVertexAttribPointer(0,4,GL_FLOAT,GL_FALSE,sizeof(verts[0]),verts);
    glDrawArrays(GL_TRIANGLE_FAN,0,4);
    glDisableVertexAttribArray(0);
    glUseProgram(0);
    return 1;
}
