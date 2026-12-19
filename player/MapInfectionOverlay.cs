using System;

static class MapInfectionOverlay {
    // Must match CC_COUNTRY_OVERLAY_TAG in graphics.h. Colors in this
    // mode carry the straight RGBA of the optional country overlay.
    internal const uint Mode = 0xfd34271cu;

    internal enum Palette { Standard, Neurax, Cuddlebug, Necroa, Simian, Shadow }

    // RGB values of the original first-player color sets. The country
    // update writes its calculated overlay alpha in place of palette alpha.
    internal static uint Pack(Palette palette, float infected, float zombie, float dead) {
        float alpha=Alpha(infected,zombie,dead);
        if(alpha==0)return 0;
        uint live=Live(palette), lost=Lost(palette);
        float blend=Math.Min(1,Math.Max(0,zombie+dead));
        return Channel(live,lost,0,blend)|(Channel(live,lost,8,blend)<<8)|
            (Channel(live,lost,16,blend)<<16)|((uint)(alpha*255f+.5f)<<24);
    }

    static uint Live(Palette palette){
        switch(palette){
        case Palette.Neurax:return 0x003dfcu;
        case Palette.Necroa:return 0x090069u;
        case Palette.Simian:return 0x00d8ffu;
        case Palette.Shadow:return 0xa30365u;
        default:return 0x0000ffu;
        }
    }

    static uint Lost(Palette palette){
        switch(palette){
        case Palette.Neurax:return 0x00165au;
        case Palette.Cuddlebug:return 0x000028u;
        case Palette.Necroa:return 0x010111u;
        case Palette.Simian:return 0x00305eu;
        case Palette.Shadow:return 0x050528u;
        default:return 0x28285cu;
        }
    }

    internal static uint DotTint(Palette palette,float dead){
        dead=Math.Min(1,Math.Max(0,dead));
        float mix=.75f*dead;
        uint target=Lost(palette);
        return Channel(0xffffffu,target,0,mix)|(Channel(0xffffffu,target,8,mix)<<8)|
            (Channel(0xffffffu,target,16,mix)<<16)|((uint)(.7f*(1-dead)*255+.5f)<<24);
    }

    static uint Channel(uint start,uint end,int shift,float t) {
        float a=(start>>shift)&255, b=(end>>shift)&255;
        return (uint)(a+(b-a)*t+.5f);
    }

    // CountryView.UpdateSpreadWaves uses these for the full-country
    // material overlay. The first outbreak bubble/particles are separate.
    internal static float Alpha(float infected, float zombie, float dead) {
        const float threshold=0.20f, minimum=0.01f, maximum=0.25f;
        float affected=infected+zombie+dead;
        if(!(affected>threshold))return 0;
        float alpha=Math.Min(maximum,maximum/(1-threshold)*(affected-threshold));
        return alpha>minimum?alpha:0;
    }
}
