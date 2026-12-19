// The streaming task on Vita uses its own kernel descriptor. In particular
// it does not wait on stdio locks shared with Mono, log writes or UI loading.
#ifdef __vita__
typedef SceUID music_file;
#define NO_MUSIC (-1)
static music_file stream_open(const char *name){
    char path[96];
    snprintf(path,sizeof(path),CC_MEDIA "/%s.pcm",name);
    return sceIoOpen(path,SCE_O_RDONLY,0);
}
static int stream_seek(music_file f,unsigned frame){
    return sceIoLseek32(f,(long)frame*4,SCE_SEEK_SET)==(long)frame*4;
}
static long stream_length(music_file f){return sceIoLseek32(f,0,SCE_SEEK_END);}
static void stream_close(music_file f){sceIoClose(f);}
static int stream_read(music_file f,int16_t *p,unsigned frames){
    unsigned bytes=frames*4,done=0;
    while(done<bytes){
        int n=sceIoRead(f,(unsigned char*)p+done,bytes-done);
        if(n<=0)return 0;
        done+=(unsigned)n;
    }
    return 1;
}
#else
typedef FILE *music_file;
#define NO_MUSIC NULL
static music_file stream_open(const char *name){return open_clip(name);}
static int stream_seek(music_file f,unsigned frame){return !fseek(f,(long)frame*4,SEEK_SET);}
static long stream_length(music_file f){return fseek(f,0,SEEK_END)?-1:ftell(f);}
static void stream_close(music_file f){fclose(f);}
static int stream_read(music_file f,int16_t *p,unsigned frames){
    return fread(p,4,frames,f)==frames;
}
#endif
static void *read_music(void *unused){
    (void)unused;
    static int16_t chunk[SAMPLES*READ_BLOCK] __attribute__((aligned(64)));
    unsigned current=~0u,pos=0,length=0;
    music_file f=NO_MUSIC;
    while(!load(&stop)){
        unsigned requested=load(&mode);
        if(current!=requested){
            if(f!=NO_MUSIC)stream_close(f);
            f=NO_MUSIC;current=requested;pos=length=0;
        }
        unsigned w=load(&write_at);
        if(w-load(&read_at)>SLOTS-READ_BLOCK){pause_us(8000);continue;}
        if(f==NO_MUSIC){
            f=stream_open(scores[requested]);
#ifdef CC_DESKTOP
            fprintf(stderr,"Audio stream %s %s\n",scores[requested],f!=NO_MUSIC?"opened":"missing");
#endif
            if(f==NO_MUSIC && requested>1)f=stream_open("standard_music");
            long bytes=f==NO_MUSIC?-1:stream_length(f);
            if(bytes<4 || bytes%4 || !stream_seek(f,pos)){
                if(f!=NO_MUSIC)stream_close(f);
                f=NO_MUSIC;increment(&read_errors);pause_us(50000);continue;
            }
            length=(unsigned)bytes/4;
        }
        unsigned filled=0;
        while(filled<FRAMES*READ_BLOCK && !load(&stop) && current==load(&mode)){
            if(pos>=length){
                pos=0;
                if(!stream_seek(f,0))break;
            }
            unsigned n=FRAMES*READ_BLOCK-filled;
            if(n>length-pos)n=length-pos;
            if(!stream_read(f,chunk+2*filled,n))break;
            cc_profile_audio(n*4,0,0);
            // Normal 32 KiB reads have no edge samples at all.
            if(pos<64 || length-pos-n<64){
                for(unsigned j=0;j<n;j++){
                    unsigned edge=pos+j;
                    if(length-1-edge<edge)edge=length-1-edge;
                    if(edge<64)for(int c=0;c<2;c++)
                        chunk[2*(filled+j)+c]=chunk[2*(filled+j)+c]*(int)edge/64;
                }
            }
            filled+=n;pos+=n;
        }
        if(current!=load(&mode) || load(&stop))continue;
        if(filled!=FRAMES*READ_BLOCK){
            // Retry from the beginning of the unpublished block after a short
            // read or resume, without splicing silence into the PCM stream.
            pos=(pos+length-(filled%length))%length;
            stream_close(f);f=NO_MUSIC;increment(&read_errors);pause_us(20000);continue;
        }
        for(unsigned j=0;j<READ_BLOCK;j++){
            struct block *b=&ring[(w+j)%SLOTS];b->mode=current;
            memcpy(b->samples,chunk+j*SAMPLES,sizeof(b->samples));
        }
        store(&write_at,w+READ_BLOCK);
    }
    if(f!=NO_MUSIC)stream_close(f);
    return NULL;
}
