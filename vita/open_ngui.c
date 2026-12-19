#include "open_ngui.h"
#include <psp2/gxm.h>
#include <vitaGL.h>
#include "open_ngui_pair.inc"

static GLuint program;
static GLint wvp,uv,point,atlas;
static int tried;
static void (*log_status)(const char *);
static unsigned batches;

static int bind_stage(GLuint p,GLuint *shader,GLenum kind,const void *bytes,GLsizei n){
    if(sceGxmProgramCheck((const SceGxmProgram *)bytes)<0)return 0;
    *shader=glCreateShader(kind);
    if(!*shader)return 0;
    vglShaderGxpBinary(1,shader,bytes,n);
    GLint ready=0;glGetShaderiv(*shader,GL_COMPILE_STATUS,&ready);
    if(!ready)return 0;
    glAttachShader(p,*shader);
    return 1;
}
int cc_open_ngui_ready(void (*log)(const char *)){
    if(tried)return program!=0;
    tried=1; log_status=log;
    GLuint p=glCreateProgram(),v=0,f=0;
    if(!p)goto fail;
    if(!bind_stage(p,&v,GL_VERTEX_SHADER,cc_vertex_gxp,sizeof(cc_vertex_gxp)) ||
       !bind_stage(p,&f,GL_FRAGMENT_SHADER,cc_fragment_gxp,sizeof(cc_fragment_gxp)))goto fail;
    const char *names[]={"Nposition","Otexcoord0","Pcolor"};
    for(GLuint i=0;i<3;i++)glBindAttribLocation(p,i,names[i]);
    glLinkProgram(p);
    GLint linked=0;glGetProgramiv(p,GL_LINK_STATUS,&linked);
    if(!linked)goto fail;
    for(GLuint i=0;i<3;i++)if(glGetAttribLocation(p,names[i])!=(GLint)i)goto fail;
    wvp=glGetUniformLocation(p,"Jwvp");uv=glGetUniformLocation(p,"Ktexmat");
    point=glGetUniformLocation(p,"Mpoint_size");atlas=glGetUniformLocation(p,"tex");
    if(wvp<0 || uv<0 || point<0 || atlas<0)goto fail;
    glDeleteShader(v);glDeleteShader(f);
    program=p;
    if(log_status)log_status("Open NGUI: exact single-texture tint pair linked");
    return 1;
fail:
    if(v)glDeleteShader(v);
    if(f)glDeleteShader(f);
    if(p)glDeleteProgram(p);
    if(log_status)log_status("Open NGUI: shader initialization failed; retaining stock path");
    return 0;
}

static void multiply(GLfloat *out,const GLfloat *a,const GLfloat *b){
    for(int col=0;col<4;col++)for(int row=0;row<4;row++){
        GLfloat sum=0;
        for(int k=0;k<4;k++)sum+=a[k*4+row]*b[col*4+k];
        out[col*4+row]=sum;
    }
}
int cc_open_ngui_draw(const float *xyuv,const unsigned char *rgba,int count){
    if(!program || !xyuv || !rgba || count<=0 || count%4 || count>4096)return 0;
    GLint bound_array=0,bound_index=0,current=0,active=GL_TEXTURE0;
    glGetIntegerv(GL_ARRAY_BUFFER_BINDING,&bound_array);
    glGetIntegerv(GL_ELEMENT_ARRAY_BUFFER_BINDING,&bound_index);
    glGetIntegerv(GL_CURRENT_PROGRAM,&current);
    glGetIntegerv(GL_ACTIVE_TEXTURE,&active);
    // Do not touch draw state outside the single-texture legacy UI contract.
    if(bound_array || bound_index || current || active!=GL_TEXTURE0)return 0;
    GLfloat proj[16]={0},model[16]={0},matrix[16],tex_mat[16]={0};
    glGetFloatv(GL_PROJECTION_MATRIX,proj);
    glGetFloatv(GL_MODELVIEW_MATRIX,model);
    glGetFloatv(GL_TEXTURE_MATRIX,tex_mat);
    multiply(matrix,proj,model);
    if(glGetError()!=GL_NO_ERROR){
        glDeleteProgram(program);program=0;
        if(log_status)log_status("Open NGUI: current matrix state unsupported; retaining stock path");
        return 0;
    }
    enum { CHUNK=256 };
    // Fixed scratch on the render thread; use complete float4 streams,
    // like the validated GXP runtime fixture. Never change blend or scissor.
    static GLfloat vertices[CHUNK][12];
    glUseProgram(program);
    // GL gives column-major matrices, while this native GXP's VDP sequence
    // reads consecutive ROW vectors. vitaGL's transpose flag performs that
    // conversion before copying the four float4 rows into the GXM uniforms.
    glUniformMatrix4fv(wvp,1,GL_TRUE,matrix);
    glUniformMatrix4fv(uv,1,GL_TRUE,tex_mat);
    glUniform1f(point,1.f);glUniform1i(atlas,0);
    for(GLuint i=0;i<3;i++)glEnableVertexAttribArray(i);
    // The existing cc_widgets API always enters with buffer 0; this path
    // uses client arrays too. Each chunk draws only that chunk's quads.
    for(int base=0;base<count;base+=CHUNK){
        int chunk=count-base;
        if(chunk>CHUNK)chunk=CHUNK;
        for(int i=0;i<chunk;i++){
            const float *p=xyuv+4*(base+i);
            const unsigned char *c=rgba+4*(base+i);
            GLfloat *out=vertices[i];
            out[0]=p[0];out[1]=p[1];out[2]=0;out[3]=1;
            out[4]=p[2];out[5]=p[3];out[6]=0;out[7]=0;
            for(int j=0;j<4;j++)out[8+j]=c[j]*(1.f/255.f);
        }
        for(GLuint i=0;i<3;i++)glVertexAttribPointer(i,4,GL_FLOAT,GL_FALSE,sizeof(vertices[0]),&vertices[0][i*4]);
        // Preserve the pinned vitaGL GL_QUADS triangulation (0,1,3 and 1,2,3).
        // Using the other diagonal changes interpolation of arbitrary vertex tints.
        glDrawArrays(GL_QUADS,0,chunk);
    }
    for(GLuint i=0;i<3;i++)glDisableVertexAttribArray(i);
    glUseProgram(0);
    if(glGetError()!=GL_NO_ERROR){
        glDeleteProgram(program);program=0;
        if(log_status)log_status("Open NGUI: draw error; next batch will use stock path");
    }else ++batches;
    return 1;
}
unsigned cc_open_ngui_batches(void){return batches;}
