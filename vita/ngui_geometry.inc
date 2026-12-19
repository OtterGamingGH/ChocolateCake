// Retain only byte-identical NGUI batches. A texture is still bound for every
// submission, and draw order/alpha state never participate in cache reordering.
// A new payload draws from client memory first; only repeated data earns a VBO.
enum { CC_NGUI_GEOMETRY_SLOTS=16, CC_NGUI_GEOMETRY_BYTES=8192 };
struct cc_ngui_geometry {
    unsigned char shadow[CC_NGUI_GEOMETRY_BYTES];
    uint64_t used;
    int texture,count;
    GLuint vbo;
};
static struct cc_ngui_geometry ngui_geometry[CC_NGUI_GEOMETRY_SLOTS];
static uint64_t ngui_geometry_clock;
static int ngui_geometry_disabled;

static GLuint cc_ngui_geometry_lookup(int texture,int count,const float *xyuv,
                                      const unsigned char *rgba){
    if(ngui_geometry_disabled || !texture || count<16 ||
       (size_t)count>CC_NGUI_GEOMETRY_BYTES/(4*(sizeof(float)+1)) || count%4!=0)return 0;
    const size_t coords=(size_t)count*4*sizeof(float),colors=(size_t)count*4;
    struct cc_ngui_geometry *free_slot=NULL,*cold=NULL,*old=NULL;
    const uint64_t now=++ngui_geometry_clock;
    for(unsigned i=0;i<CC_NGUI_GEOMETRY_SLOTS;i++){
        struct cc_ngui_geometry *slot=ngui_geometry+i;
        if(!slot->count){free_slot=slot;continue;}
        if(slot->texture==texture && slot->count==count &&
           !memcmp(slot->shadow,xyuv,coords) &&
           !memcmp(slot->shadow+coords,rgba,colors)){
            slot->used=now;
            if(!slot->vbo){
                GLuint vbo=0;
                glGenBuffers(1,&vbo);
                if(vbo){
                    glBindBuffer(GL_ARRAY_BUFFER,vbo);
                    glBufferData(GL_ARRAY_BUFFER,coords+colors,slot->shadow,GL_STATIC_DRAW);
                    GLenum result=glGetError();
                    glBindBuffer(GL_ARRAY_BUFFER,0);
                    if(result==GL_NO_ERROR){
                        slot->vbo=vbo;
                        cc_profile_ngui_upload();
                        return vbo;
                    }
                    glDeleteBuffers(1,&vbo);
                }
                // Cache creation is optional; do not retry an unsupported or
                // out-of-memory backend on every draw. Keep the existing path.
                ngui_geometry_disabled=1;
                return 0;
            }
            return slot->vbo;
        }
        if(!slot->vbo && (!cold || slot->used<cold->used))cold=slot;
        if(!old || slot->used<old->used)old=slot;
    }
    struct cc_ngui_geometry *slot=free_slot?free_slot:cold?cold:old;
    if(slot->vbo){glDeleteBuffers(1,&slot->vbo);slot->vbo=0;}
    slot->texture=texture;
    slot->count=count;
    slot->used=now;
    memcpy(slot->shadow,xyuv,coords);
    memcpy(slot->shadow+coords,rgba,colors);
    return 0;
}

static void cc_ngui_geometry_draw(GLuint geometry,int count,const float *xyuv,
                                  const unsigned char *rgba){
    glEnableClientState(GL_COLOR_ARRAY);
    if(geometry){
        glBindBuffer(GL_ARRAY_BUFFER,geometry);
        glVertexPointer(2,GL_FLOAT,16,NULL);
        glTexCoordPointer(2,GL_FLOAT,16,(const void *)(uintptr_t)(2*sizeof(float)));
        glColorPointer(4,GL_UNSIGNED_BYTE,0,(const void *)(uintptr_t)((size_t)count*4*sizeof(float)));
    }else{
        glVertexPointer(2,GL_FLOAT,16,xyuv);
        glTexCoordPointer(2,GL_FLOAT,16,xyuv+2);
        glColorPointer(4,GL_UNSIGNED_BYTE,0,rgba);
    }
    glDrawArrays(GL_QUADS,0,count);
    glDisableClientState(GL_COLOR_ARRAY);
    if(geometry)glBindBuffer(GL_ARRAY_BUFFER,0);
}
