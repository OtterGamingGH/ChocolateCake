// FFmpeg is an optional desktop decoder. Both streams come from the same
// external MP4 as Vita. Decode on demand and cap queued audio and frame memory.
#include <unistd.h>
#include <fcntl.h>
#include <errno.h>
#include <spawn.h>
#include <sys/wait.h>
#include <signal.h>
#include <poll.h>
extern char **environ;
static int movie_start(int *video,int *music){
    int v[2],a[2];
    if(pipe(v))return -1;
    if(pipe(a)){close(v[0]);close(v[1]);return -1;}
    posix_spawn_file_actions_t act;
    posix_spawn_file_actions_init(&act);
    posix_spawn_file_actions_adddup2(&act,v[1],1);
    posix_spawn_file_actions_adddup2(&act,a[1],3);
    int fds[]={v[0],v[1],a[0],a[1]};
    for(int i=0;i<4;i++)if(fds[i]>3)posix_spawn_file_actions_addclose(&act,fds[i]);
    char *args[]={"ffmpeg","-v","error","-nostdin","-threads","2","-i","./" CC_MEDIA "/intro.mp4",
        "-map","0:v:0","-threads","1","-pix_fmt","rgba","-f","rawvideo","pipe:1",
        "-map","0:a:0","-af","aresample=async=1:first_pts=0","-ac","2","-ar","48000","-f","s16le","pipe:3",NULL};
    pid_t pid;
    int rc=posix_spawnp(&pid,"ffmpeg",&act,NULL,args,environ);
    posix_spawn_file_actions_destroy(&act);
    close(v[1]);close(a[1]);
    if(rc){close(v[0]);close(a[0]);return -1;}
    *video=v[0];*music=a[0];
    fcntl(*video,F_SETFL,O_NONBLOCK);fcntl(*music,F_SETFL,O_NONBLOCK);
    return pid;
}
static void movie_stop(pid_t pid){
    int status;
    for(int i=0;i<60;i++){
        pid_t ret=waitpid(pid,&status,WNOHANG);
        if(ret==pid || (ret<0 && errno==ECHILD))return;
        if(!i)kill(pid,SIGTERM);
        SDL_Delay(5);
    }
    kill(pid,SIGKILL);
    while(waitpid(pid,&status,0)<0 && errno==EINTR){}
}
static int desktop_intro(int checking){
    enum { W=960,H=540,BYTES=W*H*4 };
    int video,music;
    unsigned char *pixels=malloc(BYTES);
    if(!pixels)return 0;
    pid_t pid=movie_start(&video,&music);
    if(pid<0){free(pixels);cc_status("Intro decoder unavailable. Install ffmpeg for desktop movie playback.");return 0;}
    SDL_AudioSpec spec={0};spec.freq=48000;spec.format=AUDIO_S16LSB;spec.channels=2;spec.samples=1024;
    SDL_AudioDeviceID dev=SDL_OpenAudioDevice(NULL,0,&spec,NULL,0);
    GLuint tex=0;glGenTextures(1,&tex);glBindTexture(GL_TEXTURE_2D,tex);
    glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_MIN_FILTER,GL_LINEAR);
    glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_MAG_FILTER,GL_LINEAR);
    glTexImage2D(GL_TEXTURE_2D,0,GL_RGBA,W,H,0,GL_RGBA,GL_UNSIGNED_BYTE,NULL);
    unsigned used=0,frames=0,audio_bytes=0,drawn=0;
    Uint64 entry=SDL_GetTicks64(),last=entry,origin=0;
    int quit=0,skipped=0,done=0,video_end=0,audio_end=0;
    while(!done){
        Uint64 now=SDL_GetTicks64();
        SDL_Event e;
        if(checking==2 && frames==12){
            SDL_Event input={0};
            input.type=SDL_KEYDOWN;input.key.keysym.sym=SDLK_x;
            SDL_PushEvent(&input);
        }
        while(SDL_PollEvent(&e)){
            if(e.type==SDL_QUIT)quit=1;
            if((e.type==SDL_KEYDOWN && !e.key.repeat) ||
                e.type==SDL_MOUSEBUTTONUP || e.type==SDL_CONTROLLERBUTTONDOWN)skipped=1;
        }
        if(quit || skipped || now-last>5000 || now-entry>110000)break;
        if(!origin && used==BYTES){
            origin=now;
            if(dev)SDL_PauseAudioDevice(dev,0);
        }
        if(used==BYTES && now>=origin+frames*1000ull/24){
            if(now<origin+(frames+1)*1000ull/24 || frames==0){
                glTexSubImage2D(GL_TEXTURE_2D,0,0,0,W,H,GL_RGBA,GL_UNSIGNED_BYTE,pixels);
                cc_video_quad();SDL_GL_SwapWindow(window);drawn++;
            }
            used=0;frames++;last=now;
        }
        if(video_end && audio_end){
            if(!dev || !SDL_GetQueuedAudioSize(dev) || !origin)done=1;
            else SDL_Delay(2);
            continue;
        }
        int want_audio=!audio_end && (!dev || SDL_GetQueuedAudioSize(dev)<48000);
        struct pollfd fds[]={{!video_end && used<BYTES?video:-1,POLLIN,0},{want_audio?music:-1,POLLIN,0}};
        int rc=poll(fds,2,used==BYTES?2:10);
        if(rc<0 && errno!=EINTR)break;
        if(fds[0].revents){
            ssize_t n=read(video,pixels+used,BYTES-used);
            if(n>0)used+=n;
            else if(n==0 || (errno!=EAGAIN && errno!=EINTR))video_end=1;
        }
        if(fds[1].revents){
            unsigned char pcm[16384];
            ssize_t n=read(music,pcm,sizeof(pcm));
            if(n>0){
                if(dev && SDL_QueueAudio(dev,pcm,n)==0)audio_bytes+=n;
            }else if(n==0 || (errno!=EAGAIN && errno!=EINTR))audio_end=1;
        }
    }
    if(dev)SDL_CloseAudioDevice(dev);
    if(!done)kill(pid,SIGTERM);
    close(music);close(video);movie_stop(pid);
    glDeleteTextures(1,&tex);free(pixels);
    printf("Intro frames=%u drawn=%u audio_bytes=%u elapsed_ms=%llu done=%d skipped=%d\n",
           frames,drawn,audio_bytes,(unsigned long long)(SDL_GetTicks64()-entry),done,skipped);
    fflush(stdout);
    if(quit)return -1;
    if(checking==2)return skipped && frames==12 && drawn>0;
    return checking?(done && frames==2309 && drawn>0 && audio_bytes>18000000 && !used):1;
}
