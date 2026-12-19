#include "cc_paths.h"
#include "graphics.h"
#include "profile.h"
#include "platform.h"
#include "terrain_light.h"
#ifdef __vita__
#include <vitaGL.h>
#else
#define GL_GLEXT_PROTOTYPES
#include <GL/gl.h>
#define glOrthof glOrtho
#endif
#ifdef CC_OPEN_LAUNCH_SHADER
#include "open_launch_draw.h"
#endif
#ifdef CC_OPEN_NGUI_SHADER
#include "open_ngui.h"
#endif
#ifdef CC_OPEN_TERRAIN_SHADER
#include "open_terrain.h"
#endif
#ifdef CC_OPEN_SOLID_SHADER
#include "open_solid_draw.h"
#endif
#include <stdlib.h>
#include <math.h>
#include <stdio.h>
#include <string.h>
#include <zlib.h>

struct batch { unsigned texture,country,count; GLuint buffer;
#ifdef __vita__
    float *face_light;
#endif
#ifdef CC_OPEN_TERRAIN_SHADER
    struct cc_open_land land;
#endif
};
static struct batch *batches;
#ifdef __vita__
static float *land_color_scratch;
static unsigned land_color_capacity;
static int land_cpu_light=1;
#endif
static GLuint *materials,canvas,widget,title;
static int texture_id,texture_revision;
struct cached_texture {
    int id,revision; unsigned bytes,used; GLuint name;
    unsigned char la;
};
static struct cached_texture cache[128];
static unsigned clock_tick,cache_bytes;
static unsigned batch_count,terrain_color_count;
static const float screen_quad[]={0,0,0,0,960,0,1,0,960,544,1,1,0,544,0,1};

static void upload_format(GLuint name,unsigned w,unsigned h,const void *pixels,int wrap,
                          GLenum internal,GLenum format,unsigned bytes){
    glBindTexture(GL_TEXTURE_2D,name);
    glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_WRAP_S,wrap);
    glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_WRAP_T,wrap);
    glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_MAG_FILTER,GL_LINEAR);
    glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_MIN_FILTER,GL_LINEAR);
    cc_profile_upload(bytes);
    glTexImage2D(GL_TEXTURE_2D,0,internal,w,h,0,format,GL_UNSIGNED_BYTE,pixels);
}
static void upload(GLuint name,unsigned w,unsigned h,const void *pixels,int wrap){
    upload_format(name,w,h,pixels,wrap,GL_RGBA,GL_RGBA,w*h*4);
}

void cc_graphics_start(void){
#ifdef __vita__
    vglInitWithCustomSizes(4<<20,960,544,16<<20,48<<20,2<<20,0,SCE_GXM_MULTISAMPLE_NONE);
#endif
    glViewport(0,0,960,544);
    glMatrixMode(GL_PROJECTION);
    glLoadIdentity();
    glOrthof(0,960,544,0,-8192,8192);
    glMatrixMode(GL_MODELVIEW);
    glLoadIdentity();
    glDisable(GL_CULL_FACE);
    glDisable(GL_DEPTH_TEST);
    glEnable(GL_TEXTURE_2D);
    glEnableClientState(GL_VERTEX_ARRAY);
    glEnableClientState(GL_TEXTURE_COORD_ARRAY);
    glBlendFunc(GL_SRC_ALPHA,GL_ONE_MINUS_SRC_ALPHA);
    glGenTextures(1,&canvas);
    glGenTextures(1,&widget);
#ifdef CC_OPEN_SOLID_SHADER
    cc_open_solid_init(cc_status);
#endif
}

static int read_exact(gzFile file,void *buf,unsigned bytes){
    return gzread(file,buf,bytes)==(int)bytes;
}

#include "vehicles.inc"

static float zoom_level=1,focus_x=480,focus_y=272;
static int show_clouds=1;
static GLuint ocean_tex,cloud_tex,sky_tex;
extern float cc_time;
#include "flow.inc"
void cc_camera(float z,float x,float y,int clouds,float a,float b,float length){
    zoom_level=z;focus_x=x;focus_y=y;show_clouds=clouds;
    flow_a=a;flow_b=b;flow_period=length;
}
static void world_projection(float *out){
    float tilt=.10f+(zoom_level-1)*.16f, slope=.000055f+.00020f*(zoom_level-1);
    float sx=zoom_level/480.f,sy=-zoom_level*cosf(tilt)/272.f;
    const float camera[]={sx,0,0,0, 0,sy,0,-slope,
        0,-zoom_level*sinf(tilt)*2.5f/272.f,.008f,.0018f,
        -sx*focus_x,-sy*focus_y,0,1+slope*focus_y};
    if(out)memcpy(out,camera,sizeof(camera));
    glMatrixMode(GL_PROJECTION);glPushMatrix();glLoadMatrixf(camera);
    glMatrixMode(GL_MODELVIEW);
}
static void screen_projection(void){glMatrixMode(GL_PROJECTION);glPopMatrix();glMatrixMode(GL_MODELVIEW);}
static GLuint material_file(const char *path,int width){
    FILE *f=fopen(path,"rb");if(!f)return 0;
    size_t n=width*width*4;void *p=malloc(n);GLuint tex=0;
    if(p && fread(p,1,n,f)==n){glGenTextures(1,&tex);upload(tex,width,width,p,GL_REPEAT);}
    free(p);fclose(f);return tex;
}
int cc_world_load(const char *path){
    gzFile file=gzopen(path,"rb");
    unsigned header[3],ntex=0,nbatch=0,loaded=0,total=0,country_count=1;
    if(!file)return 0;
#ifdef CC_OPEN_TERRAIN_SHADER
    int open_land=0;
    unsigned land_vertices=0;
#endif
    if(!read_exact(file,header,sizeof(header)) || memcmp(header,"CCM1",4))goto fail;
    ntex=header[1];nbatch=header[2];
    if(!ntex || ntex>32 || !nbatch || nbatch>2048)goto fail;
    materials=calloc(ntex,sizeof(*materials));
    batches=calloc(nbatch,sizeof(*batches));
    if(!materials || !batches)goto fail;
#ifdef CC_OPEN_TERRAIN_SHADER
    open_land=cc_open_land_ready(cc_status);
#endif
    glGenTextures(ntex,materials);
    loaded=ntex;
    for(unsigned i=0;i<ntex;i++){
        unsigned size[2];
        if(!read_exact(file,size,sizeof(size)) || !size[0] || !size[1] || size[0]>1024 || size[1]>1024)goto fail;
        unsigned bytes=size[0]*size[1]*4;
        void *pixels=malloc(bytes);
        if(!pixels)goto fail;
        int ok=read_exact(file,pixels,bytes);
        // The first batch is SeaBed_Plane. Restore the diffuse light contribution before upload.
        if(ok && i==0){
            unsigned char *rgb=pixels, lut[256];
            for(int j=0;j<256;j++)lut[j]=(unsigned char)(255*powf(j/255.f,.72f));
            for(unsigned j=0;j<bytes;j+=4)for(int c=0;c<3;c++)rgb[j+c]=lut[rgb[j+c]];
        }
        if(ok)upload(materials[i],size[0],size[1],pixels,GL_REPEAT);
        free(pixels);
        if(!ok)goto fail;
    }
    for(unsigned i=0;i<nbatch;i++){
        struct batch *b=batches+i;
        unsigned desc[3];
        if(!read_exact(file,desc,sizeof(desc)) || desc[0]>=ntex || desc[1]>255 ||
           !desc[2] || desc[2]%3 || desc[2]>65535 || total+desc[2]>500000)goto fail;
        b->texture=desc[0];b->country=desc[1];b->count=desc[2];
        if(b->country>=country_count)country_count=b->country+1;
        total+=b->count;
        unsigned bytes=b->count*5*sizeof(float);
        float *vertices=malloc(bytes);
        if(!vertices)goto fail;
        if(!read_exact(file,vertices,bytes)){free(vertices);goto fail;}
        glGenBuffers(1,&b->buffer);
        glBindBuffer(GL_ARRAY_BUFFER,b->buffer);
        if(i>=2){
            // Country mesh winding differs across the exported batches. Orient each face toward the camera.
            float *lit=malloc(b->count*8*sizeof(float));
            if(!lit){free(vertices);goto fail;}
#ifdef __vita__
            if(land_cpu_light){
                b->face_light=malloc((b->count/3)*sizeof(*b->face_light));
                if(!b->face_light)land_cpu_light=0;
                if(land_cpu_light && b->count>land_color_capacity){
                    float *scratch=realloc(land_color_scratch,(size_t)b->count*4*sizeof(float));
                    if(scratch){land_color_scratch=scratch;land_color_capacity=b->count;}
                    else land_cpu_light=0;
                }
            }
#endif
            for(unsigned j=0;j<b->count;j+=3){
                const float *a=vertices+5*j,*v=a+5,*c=v+5;
                float dx=v[0]-a[0],dy=v[1]-a[1],dz=(v[2]-a[2])*2.5f;
                float ex=c[0]-a[0],ey=c[1]-a[1],ez=(c[2]-a[2])*2.5f;
                float nx=dy*ez-dz*ey,ny=dz*ex-dx*ez,nz=dx*ey-dy*ex;
                float len=sqrtf(nx*nx+ny*ny+nz*nz);
                float factor=len>.00001f?(nz>0?-1.f:1.f)/len:0;
                for(int k=0;k<3;k++){
                    float *dest=lit+8*(j+k);memcpy(dest,a+5*k,20);
                    dest[5]=nx*factor;dest[6]=ny*factor;dest[7]=len>.00001f?nz*factor:-1.f;
                }
#ifdef __vita__
                if(land_cpu_light)b->face_light[j/3]=cc_land_lambert(lit+8*j+5);
#endif
            }
            glBufferData(GL_ARRAY_BUFFER,b->count*32,lit,GL_STATIC_DRAW);
#ifdef CC_OPEN_TERRAIN_SHADER
            // Do not let optional setup consume a stock buffer error.
            if(glGetError()!=GL_NO_ERROR){free(lit);free(vertices);goto fail;}
            if(open_land){
                if(b->count>CC_OPEN_LAND_LIMIT-land_vertices ||
                   !cc_open_land_prepare(&b->land,lit,b->count)){
                    // Never leave an incomplete optional world or hold its budget.
                    for(unsigned k=2;k<=i;k++)cc_open_land_free(&batches[k].land);
                    cc_open_land_release_scratch();
                    cc_status("Open terrain: mesh unavailable or exceeds budget; retaining stock path");
                    open_land=0;
                }else land_vertices+=b->count;
            }
#endif
            free(lit);
        }else glBufferData(GL_ARRAY_BUFFER,bytes,vertices,GL_STATIC_DRAW);
        glBindBuffer(GL_ARRAY_BUFFER,0);
        free(vertices);
        if(glGetError()!=GL_NO_ERROR)goto fail;
    }
    if(gzgetc(file)!=-1 || !gzeof(file))goto fail;
    gzclose(file);
    ocean_tex=material_file(CC_MEDIA "/ocean.rgba",512);
    sky_tex=material_file(CC_MEDIA "/sky.rgba",512);
    cloud_tex=material_file(CC_MEDIA "/cloud.rgba",256);
    if(load_flow() && ocean_tex && cloud_tex)cc_status("Sea flow grid loaded, cloud materials A/B/C/D");
    else cc_status("Sea flow or cloud materials unavailable");
    load_vehicles();
    cc_load_marks(CC_MEDIA "/marks.rgba");
    batch_count=nbatch;terrain_color_count=country_count;
#ifdef __vita__
    if(!land_cpu_light){
        for(unsigned i=2;i<nbatch;i++){free(batches[i].face_light);batches[i].face_light=NULL;}
        free(land_color_scratch);land_color_scratch=NULL;land_color_capacity=0;
    }
    cc_status(land_cpu_light?"Terrain: CPU lighting with cached land":"Terrain: CPU lighting unavailable; using stock draw");
#endif
    return 1;
fail:
#ifdef __vita__
    free(land_color_scratch);land_color_scratch=NULL;land_color_capacity=0;
#endif
    if(batches)for(unsigned i=0;i<nbatch;i++){
#ifdef __vita__
        free(batches[i].face_light);
#endif
        glDeleteBuffers(1,&batches[i].buffer);
#ifdef CC_OPEN_TERRAIN_SHADER
        cc_open_land_free(&batches[i].land);
#endif
    }
#ifdef CC_OPEN_TERRAIN_SHADER
    cc_open_land_release_scratch();
#endif
    if(loaded)glDeleteTextures(loaded,materials);
    free(batches);free(materials);batches=NULL;materials=NULL;
    gzclose(file);
    return 0;
}

static void textured_quad(const float *coords){
    glColor4ub(255,255,255,255);
    glVertexPointer(2,GL_FLOAT,16,coords);
    glTexCoordPointer(2,GL_FLOAT,16,coords+2);
    cc_profile_draw();glDrawArrays(GL_QUADS,0,4);
}

static void quad(void){textured_quad(screen_quad);}

#ifdef CC_OPEN_LAUNCH_SHADER
#ifndef CC_OPEN_RGBA_CACHE
#define CC_OPEN_RGBA_CACHE "ux0:data/ChocolateCake/cache-open-launch"
#endif
static int use_open_launch;
#endif
// Full-screen, unblended and untinted. NV12 still uses the platform texture
// format and its BT.601 conversion; the shader just samples the bound texture.
// Blended NGUI and the world renderer stay on their fixed-function paths.
static void opaque_screen_quad(void){
#ifdef CC_OPEN_LAUNCH_SHADER
    if(use_open_launch){
        glColor4ub(255,255,255,255);
        cc_profile_draw();cc_open_launch_draw(screen_quad);
        return;
    }
#endif
    quad();
}

void cc_video_quad(void){
    glDisable(GL_BLEND);
#ifdef CC_OPEN_NV12_SHADER
    opaque_screen_quad();
#else
    quad();
#endif
    glEnable(GL_BLEND);
}

// Upload once before AVPlayer starts. Keep the same frame through decoder
// shutdown, trophy registration, world load and managed scene construction.
static GLuint launch;
int cc_launch_prepare(void){
    gzFile input=gzopen(CC_MEDIA "/launch.gz","rb");
    if(!input)return 0;
    unsigned bytes=960*544*4;
    unsigned char *rgba=malloc(bytes);
    if(rgba && read_exact(input,rgba,bytes)){
        glGenTextures(1,&launch);upload(launch,960,544,rgba,GL_CLAMP_TO_EDGE);
    }
    free(rgba);gzclose(input);
#ifdef CC_OPEN_LAUNCH_SHADER
    if(launch)use_open_launch=cc_open_launch_init(CC_OPEN_RGBA_CACHE,cc_status);
#endif
    return launch!=0;
}
int cc_launch_draw(void){
    if(!launch)return 0;
    glDisable(GL_BLEND);
    glBindTexture(GL_TEXTURE_2D,launch);
    opaque_screen_quad();
    glEnable(GL_BLEND);
    return 1;
}
void cc_launch_release(void){
    if(launch){glDeleteTextures(1,&launch);launch=0;}
}

void cc_background(const uint32_t *pixels){
    glDisable(GL_BLEND);
    glClearColor(0.06f,0.08f,0.11f,1);
    glClear(GL_COLOR_BUFFER_BIT);
    upload(canvas,960,544,pixels,GL_CLAMP_TO_EDGE);
    opaque_screen_quad();
    glEnable(GL_BLEND);
}

void cc_cached_background(const uint32_t *pixels){
    static GLuint menu;
    glDisable(GL_BLEND);
    if(!menu && pixels){glGenTextures(1,&menu);upload(menu,960,544,pixels,GL_CLAMP_TO_EDGE);}
    else {
        glBindTexture(GL_TEXTURE_2D,menu);
        if(pixels){
            cc_profile_upload(960*544*4);
            glTexSubImage2D(GL_TEXTURE_2D,0,0,0,960,544,GL_RGBA,GL_UNSIGNED_BYTE,pixels);
        }
    }
    opaque_screen_quad();
    glEnable(GL_BLEND);
}

int cc_title_background(const uint32_t *pixels){
    if(!title){
        glGenTextures(1,&title);
        if(!title)return 0;
        upload(title,960,544,pixels,GL_CLAMP_TO_EDGE);
#ifdef __vita__
        const int backed=vglGetTexDataPointer(GL_TEXTURE_2D)!=NULL;
#else
        GLint width=0,height=0;
        glGetTexLevelParameteriv(GL_TEXTURE_2D,0,GL_TEXTURE_WIDTH,&width);
        glGetTexLevelParameteriv(GL_TEXTURE_2D,0,GL_TEXTURE_HEIGHT,&height);
        const int backed=width==960 && height==544;
#endif
        if(!backed){glDeleteTextures(1,&title);title=0;return 0;}
    } else glBindTexture(GL_TEXTURE_2D,title);
    glDisable(GL_BLEND);
    opaque_screen_quad();
    glEnable(GL_BLEND);
    return 1;
}

static void solid_rect(float x,float y,float w,float h){
    const float xy[]={x,y,x+w,y,x+w,y+h,x,y+h};
    cc_profile_draw();
#ifdef CC_OPEN_SOLID_SHADER
    if(cc_open_solid_draw(xy))return;
#endif
    glVertexPointer(2,GL_FLOAT,0,xy);
    glDrawArrays(GL_QUADS,0,4);
}
static void solid_start(void){
    glDisable(GL_TEXTURE_2D);
    glDisableClientState(GL_TEXTURE_COORD_ARRAY);
}
static void solid_end(void){
    glEnable(GL_TEXTURE_2D);
    glEnableClientState(GL_TEXTURE_COORD_ARRAY);
}
#include "prewarm.inc"
void cc_game_background(int map){
    glClearColor(16/255.f,27/255.f,35/255.f,1.f);
    glClear(GL_COLOR_BUFFER_BIT);
    if(map){glEnable(GL_BLEND);return;}
    glEnable(GL_BLEND);
}

static GLuint marker_sheet,hub_sheet;
struct bonus_pose {float z,scale,pin_z,pin_scale,shadow_scale;};
static struct bonus_pose motion[202];

static void bonus_sprite(float *v,int *count,int slot,float x,float y,float w,float h){
    if(w<.03f || h<.03f || *count>=3*256)return;
    for(int j=0;j<4;j++){
        int k=(*count*4+j)*4,right=j==1||j==2,bottom=j>=2;
        v[k]=x+(right?w:-w);v[k+1]=y+(bottom?h:-h);
        v[k+2]=((slot%8)*64+.5f+63*right)/512.f;
        v[k+3]=((slot/8)*64+.5f+63*bottom)/256.f;
    }
    ++*count;
}
static GLuint spread_sheet;
static unsigned char burst_colors[29][4];
static void load_spread(void){
    if(spread_sheet)return;
    FILE *f=fopen(CC_MEDIA "/spread.bin","rb");
    if(!f)return;
    const unsigned size=1024u*1024u*2;
    void *p=malloc(size);
    char magic[4];
    if(p && fread(magic,4,1,f)==1 && !memcmp(magic,"CCP1",4) &&
        fread(burst_colors,sizeof(burst_colors),1,f)==1 && fread(p,size,1,f)==1){
        glGenTextures(1,&spread_sheet);
        glBindTexture(GL_TEXTURE_2D,spread_sheet);
        glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_MAG_FILTER,GL_LINEAR);
        glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_MIN_FILTER,GL_LINEAR);
        glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_WRAP_S,GL_CLAMP_TO_EDGE);
        glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_WRAP_T,GL_CLAMP_TO_EDGE);
        cc_profile_upload(size);
        glTexImage2D(GL_TEXTURE_2D,0,GL_RGBA,1024,1024,0,GL_RGBA,GL_UNSIGNED_SHORT_4_4_4_4,p);
    }
    free(p);fclose(f);
}
// The prefab turns Explode on six frames into the click. Both systems
// continue after the sphere has disappeared, until DeathCallback at 1.983s.
static void draw_spread(const int16_t *markers,int count,float *v){
    if(!spread_sheet)return;
    int first=0;
    for(int i=0;i<count;i++){
        int id=markers[3*i+2]-1024-202*32;
        if(id<0 || id>=56*32 || id%32>=29)continue;
        if(!first){
            glBindTexture(GL_TEXTURE_2D,spread_sheet);
            glBlendFunc(GL_ONE,GL_ONE_MINUS_SRC_ALPHA);
            glVertexPointer(2,GL_FLOAT,16,v);
            glTexCoordPointer(2,GL_FLOAT,16,v+2);
        }
        int frame=id/32;
        const unsigned char *tint=burst_colors[id%32];
        float radius=80.f/zoom_level;
        for(int j=0;j<4;j++){
            int right=j==1||j==2,bottom=j>=2;
            v[j*4]=20+markers[i*3]+(right?radius:-radius);
            v[j*4+1]=114+markers[i*3+1]-31.43f/zoom_level+(bottom?radius:-radius);
            v[j*4+2]=((frame%8)*128+0.5f+127*right)/1024.f;
            v[j*4+3]=((frame/8)*128+0.5f+127*bottom)/1024.f;
        }
        glColor4ub(tint[0],tint[1],tint[2],255);
        // The client pointers are anchored at the first quad. Dispatch
        // each later burst from its own positions and UVs.
        cc_profile_draw();glDrawArrays(GL_QUADS,first,4);
        first+=4;v+=16;
    }
    if(first){
        glBlendFunc(GL_SRC_ALPHA,GL_ONE_MINUS_SRC_ALPHA);
        glColor4ub(255,255,255,255);
    }
}
#include "spread_dots.inc"
void cc_load_marks(const char *path){
    load_spread_dots();
    load_spread();
    unsigned char data[128*32*4];
    FILE *file=fopen(path,"rb");
    if(!file)return;
    unsigned char *pixels=malloc(512*256*4);
    char magic[4];
    if(pixels && fread(magic,4,1,file)==1 && !memcmp(magic,"CCB2",4) &&
        fread(motion,sizeof(motion),1,file)==1 && fread(pixels,512*256*4,1,file)==1){
        glGenTextures(1,&marker_sheet);upload(marker_sheet,512,256,pixels,GL_CLAMP_TO_EDGE);
    }
    free(pixels);fclose(file);
    file=fopen(CC_MEDIA "/hubs.rgba","rb");
    if(!file)return;
    if(fread(data,sizeof(data),1,file)==1){
        glGenTextures(1,&hub_sheet);upload(hub_sheet,128,32,data,GL_CLAMP_TO_EDGE);
    }
    fclose(file);
}
void cc_map_marks_colored(const int16_t *markers,int count,int x,int y,const uint32_t *colors){
    static float vertices[3*256*4*4];
    const int marker_count=count>256?256:count;
    glEnable(GL_SCISSOR_TEST);
    glScissor(0,0,960,544);
    world_projection(NULL);
    draw_spread_dots(markers,count,colors);
    if(show_clouds && cloud_tex)draw_clouds();
    if(hub_sheet){
        int n=0;
        for(int i=0;i<marker_count;i++){
            int t=markers[3*i+2]-600;
            if(t<0||t>3)continue;
            float cx=20+markers[i*3],cy=114+markers[i*3+1],r=4.5f/zoom_level;
            for(int j=0;j<4;j++){
                int right=j==1||j==2,bottom=j>=2;
                vertices[n++]=cx+(right?r:-r);vertices[n++]=cy+(bottom?r:-r);
                vertices[n++]=(32*t+.5f+31*right)/128.f;vertices[n++]=(.5f+31*bottom)/32.f;
            }
        }
        if(n){
            glColor4ub(255,255,255,255);glBindTexture(GL_TEXTURE_2D,hub_sheet);
            glVertexPointer(2,GL_FLOAT,16,vertices);glTexCoordPointer(2,GL_FLOAT,16,vertices+2);
            cc_profile_draw();glDrawArrays(GL_QUADS,0,n/4);
        }
    }
    draw_vehicles(markers,marker_count);
    if(marker_count && marker_sheet){
        draw_spread(markers,marker_count,vertices);
        int quads=0;
        float unit=1.f/zoom_level;
        // Submit all shadows first so they never darken a nearby icon.
        for(int layer=0;layer<2;layer++)for(int i=0;i<marker_count;i++){
            int packed=markers[3*i+2]-1024;
            if(packed<0 || packed/32>=202 || packed%32>=29)continue;
            int slot=packed%32;
            struct bonus_pose p=motion[packed/32];
            float cx=20+markers[3*i],cy=114+markers[3*i+1];
            if(!layer){
                bonus_sprite(vertices,&quads,31,cx,cy,30*unit*p.shadow_scale,12*unit*p.shadow_scale);
                continue;
            }
            float r=21*unit*p.scale;
            bonus_sprite(vertices,&quads,slot>=20 && slot<=23?30:29,cx,cy-22*unit*p.pin_z,
                20*unit*p.pin_scale,12*unit*p.pin_scale);
            bonus_sprite(vertices,&quads,slot,cx,cy-22*unit*p.z,r,r);
        }
        glColor4ub(255,255,255,255);
        glBindTexture(GL_TEXTURE_2D,marker_sheet);
        glVertexPointer(2,GL_FLOAT,16,vertices);
        glTexCoordPointer(2,GL_FLOAT,16,vertices+2);
        if(quads){cc_profile_draw();glDrawArrays(GL_QUADS,0,quads*4);}
    }
    solid_start();glColor4ub(255,255,255,255);
    solid_rect(x+14,y+114,5,1);solid_rect(x+22,y+114,5,1);
    solid_rect(x+20,y+108,1,5);solid_rect(x+20,y+116,1,5);
    glDisable(GL_SCISSOR_TEST);solid_end();screen_projection();
}

// Original Country Borders uses a separate alpha-blended infection
// pass. The plain terrain and outbreak markers must not inherit its RGBA.
static void draw_country_overlay(const uint32_t *colors){
    int active=0;
    for(unsigned i=2;i<batch_count;i++){
        struct batch *b=batches+i;
        uint32_t rgba=b->country?colors[b->country]:0;
        if(!(rgba>>24))continue;
        if(!active){
            active=1;
            glDisable(GL_TEXTURE_2D);
            glEnable(GL_BLEND);
            glBlendFuncSeparate(GL_SRC_ALPHA,GL_ONE_MINUS_SRC_ALPHA,GL_ONE,GL_ONE_MINUS_SRC_ALPHA);
            glDepthMask(GL_FALSE);
        }
        glColor4ub(rgba&255,(rgba>>8)&255,(rgba>>16)&255,rgba>>24);
        glBindBuffer(GL_ARRAY_BUFFER,b->buffer);
        glVertexPointer(3,GL_FLOAT,32,NULL);
        cc_profile_draw();glDrawArrays(GL_TRIANGLES,0,b->count);
    }
    if(active){
        glDepthMask(GL_TRUE);
        glEnable(GL_TEXTURE_2D);
        glBlendFunc(GL_SRC_ALPHA,GL_ONE_MINUS_SRC_ALPHA);
        glColor4ub(255,255,255,255);
    }
}

static void draw_terrain(const uint32_t *colors,int selected,int sea,const float *camera){
#ifdef CC_OPEN_TERRAIN_SHADER
    int open_land=!sea && batch_count>2 && batches[2].land.count && cc_open_land_begin(camera);
#else
    (void)camera;
#endif
    const int overlay=(colors[0]>>24)==CC_COUNTRY_OVERLAY_TAG;
    glEnable(GL_SCISSOR_TEST);
    glScissor(0,0,960,544);
    glDisable(GL_BLEND);
    if(!sea){
#ifdef __vita__
        if(land_cpu_light){
            glDisable(GL_LIGHTING);glDisable(GL_LIGHT0);glDisable(GL_COLOR_MATERIAL);
            glEnableClientState(GL_COLOR_ARRAY);
        }else
#endif
        {
        glLightModelfv(GL_LIGHT_MODEL_AMBIENT,cc_land_ambient);glLightfv(GL_LIGHT0,GL_POSITION,cc_land_sun);
        glLightfv(GL_LIGHT0,GL_DIFFUSE,cc_land_diffuse);glColorMaterial(GL_FRONT_AND_BACK,GL_AMBIENT_AND_DIFFUSE);
        glEnable(GL_LIGHTING);glEnable(GL_LIGHT0);glEnable(GL_COLOR_MATERIAL);glEnableClientState(GL_NORMAL_ARRAY);
        }
    }
    for(unsigned i=sea?0:2;i<(sea?2:batch_count);i++){
        struct batch *b=batches+i;
        int xeno=(colors[0]>>24)==0xfe;
        int ocean=xeno?(int)(colors[0]&255):0;
        uint32_t tint=0;
        if(i==0)glColor4ub(204+ocean/5,204-ocean/6,209+ocean/12,255);
        else if(i==1){
            if(flow_count && flow_period>0 && ocean_tex){draw_flow();continue;}
            glEnable(GL_BLEND);glColor4ub(255,255,255,51);
        } else {
            if(b->country)glDisable(GL_BLEND);else glEnable(GL_BLEND);
            tint=cc_land_tint(b->country,overlay?0xff585238u:colors[b->country],selected,xeno);
            glColor4ub(tint&255,(tint>>8)&255,(tint>>16)&255,255);
        }
        glBindTexture(GL_TEXTURE_2D,i==1 && ocean_tex?ocean_tex:materials[b->texture]);
#ifdef CC_OPEN_TERRAIN_SHADER
        if(open_land && cc_open_land_draw(&b->land,tint)){
            cc_profile_draw();
            continue;
        }
#endif
        glBindBuffer(GL_ARRAY_BUFFER,b->buffer);
        glVertexPointer(3,GL_FLOAT,sea?20:32,NULL);
        glTexCoordPointer(2,GL_FLOAT,sea?20:32,(void*)(3*sizeof(float)));
        if(!sea){
#ifdef __vita__
            if(land_cpu_light){
                // The Vita fixed-function lighting can emit a bad first
                // terrain frame; retaining that FBO then preserves it.
                // Keep the FBO and the original texture/normal inputs, but
                // upload prelit vertex colors only on a dirty terrain draw.
                for(unsigned j=0;j<b->count;j+=3){
                    float *out=land_color_scratch+4*j;
                    cc_land_prelight(out,b->face_light[j/3],tint);
                    memcpy(out+4,out,4*sizeof(float));memcpy(out+8,out,4*sizeof(float));
                }
                glBindBuffer(GL_ARRAY_BUFFER,0);
                glColorPointer(4,GL_FLOAT,0,land_color_scratch);
            }else
#endif
            glNormalPointer(GL_FLOAT,32,(void*)(5*sizeof(float)));
        }
        cc_profile_draw();glDrawArrays(GL_TRIANGLES,0,b->count);
        if(i==0 && sky_tex && show_clouds){
            glEnable(GL_BLEND);glBindTexture(GL_TEXTURE_2D,sky_tex);glColor4ub(220,237,245,114);
            glMatrixMode(GL_TEXTURE);glPushMatrix();glLoadIdentity();
            glTranslatef(fmodf(cc_time*.00085f,1.f),fmodf(cc_time*.00032f,1.f),0);
            glMatrixMode(GL_MODELVIEW);cc_profile_draw();glDrawArrays(GL_TRIANGLES,0,b->count);
            glMatrixMode(GL_TEXTURE);glPopMatrix();glMatrixMode(GL_MODELVIEW);
        }
    }
    if(!sea){
#ifdef __vita__
        if(land_cpu_light)glDisableClientState(GL_COLOR_ARRAY);
#endif
        glDisableClientState(GL_NORMAL_ARRAY);glDisable(GL_LIGHTING);glDisable(GL_LIGHT0);glDisable(GL_COLOR_MATERIAL);
        if(overlay)draw_country_overlay(colors);
    }
    glBindBuffer(GL_ARRAY_BUFFER,0);
    glDisable(GL_SCISSOR_TEST);
    glEnable(GL_BLEND);
}

int cc_world_draw(const uint32_t *colors,int selected){
    static GLuint target,texture;
    static int tried,previous_selection=-1;
    static uint32_t previous[256];
    static float old_x,old_y,old_zoom;
    static const float upside_down[]={0,0,0,1,960,0,1,1,960,544,1,0,0,544,0,0};
    if(!batch_count)return 0;
    if(!tried){
        tried=1;
        glGenTextures(1,&texture);
        glBindTexture(GL_TEXTURE_2D,texture);
        glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_MIN_FILTER,GL_NEAREST);
        glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_MAG_FILTER,GL_NEAREST);
        glTexImage2D(GL_TEXTURE_2D,0,GL_RGBA,960,544,0,GL_RGBA,GL_UNSIGNED_BYTE,NULL);
        glGenFramebuffers(1,&target);
        glBindFramebuffer(GL_FRAMEBUFFER,target);
        glFramebufferTexture2D(GL_FRAMEBUFFER,GL_COLOR_ATTACHMENT0,GL_TEXTURE_2D,texture,0);
        GLuint depth;glGenRenderbuffers(1,&depth);glBindRenderbuffer(GL_RENDERBUFFER,depth);
        glRenderbufferStorage(GL_RENDERBUFFER,GL_DEPTH_COMPONENT16,960,544);
        glFramebufferRenderbuffer(GL_FRAMEBUFFER,GL_DEPTH_ATTACHMENT,GL_RENDERBUFFER,depth);
        int usable=target && glCheckFramebufferStatus(GL_FRAMEBUFFER)==GL_FRAMEBUFFER_COMPLETE && glGetError()==GL_NO_ERROR;
        glBindFramebuffer(GL_FRAMEBUFFER,0);
        if(!usable){
            glDeleteRenderbuffers(1,&depth);glDeleteFramebuffers(1,&target);glDeleteTextures(1,&texture);target=0;
        }
    }
    float camera[16];
    world_projection(camera);draw_terrain(colors,selected,1,NULL);
    if(!target){
        glClear(GL_DEPTH_BUFFER_BIT);glEnable(GL_DEPTH_TEST);glDepthFunc(GL_LEQUAL);
        draw_terrain(colors,selected,0,camera);glDisable(GL_DEPTH_TEST);screen_projection();return 1;
    }
    if(old_x!=focus_x || old_y!=focus_y || old_zoom!=zoom_level || previous_selection!=selected || memcmp(previous,colors,terrain_color_count*sizeof(*previous))){
        glBindFramebuffer(GL_FRAMEBUFFER,target);
        glClearColor(0,0,0,0);glClear(GL_COLOR_BUFFER_BIT|GL_DEPTH_BUFFER_BIT);
        glEnable(GL_DEPTH_TEST);glDepthFunc(GL_LEQUAL);draw_terrain(colors,selected,0,camera);glDisable(GL_DEPTH_TEST);
        glBindFramebuffer(GL_FRAMEBUFFER,0);
        old_x=focus_x;old_y=focus_y;old_zoom=zoom_level;
        previous_selection=selected;memcpy(previous,colors,terrain_color_count*sizeof(*previous));
    }
    screen_projection();glEnable(GL_BLEND);
    glBindTexture(GL_TEXTURE_2D,texture);textured_quad(upside_down);
    return 1;
}

void cc_map_marks(const int16_t *markers,int count,int x,int y){
    cc_map_marks_colored(markers,count,x,y,NULL);
}

void cc_overlay(const uint32_t *pixels){
    upload(canvas,960,544,pixels,GL_CLAMP_TO_EDGE);
    quad();
}
#include "ui_layer.inc"
void cc_choose_texture(int id,int revision){texture_id=id;texture_revision=revision;}

// A hint can be stale after eviction or a hash collision. The actual texture
// ID is always verified before use; hints change lookup only.
#ifndef CC_NGUI_TEXTURE_MIB
#ifdef CC_DESKTOP
#define CC_NGUI_TEXTURE_MIB 13
#else
#define CC_NGUI_TEXTURE_MIB 8
#endif
#endif
#if CC_NGUI_TEXTURE_MIB < 8 || CC_NGUI_TEXTURE_MIB > 16
#error CC_NGUI_TEXTURE_MIB must be between 8 and 16
#endif
static unsigned widget_budget=CC_NGUI_TEXTURE_MIB<<20;
static unsigned char widget_hint[1024];
_Static_assert(sizeof(cache)/sizeof(cache[0])<256,"NGUI texture hints use one-byte slot indices");
static int widget_hint_disabled;

// A recently evicted original atlas being requested again is evidence of
// thrashing. For a short interval, account for reupload cost when LRU
// would discard a large page. Keep ordinary recency outside that case.
enum { CC_WIDGET_LARGE=1<<20, CC_WIDGET_GHOSTS=8,
       CC_WIDGET_REUSE_WINDOW=80, CC_WIDGET_CHURN_WINDOW=160,
       CC_WIDGET_AGE_BLOCK=24 };
static struct { int id; unsigned tick; } widget_ghost[CC_WIDGET_GHOSTS];
static unsigned widget_ghost_next,widget_churn_tick;
static int widget_churning;
#ifndef __vita__
static int widget_adaptive_off;
#endif

static void widget_note_large_miss(void){
#if defined(__vita__) && !defined(CC_AOT)
    return; // Stay with the established 8 MiB Mono policy.
#elif !defined(__vita__)
    if(widget_adaptive_off)return;
#endif
    for(unsigned i=0;i<CC_WIDGET_GHOSTS;i++){
        if(widget_ghost[i].id==texture_id &&
           clock_tick-widget_ghost[i].tick<=CC_WIDGET_REUSE_WINDOW){
            widget_churning=1;
            widget_churn_tick=clock_tick;
            break;
        }
    }
}

static struct cached_texture *widget_victim(struct cached_texture *lru){
    if(!widget_churning || clock_tick-widget_churn_tick>=CC_WIDGET_CHURN_WINDOW ||
       lru->bytes<CC_WIDGET_LARGE)return lru;
    struct cached_texture *best=lru;
    unsigned best_age=(clock_tick-lru->used)/CC_WIDGET_AGE_BLOCK;
    if(!best_age)best_age=1;
    for(unsigned i=0;i<sizeof(cache)/sizeof(cache[0]);i++){
        struct cached_texture *slot=cache+i;
        if(!slot->id)continue;
        unsigned age=(clock_tick-slot->used)/CC_WIDGET_AGE_BLOCK;
        if(!age)age=1;
        // Compare cost / recent-age as rationals without division by age.
        if((uint64_t)slot->bytes*best_age<(uint64_t)best->bytes*age){
            best=slot;
            best_age=age;
        }
    }
    return best;
}

#include "ngui_lossless_la.inc"

static void evict_widget(struct cached_texture *slot){
    if(slot->bytes>=CC_WIDGET_LARGE){
        unsigned index=widget_ghost_next++%CC_WIDGET_GHOSTS;
        widget_ghost[index].id=slot->id;
        widget_ghost[index].tick=clock_tick;
    }
    glDeleteTextures(1,&slot->name);
    cache_bytes-=slot->bytes;
    memset(slot,0,sizeof(*slot));
}

static int bind_cached_widget(struct cached_texture *slot,const unsigned char *pixels,int w,int h){
    if(slot->la && (w!=CC_NGUI_LA_EDGE || h!=CC_NGUI_LA_EDGE))return 0;
    glBindTexture(GL_TEXTURE_2D,slot->name);
    if(slot->revision!=texture_revision){
        if(slot->la){
            if(!cc_widget_pack_la(pixels,w,h))return 0;
            cc_profile_upload(slot->bytes);
            cc_profile_ngui_texture_upload(slot->bytes,cache_bytes);
            // The caller supplies the complete page. Replace it rather than
            // asking vitaGL's subimage path to copy the old texture first.
            glTexImage2D(GL_TEXTURE_2D,0,CC_NGUI_LA_INTERNAL,w,h,0,GL_LUMINANCE_ALPHA,
                         GL_UNSIGNED_BYTE,cc_widget_la_pixels);
            if(!cc_widget_backed_la())return 0;
        }else{
            cc_profile_upload((unsigned)(4*w*h));
            cc_profile_ngui_texture_upload((unsigned)(4*w*h),cache_bytes);
            glTexSubImage2D(GL_TEXTURE_2D,0,0,0,w,h,GL_RGBA,GL_UNSIGNED_BYTE,pixels);
        }
        slot->revision=texture_revision;
    }
    slot->used=clock_tick;
    return 1;
}

// First-time RGBA allocation can fail after GL has returned a name.
static int widget_rgba_backed(int w,int h){
#ifdef __vita__
    // A freshly allocated texture name has no storage if vitaGL failed.
    // The pinned implementation just returns the current texture slot's data.
    (void)w;(void)h;
    return vglGetTexDataPointer(GL_TEXTURE_2D)!=NULL;
#else
    GLint actual_w=0,actual_h=0;
    glGetTexLevelParameteriv(GL_TEXTURE_2D,0,GL_TEXTURE_WIDTH,&actual_w);
    glGetTexLevelParameteriv(GL_TEXTURE_2D,0,GL_TEXTURE_HEIGHT,&actual_h);
    return actual_w==w && actual_h==h;
#endif
}

static int bind_widget(const unsigned char *pixels,int w,int h){
    const unsigned rgba_bytes=4u*w*h;
    cc_profile_widget(rgba_bytes);
    if(!texture_id || rgba_bytes>widget_budget){
        cc_profile_ngui_texture_upload(rgba_bytes,cache_bytes);
        upload(widget,w,h,pixels,GL_CLAMP_TO_EDGE);
        return 1;
    }
    const unsigned hint=((uint32_t)texture_id*2654435761u)>>22;
    unsigned checks=0,bytes=rgba_bytes;
    int prepared=0,la=0;
    struct cached_texture *empty=NULL;
    ++clock_tick;
    if(widget_churning && clock_tick-widget_churn_tick>=CC_WIDGET_CHURN_WINDOW)
        widget_churning=0;
    if(!widget_hint_disabled && widget_hint[hint]){
        struct cached_texture *slot=&cache[widget_hint[hint]-1];
        ++checks;
        if(slot->id==texture_id){
            if(bind_cached_widget(slot,pixels,w,h)){
                cc_profile_ngui_texture(checks,1);
                return 1;
            }
            // An LA revision unexpectedly became colored (or failed GPU
            // allocation). Re-admit it at the full, correct RGBA size.
            evict_widget(slot);
            prepared=1;
        }
    }
    int checked_miss=0;
    for(;;){
        struct cached_texture *oldest=NULL;
        for(unsigned i=0;i<sizeof(cache)/sizeof(cache[0]);i++){
            struct cached_texture *slot=cache+i;
            ++checks;
            if(slot->id==texture_id){
                if(bind_cached_widget(slot,pixels,w,h)){
                    if(!widget_hint_disabled)widget_hint[hint]=i+1;
                    cc_profile_ngui_texture(checks,0);
                    return 1;
                }
                evict_widget(slot);
                prepared=1;la=0;bytes=rgba_bytes;
            }
            if(!slot->id){empty=slot;continue;}
            if(!oldest || slot->used<oldest->used)oldest=slot;
        }
        if(!prepared){
            la=cc_widget_la_enabled && texture_revision>0 &&
                !(texture_revision&0x40000000) && cc_widget_pack_la(pixels,w,h);
            if(la)bytes=rgba_bytes/2;
            prepared=1;
        }
        if(!checked_miss && bytes>=CC_WIDGET_LARGE){
            widget_note_large_miss();
            checked_miss=1;
        }
        if(!empty || cache_bytes+bytes>widget_budget){
            empty=widget_victim(oldest);
            evict_widget(empty);
            continue;
        }
        GLuint name=0;
        glGenTextures(1,&name);
        if(la){
            if(name){
                cc_profile_ngui_texture_upload(bytes,cache_bytes+bytes);
                upload_format(name,w,h,cc_widget_la_pixels,GL_CLAMP_TO_EDGE,
                              CC_NGUI_LA_INTERNAL,GL_LUMINANCE_ALPHA,bytes);
            }
            if(!name || !cc_widget_backed_la()){
                if(name)glDeleteTextures(1,&name);
                la=0;bytes=rgba_bytes;
                // Retry using the original storage format and its budget.
                // This new name has not yet been published in the cache.
                continue;
            }
        }else{
            if(name){
                cc_profile_ngui_texture_upload(bytes,cache_bytes+bytes);
                upload(name,w,h,pixels,GL_CLAMP_TO_EDGE);
            }
            if(!name || !widget_rgba_backed(w,h)){
                if(name)glDeleteTextures(1,&name);
                cc_profile_ngui_texture(checks,0);
                if(!widget)return 0;
                // The reserved transient texture can still draw the current
                // widget, but never publish a failed ID or charge cache bytes.
                cc_profile_ngui_texture_upload(bytes,cache_bytes);
#ifndef __vita__
                // Desktop GL may retain old same-sized storage on OOM.
                // Account for errors from the failed admission before retry.
                while(glGetError()!=GL_NO_ERROR){}
#endif
                upload(widget,w,h,pixels,GL_CLAMP_TO_EDGE);
#ifndef __vita__
                if(glGetError()!=GL_NO_ERROR)return 0;
#endif
                return widget_rgba_backed(w,h);
            }
        }
        empty->id=texture_id;empty->revision=texture_revision;
        empty->used=clock_tick;empty->bytes=bytes;cache_bytes+=bytes;
        empty->name=name;empty->la=(unsigned char)la;
        if(!widget_hint_disabled)widget_hint[hint]=(unsigned)(empty-cache)+1;
        cc_profile_ngui_texture(checks,0);
        return 1;
    }
}
#include "ngui_geometry.inc"
void cc_widgets(const unsigned char *pixels,int w,int h,const float *xyuv,const unsigned char *rgba,int count){
#ifndef __vita__
    static int checked_geometry_mode;
    if(!checked_geometry_mode){
        checked_geometry_mode=1;
        if(getenv("CC_DIRECT_NGUI_GEOMETRY"))ngui_geometry_disabled=1;
        const char *adaptive=getenv("CC_NGUI_ADAPTIVE_CACHE");
        if(adaptive && !strcmp(adaptive,"0"))widget_adaptive_off=1;
        if(getenv("CC_LINEAR_NGUI_TEXTURE_LOOKUP"))widget_hint_disabled=1;
        const char *la=getenv("CC_NGUI_LOSSLESS_LA");
        if(la && (!strcmp(la,"0") || !strcmp(la,"1")))cc_widget_la_enabled=la[0]=='1';
        const char *mib=getenv("CC_NGUI_TEXTURE_MIB");
        if(mib){
            if(mib[0]=='8' && !mib[1])widget_budget=8u<<20;
            else if(mib[0]=='9' && !mib[1])widget_budget=9u<<20;
            else if(mib[0]=='1' && mib[1]>='0' && mib[1]<='6' && !mib[2])
                widget_budget=(unsigned)(10+mib[1]-'0')<<20;
        }
    }
#endif
    if(!bind_widget(pixels,w,h))return;
    // Sharedassets shader 1641 uses One, OneMinusSrcAlpha. Straight-alpha
    // sheets use the blend factors of 1638. Restore the default for the HUD.
    int premultiplied=(texture_revision & 0x40000000)!=0;
#ifdef CC_OPEN_NGUI_SHADER
    if(cc_open_ngui_ready(cc_status)){
        if(premultiplied)glBlendFunc(GL_ONE,GL_ONE_MINUS_SRC_ALPHA);
        int submitted=cc_open_ngui_draw(xyuv,rgba,count);
        if(premultiplied)ui_blend();
        if(submitted){
            cc_profile_draw();
            cc_profile_ngui_geometry(0,(unsigned)count * (4u * sizeof(float) + 4u));
            return;
        }
    }
#endif
    GLuint geometry=cc_ngui_geometry_lookup(texture_id,count,xyuv,rgba);
    if(premultiplied)glBlendFunc(GL_ONE,GL_ONE_MINUS_SRC_ALPHA);
    cc_profile_draw();
    cc_profile_ngui_geometry(geometry,(unsigned)count * (4u * sizeof(float) + 4u));
    cc_ngui_geometry_draw(geometry,count,xyuv,rgba);
    if(premultiplied)ui_blend();
}
#include "preview.inc"
void cc_swap(void){
    CC_SCOPE(CC_SWAP);
#ifdef __vita__
    extern int cc_dialog_active(void);
    vglSwapBuffers(cc_dialog_active()?GL_TRUE:GL_FALSE);
    cc_profile_present();
#elif defined(CC_DESKTOP)
    extern void desktop_swap(void);desktop_swap();
    cc_profile_present();
#else
    glFinish();
#endif
}
