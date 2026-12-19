#include "cc_paths.h"
#include "profile.h"
#include "platform.h"
#include "graphics.h"
#include "audio.h"
#include "menu_assets.h"
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <zlib.h>
static int current_page=-1;
static int preview_model=-1,preview_blue;
void cc_preview(int model,int blue){preview_model=model;preview_blue=blue;}
void cc_map(const unsigned char *ids,int cx,int cy,int selected){
    uint32_t colors[256];
    for(int i=0;i<256;i++)colors[i]=0xff787257;
    cc_campaign(ids,colors,NULL,0,cx,cy,selected);
    cc_swap();
}
enum { MENU_PAGES=11, MENU_ROWS=7, CARD_X=446, CARD_Y=134, CARD_W=466, CARD_H=330 };
static uint32_t surface[960*544], menu_frame[960*544];
static uint32_t cards[MENU_ROWS][CARD_W*CARD_H];
static uint32_t cover[CC_COVER_WIDTH*CC_COVER_HEIGHT];
static int menu_frame_ready;

static void copy_rows(uint32_t *dst,unsigned pitch,const uint32_t *src,unsigned width,unsigned height){
    for(unsigned y=0;y<height;y++)memcpy(dst+y*pitch,src+y*width,width*sizeof(uint32_t));
}

// Title / Single Player default to a lazy fallback. The imported NGUI
// path provides its own opaque background before emitting any widgets.
static int pending_page=-1,pending_row;
void cc_menu(int page,int row){
    static int last_row=-1;
    preview_model=-1;
    if(current_page>=0 && (page!=current_page ||
       ((page==0||page==1) && row!=last_row)))cc_audio_play(CC_MENU);
    current_page=page;
    last_row=row;
    menu_frame_ready=1;
    pending_page=page==0||page==1?page:-1;
    pending_row=row;
}

static void draw_pending_menu(void){
    if(pending_page<0)return;
    const int page=pending_page,row=pending_row;
    pending_page=-1;
    CC_SCOPE(CC_GL);
    static int cached=-1,row_count,last_drawn_page=-1,last_drawn_row=-1;
    static int cover_ready=-1;
    menu_frame_ready=0;
    if(cached!=page){
        cached=-1;
        char path[80];
        snprintf(path,sizeof(path),CC_FRONTEND "/%d.gz",page);
        gzFile f=gzopen(path,"rb");
        if(!f){cc_status("Missing menu surface");return;}
        row_count=gzgetc(f);
        int complete=row_count>=0 && row_count<=MENU_ROWS &&
            gzread(f,surface,sizeof(surface))==sizeof(surface);
        for(int i=0;complete && i<row_count;i++)
            complete=gzread(f,cards[i],sizeof(cards[i]))==sizeof(cards[i]);
        gzclose(f);
        if(!complete){cc_status("Incomplete menu surface");return;}
        cached=page;
    }
    if(page==0 && cover_ready<0){
        cover_ready=cc_read_title_cover(CC_CONTENT "/PlagueIncEvolved_Data/sharedassets0.assets.resS",cover);
        cc_status(cover_ready?"Loaded original title textures.":"Original title texture stream unavailable or incompatible.");
    }

    menu_frame_ready=1;
    if(page==last_drawn_page && row==last_drawn_row){cc_cached_background(NULL);return;}
    last_drawn_page=page;last_drawn_row=row;
    memcpy(menu_frame,surface,sizeof(menu_frame));
    if(row<0 || row>=row_count){
        cc_cached_background(menu_frame);
        cc_swap();
        return;
    }
    copy_rows(menu_frame+CARD_Y*960+CARD_X,960,cards[row],CARD_W,CARD_H);
    if(page==0 && cover_ready)
        copy_rows(menu_frame+(CARD_Y+16)*960+CARD_X+16,960,cover,CC_COVER_WIDTH,CC_COVER_HEIGHT);
    cc_cached_background(menu_frame);
}

void cc_original_title(void){
    cc_launch_release();
    if(preview_model>=0 && preview_model<=12){cc_specimen(preview_model,preview_blue!=0);return;}
    CC_SCOPE(CC_GL);
    static uint32_t *texture;
    static int checked;
    if(!checked){
        checked=1;
        gzFile f=gzopen(CC_MEDIA "/title.gz","rb");
        if(f){
            texture=malloc(sizeof(menu_frame));
            if(texture && gzread(f,texture,sizeof(menu_frame))!=sizeof(menu_frame)){
                free(texture);
                texture=NULL;
            }
            gzclose(f);
        }
    }
    if(texture && cc_title_background(texture))pending_page=-1;
    else draw_pending_menu();

}

void cc_ngui(const unsigned char *pixels,int width,int height,const float *xyuv,
             const unsigned char *tint,int count){
    CC_SCOPE(CC_GL);
    draw_pending_menu();
    if(!menu_frame_ready)return;
    cc_widgets(pixels,width,height,xyuv,tint,count);
}

void cc_present_ngui(void){
    draw_pending_menu();
    if(!menu_frame_ready)return;
    cc_swap();
}

static void campaign_dot(int x,int y,int radius,uint32_t color){
    for(int dy=-radius;dy<=radius;dy++)for(int dx=-radius;dx<=radius;dx++){
        if(dx*dx+dy*dy>radius*radius || x+dx<0 || x+dx>=920 || y+dy<0 || y+dy>=365)continue;
        menu_frame[(y+dy+114)*960+x+dx+20]=color;
    }
}

void cc_campaign(const unsigned char *ids,const uint32_t *colors,const int16_t *markers,
                 int count,int cursor_x,int cursor_y,int selected){
    CC_SCOPE(CC_GL);

    menu_frame_ready=1;
    pending_page=-1;
    current_page=6;
    
    cc_game_background(ids!=NULL);
    if(!ids)return;
    if(cc_world_draw(colors,selected)){
        cc_map_marks_colored(markers,count<0?0:count>CC_MAP_MARK_LIMIT?CC_MAP_MARK_LIMIT:count,
                             cursor_x,cursor_y,colors);
        return;
    }
    const int overlay=(colors[0]>>24)==CC_COUNTRY_OVERLAY_TAG;
    uint32_t flat[256];
    if(overlay){
        flat[0]=0xff34271cu;
        for(unsigned id=1;id<256;id++){
            const uint32_t src=colors[id], base=0xff585238u;
            const unsigned a=src>>24;
            uint32_t value=0xff000000u;
            for(unsigned shift=0;shift<24;shift+=8){
                unsigned fg=(src>>shift)&255, bg=(base>>shift)&255;
                value|=((fg*a+bg*(255-a)+127)/255)<<shift;
            }
            flat[id]=value;
        }
    }
    memset(menu_frame,0,sizeof(menu_frame));
    for(int y=0;y<365;y++){
        for(int x=0;x<920;x++){
            int k=y*920+x,id=ids[k];
            int border=id && ((x>0 && ids[k-1]!=id) || (y>0 && ids[k-920]!=id));
            uint32_t color=overlay?flat[id]:colors[id];
            if(border)color=id==selected?0xffd0e48c:0xff514033;
            menu_frame[(114+y)*960+20+x]=color;
        }
    }
    for(int i=0;i<count;i++){
        int x=markers[i*3],y=markers[i*3+1],type=markers[i*3+2];
        if((type&0xfe00)==0x4000)continue; // Optional GL stamps never become stock fallback dots.
        if(type==0 || type>=4)campaign_dot(x,y,2,0xffe6e6d6);
        else {
            campaign_dot(x,y,7,0xff2b251a);
            campaign_dot(x,y,5,type==2?0xffe4a659:0xff55c4f7);
        }
    }
    for(int i=-6;i<=6;i++){
        if(i>=-1 && i<=1)continue;
        if(cursor_x+i>=0 && cursor_x+i<920)menu_frame[(114+cursor_y)*960+20+cursor_x+i]=0xffffffff;
        if(cursor_y+i>=0 && cursor_y+i<365)menu_frame[(114+cursor_y+i)*960+20+cursor_x]=0xffffffff;
    }
    cc_overlay(menu_frame);
}
