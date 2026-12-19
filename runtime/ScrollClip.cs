using System;
using UnityEngine;

namespace ChocolateCake {
    // The alpha curve of NGUI's vertical SoftClip has two linear ramps.
    // Split a quad at all four boundaries before interpolation. This keeps
    // the centre opaque even when both ends of a sprite are outside.
    sealed class ScrollClip {
        internal readonly BetterList<Vector3> pos=new BetterList<Vector3>();
        internal readonly BetterList<Vector2> uv=new BetterList<Vector2>();
        internal readonly BetterList<Color32> rgba=new BetterList<Color32>();
        readonly BetterList<Vector3> output;
        readonly BetterList<Vector2> tex;
        readonly BetterList<Color32> tint;
        internal ScrollClip(BetterList<Vector3> p,BetterList<Vector2> t,BetterList<Color32> c) {
            output=p;tex=t;tint=c;
        }

        static byte Mix(byte a,byte b,float t){return (byte)(a+(b-a)*t+.5f);}
        void At(int i,int j,float y,float weight) {
            var a=pos.buffer[i];var b=pos.buffer[j];
            float t=(y-a.y)/(b.y-a.y);
            output.Add(new Vector3(a.x+(b.x-a.x)*t,y,a.z+(b.z-a.z)*t));
            var u=uv.buffer[i];var v=uv.buffer[j];
            tex.Add(new Vector2(u.x+(v.x-u.x)*t,u.y+(v.y-u.y)*t));
            var ca=rgba.buffer[i];var cb=rgba.buffer[j];
            tint.Add(new Color32(Mix(ca.r,cb.r,t),Mix(ca.g,cb.g,t),Mix(ca.b,cb.b,t),
                (byte)(Mix(ca.a,cb.a,t)*weight+.5f)));
        }
        void Band(int a,int b,int c,int d,float bottom,float top,float left,float right) {
            if(top<=bottom)return;
            if(pos.buffer[a].y>pos.buffer[b].y){
                float swap=bottom;bottom=top;top=swap;swap=left;left=right;right=swap;
            }
            At(a,b,bottom,left);At(a,b,top,right);
            At(d,c,top,right);At(d,c,bottom,left);
        }
        void Copy(int i,float weight){
            output.Add(pos.buffer[i]);tex.Add(uv.buffer[i]);
            var col=rgba.buffer[i];col.a=(byte)(col.a*weight+.5f);tint.Add(col);
        }
        static void Transpose(BetterList<Vector3> points,int first){
            for(int i=first;i<points.size;i++){
                var p=points.buffer[i];points.buffer[i]=new Vector3(p.y,p.x,p.z);
            }
        }
        internal void EmitHorizontal(float center,float half,float edge){
            int first=output.size;
            Transpose(pos,0);Emit(center,half,edge);Transpose(output,first);
        }
        internal void Emit(float center,float half,float edge) {
            float low=center-half,high=center+half;
            edge=Math.Max(0,Math.Min(half,edge));
            for(int i=0;i<pos.size;i+=4){
                int a=i,b=i+1,c=i+2,d=i+3;
                // Rotate indices if the first edge runs horizontally.
                var p=pos.buffer;
                if(p[a].y==p[b].y){a=i+1;b=i+2;c=i+3;d=i;}
                if(p[a].y!=p[d].y||p[b].y!=p[c].y) {
                    // Rotated geometry has no constant-Y edge.
                    for(int j=i;j<i+4;j++){
                        float distance=half-Math.Abs(p[j].y-center);
                        Copy(j,distance<0?0:edge==0?1:Math.Min(1,distance/edge));
                    }
                    continue;
                }
                float y0=Math.Max(low,Math.Min(p[a].y,p[b].y));
                float y1=Math.Min(high,Math.Max(p[a].y,p[b].y));
                if(y1<=y0)continue;
                if(y0<low+edge){
                    float end=Math.Min(y1,low+edge);
                    Band(a,b,c,d,y0,end,(y0-low)/edge,(end-low)/edge);
                }
                Band(a,b,c,d,Math.Max(y0,low+edge),Math.Min(y1,high-edge),1,1);
                if(y1>high-edge){
                    float start=Math.Max(y0,high-edge);
                    Band(a,b,c,d,start,y1,(high-start)/edge,(high-y1)/edge);
                }
            }
            pos.Clear();uv.Clear();rgba.Clear();
        }
        internal static void Verify() {
            var p=new BetterList<Vector3>();var u=new BetterList<Vector2>();var c=new BetterList<Color32>();
            var clip=new ScrollClip(p,u,c);
            for(int mode=0;mode<4;mode++){
                for(int i=0;i<4;i++){
                    int k=(i+mode)%4;
                    float t=(k==1||k==2)?1:0;
                    clip.pos.Add(new Vector3(k<2?0:1,-272+200*t-100,0));
                    clip.uv.Add(new Vector2(0,t));clip.rgba.Add(new Color32(2,3,4,172));
                }
                clip.Emit(-272,60,20);
                if(p.size!=12||u.size!=12||c.size!=12)throw new Exception("SoftClip quad count");
                for(int j=0;j<p.size;j++){
                    float y=p.buffer[j].y+272;
                    if(Math.Abs(y)>60||Math.Abs((y+100)/200-u.buffer[j].y)>.0001f||
                       c.buffer[j].a!=(Math.Abs(y)==60?0:172))throw new Exception("SoftClip UV or alpha");
                }
                p.Clear();u.Clear();c.Clear();
            }
            Platform.Status("SoftClip checks passed for 4 quad orders, both ramps, central opacity and UVs");
        }
    }
}
