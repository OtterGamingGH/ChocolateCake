#include "menu_assets.h"
#include "menu_index.h"
#include <stdio.h>
#include <zlib.h>

enum { BG_SIZE=256, LOGO_DRAW_WIDTH=340 };
#define LOGO_DRAW_HEIGHT (LOGO_DRAW_WIDTH*LOGO_HEIGHT/LOGO_WIDTH)

static uint16_t little16(const uint8_t *p){
    return p[0] | p[1]<<8;
}

static uint32_t rgb565(uint16_t value){
    unsigned r=value>>11,g=(value>>5)&63,b=value&31;
    return ((r<<3)|(r>>2)) | (((g<<2)|(g>>4))<<8) | (((b<<3)|(b>>2))<<16);
}

static uint32_t blend(uint32_t a,uint32_t b,unsigned weight,unsigned total){
    uint32_t color=0xff000000;
    for(unsigned shift=0;shift<24;shift+=8){
        unsigned v=((a>>shift)&255)*weight+((b>>shift)&255)*(total-weight);
        color|=(v/total)<<shift;
    }
    return color;
}

static uint32_t sample_dxt1(const uint8_t *image,unsigned x,unsigned y){
    const uint8_t *block=image+8*((y/4)*(BG_SIZE/4)+x/4);
    uint16_t a=little16(block),b=little16(block+2);
    uint32_t colors[]={rgb565(a),rgb565(b),0,0};
    colors[2]=a>b?blend(colors[0],colors[1],2,3):blend(colors[0],colors[1],1,2);
    if(a>b)colors[3]=blend(colors[0],colors[1],1,3);
    return colors[(block[4+y%4]>>(2*(x%4)))&3]|0xff000000;
}

static int read_cover(FILE *file,uint32_t *cover){
    uint8_t background[BG_SIZE*BG_SIZE/2];
    if(fseek(file,BACKGROUND_OFFSET,SEEK_SET)!=0 ||
       fread(background,1,sizeof(background),file)!=sizeof(background) ||
       crc32(0,background,sizeof(background))!=BACKGROUND_CRC) return 0;

    for(unsigned y=0;y<CC_COVER_HEIGHT;y++){
        // Center-crop the square source to the cover's aspect ratio.
        const unsigned visible=BG_SIZE*CC_COVER_HEIGHT/CC_COVER_WIDTH;
        unsigned sy=(BG_SIZE-visible)/2+(CC_COVER_HEIGHT-1-y)*visible/CC_COVER_HEIGHT;
        for(unsigned x=0;x<CC_COVER_WIDTH;x++)
            cover[y*CC_COVER_WIDTH+x]=sample_dxt1(background,x*BG_SIZE/CC_COVER_WIDTH,sy);
    }

    uint8_t row[LOGO_WIDTH*4];
    const unsigned left=(CC_COVER_WIDTH-LOGO_DRAW_WIDTH)/2;
    const unsigned top=(CC_COVER_HEIGHT-LOGO_DRAW_HEIGHT)/2;
    uLong checksum=0;
    unsigned draw_y=0;
    for(unsigned y=0;y<LOGO_HEIGHT;y++){
        if(fseek(file,LOGO_OFFSET-y*LOGO_STRIDE,SEEK_SET)!=0 ||
           fread(row,1,sizeof(row),file)!=sizeof(row)) return 0;
        checksum=crc32(checksum,row,sizeof(row));
        while(draw_y<LOGO_DRAW_HEIGHT && draw_y*LOGO_HEIGHT/LOGO_DRAW_HEIGHT==y){
            uint32_t *out=cover+(top+draw_y)*CC_COVER_WIDTH+left;
            for(unsigned x=0;x<LOGO_DRAW_WIDTH;x++){
                const uint8_t *p=row+4*(x*LOGO_WIDTH/LOGO_DRAW_WIDTH);
                uint32_t rgb=p[0]|p[1]<<8|p[2]<<16;
                out[x]=blend(rgb,out[x],p[3],255);
            }
            draw_y++;
        }
    }
    return checksum==LOGO_CRC;
}

int cc_read_title_cover(const char *stream_path,uint32_t *cover){
    FILE *file=fopen(stream_path,"rb");
    if(!file)return 0;
    int result=read_cover(file,cover);
    fclose(file);
    return result;
}
