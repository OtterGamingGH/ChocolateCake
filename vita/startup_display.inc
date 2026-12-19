// Own the startup scanout until the decoder or complete title takes over.
// This buffer never serves as a vitaGL render target, so hidden shader/title
// warmup cannot invalidate it.
static SceUID startup_block=-1;
static const void *startup_base;
static int startup_display_begin(void){
    enum { W=960,H=544,BYTES=W*H*4 };
    gzFile input=gzopen(CC_MEDIA "/launch.gz","rb");
    if(!input)return 0;
    // The noncached physically contiguous memory satisfies SceDisplay's
    // alignment, and does not require a separate GXM texture or mapping.
    SceUID id=sceKernelAllocMemBlock("CakeStartupDisplay",
        SCE_KERNEL_MEMBLOCK_TYPE_USER_MAIN_PHYCONT_NC_RW,(BYTES+0xfffff)&~0xfffff,NULL);
    void *base=NULL;
    int ok=id>=0 && sceKernelGetMemBlockBase(id,&base)>=0 && base &&
        gzread(input,base,BYTES)==BYTES && gzgetc(input)==-1 && gzeof(input);
    if(gzclose(input)!=Z_OK)ok=0;
    if(ok){
        SceDisplayFrameBuf frame={sizeof(frame),base,W,SCE_DISPLAY_PIXELFORMAT_A8B8G8R8,W,H};
        int rc=sceDisplaySetFrameBuf(&frame,SCE_DISPLAY_SETBUF_NEXTFRAME);
        if(rc>=0){startup_block=id;startup_base=base;return 1;}
        tracef("Startup display rejected: 0x%08x",(unsigned)rc);
    }
    if(id>=0)sceKernelFreeMemBlock(id);
    return 0;
}
static void startup_display_release(void){
    if(startup_block<0)return;
    // The first complete title is queued by managed Present immediately
    // before Poll. Do not free until the display has left our scanout.
    if(sceGxmDisplayQueueFinish()<0)return;
    if(sceDisplayWaitVblankStart()<0)return;
    SceDisplayFrameBuf current={.size=sizeof(current)};
    if(sceDisplayGetFrameBuf(&current,SCE_DISPLAY_SETBUF_IMMEDIATE)<0 ||
       !current.base || current.base==startup_base)return;
    if(sceKernelFreeMemBlock(startup_block)>=0){
        startup_block=-1;startup_base=NULL;
        log_line("Startup display handed off to the player.");
    }
}
