#include "open_terrain.h"
#include "terrain_light.h"
#include <psp2/gxm.h>
#include <stdlib.h>
#include <string.h>
#include <vitaGL.h>
#include "open_ngui_pair.inc"

static GLuint program;
static GLint matrix,tex_matrix,sampler,point;
static int tried;
static void (*report)(const char *);
static float *scratch;
static unsigned scratch_vertices,draws,color_uploads;

static int attach(GLuint p,GLuint *shader,GLenum kind,const void *bytes,GLsizei n){
    if(sceGxmProgramCheck((const SceGxmProgram *)bytes)<0)return 0;
    *shader=glCreateShader(kind);
    if(!*shader)return 0;
    vglShaderGxpBinary(1,shader,bytes,n);
    GLint ok=0;glGetShaderiv(*shader,GL_COMPILE_STATUS,&ok);
    if(!ok)return 0;
    glAttachShader(p,*shader);
    return 1;
}
int cc_open_land_ready(void (*log)(const char *)){
    if(tried)return program!=0;
    tried=1;report=log;
    GLuint p=glCreateProgram(),v=0,f=0;
    if(!p)goto fail;
    if(!attach(p,&v,GL_VERTEX_SHADER,cc_vertex_gxp,sizeof(cc_vertex_gxp)) ||
       !attach(p,&f,GL_FRAGMENT_SHADER,cc_fragment_gxp,sizeof(cc_fragment_gxp)))goto fail;
    const char *attrs[]={"Nposition","Otexcoord0","Pcolor"};
    for(GLuint i=0;i<3;i++)glBindAttribLocation(p,i,attrs[i]);
    glLinkProgram(p);
    GLint ok=0;glGetProgramiv(p,GL_LINK_STATUS,&ok);
    if(!ok)goto fail;
    for(GLuint i=0;i<3;i++)if(glGetAttribLocation(p,attrs[i])!=(GLint)i)goto fail;
    matrix=glGetUniformLocation(p,"Jwvp");tex_matrix=glGetUniformLocation(p,"Ktexmat");
    sampler=glGetUniformLocation(p,"tex");point=glGetUniformLocation(p,"Mpoint_size");
    if(matrix<0 || tex_matrix<0 || sampler<0 || point<0 || glGetError()!=GL_NO_ERROR)goto fail;
    glDeleteShader(v);glDeleteShader(f);
    program=p;
    if(report)report("Open terrain: directional prelit shader linked");
    return 1;
fail:
    if(v)glDeleteShader(v);
    if(f)glDeleteShader(f);
    if(p)glDeleteProgram(p);
    if(report)report("Open terrain: could not initialize; retaining stock path");
    return 0;
}
void cc_open_land_free(struct cc_open_land *b){
    if(b->vao)glDeleteVertexArrays(1,&b->vao);
    if(b->mesh)glDeleteBuffers(1,&b->mesh);
    if(b->color)glDeleteBuffers(1,&b->color);
    free(b->lambert);
    memset(b,0,sizeof(*b));
}
void cc_open_land_release_scratch(void){
    free(scratch);scratch=NULL;scratch_vertices=0;
}
int cc_open_land_prepare(struct cc_open_land *b,const float *src,unsigned n){
    if(!program || !src || !n || n%3 || n>CC_OPEN_LAND_BATCH_LIMIT || b->count)return 0;
    if(n>scratch_vertices){
        float *new_scratch=realloc(scratch,n*4*sizeof(float));
        if(!new_scratch)return 0;
        scratch=new_scratch;scratch_vertices=n;
    }
    float *pos_uv=malloc(n*8*sizeof(float));
    b->lambert=malloc(n*sizeof(float));
    if(!pos_uv || !b->lambert)goto fail;
    for(unsigned i=0;i<n;i++){
        const float *in=src+8*i;
        float *dst=pos_uv+8*i;
        dst[0]=in[0];dst[1]=in[1];dst[2]=in[2];dst[3]=1.f;
        dst[4]=in[3];dst[5]=in[4];dst[6]=0.f;dst[7]=1.f;
        b->lambert[i]=cc_land_lambert(in+5);
    }
    glGenVertexArrays(1,&b->vao);
    glGenBuffers(1,&b->mesh);glGenBuffers(1,&b->color);
    if(!b->vao || !b->mesh || !b->color)goto fail;
    glBindVertexArray(b->vao);
    glBindBuffer(GL_ARRAY_BUFFER,b->mesh);
    glBufferData(GL_ARRAY_BUFFER,n*8*sizeof(float),pos_uv,GL_STATIC_DRAW);
    glVertexAttribPointer(0,4,GL_FLOAT,GL_FALSE,8*sizeof(float),NULL);
    glVertexAttribPointer(1,4,GL_FLOAT,GL_FALSE,8*sizeof(float),(const void *)(4*sizeof(float)));
    glBindBuffer(GL_ARRAY_BUFFER,b->color);
    glVertexAttribPointer(2,4,GL_FLOAT,GL_FALSE,4*sizeof(float),NULL);
    for(GLuint i=0;i<3;i++)glEnableVertexAttribArray(i);
    glBindVertexArray(0);glBindBuffer(GL_ARRAY_BUFFER,0);
    if(glGetError()!=GL_NO_ERROR)goto fail;
    b->count=n;free(pos_uv);
    return 1;
fail:
    glBindVertexArray(0);glBindBuffer(GL_ARRAY_BUFFER,0);
    free(pos_uv);cc_open_land_free(b);
    return 0;
}
int cc_open_land_begin(const float projection[16]){
    if(!program || !projection)return 0;
    static const float identity[]={1,0,0,0,0,1,0,0,0,0,1,0,0,0,0,1};
    // The land modelview and texture matrices are both identity. The game's
    // world_projection loads the complete projection here, without GL reads.
    glUseProgram(program);
    // The independently compiled GXP takes four row vectors for VDP.
    // The application's projection is column-major OpenGL input.
    glUniformMatrix4fv(matrix,1,GL_TRUE,projection);
    glUniformMatrix4fv(tex_matrix,1,GL_TRUE,identity);
    glUniform1f(point,1.f);glUniform1i(sampler,0);
    glUseProgram(0);
    if(glGetError()!=GL_NO_ERROR){
        glDeleteProgram(program);program=0;
        if(report)report("Open terrain: matrix setup failed; retaining stock path");
        return 0;
    }
    return 1;
}
int cc_open_land_draw(struct cc_open_land *b,uint32_t tint){
    if(!program || !b->count || b->count>scratch_vertices || (tint>>24)!=255)return 0;
    if(!b->valid_tint || b->tint!=tint){
        for(unsigned i=0;i<b->count;i++)cc_land_prelight(scratch+4*i,b->lambert[i],tint);
        glBindBuffer(GL_ARRAY_BUFFER,b->color);
        // Pinned vitaGL may allocate a full replacement for glBufferSubData
        // while in flight too. Full glBufferData checks allocation failure.
        glBufferData(GL_ARRAY_BUFFER,b->count*4*sizeof(float),scratch,GL_STATIC_DRAW);
        glBindBuffer(GL_ARRAY_BUFFER,0);
        if(glGetError()!=GL_NO_ERROR){
            b->valid_tint=0;
            if(report)report("Open terrain: tint upload failed for a batch; retaining stock path");
            return 0;
        }
        b->tint=tint;b->valid_tint=1;++color_uploads;
    }
    glUseProgram(program);
    glBindVertexArray(b->vao);
    glDrawArrays(GL_TRIANGLES,0,b->count);
    glBindVertexArray(0);glUseProgram(0);
    if(glGetError()!=GL_NO_ERROR){
        glDeleteProgram(program);program=0;
        if(report)report("Open terrain: draw error; next batch will use stock path");
    }else ++draws;
    return 1;
}
unsigned cc_open_land_draws(void){return draws;}
unsigned cc_open_land_color_uploads(void){return color_uploads;}
