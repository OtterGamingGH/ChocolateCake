// Original dynamic font pages are RGBA arrays with grayscale RGB and
// independent alpha. Compact only pages we can prove meet that invariant.
// OpenGL levels and linear filtering see the same (L,L,L,A) texels, including
// the padding outside each glyph. No UV, draw, blend, or shader changes.
enum { CC_NGUI_LA_EDGE=256 };
#ifdef __vita__
#define CC_NGUI_LA_INTERNAL GL_LUMINANCE_ALPHA // pinned vitaGL A8L8 / GRRR
#else
#define CC_NGUI_LA_INTERNAL GL_LUMINANCE8_ALPHA8
#endif
static int cc_widget_la_enabled=
#if !defined(__vita__)
    1
#elif defined(CC_NGUI_LOSSLESS_LA)
    CC_NGUI_LOSSLESS_LA
#else
    0
#endif
    ;
static unsigned char *cc_widget_la_pixels;

static int cc_widget_pack_la(const unsigned char *pixels,int w,int h){
    if(w!=CC_NGUI_LA_EDGE || h!=CC_NGUI_LA_EDGE)return 0;
    const unsigned count=CC_NGUI_LA_EDGE*CC_NGUI_LA_EDGE;
    if(!cc_widget_la_pixels)cc_widget_la_pixels=malloc(count*2);
    if(!cc_widget_la_pixels)return 0;
    for(unsigned i=0;i<count;i++,pixels+=4){
        if(pixels[0]!=pixels[1] || pixels[1]!=pixels[2])return 0;
        cc_widget_la_pixels[2*i]=pixels[0];
        cc_widget_la_pixels[2*i+1]=pixels[3];
    }
    return 1;
}

static int cc_widget_backed_la(void){
#ifdef __vita__
    if(!vglGetTexDataPointer(GL_TEXTURE_2D))return 0;
    const SceGxmTexture *texture=vglGetGxmTexture(GL_TEXTURE_2D);
    return texture && sceGxmTextureGetFormat(texture)==SCE_GXM_TEXTURE_FORMAT_A8L8;
#else
    GLint width=0,luminance=0,alpha=0;
    glGetTexLevelParameteriv(GL_TEXTURE_2D,0,GL_TEXTURE_WIDTH,&width);
    glGetTexLevelParameteriv(GL_TEXTURE_2D,0,GL_TEXTURE_LUMINANCE_SIZE,&luminance);
    glGetTexLevelParameteriv(GL_TEXTURE_2D,0,GL_TEXTURE_ALPHA_SIZE,&alpha);
    return width==CC_NGUI_LA_EDGE && luminance==8 && alpha==8;
#endif
}
