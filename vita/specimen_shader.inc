// Common tangent-space lighting, with Cg bindings for vitaGL and GLSL 1.20 for SDL.
#ifdef __vita__
#define SPEC_HEADER ""
#define SPEC_VERTEX "void main(float3 pos,float3 nor,float2 uv,float4 tan4,out float4 clip:POSITION,out float3 N:TEXCOORD0,out float4 T:TEXCOORD1,out float2 V:TEXCOORD2){"
#define SPEC_FRAGMENT "uniform sampler2D surfaceMap:TEXUNIT0;float4 main(float3 N:TEXCOORD0,float4 T:TEXCOORD1,float2 V:TEXCOORD2){float3 tex=tex2D<float>(surfaceMap,V).rgb;"
#define SPEC_END "return float4(rgb,1.0);}"
#else
#define SPEC_HEADER "#version 120\n#define float2 vec2\n#define float3 vec3\n#define float4 vec4\nvarying vec3 N;varying vec4 T;varying vec2 V;\n"
#define SPEC_VERTEX "attribute vec3 pos,nor;attribute vec2 uv;attribute vec4 tan4;\n#define clip gl_Position\nvoid main(){"
#define SPEC_FRAGMENT "uniform sampler2D surfaceMap;void main(){vec3 tex=texture2D(surfaceMap,V).rgb;"
#define SPEC_END "gl_FragColor=vec4(rgb,1.0);}"
#endif
static const char *spec_vs=SPEC_HEADER
"uniform float4 spin; uniform float4 centre;"
"float3 turn(float3 p){float x=p.x*spin.x+p.z*spin.y;return float3(x*spin.z-p.y*spin.w,p.y*spin.z+x*spin.w,p.z*spin.x-p.x*spin.y);}"
SPEC_VERTEX
"float3 p=pos;p.y+=centre.w*sin(5.0*p.x+spin.y*6.0);p=turn(p)*centre.z;"
"clip=float4((centre.x+p.x)/480.0-1.0,1.0-(centre.y-p.y)/272.0,-p.z/8192.0,1.0);"
"N=turn(nor);T=float4(turn(tan4.xyz),tan4.w);V=uv;}";
static const char *spec_fs=SPEC_HEADER
"uniform float4 baseTone,edgeTone,glowTone,specTone;"
SPEC_FRAGMENT
"float3 n=normalize(N);float3 t=normalize(T.xyz);float3 b=cross(n,t)*T.w;"
"float2 slope=(tex.rg*2.0-1.0)*edgeTone.w;"
"n=normalize(n*sqrt(max(0.01,1.0-dot(slope,slope)))+slope.x*t+slope.y*b);"
"float3 l=normalize(float3(-0.49,0.66,0.76));float3 eye=float3(0.0,0.0,1.0);"
"float diff=max(0.0,dot(n,l));float rim=pow(max(0.0,1.0-abs(n.z)),max(0.5,baseTone.w));"
"float spec=pow(max(0.0,dot(n,normalize(l+eye))),max(1.0,specTone.w));"
"float3 rgb=glowTone.rgb*0.29+baseTone.rgb*(0.16+0.58*diff)*(1.0+glowTone.w*(tex.b-0.5))+edgeTone.rgb*(0.74*rim)+specTone.rgb*spec;"
SPEC_END;
static GLuint specimen_program,normal_tex;
static int spec_ready;
extern void cc_status(const char *);
static void init_specimen_shader(void){
    if(spec_ready)return;
    spec_ready=1;
#ifndef __vita__
    if(getenv("CC_FIXED_PREVIEW"))return;
#endif
    GLuint program=glCreateProgram();
    const char *src[]={spec_vs,spec_fs};
    GLint ok=0;
    for(int i=0;i<2;i++){
        GLuint sh=glCreateShader(i?GL_FRAGMENT_SHADER:GL_VERTEX_SHADER);
        GLint len=strlen(src[i]);
        glShaderSource(sh,1,&src[i],&len);glCompileShader(sh);
        glGetShaderiv(sh,GL_COMPILE_STATUS,&ok);
        if(!ok){
            char msg[512]={0};glGetShaderInfoLog(sh,511,NULL,msg);cc_status(msg);
            glDeleteShader(sh);glDeleteProgram(program);cc_status("Preview fallback: shader compilation");return;
        }
        glAttachShader(program,sh);glDeleteShader(sh);
    }
    const char *names[]={"pos","nor","uv","tan4"};
    for(int i=0;i<4;i++)glBindAttribLocation(program,i,names[i]);
    glLinkProgram(program);glGetProgramiv(program,GL_LINK_STATUS,&ok);
    if(!ok){glDeleteProgram(program);cc_status("Preview fallback: shader link");return;}
    specimen_program=program;cc_status("Preview shader ready: tangent normals, emission and rim");
}
static void draw_lit(int k,int blue,float cx,float cy,float radius,float light,float c,float s,float u,float v){
    float *m=specimen.mat;
    GLuint p=specimen_program;
    glUseProgram(p);glBindTexture(GL_TEXTURE_2D,normal_tex);
#ifndef __vita__
    glUniform1i(glGetUniformLocation(p,"surfaceMap"),0);
#endif
    glUniform4f(glGetUniformLocation(p,"centre"),cx,cy,radius,k==3?.21f:0);
    glUniform4f(glGetUniformLocation(p,"spin"),c,s,u,v);
    glUniform4f(glGetUniformLocation(p,"baseTone"),m[0]*light,m[1]*light,m[2]*light,m[9]);
    glUniform4f(glGetUniformLocation(p,"edgeTone"),(blue?.56f:m[6])*light,(blue?.9f:m[7])*light,(blue?1.f:m[8])*light,k==11?.34f:.66f);
    glUniform4f(glGetUniformLocation(p,"glowTone"),m[3]*light,m[4]*light,m[5]*light,k>=11?1.f:0.f);
    glUniform4f(glGetUniformLocation(p,"specTone"),m[10],m[11],m[12],m[13]);
    specimen_vertex *a=specimen.input;
    for(int i=0;i<4;i++)glEnableVertexAttribArray(i);
    glVertexAttribPointer(0,3,GL_FLOAT,GL_FALSE,sizeof(*a),&a->x);
    glVertexAttribPointer(1,3,GL_FLOAT,GL_FALSE,sizeof(*a),&a->nx);
    glVertexAttribPointer(2,2,GL_FLOAT,GL_FALSE,sizeof(*a),&a->u);
    glVertexAttribPointer(3,4,GL_FLOAT,GL_FALSE,sizeof(*a),&a->tx);
    cc_profile_draw();glDrawElements(GL_TRIANGLES,specimen.count,GL_UNSIGNED_SHORT,specimen.indices);
    for(int i=0;i<4;i++)glDisableVertexAttribArray(i);
    glUseProgram(0);
}
