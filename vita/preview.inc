// Tangent-space render of the original DiseaseCamera front meshes.
typedef struct {float x,y,z,nx,ny,nz,u,v,tx,ty,tz,tw;} specimen_vertex;
typedef struct {float x,y,z,u,v;unsigned char rgba[4];} shaded_vertex;
// The CPU renderer runs on Vita and the external Linux probe. Retain the
// current and previous assets, not frames: rotation, tint and geometry math
// still run normally every draw. At most two 1 MiB reliefs remain live.
#if defined(__vita__) || defined(CC_EXTERNAL_DATA)
#define CC_PREVIEW_CPU
enum { PREVIEW_SLOTS=2 };
#else
enum { PREVIEW_SLOTS=1 };
#endif
typedef struct {
    int key;
    float mat[14];
    unsigned n,count;
    specimen_vertex *input;
    unsigned short *indices;
    GLuint relief;
} specimen_asset;
static specimen_asset specimen_cache[PREVIEW_SLOTS];
static unsigned specimen_slot;
#define specimen (specimen_cache[specimen_slot])
static shaded_vertex specimen_view[16384];
#ifndef CC_PREVIEW_CPU
#include "specimen_shader.inc"
#endif
// Bake the tangent-space texture into the rotating mesh once per selection.
// Reuse tx for local surface detail once the tangent has been consumed.
static void sample_normals(specimen_asset *asset,int key,const unsigned char *map){
    const float strength=(key==11?.34f:.66f)/127.5f;
    for(unsigned i=0;i<asset->n;i++){
        specimen_vertex *p=asset->input+i;
        // Bilinear sample at texel centers with the material's repeat wrap.
        float x=p->u*512-.5f,y=p->v*512-.5f;
        int ix=(int)floorf(x),iy=(int)floorf(y);
        float fx=x-ix,fy=y-iy,tex[3];
        int row0=(iy&511)*512,row1=((iy+1)&511)*512,x0=ix&511,x1=(ix+1)&511;
        for(int j=0;j<3;j++){
            float a=map[3*(row0+x0)+j],b=map[3*(row0+x1)+j];
            float c=map[3*(row1+x0)+j],d=map[3*(row1+x1)+j];
            tex[j]=(1-fy)*(a+(b-a)*fx)+fy*(c+(d-c)*fx);
        }
        float a=(tex[0]-127.5f)*strength,b=(tex[1]-127.5f)*strength*p->tw;
        float z=sqrtf(fmaxf(.01f,1.f-a*a-b*b));
        float nx=z*p->nx+a*p->tx+b*(p->ny*p->tz-p->nz*p->ty);
        float ny=z*p->ny+a*p->ty+b*(p->nz*p->tx-p->nx*p->tz);
        float nz=z*p->nz+a*p->tz+b*(p->nx*p->ty-p->ny*p->tx);
        float inv=1.f/sqrtf(fmaxf(.0001f,nx*nx+ny*ny+nz*nz));
        p->nx=nx*inv;p->ny=ny*inv;p->nz=nz*inv;
        p->tx=key>=11?.5f+tex[2]/255.f:1.f;
    }
}

static void specimen_drop(specimen_asset *asset){
    if(asset->relief)glDeleteTextures(1,&asset->relief);
    free(asset->input);free(asset->indices);memset(asset,0,sizeof(*asset));
}

static int specimen_has_relief(void){
#ifdef __vita__
    return vglGetTexDataPointer(GL_TEXTURE_2D)!=NULL;
#else
    GLint width=0,height=0;
    glGetTexLevelParameteriv(GL_TEXTURE_2D,0,GL_TEXTURE_WIDTH,&width);
    glGetTexLevelParameteriv(GL_TEXTURE_2D,0,GL_TEXTURE_HEIGHT,&height);
    return width==512 && height==512;
#endif
}

// Return -1 for allocation pressure and zero for bad or absent data.
// Do not publish a slot until all bytes and texture backing are verified.
static int specimen_read(specimen_asset *asset,int key){
    char path[80];
    snprintf(path,sizeof(path),CC_FRONTEND "/preview%d.bin",key);
    FILE *f=fopen(path,"rb");
    if(!f)return 0;
    int result=0;
    unsigned char *tex=NULL;
    if(fread(&asset->n,4,1,f)!=1 || fread(&asset->count,4,1,f)!=1 ||
       !asset->n || asset->n>16384 || !asset->count || asset->count>96000 || asset->count%3)goto done;
    asset->input=malloc(sizeof(specimen_vertex)*asset->n);
    asset->indices=malloc(sizeof(unsigned short)*asset->count);
    tex=malloc(512*512*4);
    if(!tex||!asset->input||!asset->indices){result=-1;goto done;}
    if(fread(asset->input,sizeof(specimen_vertex),asset->n,f)!=asset->n ||
       fread(asset->indices,sizeof(unsigned short),asset->count,f)!=asset->count ||
       fread(tex,1,512*512,f)!=512*512)goto done;
    for(unsigned i=0;i<asset->count;i++)if(asset->indices[i]>=asset->n)goto done;
    for(int i=512*512-1;i>=0;i--){
        unsigned char l=tex[i];tex[4*i]=tex[4*i+1]=tex[4*i+2]=l;tex[4*i+3]=255;
    }
    glGenTextures(1,&asset->relief);
    if(!asset->relief){result=-1;goto done;}
    upload(asset->relief,512,512,tex,GL_REPEAT);
    if(!specimen_has_relief()){result=-1;goto done;}
    if(fread(tex,3,512*512,f)!=512*512 || fread(asset->mat,4,14,f)!=14)goto done;
#ifndef CC_PREVIEW_CPU
    init_specimen_shader();
    if(specimen_program){
        for(int i=512*512-1;i>=0;i--){
            memmove(tex+i*4,tex+i*3,3);tex[i*4+3]=255;
        }
        if(!normal_tex)glGenTextures(1,&normal_tex);
        upload(normal_tex,512,512,tex,GL_REPEAT);
    }else
#endif
    sample_normals(asset,key,tex);
    asset->key=key;
    result=1;
done:
    free(tex);fclose(f);
    if(result!=1)specimen_drop(asset);
    return result;
}

static int specimen_load(int key){
    if(specimen.relief && specimen.key==key)return 1;
    const unsigned next=(specimen_slot+1)%PREVIEW_SLOTS;
    specimen_asset *asset=&specimen_cache[next];
    if(!asset->relief || asset->key!=key){
        specimen_drop(asset);
        int result=specimen_read(asset,key);
        if(result<0 && next!=specimen_slot && specimen.relief){
            // Preserve a path forward on tight devices: drop the old
            // selection and retry with a one-entry working set.
            specimen_drop(&specimen);
            result=specimen_read(asset,key);
        }
        if(result!=1)return 0;
        char message[144];
        snprintf(message,sizeof(message),"Preview model=%d material=%s vertices=%u triangles=%u rim=%.3f spec=%.2f",key,
            key==11?"Crystal":"Rim Bumpmapped",asset->n,asset->count/3,asset->mat[9],asset->mat[13]);
        cc_status(message);
    }
    specimen_slot=next;
    for(unsigned i=0;i<specimen.n;i++){
        specimen_view[i].u=specimen.input[i].u;
        specimen_view[i].v=specimen.input[i].v;
    }
    return 1;
}
static void specimen_draw(int k,float cx,float cy,float radius,float phase,float light,int blue){
    float angle=phase+cc_time*.29f;
    if(k==3 || k==4)angle=.18f*sinf(angle)+(k==4?1.57f:0);
    float c=cosf(angle),s=sinf(angle),a=(k==0?.93f:k==3?-.46f:.38f)+.14f*sinf(.6f*cc_time+phase);
    float u=cosf(a),v=sinf(a);
#ifndef CC_PREVIEW_CPU
    if(specimen_program){draw_lit(k,blue,cx,cy,radius,light,c,s,u,v);return;}
#endif
    glEnableClientState(GL_COLOR_ARRAY);
    const float *m=specimen.mat;
    const float edge[3]={blue?.56f:m[6],blue?.90f:m[7],blue?1.f:m[8]};
    // A small table avoids thousands of calls to powf per frame.
    static int lookup_key=-1;
    static float rim_curve[257],spec_curve[257];
    if(lookup_key!=k){
        for(int i=0;i<=256;i++){
            rim_curve[i]=powf(i/256.f,fmaxf(.5f,m[9]));
            spec_curve[i]=powf(i/256.f,fmaxf(1.f,m[13]));
        }
        lookup_key=k;
    }
    for(unsigned i=0;i<specimen.n;i++){
        specimen_vertex p=specimen.input[i];
        shaded_vertex *q=specimen_view+i;
        if(k==3)p.y+=.21f*sinf(p.x*5+cc_time);
        float x=p.x*c+p.z*s,z=p.z*c-p.x*s;
        q->x=cx+radius*(x*u-p.y*v);
        q->y=cy-radius*(p.y*u+x*v);
        q->z=z*radius;
        float rx=p.nx*c+p.nz*s,nz=p.nz*c-p.nx*s;
        float nx=rx*u-p.ny*v,ny=p.ny*u+rx*v;
        float diffuse=(.16f+.58f*fmaxf(0,-.489f*nx+.659f*ny+.759f*nz))*p.tx;
        float rim=rim_curve[(int)(256.f*(1.f-fminf(1.f,fabsf(nz))))]*.74f;
        float h=fmaxf(0.f,-.268f*nx+.360f*ny+.894f*nz);
        h=spec_curve[(int)(256.f*fminf(1.f,h))];
        for(int j=0;j<3;j++){
            float channel=.29f*m[j+3]+light*(m[j]*diffuse+edge[j]*rim)+m[j+10]*h;
            q->rgba[j]=(unsigned char)(255*fminf(1.f,fmaxf(0.f,channel)));
        }
        q->rgba[3]=255;
    }
    glVertexPointer(3,GL_FLOAT,sizeof(shaded_vertex),&specimen_view[0].x);
    glTexCoordPointer(2,GL_FLOAT,sizeof(shaded_vertex),&specimen_view[0].u);
    glColorPointer(4,GL_UNSIGNED_BYTE,sizeof(shaded_vertex),specimen_view[0].rgba);
    cc_profile_draw();glDrawElements(GL_TRIANGLES,specimen.count,GL_UNSIGNED_SHORT,specimen.indices);
}
static void specimen_panel(int k,int blue,int overview){
    static GLuint lens[2];
    if(!lens[blue]){
        unsigned char *rgba=malloc(960*544*4);
        FILE *f=fopen(blue?CC_FRONTEND "/scope1.rgba":CC_FRONTEND "/scope0.rgba","rb");
        if(f && rgba && fread(rgba,960*544*4,1,f)==1){
            glGenTextures(1,&lens[blue]);upload(lens[blue],960,544,rgba,GL_CLAMP_TO_EDGE);
        }
        if(f)fclose(f);
        free(rgba);
    }
    if(!overview)glClearColor(.08f,.01f,.025f,1);
    glClear(GL_DEPTH_BUFFER_BIT|(overview?0:GL_COLOR_BUFFER_BIT));
    if(overview){glEnable(GL_SCISSOR_TEST);glScissor(18,150,606,285);}
    glDisable(GL_BLEND);
    if(lens[blue]){
        const float coords[]={0,0,0,0,960,0,1,0,960,544,1,1,0,544,0,1};
        // Preserve the microscope aspect ratio, cropping just the top and bottom.
        const float window[]={18,108,0,.085f,624,108,1,.085f,624,394,1,.915f,18,394,0,.915f};
        const float *uv=overview?window:coords;
        glBindTexture(GL_TEXTURE_2D,lens[blue]);
        glColor4ub(255,255,255,255);
        glVertexPointer(2,GL_FLOAT,16,uv);glTexCoordPointer(2,GL_FLOAT,16,uv+2);
        cc_profile_draw();glDrawArrays(GL_QUADS,0,4);
    }
    if(specimen_load(k)){
        glBindTexture(GL_TEXTURE_2D,specimen.relief);
        glEnable(GL_DEPTH_TEST);glDepthFunc(GL_LEQUAL);
        specimen_draw(k,overview?321:480,overview?251:272,(overview?.74f:1.f)*(k==2?140:125),.36f,k<7?.56f:.86f,blue);
        glDisable(GL_DEPTH_TEST);glDisableClientState(GL_COLOR_ARRAY);
        glEnableClientState(GL_VERTEX_ARRAY);glEnableClientState(GL_TEXTURE_COORD_ARRAY);

    }
    glColor4ub(255,255,255,255);glEnable(GL_BLEND);
    if(overview)glDisable(GL_SCISSOR_TEST);
}
void cc_specimen(int k,int blue){specimen_panel(k,blue,0);}
void cc_overview(int k,int blue){
    if(k>=0 && k<=12)specimen_panel(k,blue,1);
}
