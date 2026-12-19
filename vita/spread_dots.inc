// Authored runtime for the optional, locally generated CCD2 companion.
static GLuint germ_sheet;
static float germ_scale,germ_min,germ_max;
static void load_spread_dots(void){
    if(germ_sheet)return;
    FILE *f=fopen("app0:/media/spread-dots.bin","rb");
    if(!f)f=fopen(CC_MEDIA "/spread-dots.bin","rb");
    if(!f)return;
    char magic[4];
    float scale[3];
    size_t size=128u*64u*4u;
    unsigned char *p=malloc(size);
    if(p && fread(magic,4,1,f)==1 && !memcmp(magic,"CCD2",4) &&
        fread(scale,sizeof(scale),1,f)==1 &&
        scale[0]>=1.f && scale[0]<=200.f && scale[1]>0.f &&
        scale[2]>=scale[1] && scale[2]<=1.f &&
        fseek(f,16+256*4,SEEK_SET)==0 && fread(p,1,size,f)==size &&
        fseek(f,0,SEEK_END)==0 && ftell(f)==34000){
        glGenTextures(1,&germ_sheet);
        if(germ_sheet){
            upload(germ_sheet,128,64,p,GL_CLAMP_TO_EDGE);
            germ_scale=scale[0];germ_min=scale[1];germ_max=scale[2];
            cc_status("Loaded original map germ stamps.");
        }
    }
    free(p);fclose(f);
}

struct germ_vertex { float x,y,u,v; unsigned char rgba[4]; };
static struct germ_vertex germ_vertices[4*CC_SPREAD_DOT_LIMIT];

static void draw_spread_dots(const int16_t *markers,int count,const uint32_t *colors){
    if(!germ_sheet || !colors || !markers || count<=0)return;
    unsigned n=0;
    for(int i=0;i<count && n<CC_SPREAD_DOT_LIMIT;i++){
        unsigned code=(unsigned)(uint16_t)markers[3*i+2];
        if((code&0xfe00u)!=0x4000u)continue;
        unsigned px=(uint16_t)markers[3*i],py=(uint16_t)markers[3*i+1];
        float x=(px&8191u)/8.f,y=(py&4095u)/8.f;
        unsigned country=(px>>13)|((py>>12)<<3);
        if(x>=920 || y>=365 || country>=112)continue;
        unsigned tint=code&15u, tile=(code>>8)&1u;
        // The original has a separate dead texture only in multiplayer
        // or Cure. These stamps cover neither; Classic still grades its
        // living texture and terrain tint. The route stamp uses tint 15.
        if(tint==14u && tile)continue;
        uint32_t rgba=colors[240+tint];
        if(country){
            uint32_t light=colors[128+country], mixed=0;
            for(unsigned shift=0;shift<32;shift+=8)
                mixed|=((((rgba>>shift)&255)*((light>>shift)&255)+127)/255)<<shift;
            rgba=mixed;
        }
        if(!(rgba>>24))continue;
        float size=tint==15?.11f:germ_min+(germ_max-germ_min)*((code>>4)&15u)/15.f;
        float r=.5f*germ_scale*size;
        for(int j=0;j<4;j++){
            unsigned right=j==1||j==2,bottom=j>=2;
            struct germ_vertex *v=&germ_vertices[4*n+j];
            v->x=20+x+(right?r:-r);v->y=114+y+(bottom?r:-r);
            v->u=(64*tile+.5f+63*right)/128.f;v->v=(.5f+63*bottom)/64.f;
            for(unsigned k=0;k<4;k++)v->rgba[k]=(unsigned char)(rgba>>(8*k));
        }
        n++;
    }
    if(!n)return;
    glBindTexture(GL_TEXTURE_2D,germ_sheet);
    glEnableClientState(GL_COLOR_ARRAY);
    glVertexPointer(2,GL_FLOAT,sizeof(*germ_vertices),&germ_vertices[0].x);
    glTexCoordPointer(2,GL_FLOAT,sizeof(*germ_vertices),&germ_vertices[0].u);
    glColorPointer(4,GL_UNSIGNED_BYTE,sizeof(*germ_vertices),germ_vertices[0].rgba);
    cc_profile_draw();glDrawArrays(GL_QUADS,0,4*n);
    glDisableClientState(GL_COLOR_ARRAY);
    glColor4ub(255,255,255,255);
}
