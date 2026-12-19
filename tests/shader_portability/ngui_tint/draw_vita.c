#include <psp2/gxm.h>
#include <psp2/io/stat.h>
#include <psp2/kernel/processmgr.h>
#include <stdio.h>
#include <vitaGL.h>
#include "pair.inc"

static FILE *status;
static void record(const char *text) { fprintf(status,"%s\n",text); fflush(status); }

static int test(void) {
    vglInitWithCustomSizes(4<<20,960,544,16<<20,48<<20,2<<20,0,SCE_GXM_MULTISAMPLE_NONE);
    GLuint program=glCreateProgram();
    const void *binaries[]={cc_vertex_gxp,cc_fragment_gxp};
    const GLsizei sizes[]={sizeof(cc_vertex_gxp),sizeof(cc_fragment_gxp)};
    const GLenum types[]={GL_VERTEX_SHADER,GL_FRAGMENT_SHADER};
    if(!program)return 2;
    for(unsigned i=0;i<2;++i){
        if(sceGxmProgramCheck((const SceGxmProgram*)binaries[i])<0)return 3;
        GLuint shader=glCreateShader(types[i]);
        if(!shader)return 4;
        vglShaderGxpBinary(1,&shader,binaries[i],sizes[i]);
        GLint good=0; glGetShaderiv(shader,GL_COMPILE_STATUS,&good);
        if(!good)return 5;
        glAttachShader(program,shader);
    }
    const char *attrs[]={"Nposition","Otexcoord0","Pcolor"};
    for(GLuint i=0;i<3;i++)glBindAttribLocation(program,i,attrs[i]);
    glLinkProgram(program);
    GLint linked=0; glGetProgramiv(program,GL_LINK_STATUS,&linked);
    if(!linked)return 6;
    for(GLuint i=0;i<3;i++)if(glGetAttribLocation(program,attrs[i])!=(GLint)i)return 7;
    GLint wvp=glGetUniformLocation(program,"Jwvp");
    GLint uv=glGetUniformLocation(program,"Ktexmat");
    GLint point=glGetUniformLocation(program,"Mpoint_size");
    GLint atlas=glGetUniformLocation(program,"tex");
    if(wvp<0 || uv<0 || point<0 || atlas<0)return 8;
    record("GXM pair linked with expected attributes and uniforms");
    static const GLfloat wvp_mat[]={.75f,0,0,0, 0,.8f,0,0, 0,0,1,0, 0,0,0,1};
    static const GLfloat uv_mat[]={-1,0,0,0, 0,1,0,0, 0,0,1,0, 1,0,0,1};
    static const GLfloat verts[4][12]={
        {-1,-1,0,1, 0,0,27,-2, 1,0,0,.2f},
        {1,-1,0,1, 1,0,-13,7, 0,1,0,.45f},
        {1,1,0,1, 1,1,6,5, 0,0,1,.75f},
        {-1,1,0,1, 0,1,-1,2, 1,1,1,1}};
    static const unsigned char rgba[]={230,180,210,220, 100,200,40,120, 55,22,113,220, 255,125,155,200};
    GLuint texture=0; glGenTextures(1,&texture); glActiveTexture(GL_TEXTURE0);
    glBindTexture(GL_TEXTURE_2D,texture);
    glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_MIN_FILTER,GL_NEAREST);
    glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_MAG_FILTER,GL_NEAREST);
    glTexImage2D(GL_TEXTURE_2D,0,GL_RGBA,2,2,0,GL_RGBA,GL_UNSIGNED_BYTE,rgba);
    glDisable(GL_CULL_FACE);glDisable(GL_DEPTH_TEST);
    glViewport(0,0,960,544);
    glClearColor(.15f,.09f,.23f,1);glClear(GL_COLOR_BUFFER_BIT);
    glEnable(GL_BLEND);glBlendFunc(GL_SRC_ALPHA,GL_ONE_MINUS_SRC_ALPHA);
    glUseProgram(program);
    glUniformMatrix4fv(wvp,1,GL_FALSE,wvp_mat);
    glUniformMatrix4fv(uv,1,GL_FALSE,uv_mat);
    glUniform1f(point,1);glUniform1i(atlas,0);
    for(GLuint i=0;i<3;i++){
        glEnableVertexAttribArray(i);
        glVertexAttribPointer(i,4,GL_FLOAT,GL_FALSE,sizeof(verts[0]),&verts[0][i*4]);
    }
    glDrawArrays(GL_TRIANGLE_FAN,0,4);
    if(glGetError()!=GL_NO_ERROR)return 9;
    record("Textured vertex-tint draw dispatched");
    vglSwapBuffers(GL_FALSE);
    return glGetError()==GL_NO_ERROR ? 0 : 10;
}
int main(void) {
    sceIoMkdir("ux0:data/cc-open-launch-fixture",0777);
    status=fopen("ux0:data/cc-open-launch-fixture/run.log","w");
    if(!status){sceKernelExitProcess(1);return 1;}
    int rc=test();
    if(rc==0)record("CC_OPEN_NGUI_RUNTIME_PASS");
    else { fprintf(status,"CC_OPEN_NGUI_RUNTIME_FAIL %d\n",rc); fflush(status); }
    fclose(status);
    sceKernelExitProcess(rc);return rc;
}
