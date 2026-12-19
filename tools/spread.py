"""Bake the two overlapping particle systems enabled by the clicked clip.

Store one common, premultiplied sheet. The original per-prefab tint is applied
at draw time. Fixed seeds make the effect reproducible without per-frame RNG.
"""
import math,random
from PIL import Image
import numpy as np

def curve(prop,t):
    keys=prop['maxCurve']['m_Curve']
    for a,b in zip(keys,keys[1:]):
        if t>b['time']:continue
        d=b['time']-a['time']
        s=(t-a['time'])/d
        return prop['scalar']*((1-s)**2*((1+2*s)*a['value']+s*d*a['outSlope'])+
            s*s*((3-2*s)*b['value']+(s-1)*d*b['inSlope']))
    return keys[-1]['value']*prop['scalar']

def particles(objects,index,texture,frames):
    rng=random.Random(index)
    data=objects[index].read_typetree()
    init=data['InitialModule']
    grad=data['ColorModule']['gradient']['maxGradient']
    alpha=[(grad['atime'+str(i)]/65535,grad['key'+str(i)]['a']) for i in range(grad['m_NumAlphaKeys'])]
    uv=data['UVModule']
    assert (uv['tilesX'],uv['tilesY'])==(4,2)
    sprites=[texture.crop((x,y,x+128,y+128)) for y in range(0,256,128) for x in range(0,512,128)]
    limit=data['ClampVelocityModule']
    def pick(prop):
        return rng.uniform(prop['minScalar'],prop['scalar']) if prop['minMaxState']==3 else prop['scalar']
    count=int(data['EmissionModule']['m_Bursts'][0]['countCurve']['scalar'])
    for _ in range(count):
        duration=pick(init['startLifetime'])
        size=pick(init['startSize'])
        speed=pick(init['startSpeed'])
        angle=pick(init['startRotation'])
        omega=pick(data['RotationModule']['curve'])
        theta=rng.uniform(0,2*math.pi)
        width=math.sqrt(max(0,1-rng.uniform(-1,1)**2))
        radial=data['ShapeModule']['radius']['value']*rng.random()**(1/3)
        for k,frame in enumerate(frames):
            age=k/30
            t=age/duration
            if t>=1:break
            if k:
                for step in range(2):
                    if limit['enabled']:
                        speed-=max(0,speed-limit['magnitude']['scalar'])*limit['dampen']
                    radial+=speed/60
            diameter=round(32*size*curve(data['SizeModule']['curve'],t))
            if diameter<2:continue
            opacity=init['startColor']['maxColor']['a']*float(np.interp(t,*zip(*alpha)))
            # The premultiplied source stores RGB energy separately from coverage.
            sprite=sprites[min(7,int(8*curve(uv['frameOverTime'],t)))]
            sprite=sprite.resize((diameter,diameter),Image.Resampling.BILINEAR)
            sprite=sprite.rotate(math.degrees(angle+age*omega),Image.Resampling.BILINEAR)
            sprite.putalpha(sprite.getchannel('A').point(lambda a:a*opacity))
            r=32*radial*width
            frame.alpha_composite(sprite,(round(64+r*math.cos(theta)-diameter/2),
                                          round(64+r*math.sin(theta)-diameter/2)))

def bake(objects,ids,path):
    def children(go):
        for ch in go.m_Component[0].component.deref().read().m_Children:
            yield ch.deref().read().m_GameObject.deref().read()
    colors=[]
    for key in ids:
        explode=next(c for c in children(objects[key].read()) if c.m_Name=='Explode')
        source=next(c for c in children(explode) if any(x.component.deref().type.name=='ParticleSystem' for x in c.m_Component))
        comp=next(c.component.deref() for c in source.m_Component if c.component.deref().type.name=='ParticleSystem')
        tint=comp.read_typetree()['InitialModule']['startColor']['maxColor']
        colors.extend(round(255*tint[c]) for c in 'rgba')
    tex=objects[454].read().image.convert('RGBA')
    pixels=np.array(tex,dtype=float)
    pixels[:,:,:3]=np.minimum(255,255*pixels[:,:,:3]/np.maximum(1,pixels[:,:,3:]))
    frames=[Image.new('RGBA',(128,128)) for _ in range(56)]
    for system in (84427,84480):particles(objects,system,Image.fromarray(np.uint8(pixels)),frames)
    atlas=Image.new('RGBA',(1024,1024))
    for k,frame in enumerate(frames):atlas.paste(frame,(128*(k%8),128*(k//8)))
    # RGBA4444 reduces the cost of the translucent effect on Vita.
    p=np.asarray(atlas,dtype=np.uint16)
    p=p.copy()
    p[:,:,:3]=(p[:,:,:3]*p[:,:,3:]+127)//255
    a,b,c,d=np.moveaxis((p+8)//17,2,0)
    path.write_bytes(b'CCP1'+bytes(colors)+((a<<12)|(b<<8)|(c<<4)|d).astype('<u2').tobytes())
