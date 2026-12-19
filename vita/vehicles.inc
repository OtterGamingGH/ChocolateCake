// Classic vehicles share a material. Submit small groups of moving instances
// together, preserving the per-mesh UV seams and depth order from the exporter.
enum { VEHICLE_BATCH=8, MODEL_VERTICES=1024, MODEL_INDICES=4096 };
struct model { unsigned vertices,indices; float *data; uint16_t *triangles; };
static struct model vehicles[2];
static GLuint vehicle_texture;

static void load_vehicles(void){
    gzFile f=gzopen(CC_MEDIA "/vehicles.gz","rb");
    if(!f)return;
    char tag[4];
    unsigned char *pixels=malloc(256*256*4);
    if(!pixels || !read_exact(f,tag,4) || memcmp(tag,"CCV1",4) || !read_exact(f,pixels,256*256*4))goto done;
    for(int i=0;i<2;i++){
        struct model *m=&vehicles[i];
        unsigned sizes[2];
        if(!read_exact(f,sizes,8) || !sizes[0] || sizes[0]>MODEL_VERTICES || !sizes[1] || sizes[1]>MODEL_INDICES || sizes[1]%3)goto done;
        m->vertices=sizes[0];m->indices=sizes[1];
        m->data=malloc(m->vertices*20);m->triangles=malloc(m->indices*2);
        if(!m->data || !m->triangles || !read_exact(f,m->data,m->vertices*20) || !read_exact(f,m->triangles,m->indices*2))goto done;
        for(unsigned j=0;j<m->indices;j++)if(m->triangles[j]>=m->vertices)goto done;
    }
    glGenTextures(1,&vehicle_texture);
    upload(vehicle_texture,256,256,pixels,GL_CLAMP_TO_EDGE);
done:
    if(!vehicle_texture)for(int i=0;i<2;i++){free(vehicles[i].data);free(vehicles[i].triangles);}
    free(pixels);gzclose(f);
}
static void draw_vehicles(const int16_t *marks,int count){
    static float data[VEHICLE_BATCH*MODEL_VERTICES*5];
    static uint16_t indices[VEHICLE_BATCH*MODEL_INDICES];
    unsigned v=0,n=0,instances=0;
    if(!vehicle_texture)return;
    glColor4ub(255,255,255,255);
    glBindTexture(GL_TEXTURE_2D,vehicle_texture);
    glVertexPointer(3,GL_FLOAT,20,data);glTexCoordPointer(2,GL_FLOAT,20,data+3);
    for(int i=0;i<=count;i++){
        if(instances && (instances==VEHICLE_BATCH || i==count)){
            cc_profile_draw();glDrawElements(GL_TRIANGLES,n,GL_UNSIGNED_SHORT,indices);
            v=n=instances=0;
        }
        if(i==count)break;
        int code=marks[i*3+2];
        if(code<4 || code>=516)continue;
        const struct model *m=vehicles+(code-4)/256;
        float angle=((code-4)%256)*(6.2831853f/256),s=sinf(angle),c=cosf(angle);
        float x=20+marks[i*3],y=114+marks[i*3+1];
        for(unsigned j=0;j<m->vertices;j++){
            const float *src=m->data+5*j;float *dst=data+5*(v+j);
            dst[0]=x+c*src[0]-s*src[1];dst[1]=y+s*src[0]+c*src[1];
            dst[2]=src[2];dst[3]=src[3];dst[4]=src[4];
        }
        for(unsigned j=0;j<m->indices;j++)indices[n++]=v+m->triangles[j];
        v+=m->vertices;instances++;
    }
}
