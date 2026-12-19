// Fixed-function equivalent of two offset samples on world_planeSea_Flow.
// Flow.dll supplies phase and speed. Albedo and approximate specular lighting
// share one repeating texture, so only UVs change between frames.
struct flow_vertex { float x,y,z,u,v,du,dv; };
static struct flow_vertex *flow_grid;
static float *flow_points;
static unsigned flow_count;
static float flow_alpha,flow_a,flow_b,flow_period;
static int load_flow(void){
    FILE *f=fopen(CC_MEDIA "/flow.bin","rb");
    if(!f)return 0;
    unsigned h[3],count;
    float alpha;
    int valid=fread(h,sizeof(h),1,f)==1 && h[0]==0x31304c46 &&
        fread(&count,sizeof(count),1,f)==1 && count && count%3==0 && count<=4096 &&
        fread(&alpha,sizeof(alpha),1,f)==1 && alpha>=0 && alpha<=1;
    struct flow_vertex *grid=NULL;
    float *points=NULL;
    if(valid){
        grid=malloc(sizeof(*grid)*count);
        points=malloc(2*count*5*sizeof(*points));
        valid=grid && points && fread(grid,sizeof(*grid),count,f)==count && fgetc(f)==EOF;
    }
    fclose(f);
    if(!valid){free(grid);free(points);return 0;}
    flow_grid=grid;flow_points=points;flow_count=count;flow_alpha=alpha;
    for(unsigned i=0;i<count*2;i++)memcpy(points+i*5,grid+i%count,sizeof(float)*3);
    return 1;
}
static void draw_flow(void){
    float t=fminf(1,fmaxf(0,flow_a/flow_period));
    float ramp=1-fabsf(2*t-1);
    // Preserve total opacity through the two SrcAlpha blend operations.
    float opacity=flow_alpha*.30f,second=opacity*(1-ramp);
    const float weights[]={opacity*ramp/(1-second),second};
    const float phases[]={flow_a,flow_b};
    glEnable(GL_BLEND);
    glBindBuffer(GL_ARRAY_BUFFER,0);
    glBindTexture(GL_TEXTURE_2D,ocean_tex);
    for(unsigned pass=0;pass<2;pass++){
        int alpha=(int)(weights[pass]*255+.5f);
        if(!alpha)continue;
        float *v=flow_points+pass*flow_count*5;
        for(unsigned j=0;j<flow_count;j++){
            const struct flow_vertex *s=flow_grid+j;
            v[j*5+3]=s->u+s->du*phases[pass];
            v[j*5+4]=s->v+s->dv*phases[pass];
        }
        glColor4ub(255,255,255,alpha);
        glVertexPointer(3,GL_FLOAT,20,v);
        glTexCoordPointer(2,GL_FLOAT,20,v+3);
        cc_profile_draw();glDrawArrays(GL_TRIANGLES,0,flow_count);
    }
}
static void draw_clouds(void){
    // Bake material tint into each tile. Submit all four emitters together.
    static float quads[29*4*5];
    glBindBuffer(GL_ARRAY_BUFFER,0);
    glBindTexture(GL_TEXTURE_2D,cloud_tex);glColor4ub(250,252,255,139);
    for(int i=0;i<29;i++){
        float x=fmodf(i*187.f+cc_time*(2.2f+(i%4)*.35f),1350.f)-200;
        float y=(i*233)%440+50,w=115+(i*41)%140,h=w*.63f;
        float u=((i&1)*128+.5f)/256.f,v=(((i>>1)&1)*128+.5f)/256.f;
        for(int j=0;j<4;j++){
            int r=j==1||j==2,b=j>=2;
            float *p=quads+20*i+5*j;
            p[0]=x+r*w;p[1]=y+b*h;p[2]=-12;
            p[3]=u+r*(127.f/256.f);p[4]=v+b*(127.f/256.f);
        }
    }
    glVertexPointer(3,GL_FLOAT,20,quads);glTexCoordPointer(2,GL_FLOAT,20,quads+3);
    cc_profile_draw();glDrawArrays(GL_QUADS,0,29*4);
}
