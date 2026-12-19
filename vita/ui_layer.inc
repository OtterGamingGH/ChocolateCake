// One shared transparent layer for settled NGUI panels. Use the same
// orientation as the map render target. The Vita never reads it back.
static GLuint ui_fb,ui_tex;
static int ui_capturing,ui_valid,ui_unavailable;
static unsigned ui_builds,ui_replays;
static void ui_blend(void){
    if(ui_capturing)glBlendFuncSeparate(GL_SRC_ALPHA,GL_ONE_MINUS_SRC_ALPHA,GL_ONE,GL_ONE_MINUS_SRC_ALPHA);
    else glBlendFunc(GL_SRC_ALPHA,GL_ONE_MINUS_SRC_ALPHA);
}
static int ui_composite(void){
    static const float uv[]={0,0,0,1,960,0,1,1,960,544,1,0,0,544,0,0};
    glEnable(GL_BLEND);
    glBlendFunc(GL_ONE,GL_ONE_MINUS_SRC_ALPHA);
    glBindTexture(GL_TEXTURE_2D,ui_tex);
    glColor4ub(255,255,255,255);
    textured_quad(uv);
    ui_blend();
    return 1;
}
int cc_ui_layer(int op){
    if(ui_unavailable)return 0;
    if(op==0){
        ui_valid=0;
        return 0;
    }
    if(op==2){
        if(!ui_valid||ui_capturing)return 0;
        ++ui_replays;
        if(ui_replays==1||!(ui_replays%600)){
            char msg[88];snprintf(msg,sizeof msg,"NGUI retained layers built=%u reused=%u",ui_builds,ui_replays);cc_status(msg);
        }
        return ui_composite();
    }
    if(op==3){
        if(!ui_capturing)return 0;
        glBindFramebuffer(GL_FRAMEBUFFER,0);
        ui_capturing=0;
        ui_valid=1;
        ++ui_builds;
        return ui_composite();
    }
    if(op!=1||ui_capturing)return 0;
    ui_valid=0;
    if(!ui_fb){
#ifndef __vita__
        if(getenv("CC_DIRECT_UI")){ui_unavailable=1;return 0;}
#endif
        glGenTextures(1,&ui_tex);
        glBindTexture(GL_TEXTURE_2D,ui_tex);
        glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_MIN_FILTER,GL_NEAREST);
        glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_MAG_FILTER,GL_NEAREST);
        glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_WRAP_S,GL_CLAMP_TO_EDGE);
        glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_WRAP_T,GL_CLAMP_TO_EDGE);
        glTexImage2D(GL_TEXTURE_2D,0,GL_RGBA,960,544,0,GL_RGBA,GL_UNSIGNED_BYTE,NULL);
        glGenFramebuffers(1,&ui_fb);glBindFramebuffer(GL_FRAMEBUFFER,ui_fb);
        glFramebufferTexture2D(GL_FRAMEBUFFER,GL_COLOR_ATTACHMENT0,GL_TEXTURE_2D,ui_tex,0);
        if(!ui_fb||!ui_tex||glCheckFramebufferStatus(GL_FRAMEBUFFER)!=GL_FRAMEBUFFER_COMPLETE||glGetError()!=GL_NO_ERROR){
            glBindFramebuffer(GL_FRAMEBUFFER,0);
            if(ui_fb)glDeleteFramebuffers(1,&ui_fb);
            if(ui_tex)glDeleteTextures(1,&ui_tex);
            ui_unavailable=1;
            cc_status("NGUI layer unavailable, using direct drawing");return 0;
        }
    }else glBindFramebuffer(GL_FRAMEBUFFER,ui_fb);
    ui_capturing=1;
    glDisable(GL_DEPTH_TEST);glEnable(GL_BLEND);ui_blend();
    glClearColor(0,0,0,0);glClear(GL_COLOR_BUFFER_BIT);
    return 1;
}
