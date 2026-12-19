using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
namespace ChocolateCake {
    public sealed partial class GameHud {
        sealed class Region { public int id,w,h,l,r,t,b; public byte[] rgba; }
        readonly Dictionary<string,Region> skin=new Dictionary<string,Region>(StringComparer.OrdinalIgnoreCase);
        readonly float[] vertices=new float[144], xs=new float[4],ys=new float[4],us=new float[4],vs=new float[4];
        readonly byte[] colors=new byte[144];
        void LoadSkin(){
            string path=Path.Combine(assets,"skin.bin");
            if(!File.Exists(path))return;
            using(var f=new BinaryReader(File.OpenRead(path))){
                while(f.BaseStream.Position<f.BaseStream.Length){
                    string k=new string(f.ReadChars(f.ReadUInt16()));
                    var r=new Region{id=scene.NewId(),w=f.ReadInt32(),h=f.ReadInt32(),l=f.ReadInt32(),r=f.ReadInt32(),t=f.ReadInt32(),b=f.ReadInt32()};
                    r.rgba=f.ReadBytes(checked(r.w*r.h*4));skin[k]=r;
                }
            }
            for(int i=0;i<colors.Length;i++)colors[i]=255;
        }
        static void Axis(float[] xy,float[] uv,float x,float size,int dim,int a,int b,float scale){
            xy[0]=x;xy[1]=x+a*scale;xy[2]=x+size-b*scale;xy[3]=x+size;
            uv[0]=0;uv[1]=(float)a/dim;uv[2]=1f-(float)b/dim;uv[3]=1;
        }
        public bool Skin(string key,float x,float y,float w,float h,bool blue=false){
            Region r;
            if((!blue || !skin.TryGetValue(key+"_Cure",out r)) && !skin.TryGetValue(key,out r))return false;
            if(w<=0 || h<=0)return true;
            int l=r.l,right=r.r;
            bool strip=key.StartsWith("Button_Main_",StringComparison.Ordinal) || key.StartsWith("Tab_Middle",StringComparison.Ordinal);
            if(strip && l+right==0){
                // Retain the angled ends when a button is wider than its sprite.
                l=right=Math.Min(r.h,(r.w-1)/2);
            }
            if(l+right+r.t+r.b==0){
                // An unsliced sprite is artwork, not a resizable panel.
                float fit=Math.Min(w/r.w,h/r.h);
                x+=(w-r.w*fit)*.5f;y+=(h-r.h*fit)*.5f;
                w=r.w*fit;h=r.h*fit;
            }
            float scale=Math.Min(strip?h/r.h:.5f,Math.Min(w/Math.Max(1,l+right),h/Math.Max(1,r.t+r.b)));
            Axis(xs,us,x,w,r.w,l,right,scale);Axis(ys,vs,y,h,r.h,r.t,r.b,scale);
            int k=0;
            for(int j=0;j<3;j++)for(int i=0;i<3;i++){
                if(xs[i+1]<=xs[i] || ys[j+1]<=ys[j])continue;
                for(int a=0;a<4;a++){
                    int u=i+(a==1||a==2?1:0),v=j+(a>=2?1:0);
                    vertices[k++]=xs[u];vertices[k++]=ys[v];vertices[k++]=us[u];vertices[k++]=vs[v];
                }
            }
            for(int j=3;j<k;j+=4)colors[j]=Opacity;
            Platform.DrawNgui(r.id,0,r.rgba,r.w,r.h,vertices,colors,k/4);
            return true;
        }
        public void Window(string heading,bool blue=false){
            Panel(96,63,768,420,false,blue);
            Skin("Dec_Underline",113,104,731,7,blue);
            Text(heading,118,73,645,23);
            Skin("Button_Main_Large_Normal",750,72,98,28,blue);
            Text("Back",778,78,64,15);
        }
        public void Button(string caption,int x,int y,int w,int h,bool active,bool blue=false){
            if(!Skin(active?"Button_Main_Large_Hover":"Button_Main_Large_Normal",x,y,w,h,blue))Panel(x,y,w,h,active,blue);
            Text(caption,x+16,y+(h-18)/2,w-27,16);
        }
    }
}
