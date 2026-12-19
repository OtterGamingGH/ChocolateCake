#include <stddef.h>
#define STB_TRUETYPE_IMPLEMENTATION
#define STBTT_STATIC
#include "vendor/stb_truetype.h"

int cc_glyph(const unsigned char *font,int length,int size,int code,int *metrics,
             unsigned char *bitmap,int capacity){
    if(length<12 || size<1 || size>96 || code<0 || code>0xffff)return 0;
    stbtt_fontinfo face={0};
    if(!stbtt_InitFont(&face,font,0))return 0;
    int glyph=stbtt_FindGlyphIndex(&face,code);
    if(!glyph)return 0;
    float scale=stbtt_ScaleForPixelHeight(&face,(float)size);
    int advance,ascent,descent,x0,y0,x1,y1;
    stbtt_GetGlyphHMetrics(&face,glyph,&advance,NULL);
    stbtt_GetFontVMetrics(&face,&ascent,&descent,NULL);
    stbtt_GetGlyphBitmapBox(&face,glyph,scale,scale,&x0,&y0,&x1,&y1);
    int w=x1-x0,h=y1-y0;
    if(w<0 || h<0 || w>96 || h>96 || w*h>capacity)return 0;
    metrics[0]=(int)roundf(scale*advance);
    metrics[1]=x0;
    metrics[2]=(int)roundf(ascent*scale)+y0;
    metrics[3]=w;
    metrics[4]=h;
    metrics[5]=(int)roundf(ascent*scale);
    if(w && h)stbtt_MakeGlyphBitmap(&face,bitmap,w,h,w,scale,scale,glyph);
    return 1;
}
