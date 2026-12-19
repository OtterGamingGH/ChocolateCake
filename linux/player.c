#include "cc_paths.h"
#include "platform.h"
#include "graphics.h"
#include "profile.h"
#include "audio.h"
#include <SDL2/SDL.h>
#include <GL/gl.h>
#include "vm.h"
#ifndef CC_AOT
#include <mono/jit/jit.h>
#include <mono/metadata/assembly.h>
#include <mono/metadata/mono-config.h>
#endif
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

#include "name_input.h"
static SDL_Window *window;
static SDL_AudioDeviceID audio;
static SDL_GameController *pad;
static int xeno,impacts,techs,alert_pending;
enum { PROBE_FRAMES=114, METEOR_TIMEOUT=PROBE_FRAMES+120 };
static const char *trace;
static int captures,profile_no_captures;
static int probe,tapped,tx,ty,started,prefab,frames,saved=-1,restored=-1;
static float zoom=1;
static Uint64 next;
static unsigned queued;
void cc_status(const char *s){
    if(strstr(s,"Meteor arrived:"))impacts++;
    if(xeno && !strncmp(s,"Popup ",6))alert_pending=strcmp(s,"Popup dismissed")!=0;
    if(!strncmp(s,"Evolved ",8))techs++;
    puts(s); fflush(stdout);
    if(strstr(s,"Campaign began in "))started++;
    if(strstr(s,"Loaded original menu prefab"))prefab++;
    sscanf(s,"Saved on day %d",&saved);
    sscanf(s,"Restored Classic campaign on day %d",&restored);
}
int sceAudioOutOpenPort(int type,int len,int rate,int mode){
    SDL_AudioSpec want={0};
    want.freq=rate;want.format=AUDIO_S16SYS;want.channels=2;want.samples=len;
    audio=SDL_OpenAudioDevice(NULL,0,&want,NULL,0);
    if(!audio)return -1;
    SDL_PauseAudioDevice(audio,0);return audio;
}
int sceAudioOutOutput(int p,const void *samples){
    for(int i=0;SDL_GetQueuedAudioSize(p)>8192;i++){
        if(i>200)return -1;
        SDL_Delay(2);
    }
    int rc=SDL_QueueAudio(p,samples,4096);if(!rc)queued++;return rc;
}
int sceAudioOutReleasePort(int p){SDL_CloseAudioDevice(p);return 0;}
int cc_touch(int *x,int *y){*x=tx;*y=ty;int t=tapped;tapped=0;return t;}
float cc_pinch(void){return zoom;}
static void shot(const char *name){
    unsigned char *p=malloc(960*544*4);
    if(!p)exit(4);
    glReadPixels(0,0,960,544,GL_RGBA,GL_UNSIGNED_BYTE,p);
    FILE *f=fopen(name,"wb");if(!f || glGetError()!=GL_NO_ERROR)exit(5);
    fprintf(f,"P6\n960 544\n255\n");
    for(int y=543;y>=0;y--)for(int x=0;x<960;x++)fwrite(p+4*(960*y+x),1,3,f);
    fclose(f);free(p);
}
static int movie_check,play_movie;
void desktop_swap(void){
    if(movie_check==2 && !cc_frame)shot("skip.ppm");
    if(probe){
        if(trace){
            if(!profile_no_captures && cc_frame%2==0){
                char name[64];snprintf(name,sizeof(name),"menu-%03d.ppm",cc_frame/2);
                shot(name);captures++;
            }
        }else if(xeno)switch(cc_frame){
        case 0:shot("title.ppm");break;
        case 2:shot("single.ppm");break;
        case 10:shot("special.ppm");break;
        case 12:shot("genes.ppm");break;
        case 14:shot("difficulty.ppm");break;
        case 16:shot("name.ppm");break;
        case 22:shot("impact.ppm");break;
        case 30:shot("seed.ppm");break;
        case 38:shot("tether.ppm");break;
        case 42:shot("actions.ppm");break;
        case 50:shot("map.ppm");break;
        case 110:shot("resumed.ppm");break;
        }else switch(cc_frame){
        case 0:shot("title.ppm");break;
        case 2:shot("single.ppm");break;
        case 4:shot("plague.ppm");break;
        case 6:shot("genes.ppm");break;
        case 12:shot("name.ppm");break;
        case 8:shot("difficulty.ppm");break;
        case 28:shot("popup.ppm");break;
        case 40:shot("map.ppm");break;
        case 52:shot("evolution.ppm");break;
        case 56:shot("tab.ppm");break;
        case 64:shot("pause.ppm");break;
        case 110:shot("resumed.ppm");break;
        }
    }
    SDL_GL_SwapWindow(window);
}
static float axis(int i){
    int n=pad?SDL_GameControllerGetAxis(pad,i):0;
    return abs(n)<5000?0:n/32768.f;
}
int cc_poll(void){
    tapped=0; zoom=1;
    Uint8 pressed[SDL_NUM_SCANCODES]={0};
    SDL_Event e;
    if(probe){
        int f=++frames;
        // The second meteor can still be in flight in a day-three save.
        // Let the restored simulation finish its trip, with a hard timeout.
        int limit=trace?2*(int)strlen(trace):PROBE_FRAMES;
        if(xeno && impacts<2 && restored>0)limit=METEOR_TIMEOUT;
        if(f>limit)return 0;
        SDL_Scancode code=SDL_SCANCODE_UNKNOWN;
        if(trace){
            if(!(f%2)){
                const char *letters="CUDBLRXYQEPT.NZ@";
                const SDL_Scancode codes[]={SDL_SCANCODE_RETURN,SDL_SCANCODE_UP,SDL_SCANCODE_DOWN,SDL_SCANCODE_ESCAPE,SDL_SCANCODE_LEFT,SDL_SCANCODE_RIGHT,SDL_SCANCODE_X,SDL_SCANCODE_Y,SDL_SCANCODE_Q,SDL_SCANCODE_E,SDL_SCANCODE_P,SDL_SCANCODE_TAB,SDL_SCANCODE_UNKNOWN,SDL_SCANCODE_UNKNOWN,SDL_SCANCODE_BACKSPACE,SDL_SCANCODE_UNKNOWN};
                extern int cc_waiting_for_server(void);
                if(trace[f/2-1]==46 && getenv("CC_TRACE_WAIT") && cc_waiting_for_server()){frames-=2;SDL_Delay(45);}
                const char *key=strchr(letters,trace[f/2-1]);
                if(!key)exit(10);
                
                code=codes[key-letters];
                if(*key=='@'){
                    static const char *taps;
                    if(!taps)taps=getenv("CC_TRACE_TAPS");
                    SDL_Event tap={0};int n=0;
                    if(!taps||sscanf(taps," %d,%d%n",&tap.button.x,&tap.button.y,&n)!=2||n<=0)exit(10);
                    taps+=n;
                    tap.type=SDL_MOUSEBUTTONUP;tap.button.button=SDL_BUTTON_LEFT;
                    if(SDL_PushEvent(&tap)!=1)exit(8);
                }
                if(*key=='N'){
                    SDL_Event text={0};text.type=SDL_TEXTINPUT;
                    SDL_strlcpy(text.text.text,getenv("CC_TRACE_TEXT")?getenv("CC_TRACE_TEXT"):"Test X",sizeof(text.text.text));
                    if(SDL_PushEvent(&text)!=1)exit(8);
                }
                printf("Input %d %c\n",f/2,*key);
            }
        }else if(xeno && f>PROBE_FRAMES){
            if(alert_pending && f%4==0)code=SDL_SCANCODE_RETURN;
        }else if(xeno && f>=4 && f<52){
            switch(f){
            case 4:code=SDL_SCANCODE_X;break;case 8:code=SDL_SCANCODE_UP;break;
            case 10:break;
            case 6:break;case 12:case 16:case 18:case 30:case 38:case 44:code=SDL_SCANCODE_RETURN;break;
            case 14:case 24:code=SDL_SCANCODE_X;break;
            case 20:case 26:case 32:case 34:code=SDL_SCANCODE_E;break;
            case 42:code=SDL_SCANCODE_Q;break;
            case 40:case 46:code=SDL_SCANCODE_ESCAPE;break;
            case 28:case 36:{
                SDL_Event tap={0};tap.type=SDL_MOUSEBUTTONUP;
                tap.button.button=SDL_BUTTON_LEFT;tap.button.x=f==28?385:495;tap.button.y=344;
                if(SDL_PushEvent(&tap)!=1)exit(8);
                break;
            }
            }
        }else switch(f){
        case 2: { // The same release event used by the desktop mouse.
            SDL_Event tap={0};tap.type=SDL_MOUSEBUTTONUP;
            tap.button.button=SDL_BUTTON_LEFT;tap.button.x=90;tap.button.y=255;
            if(SDL_PushEvent(&tap)!=1)exit(8);
            break;
        }
        case 4:case 6:case 12:case 16:case 30:case 70:case 72:case 80:case 84:case 92:case 94:code=SDL_SCANCODE_RETURN;break;
        case 10:case 74:case 76:case 78:code=SDL_SCANCODE_UP;break;
        case 18:case 54:case 56:code=SDL_SCANCODE_E;break;
        case 8:case 52:code=SDL_SCANCODE_X;break;
        case 60:case 86:case 88:code=SDL_SCANCODE_ESCAPE;break;
        case 14:code=SDL_SCANCODE_Y;break;
        case 64:code=SDL_SCANCODE_P;break;
        case 66:case 68:case 82:case 90:code=SDL_SCANCODE_DOWN;break;
        }
        if(code){
            SDL_Event key={0};key.type=SDL_KEYDOWN;key.key.keysym.scancode=code;
            key.key.keysym.sym=SDL_GetKeyFromScancode(code);
            if(SDL_PushEvent(&key)!=1)exit(9);
            key.type=SDL_KEYUP;if(SDL_PushEvent(&key)!=1)exit(9);
        }
    }
    static int release;
    if(editing)release=1;
    while(SDL_PollEvent(&e)){
        if(editing && e.type!=SDL_QUIT && !(e.type==SDL_KEYDOWN && e.key.keysym.sym==SDLK_F10)
                && e.type!=SDL_CONTROLLERDEVICEREMOVED){edit_event(&e);continue;}
        if(e.type==SDL_KEYDOWN && !e.key.repeat && (unsigned)e.key.keysym.scancode<SDL_NUM_SCANCODES)
            pressed[e.key.keysym.scancode]=1;
        if(e.type==SDL_QUIT)return 0;
        if(e.type==SDL_KEYDOWN && e.key.keysym.sym==SDLK_F10)return 0;
        if(e.type==SDL_CONTROLLERDEVICEADDED&&!pad)pad=SDL_GameControllerOpen(e.cdevice.which);
        if(e.type==SDL_CONTROLLERDEVICEREMOVED&&pad&&!SDL_GameControllerGetAttached(pad)){
            SDL_GameControllerClose(pad);pad=NULL;
        }
        if(e.type==SDL_MOUSEBUTTONUP&&e.button.button==SDL_BUTTON_LEFT){
            tx=e.button.x;ty=e.button.y;tapped=1;
        }
        if(e.type==SDL_MOUSEWHEEL)zoom=e.wheel.y>0?1.18f:0.85f;
    }
    const Uint8 *k=SDL_GetKeyboardState(NULL);
    const int keys[16]={SDL_SCANCODE_RETURN,SDL_SCANCODE_ESCAPE,SDL_SCANCODE_X,SDL_SCANCODE_Y,
        SDL_SCANCODE_Q,SDL_SCANCODE_E,0,0,0,0,SDL_SCANCODE_TAB,SDL_SCANCODE_P,
        SDL_SCANCODE_UP,SDL_SCANCODE_DOWN,SDL_SCANCODE_LEFT,SDL_SCANCODE_RIGHT};
    const int buttons[16]={0,1,2,3,9,10,-1,-1,7,8,4,6,11,12,13,14};
    unsigned b=0;
    for(int i=0;i<16;++i)if((keys[i]&&(k[keys[i]]||pressed[keys[i]])) ||
        (pad&&buttons[i]>=0&&SDL_GameControllerGetButton(pad,buttons[i])))b|=1u<<i;
    if(k[SDL_SCANCODE_SPACE]||pressed[SDL_SCANCODE_SPACE])b|=1;
    cc_sticks[0]=k[SDL_SCANCODE_D]-k[SDL_SCANCODE_A];if(!cc_sticks[0])cc_sticks[0]=axis(0);
    cc_sticks[1]=k[SDL_SCANCODE_W]-k[SDL_SCANCODE_S];if(!cc_sticks[1])cc_sticks[1]=-axis(1);
    cc_sticks[2]=axis(2);cc_sticks[3]=-axis(3);
    if(release){
        if(!editing && !b)release=0;
        memset(cc_sticks,0,sizeof(cc_sticks));b=tapped=0;
    }
    if(probe){
        cc_tick(1000000ull+frames*250000ull,b);
    }else{
        Uint64 now=SDL_GetTicks64();
        if(next>now)SDL_Delay((Uint32)(next-now));
        now=SDL_GetTicks64();next=now+16;
        cc_tick(now*1000,b);
    }
    return 1;
}
#include "intro.inc"
int cc_play_intro(void){
    if(play_movie){
        glFinish();
        int playback=desktop_intro(movie_check);
        if(playback<0)return -1;
        if(movie_check && !playback)return -2;
    }
    if(!cc_audio_start())fprintf(stderr,"Audio unavailable %s\n",SDL_GetError());
    return 0;
}
int main(int argc,char **argv){
    if(argc<4)return 2;
#ifdef CC_EXTERNAL_DATA
    extern const char *cc_check_data(void);
    const char *bad=cc_check_data();
    if(bad){fprintf(stderr,"Missing or mismatched file %s\n",bad);return 11;}
#endif
    xeno=argc>4&&!strcmp(argv[4],"--probe-xenolith");
    if(argc>5&&!strcmp(argv[4],"--trace"))trace=argv[5];
    profile_no_captures=trace && getenv("CC_PROFILE_NO_CAPTURES")!=NULL;
    int intro_check=argc>4 && !strcmp(argv[4],"--probe-intro");
    if(argc>4 && !strcmp(argv[4],"--probe-skip"))intro_check=2;
    probe=intro_check||trace||xeno||(argc>4&&!strcmp(argv[4],"--probe"));
    if(SDL_Init(SDL_INIT_VIDEO|SDL_INIT_TIMER)<0)goto fail;
    SDL_InitSubSystem(SDL_INIT_GAMECONTROLLER);
    SDL_InitSubSystem(SDL_INIT_AUDIO);
    SDL_GL_SetAttribute(SDL_GL_DOUBLEBUFFER,1);
    SDL_GL_SetAttribute(SDL_GL_CONTEXT_MAJOR_VERSION,2);
    SDL_GL_SetAttribute(SDL_GL_CONTEXT_MINOR_VERSION,1);
    window=SDL_CreateWindow("Plague Inc : Evolved",SDL_WINDOWPOS_CENTERED,SDL_WINDOWPOS_CENTERED,960,544,
        SDL_WINDOW_OPENGL|(probe?SDL_WINDOW_HIDDEN:SDL_WINDOW_SHOWN));
    if(!window)goto fail;
    SDL_GLContext ctx=SDL_GL_CreateContext(window);if(!ctx)goto fail;
    SDL_GL_SetSwapInterval(probe?0:1);
    cc_graphics_start();
    cc_prepare_programs();
    if(!probe || intro_check){
        if(cc_launch_prepare() && cc_launch_draw()){
            if(intro_check==2)shot("launch.ppm");
            SDL_GL_SwapWindow(window);
        }
        else if(intro_check)return 14;
    }
    movie_check=intro_check;
    play_movie=intro_check || (!probe && (argc<=4 || strcmp(argv[4],"--skip-intro")));
    if(!cc_world_load(CC_MEDIA "/world.gz"))return 3;
#ifdef CC_AOT
    int rc=cc_vm_execute(CC_CONTENT,CC_FRONTEND "/ngui.bin",EVOLVED_DATA);
    cc_audio_stop();
#else
    mono_set_dirs(argv[1],argv[2]);mono_config_parse(NULL);
    MonoDomain *domain=mono_jit_init_version("ChocolateCake","v4.0.30319");
    if(!domain)return 4;
    cc_register();
    MonoAssembly *app=mono_domain_assembly_open(domain,argv[3]);if(!app)return 5;
    char *args[]={argv[3],CC_CONTENT,CC_FRONTEND "/ngui.bin",EVOLVED_DATA};
    int rc=mono_jit_exec(domain,app,4,args);
    cc_audio_stop();mono_jit_cleanup(domain);
#endif
    if(pad)SDL_GameControllerClose(pad);
    SDL_GL_DeleteContext(ctx);SDL_DestroyWindow(window);SDL_Quit();
    if(probe){
        cc_profile_ngui_report();
        if(trace){
            printf("Trace captures=%d result=%d\n",captures,rc);
            // An input-free, retained title is expected to present only once.
            int minimum=strspn(trace,".")==strlen(trace)?1:2;
            return rc||!prefab||(!profile_no_captures && captures<minimum);
        }
        printf("Save day %d / restore day %d\n",saved,restored);
        printf("Probe prefab=%d campaign=%d frames=%d audio_blocks=%u result=%d\n",prefab,started,cc_frame,queued,rc);
        if(xeno){printf("Xenolith impacts=%d evolutions=%d\n",impacts,techs);if(impacts<2||techs<2)return 7;}
        if(!prefab||started!=1||!queued||saved<1||restored!=saved)return 6;
        if(cc_frame<PROBE_FRAMES || cc_frame>(xeno?METEOR_TIMEOUT:PROBE_FRAMES))return 6;
    }
    return rc;
fail:fprintf(stderr,"SDL initialization failed %s\n",SDL_GetError());return 1;
}
