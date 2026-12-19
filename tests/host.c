#include "../vita/platform.h"
#include "../vita/ngui_draw.h"
#include <mono/jit/jit.h>
#include <mono/metadata/assembly.h>
#include <mono/metadata/mono-config.h>
#include <assert.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
static int rendered, selected_country;
void cc_map(const unsigned char *ids,int x,int y,int selected){
    if(!ids)return;
    assert(x>=0 && x<920 && y>=0 && y<365);
    rendered++; if(selected)selected_country=selected;
}
static int confirm, imported, began, evolved, popped, simulate_campaign;
void cc_status(const char *s) {
    if(!strncmp(s,"Overlay ",8)||!strncmp(s,"Screen ",7))confirm=!strcmp(s,"Overlay Confirm");
    if(strncmp(s,"Loaded original menu prefab",27)==0)imported++;
    if(strncmp(s,"Campaign began in ",18)==0)began++;
    if(strncmp(s,"Evolved ",8)==0)evolved++;
    if(strncmp(s,"Original bonus clicked:",22)==0)popped++;
    puts(s);
    fflush(stdout);
}
enum { Title, Single, Load, Options, Help, Exit, Map, Classic, Trophies, Settings, Difficulty, Scenarios, Special, Cure, Guide, Genes, Name };
enum { Cross=1, Circle=2, Square=4, Triangle=8, L=16, R=32, RearR2=128, Select=1024, Start=2048, Up=4096, Down=8192, StickDown=65536 };
static int page=-1, row=-1, actions_taken;
enum { ScreenWidth=960, ScreenHeight=544, FramePitch=992 };
static uint32_t frame[FramePitch*ScreenHeight];
static unsigned draws, rear_atlas_batches, font_batches, campaign_surfaces, max_markers;
static int animated_batch, bonus_visible;

void cc_campaign(const unsigned char *ids,const uint32_t *colors,const int16_t *markers,
                 int count,int x,int y,int selected){
    page=Map;row=0;
    memset(frame,0,sizeof(frame));
    bonus_visible=0;
    if(!ids)return;
    assert(colors && markers && x>=0 && x<920 && y>=0 && y<365);
    campaign_surfaces++;
    if((unsigned)count>max_markers)max_markers=count;
    for(int i=0;i<count;i++)if(markers[i*3+2]>=1 && markers[i*3+2]<=3)bonus_visible=1;
    if(selected>0)selected_country=selected;
}

static int pixel_count(int left,int top,int right,int bottom){
    int total=0;
    for(int y=top;y<bottom;y++)for(int x=left;x<right;x++)
        if(frame[y*FramePitch+x])total++;
    return total;
}

void cc_ngui(const unsigned char *pixels,int width,int height,const float *xyuv,
             const unsigned char *tint,int count){
    assert(count>0 && count%4==0);
    if(width==64 && height==256 && page==Help) {
        assert(count==16);
        rear_atlas_batches++;
    }
    if(imported && (page==Title || page==Single)) {
        if(width==256 && height==256)font_batches++;
        if(page==Single && row==0 && tint[3]>0 && tint[3]<255)animated_batch++;
    }
    cc_ngui_raster(frame,ScreenWidth,ScreenHeight,FramePitch,pixels,width,height,xyuv,tint,count);
}

void cc_present_ngui(void){
    if(page==Map) {
        if(confirm)assert(pixel_count(222,161,738,379)>2000);else assert(pixel_count(20,15,905,95)>45);
    } else if(imported && (page==Title || page==Single)) {
        assert(pixel_count(35,113,434,465)>300);
    } else {
        assert(pixel_count(96,63,864,483)>2000);
    }
    for(int y=0;y<ScreenHeight;y++)assert(frame[y*FramePitch+ScreenWidth]==0);
    draws++;
}
static const struct {unsigned button; int page,row;} actions[]={
    {Cross,Single,0}, {Down,Single,1}, {Cross,Special,0}, {Circle,Single,1}, {Up,Single,0},
    {Cross,Classic,0}, {Cross,Genes,0}, {Cross,Genes,0}, {Square,Difficulty,1}, {Circle,Genes,0}, {Square,Difficulty,1}, {Up,Difficulty,0}, {Cross,Name,0}, {Circle,Difficulty,0}, {Cross,Name,0}, {Down,Name,0}, {Cross,Name,0}, {Square,Map,0}, {R,Map,0},
    {Square,Map,0}, {R,Map,0}, {R,Map,0}, {Cross,Map,0}, {Circle,Map,0},
    {Triangle,Map,0}, {Circle,Map,0},
    {Start,Map,0}, {Up,Map,0}, {Cross,Map,0}, {Down,Map,0}, {Cross,Classic,0},
    {Circle,Single,0}, {Circle,Title,0},
    {StickDown,Title,1}, {Cross,Load,0}, {Circle,Title,1},
    {Down,Title,3}, {Cross,Trophies,0}, {Circle,Title,3}, {Down,Title,4},
    {Cross,Options,0}, {Down,Options,1}, {Down,Options,2}, {Cross,Settings,0},
    {Cross,Settings,0}, {Circle,Options,2}, {Circle,Title,4},
    {Down,Title,5}, {Cross,Help,0}, {Cross,Guide,0}, {Circle,Help,0}, {Circle,Title,5},
    {Down,Title,6}, {Cross,Exit,0}, {Circle,Title,6}, {Cross,Exit,0},
    {Down,Exit,1}, {Cross,Exit,1}
};

void cc_menu(int p,int r){
    page=p;
    row=r;
    memset(frame,0,sizeof(frame));
    printf("Menu %d row %d\n",p,r);
}

int cc_poll(void){
    if(simulate_campaign) {
        cc_tick(1000000ull+cc_frame*250000ull,0);
        return cc_frame<40000;
    }
    static int elapsed_campaign_frames;
    unsigned button=0;
    if(actions_taken==19 && elapsed_campaign_frames++<740) {
        if(bonus_visible && elapsed_campaign_frames%8==1)button=Select;
        if(bonus_visible && elapsed_campaign_frames%8==3)button=R;
        cc_tick(1000000ull+cc_frame*250000ull,button);
        return 1;
    }
    if(cc_frame%2==1) {
        if(actions_taken) {
            assert(page==actions[actions_taken-1].page);
            assert(row==actions[actions_taken-1].row);
        } else assert(page==Title && row==0);
        if(actions_taken==sizeof(actions)/sizeof(actions[0]))return 0;
        button=actions[actions_taken++].button;
    }
    cc_sticks[1]=button==StickDown?-0.9f:0.0f;
    cc_tick(1000000ull+cc_frame*250000ull,button&0xffffu);
    return 1;
}
static void test_raster_edges(void){
    uint32_t pixels[6*4]={0};
    const unsigned char texture[]={255,0,0,128};
    const float quad[]={-1,3,0,1, -1,-1,0,0, 3,-1,1,0, 3,3,1,1};
    const unsigned char white[]={255,255,255,255, 255,255,255,255,
                                 255,255,255,255, 255,255,255,255};
    cc_ngui_raster(pixels,4,4,6,texture,1,1,quad,white,4);
    for(int y=0;y<4;y++)
        for(int x=0;x<6;x++)
            assert(pixels[y*6+x]==(x<3 && y<3?0xff000080:0));
}

int main(int argc,char **argv) {
    test_raster_edges();
    if(argc!=5 && argc!=6){
        fprintf(stderr,"host MONO_PREFIX PLAYER DATA NGUI_ASSETS [--expect-prefab | --campaign]\n");
        return 2;
    }
    simulate_campaign=argc==6 && strcmp(argv[5],"--campaign")==0;
    assert(cc_rear(959,498,0,108,1919,889)==64);
    assert(cc_rear(960,498,0,108,1919,889)==128);
    assert(cc_rear(959,499,0,108,1919,889)==256);
    assert(cc_rear(960,499,0,108,1919,889)==512);
    assert(!cc_rear(960,107,0,108,1919,889));
    char lib[4096],etc[4096];
    snprintf(lib,sizeof lib,"%s/lib",argv[1]); snprintf(etc,sizeof etc,"%s/etc",argv[1]);
    mono_set_dirs(lib,etc);
    mono_config_parse(NULL);
    MonoDomain *d=mono_jit_init_version("ChocolateCake","v4.0.30319");
    if(!d)return 3;
    cc_register();
    MonoAssembly *a=mono_domain_assembly_open(d,argv[2]);
    if(!a)return 4;
    char *args[]={argv[2],argv[3],argv[4],"--check-ngui"};
    int result=mono_jit_exec(d,a,4,args);
    if(result==0 && !simulate_campaign){
        printf("Trace: %u NGUI presents, %u map surfaces, %d selected, %d started, %d evolved, %u markers.\n",
               draws,campaign_surfaces,selected_country,began,evolved,max_markers);
        fflush(stdout);
        assert(draws>=28);
        assert(campaign_surfaces>25 && selected_country!=0 && began==1 && evolved==1 && popped>0 && max_markers>0);
        assert(imported==(argc==6));
        if(imported)assert(font_batches>1 && animated_batch>0);
        assert(actions_taken==sizeof(actions)/sizeof(actions[0]) && page==Exit && row==1);
        printf("NGUI frames: %u. Dynamic font batches: %u. Animated batches: %d.\n",draws,font_batches,animated_batch);
        printf("Campaign map frames: %u. Country ID: %d. Maximum vehicle and bonus markers: %u.\n",
               campaign_surfaces,selected_country,max_markers);
    }
    mono_jit_cleanup(d);
    return result;
}
