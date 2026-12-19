#pragma once
#include <math.h>
#include <stdint.h>

// Keep the stock fixed-function inputs and the opt-in CPU light in sync.
static const float cc_land_sun[4]={-.42f,-.48f,-.77f,0.f};
static const float cc_land_diffuse[4]={.38f,.37f,.35f,1.f};
static const float cc_land_ambient[4]={.87f,.87f,.88f,1.f};
static inline float cc_land_lambert(const float normal[3]){
    // The pinned vitaGL vertex shader normalizes the light, not the normal.
    const float inv=1.f/sqrtf(cc_land_sun[0]*cc_land_sun[0]+cc_land_sun[1]*cc_land_sun[1]+cc_land_sun[2]*cc_land_sun[2]);
    float d=normal[0]*(cc_land_sun[0]*inv)+normal[1]*(cc_land_sun[1]*inv)+normal[2]*(cc_land_sun[2]*inv);
    return d>0.f?d:0.f;
}
static inline uint32_t cc_land_tint(unsigned country,uint32_t color,int selected,int xeno){
    int infection=country?(int)(color&255)-56:0;
    if(infection<0)infection=0;
    if(infection>135)infection=135;
    int r=245,g=245,b=245;
    if(country){
        int focused=selected && country==(unsigned)selected;
        if(xeno){r=245-infection/3;g=245-infection;b=focused?185:255;}
        else{r=252;g=252-infection;b=(focused?199:252)-infection;}
    }
    return (uint32_t)r|((uint32_t)g<<8)|((uint32_t)b<<16)|0xff000000u;
}
static inline void cc_land_prelight(float dst[4],float lambert,uint32_t rgba){
    // Stock terrain has zero light ambient and material specular/emission RGB.
    for(unsigned i=0;i<3;i++){
        float tint=((rgba>>(8*i))&255)*(1.f/255.f);
        float lit=tint*cc_land_ambient[i]+(cc_land_diffuse[i]*lambert)*tint;
        dst[i]=lit>=1.f?1.f:lit;
    }
    dst[3]=1.f;
}
