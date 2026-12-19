#include "movie_decode.h"
#include <errno.h>
#include <stdlib.h>
#include <string.h>
#include <libavcodec/avcodec.h>
#include <libavformat/avformat.h>
#include <libavutil/pixfmt.h>
#include <libswresample/swresample.h>
#include <psp2/io/fcntl.h>

typedef struct {
    int index;
    AVCodecContext *codec;
    AVRational time;
} Stream;

typedef struct {
    Stream video, audio;
    AVFrame *frame;
    SwrContext *resampler;
    uint8_t *nv12;
    int64_t first_pts;
    unsigned video_frames;
} Decode;

static int open_stream(AVFormatContext *f,Stream *s,enum AVMediaType type,enum AVCodecID expected){
    const AVCodec *decoder=NULL;
    int rc=av_find_best_stream(f,type,-1,-1,&decoder,0);
    if(rc<0)return rc;
    s->index=rc;
    AVStream *av=f->streams[rc];
    if(av->codecpar->codec_id!=expected)return AVERROR_INVALIDDATA;
    if(type==AVMEDIA_TYPE_VIDEO && (av->codecpar->width<2 || av->codecpar->height<2 ||
       av->codecpar->width>960 || av->codecpar->height>544))return AVERROR_INVALIDDATA;
    s->time=av->time_base;
    s->codec=avcodec_alloc_context3(decoder);
    if(!s->codec)return AVERROR(ENOMEM);
    rc=avcodec_parameters_to_context(s->codec,av->codecpar);
    if(rc<0)return rc;
    s->codec->thread_count=1;
    return avcodec_open2(s->codec,decoder,NULL);
}

static int fill_audio(Decode *d,const CakeMovieOutput *out){
    AVFrame *f=d->frame;
    if(f->sample_rate!=48000 || f->ch_layout.nb_channels!=2 ||
       f->nb_samples<1 || f->nb_samples>2048)return AVERROR_INVALIDDATA;
    if(!d->resampler){
        const AVChannelLayout stereo=AV_CHANNEL_LAYOUT_STEREO;
        int rc=swr_alloc_set_opts2(&d->resampler,&stereo,AV_SAMPLE_FMT_S16,48000,
            &f->ch_layout,f->format,48000,0,NULL);
        if(rc<0)return rc;
        rc=swr_init(d->resampler);
        if(rc<0)return rc;
    }
    int16_t samples[2048*2];
    uint8_t *stage=(uint8_t*)samples;
    int n=swr_convert(d->resampler,&stage,2048,(const uint8_t **)f->extended_data,f->nb_samples);
    if(n<0)return n;
    const int64_t pts=f->best_effort_timestamp!=AV_NOPTS_VALUE?
        av_rescale_q(f->best_effort_timestamp,d->audio.time,AV_TIME_BASE_Q):0;
    return n && out->audio && out->audio(out->user,samples,(unsigned)n,pts)?AVERROR_EXIT:0;
}

static int fill_video(Decode *d,const CakeMovieOutput *out){
    const AVFrame *f=d->frame;
    if(f->format!=AV_PIX_FMT_YUV420P || f->width<2 || f->height<2 ||
       f->width>960 || f->height>544 || ((f->width|f->height)&1))return AVERROR_INVALIDDATA;
    unsigned w=f->width,h=f->height;
    if(!d->nv12){
        d->nv12=malloc(960u*544u*3u/2u);
        if(!d->nv12)return AVERROR(ENOMEM);
    }
    for(unsigned y=0;y<h;y++)memcpy(d->nv12+w*y,f->data[0]+(ptrdiff_t)y*f->linesize[0],w);
    uint8_t *uv=d->nv12+w*h;
    for(unsigned y=0;y<h/2;y++){
        const uint8_t *u=f->data[1]+(ptrdiff_t)y*f->linesize[1];
        const uint8_t *v=f->data[2]+(ptrdiff_t)y*f->linesize[2];
        for(unsigned x=0;x<w/2;x++){ uv[2*x]=u[x]; uv[2*x+1]=v[x]; }
        uv+=w;
    }
    int64_t pts=f->best_effort_timestamp;
    if(!d->video_frames)d->first_pts=pts;
    int64_t time= pts!=AV_NOPTS_VALUE && d->first_pts!=AV_NOPTS_VALUE?
        av_rescale_q(av_sat_sub64(pts,d->first_pts),d->video.time,AV_TIME_BASE_Q):
        av_rescale_q(d->video_frames,(AVRational){1,24},AV_TIME_BASE_Q);
    d->video_frames++;
    return out->video && out->video(out->user,d->nv12,w,h,time)?AVERROR_EXIT:0;
}

static int decode_packet(Decode *d,const CakeMovieOutput *out,Stream *s,const AVPacket *packet){
    int rc=avcodec_send_packet(s->codec,packet);
    if(rc<0)return rc;
    while((rc=avcodec_receive_frame(s->codec,d->frame))>=0){
        rc=s==&d->video?fill_video(d,out):fill_audio(d,out);
        av_frame_unref(d->frame);
        if(rc<0)return rc;
        if(out->stop && out->stop(out->user))return AVERROR_EXIT;
    }
    return rc==AVERROR(EAGAIN) || rc==AVERROR_EOF?0:rc;
}

static int read_file(void *arg,uint8_t *bytes,int count){
    SceUID fd=*(const SceUID *)arg;
    int n=sceIoRead(fd,bytes,count);
    return n<0?AVERROR(EIO):n?n:AVERROR_EOF;
}
static int64_t seek_file(void *arg,int64_t offset,int whence){
    SceUID fd=*(const SceUID *)arg;
    if(whence==AVSEEK_SIZE){
        SceOff orig=sceIoLseek(fd,0,SCE_SEEK_CUR);
        if(orig<0)return AVERROR(EIO);
        const SceOff size=sceIoLseek(fd,0,SCE_SEEK_END);
        if(sceIoLseek(fd,orig,SCE_SEEK_SET)<0 || size<0)return AVERROR(EIO);
        return size;
    }
    const SceOff n=sceIoLseek(fd,offset,whence&~AVSEEK_FORCE);
    return n<0?AVERROR(EIO):n;
}
int cake_software_movie(const char *file_url,const CakeMovieOutput *out){
    if(!file_url || strncmp(file_url,"file:",5) || !out)return AVERROR(EINVAL);
    AVIOContext *io=NULL;
    SceUID fd=sceIoOpen(file_url+5,SCE_O_RDONLY,0);
    if(fd<0)return AVERROR(EIO);
    AVFormatContext *f=avformat_alloc_context();
    AVPacket *packet=av_packet_alloc();
    Decode d={.frame=av_frame_alloc()};
    int rc=AVERROR(ENOMEM);
    if(!f || !packet || !d.frame)goto done;
    uint8_t *buffer=av_malloc(32768);
    if(!buffer)goto done;
    io=avio_alloc_context(buffer,32768,0,&fd,read_file,NULL,seek_file);
    if(!io){av_free(buffer);goto done;}
    f->pb=io;
    f->flags|=AVFMT_FLAG_CUSTOM_IO;
    AVDictionary *opts=NULL;
    av_dict_set(&opts,"protocol_whitelist","file",0);
    av_dict_set(&opts,"enable_drefs","0",0);
    av_dict_set(&opts,"use_absolute_path","0",0);
    const AVInputFormat *mov=av_find_input_format("mov");
    rc=mov?avformat_open_input(&f,NULL,mov,&opts):AVERROR_DEMUXER_NOT_FOUND;
    av_dict_free(&opts);
    if(rc<0)goto done;
    rc=avformat_find_stream_info(f,NULL);
    if(rc<0)goto done;
    if((rc=open_stream(f,&d.video,AVMEDIA_TYPE_VIDEO,AV_CODEC_ID_H264))<0)goto done;
    if((rc=open_stream(f,&d.audio,AVMEDIA_TYPE_AUDIO,AV_CODEC_ID_AAC))<0)goto done;
    while((rc=av_read_frame(f,packet))>=0){
        if(out->stop && out->stop(out->user)){rc=AVERROR_EXIT;goto done;}
        Stream *s=packet->stream_index==d.video.index?&d.video:packet->stream_index==d.audio.index?&d.audio:NULL;
        rc=s?decode_packet(&d,out,s,packet):0;
        av_packet_unref(packet);
        if(rc<0)goto done;
    }
    if(rc==AVERROR_EOF){
        rc=decode_packet(&d,out,&d.video,NULL);
        if(rc>=0)rc=decode_packet(&d,out,&d.audio,NULL);
        if(rc>=0 && !d.video_frames)rc=AVERROR_INVALIDDATA;
    }
done:
    swr_free(&d.resampler);
    avcodec_free_context(&d.video.codec);
    avcodec_free_context(&d.audio.codec);
    avformat_close_input(&f);
    if(io){av_freep(&io->buffer);avio_context_free(&io);}
    sceIoClose(fd);
    av_packet_free(&packet);
    av_frame_free(&d.frame);
    free(d.nv12);
    return rc;
}
