using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;

namespace ChocolateCake {
    // The campaign reads the original model and supplies a compact Vita HUD via NGUI.
    public sealed partial class GameHud {
        readonly Scene scene;
        readonly GameObject root;
        readonly NguiPanelRenderer renderer;
        readonly UIFont font;
        readonly List<UILabel> labels=new List<UILabel>();
        int used;
        readonly Dictionary<string,int> icons=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<int,byte[]> pixels=new Dictionary<int,byte[]>();
        readonly Dictionary<int,int> iconTextures=new Dictionary<int,int>();
        readonly Queue<int> recent=new Queue<int>();
        public string AssetDirectory { get { return assets; } }
        public byte Opacity=255;
        public void Icon(string name,float x,float y,float size){
            int i;
            if(string.IsNullOrEmpty(name) || !icons.TryGetValue(name,out i))return;
            byte[] data;
            if(!pixels.TryGetValue(i,out data)){
                using(var f=File.OpenRead(Path.Combine(assets,"icons.rgba")))
                using(var reader=new BinaryReader(f)){
                    f.Position=i*16384L;data=reader.ReadBytes(16384);
                    if(data.Length!=16384)return;
                }
                if(recent.Count==128)pixels.Remove(recent.Dequeue());
                recent.Enqueue(i);pixels.Add(i,data);
                if(!iconTextures.ContainsKey(i))iconTextures.Add(i,scene.NewId());
            }
            DrawQuad(iconTextures[i],0,data,64,64,x,y,size,size,new Color32(255,255,255,Opacity));
        }
        public void Panel(float x,float y,float w,float h,bool selected=false,bool cure=false){
            if(Skin(h>100?"Menu_Window":selected?"Button_Table_Selected":"Button_Table_Normal",x,y,w,h,cure))return;
            var edge=cure?new Color32(65,141,180,230):new Color32(145,67,74,230);
            Bar(x,y,w,h,selected?new Color32(251,201,134,255):edge);
            Bar(x+1,y+1,w-2,h-2,cure?new Color32(13,48,69,247):new Color32(52,13,22,247));
        }
        public void SmallText(){mapLabels=true;}
        readonly string assets;
        readonly int solidTexture;
        Material portraitMaterial;
        readonly byte[] portrait=new byte[80*80*4];
        readonly byte[] white={255,255,255,255};
        readonly float[] quad=new float[16];
        readonly byte[] tint=new byte[16];
        int portraitKey=-1;
        bool mapLabels;

        internal GameHud(Scene scene,UIFont font,string assets) {
            this.scene=scene;
            this.assets=assets;
            LoadSkin();
            string index=Path.Combine(assets,"icons.txt");
            if(File.Exists(index)){
                var keys=File.ReadAllLines(index);
                for(int i=0;i<keys.Length;i++)icons[keys[i]]=i;
            }
            solidTexture=scene.NewId();
            this.font=font;
            root=scene.CreateUiObject("Campaign HUD",null,Vector3.zero);
            root.SetActive(false);
            var panel=new UIPanel();
            scene.AddBehaviour(root,panel);
            renderer=new NguiPanelRenderer(scene,panel);
        }

        public TravelRoutes LoadRoutes(string[] countries){
            return new TravelRoutes(Path.Combine(Path.GetDirectoryName(assets),"media","routes.bin"),countries);
        }

        public void Begin() {showMap=false;audioWindow=wantedWindow=-1;used=0;mapLabels=false;wantStats=wantGenes=wantName=wantSummary=wantPicker=wantMessage=wantDifficulty=false;}
        public void Hide() {root.SetActive(false);}

        void DrawQuad(int id,int revision,byte[] pixels,int tw,int th,float x,float y,float w,float h,Color32 color){
            if(w<=0 || h<=0)return;
            for(int i=0;i<4;i++){
                int k=4*i;
                float u=i==1 || i==2?1:0, v=i>=2?1:0;
                quad[k]=x+u*w;quad[k+1]=y+v*h;quad[k+2]=u;quad[k+3]=v;
                tint[k]=color.r;tint[k+1]=color.g;tint[k+2]=color.b;tint[k+3]=color.a;
            }
            Platform.DrawNgui(id,revision,pixels,tw,th,quad,tint,4);
        }

        void UpdatePortrait(int country,int state){
            if(portraitMaterial==null)return;
            if(country==0){
                if(portraitKey==0)return;
                // CountryStateCamera uses its serialized default image when
                // no country is selected. Don't show the last country or UK.
                Array.Clear(portrait,0,portrait.Length);
                var app=(assets.StartsWith("/ux0:",StringComparison.Ordinal)?"/":"")+"app0:/";
                var path=app+"media/world-portrait.rgba";
                if(!File.Exists(path))path=Path.Combine(Path.GetDirectoryName(assets),"media","world-portrait.rgba");
                if(!File.Exists(path))path=app+"sce_sys/media/world-portrait.rgba";
                if(File.Exists(path))using(var stream=File.OpenRead(path)){
                    if(stream.Length==portrait.Length){
                        var original=new BinaryReader(stream).ReadBytes(portrait.Length);
                        if(original.Length==portrait.Length)Buffer.BlockCopy(original,0,portrait,0,portrait.Length);
                    }
                }
                portraitKey=0;
                scene.UiTexture(scene.UiMaterialTexture(portraitMaterial)).Revision++;
                return;
            }
            if(country>0){
                int group=state<2?0:state==2?1:state<5?2:3;
                int key=country*4+group;
                if(portraitKey!=key){
                    using(var stream=File.OpenRead(Path.Combine(assets,"country-hud-"+group+".rgba")))
                    using(var reader=new BinaryReader(stream)){
                        stream.Position=(country-1)*portrait.Length;
                        int read=reader.Read(portrait,0,portrait.Length);
                        if(read!=portrait.Length)throw new EndOfStreamException("Truncated country HUD portrait");
                    }
                    portraitKey=key;
                    scene.UiTexture(scene.UiMaterialTexture(portraitMaterial)).Revision++;
                }
            }
        }

        public void Meter(float x,float y,float w,float h,float value,bool blue){
            Bar(x,y,w,h,new Color32(11,10,19,198));Bar(x,y,w*Mathf.Clamp01(value),h,blue?new Color32(78,187,241,255):new Color32(223,60,74,255));
        }
        public void Sample(float x,float bottom,float w,float sick,float dead){
            Bar(x,bottom-dead,w,dead,new Color32(15,14,24,255));Bar(x,bottom-dead-sick,w,sick,new Color32(238,71,86,255));
        }
        public void Dim(){Bar(0,0,960,544,new Color32(8,5,14,145));}
        public void Bar(float x,float y,float w,float h,Color32 color){
            DrawQuad(solidTexture,0,white,1,1,x,y,w,h,color);
        }

        public void Center(string value,int x,int y,int width,int size,int lines){
            Caption(value,x+width/2,y,width,size,lines,false,UIWidget.Pivot.Top);
        }
        public void Text(string text,int x,int y,int width=900,int size=18,int lines=1,bool accent=false){
            Caption(text,x,y,width,size,lines,accent,UIWidget.Pivot.TopLeft);
        }
        void Caption(string text,int x,int y,int width,int size,int lines,bool accent,UIWidget.Pivot pivot){
            UILabel label;
            if(used==labels.Count) {
                var node=scene.CreateUiObject("Campaign caption",root,Vector3.zero);
                label=new UILabel();
                scene.AddBehaviour(node,label);
                label.bitmapFont=font;
                label.supportEncoding=false;
                label.overflowMethod=UILabel.Overflow.ClampContent;

                labels.Add(label);
            } else label=labels[used];
            used++;
            label.gameObject.SetActive(true);
            label.depth=wantedWindow>=4?40:0;
            float scale=mapLabels?size/(float)font.bmFont.charSize:1f;
            label.transform.localScale=Vector3.one*scale;
            label.fontSize=mapLabels?font.bmFont.charSize:size;
            label.width=(int)(width/scale);
            label.height=System.Math.Max(label.fontSize+4,font.bmFont.charSize+4)*lines;
            label.maxLineCount=lines;
            // UIWidget.set_pivot preserves its old world corner by moving
            // the transform. Finish layout before assigning the final anchor.
            label.pivot=pivot;
            label.color=accent?new Color32(140,228,208,Opacity):new Color32(240,244,241,Opacity);

            label.text=text.Replace('’','\'').Replace('–','-').Replace('—','-').Replace('“','"').Replace('”','"');
            label.transform.localPosition=new Vector3(x,-y,0);
        }

        internal void CheckLabelReuse(){
            Begin();SmallText();
            Center("Centered",110,90,200,16,1);
            Begin();SmallText();
            Text("Left",129,131,129,16);
            var expected=new Vector3(129,-131,0);
            var label=labels[0];
            if(label.pivot!=UIWidget.Pivot.TopLeft || label.transform.localPosition!=expected)
                throw new InvalidOperationException("Reused label moved on first frame");
            Begin();SmallText();Text("Left",129,131,129,16);
            if(label.transform.localPosition!=expected)throw new InvalidOperationException("Unstable label");
            Begin();labels[0].gameObject.SetActive(false);
            Platform.Status("Caption anchor check passed on first and repeated layout");
        }

        public void Present(bool submit=true) {
            for(int i=used;i<labels.Count;i++)labels[i].gameObject.SetActive(false);
            SyncOriginal();
            if(mapRoot!=null)mapRoot.SetActive(showMap);
            root.SetActive(true);
            scene.TickUi();
            PrepareHudFonts();
            renderer.Draw();
            if(submit){if(showMap)PresentTicker();Platform.PresentNgui();}
        }
    }
}
