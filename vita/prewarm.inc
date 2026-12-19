// The shipped vitaGL creates GXP programs lazily from fixed-function masks.
// Submit each mask against a 1px scissor before the first interactive frame.
// Do not swap: pic0 remains on the front buffer while cold programs compile.
// Bindings and program cache paths are owned by the linked vitaGL revision.
void cc_prepare_programs(void){
    static int done;
    if(done)return;
    done=1;
    static const unsigned char white[16]={255,255,255,255,255,255,255,255,255,255,255,255,255,255,255,255};
    static const float n[]={0,0,1,0,0,1,0,0,1,0,0,1};
    GLuint tiny;
    glGenTextures(1,&tiny);upload(tiny,2,2,white,GL_CLAMP_TO_EDGE);
    glEnable(GL_SCISSOR_TEST);glScissor(0,0,1,1);
    glDisable(GL_BLEND);quad();
    glEnableClientState(GL_COLOR_ARRAY);glColorPointer(4,GL_UNSIGNED_BYTE,0,white);
    quad(); // lit-on-CPU specimen
    glEnable(GL_BLEND);
    glBlendFunc(GL_SRC_ALPHA,GL_ONE_MINUS_SRC_ALPHA);quad();
    glBlendFuncSeparate(GL_SRC_ALPHA,GL_ONE_MINUS_SRC_ALPHA,GL_ONE,GL_ONE_MINUS_SRC_ALPHA);quad();
    glBlendFunc(GL_ONE,GL_ONE_MINUS_SRC_ALPHA);quad();
    glDisableClientState(GL_COLOR_ARRAY);quad();
    glBlendFunc(GL_SRC_ALPHA,GL_ONE_MINUS_SRC_ALPHA);
    solid_start();solid_rect(0,0,2,2);solid_end();
    glDisable(GL_BLEND);glEnable(GL_LIGHTING);glEnable(GL_LIGHT0);
    glEnable(GL_COLOR_MATERIAL);glEnableClientState(GL_NORMAL_ARRAY);
    glNormalPointer(GL_FLOAT,0,n);quad();
    glDisableClientState(GL_NORMAL_ARRAY);glDisable(GL_COLOR_MATERIAL);
    glDisable(GL_LIGHT0);glDisable(GL_LIGHTING);glEnable(GL_BLEND);
    glDisable(GL_SCISSOR_TEST);glDeleteTextures(1,&tiny);
    cc_status(glGetError()==GL_NO_ERROR?"Shader warmup submitted: NGUI, layer, model, map":"Shader warmup GL error");
}
