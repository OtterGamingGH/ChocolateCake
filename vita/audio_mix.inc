/* Included by audio.c and the stand-alone PCM differential fixture. */
static inline unsigned accumulate_effect(int32_t *effects,unsigned used,const int16_t *samples,unsigned n){
    // Accumulate the initialized overlap; the remainder is a new tail.
    unsigned overlap=used<n?used:n;
    for(unsigned i=0;i<2*overlap;i++)effects[i]+=samples[i];
    for(unsigned i=2*overlap;i<2*n;i++)effects[i]=samples[i];
    return used>n?used:n;
}

static inline void apply_effects(int32_t *mix,const int32_t *effects,unsigned frames,int old_volume,int volume){
    unsigned ramp=old_volume!=volume?(frames<128?frames:128):0;
    for(unsigned i=0;i<ramp;i++){
        int gain=old_volume+(volume-old_volume)*(int)i/128;
        mix[2*i]+=effects[2*i]*gain/150;
        mix[2*i+1]+=effects[2*i+1]*gain/150;
    }
    if(volume)for(unsigned i=2*ramp;i<2*frames;i++)mix[i]+=effects[i]*volume/150;
}

static inline int16_t limit_sample(int32_t s){
    enum { knee=24576, span=8191 };
    uint32_t amplitude=s<0?0u-(uint32_t)s:(uint32_t)s;
    if(amplitude<=knee)return (int16_t)s;
    uint32_t denominator=span+amplitude-knee;
    // floor(span * over / (span + over)) = span - ceil(span² / (span + over)).
    // For positive integers, ceil(n/d) = 1 + floor((n-1)/d).
    // Only the magnitude needs to be unsigned; restore the original sign last.
    int mapped=knee+span-1-(int)((span*span-1u)/denominator);
    return (int16_t)(s<0?-mapped:mapped);
}
