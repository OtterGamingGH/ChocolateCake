using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization;
using UnityEngine;

namespace ChocolateCake {
    public sealed class NguiMenu {
        const int HelpPage=4;
        struct Entry {
            public string Label;
            public bool Available;
        }

        readonly Scene scene;
        readonly GameObject root;
        readonly UISprite[] backgrounds=new UISprite[7];
        readonly UILabel[] labels=new UILabel[7];
        readonly UILabel[] arrows=new UILabel[7];
        readonly Entry[][] pages;
        readonly NguiPanelRenderer renderer;
        readonly GameObject rearLegend;
        readonly PrefabMenu prefab;
        readonly UIFont shellFont;
        int page,row;
        float nextAnimationFrame;
        bool dirty;

        public NguiMenu(Scene scene,string path,string dataRoot) {
            this.scene=scene;
            root=scene.CreateUiObject("ChocolateCake menu canvas",null,Vector3.zero);
            root.SetActive(false);
            var panel=new UIPanel();
            scene.AddBehaviour(root,panel);
            renderer=new NguiPanelRenderer(scene,panel);
            UIAtlas atlas;
            UIFont font;
            using(var input=new BinaryReader(File.OpenRead(path))) {
                if(input.ReadUInt32()!=0x3130474e) throw new InvalidDataException("NGUI menu asset version");
                int width=input.ReadInt32(),height=input.ReadInt32(),size=input.ReadInt32();
                int ascent=input.ReadInt32(),glyphCount=input.ReadInt32();
                if(width!=512 || height!=256 || size<1 || glyphCount<1 || glyphCount>256)
                    throw new InvalidDataException("NGUI bitmap font dimensions");
                var glyphs=new BMGlyph[glyphCount];
                for(int i=0;i<glyphCount;i++) {
                    var g=new BMGlyph();
                    g.index=input.ReadInt32();g.x=input.ReadInt32();g.y=input.ReadInt32();
                    g.width=input.ReadInt32();g.height=input.ReadInt32();
                    g.offsetX=input.ReadInt32();g.offsetY=input.ReadInt32();g.advance=input.ReadInt32();
                    ValidateRect(g.x,g.y,g.width,g.height,width,height);
                    glyphs[i]=g;
                }
                int bytes=checked(width*height*4);
                byte[] pixels=input.ReadBytes(bytes);
                if(pixels.Length!=bytes) throw new EndOfStreamException();
                var material=scene.UiMaterial(width,height,pixels);
                atlas=new UIAtlas();
                scene.AttachComponent(atlas,scene.NewId(),root.GetInstanceID());
                atlas.spriteMaterial=material;
                atlas.spriteList.Add(Border("Normal",0));
                atlas.spriteList.Add(Border("Focus",10));
                font=new UIFont();
                scene.AttachComponent(font,scene.NewId(),root.GetInstanceID());
                font.material=material;
                font.uvRect=new Rect(0,0,1,1);
                var bm=font.bmFont;
                bm.charSize=size; bm.baseOffset=ascent; bm.texWidth=width; bm.texHeight=height;
                foreach(var g in glyphs) {
                    var entry=bm.GetGlyph(g.index,true);
                    entry.x=g.x;entry.y=g.y;entry.width=g.width;entry.height=g.height;
                    entry.offsetX=g.offsetX;entry.offsetY=g.offsetY;entry.advance=g.advance;
                }
                pages=new Entry[input.ReadByte()][];
                for(int page=0;page<pages.Length;page++) {
                    var entries=new Entry[input.ReadByte()];
                    if(entries.Length>backgrounds.Length)throw new InvalidDataException("NGUI menu rows");
                    for(int row=0;row<entries.Length;row++) {
                        entries[row].Available=input.ReadBoolean();
                        entries[row].Label=input.ReadString();
                    }
                    pages[page]=entries;
                }
            }

            for(int i=0;i<backgrounds.Length;i++) {
                int top=134+48*i;
                var widget=new UISprite();
                var button=scene.CreateUiObject("Menu row",root,Vector3.zero);
                scene.AddBehaviour(button,widget);
                widget.atlas=atlas;
                widget.spriteName="Normal";
                widget.type=UISprite.Type.Sliced;
                widget.pivot=UIWidget.Pivot.TopLeft;
                widget.width=367;
                widget.height=42;
                button.transform.localPosition=new Vector3(48,-top,0);
                backgrounds[i]=widget;
                labels[i]=CreateLabel(button,font,22,6,300);
                arrows[i]=CreateLabel(button,font,328,6,30);
                arrows[i].text="›";
                arrows[i].color=new Color32(140,228,208,255);
            }
            shellFont=font;
            rearLegend=LoadRearLegend(Path.Combine(dataRoot,"rear.rgba"));
            prefab=PrefabMenu.Open(scene,Path.Combine(Path.GetDirectoryName(path),"prefabs.bin"),
                Path.Combine(dataRoot,"PlagueIncEvolved_Data"));
        }

        GameObject LoadRearLegend(string path) {
            if(!File.Exists(path))return null;
            byte[] pixels;
            using(var input=new BinaryReader(File.OpenRead(path))) {
                pixels=input.ReadBytes(64*256*4);
                if(pixels.Length!=64*256*4 || input.BaseStream.ReadByte()!=-1)return null;
            }
            var parent=scene.CreateUiObject("Rear touch glyphs",root,new Vector3(472,-390,0));
            parent.SetActive(false);
            var atlas=new UIAtlas();
            scene.AttachComponent(atlas,scene.NewId(),parent.GetInstanceID());
            atlas.spriteMaterial=scene.UiMaterial(64,256,pixels);
            var controls=new[]{"L2","R2","L3","R3"};
            for(int i=0;i<controls.Length;i++) {
                atlas.spriteList.Add(new UISpriteData {name=controls[i],y=i*64,width=64,height=64});
                var obj=scene.CreateUiObject(controls[i],parent,Vector3.zero);
                var glyph=new UISprite();
                scene.AddBehaviour(obj,glyph);
                glyph.atlas=atlas;
                glyph.spriteName=controls[i];
                glyph.width=glyph.height=52;
                glyph.pivot=UIWidget.Pivot.TopLeft;
                obj.transform.localPosition=new Vector3(i*58,0,0);
            }
            return parent;
        }

        static UISpriteData Border(string name,int x) {
            return new UISpriteData {name=name,x=x,y=0,width=8,height=8,
                borderLeft=2,borderRight=2,borderTop=2,borderBottom=2};
        }

        UILabel CreateLabel(GameObject row,UIFont font,int x,int y,int width) {
            var obj=scene.CreateUiObject("Menu label",row,Vector3.zero);
            var label=new UILabel();
            scene.AddBehaviour(obj,label);
            label.bitmapFont=font;
            label.width=width;
            label.height=32;
            label.fontSize=font.bmFont.charSize;
            label.pivot=UIWidget.Pivot.TopLeft;
            label.maxLineCount=1;
            label.supportEncoding=false;
            label.depth=1;
            obj.transform.localPosition=new Vector3(x,-y,0);
            return label;
        }

        static void ValidateRect(int x,int y,int w,int h,int width,int height) {
            if(x<0 || y<0 || w<0 || h<0 || w>width-x || h>height-y)
                throw new InvalidDataException("NGUI font glyph outside atlas");
        }

        public void BindRoutes(TitleRoutes routes){if(prefab!=null)prefab.BindRoutes(routes);}
        public bool Imported {get{return prefab!=null;}}
        public bool OriginalSidebar {get{return prefab!=null&&prefab.SidebarInstalled;}}
        public TitleSideAction SidebarTouch(int x,int y){return prefab==null?TitleSideAction.None:prefab.TouchSidebar(x,y);}
        public void SetRowLabel(int index,string message){labels[index].text=message;dirty=true;}
        public int Hit(int x,int y){
            if(prefab!=null && PrefabMenu.UsesRows(page))return prefab.Hit(x,y);
            if(x<48 || x>=415 || y<134 || (y-134)%48>=42)return -1;
            int index=(y-134)/48;
            return index<pages[page].Length?index:-1;
        }
        public GameHud CreateGameHud(string assets) {
            var hud=new GameHud(scene,shellFont,assets);
            if(Environment.GetEnvironmentVariable("CC_MATRIX_TEST")=="1")hud.CheckLabelReuse();
            return hud;
        }

        public void Select(int page,int row) {
            this.page=page;this.row=row;
            prefab?.Select(page,row);
            var entries=pages[page];
            for(int i=0;i<backgrounds.Length;i++) {
                bool visible=i<entries.Length && (prefab==null || !PrefabMenu.UsesRows(page));
                backgrounds[i].gameObject.SetActive(visible);
                if(!visible)continue;
                var entry=entries[i];
                backgrounds[i].spriteName=i==row?"Focus":"Normal";
                labels[i].text=entry.Label;
                labels[i].color=entry.Available?new Color32(240,244,241,255):new Color32(168,189,197,255);
                arrows[i].enabled=entry.Available;
            }
            if(rearLegend!=null)rearLegend.SetActive(page==HelpPage);
            root.SetActive(entries.Length!=0);
            dirty=true;
        }

        public string ModeTitle {get{return prefab.ModeTitle;}}
        public string ModeText {get{return prefab.ModeText;}}
        public void Invalidate(){dirty=true;}
        public void Present(System.Action extra=null) {
            bool animated=prefab!=null && prefab.Animating && Time.unscaledTime>=nextAnimationFrame;
            if((!dirty && !animated) || !root.activeInHierarchy)return;
            scene.TickUi();
            if(animated) {
                nextAnimationFrame=Time.unscaledTime+0.05f;
                if(!dirty)Platform.Menu(page,row);
            }
            dirty=false;
            if(prefab!=null && PrefabMenu.UsesRows(page))Platform.OriginalTitle();
            renderer.Draw();
            prefab?.Draw();
            if(extra!=null)extra();else Platform.PresentNgui();
        }
    }

    // UIDrawCall's mesh path is replaced at the geometry buffer boundary.
    sealed class NguiPanelRenderer {
        readonly Scene scene;
        readonly UIPanel panel;
        readonly List<UIWidget> widgets=new List<UIWidget>();
        readonly BetterList<Vector3> vertices=new BetterList<Vector3>();
        readonly BetterList<Vector2> uv=new BetterList<Vector2>();
        readonly BetterList<Color32> colors=new BetterList<Color32>();
        float[] positions=new float[0];
        byte[] tint=new byte[0];

        internal NguiPanelRenderer(Scene scene,UIPanel panel) {
            this.scene=scene;
            this.panel=panel;
        }

        readonly HashSet<UIWidget> clipped=new HashSet<UIWidget>();
        ScrollClip clip;
        readonly Dictionary<UIWidget,Vector3> specificClips=new Dictionary<UIWidget,Vector3>();
        readonly HashSet<GameObject> clipWindows=new HashSet<GameObject>();
        internal void ClipWidget(UIWidget widget,Vector3 bounds,GameObject window){
            if(clip==null)clip=new ScrollClip(vertices,uv,colors);
            clipWindows.Add(window);
            specificClips.Add(widget,bounds);
        }
        internal UIWidget Ticker;
        internal void DrawTicker(Vector3 bounds){
            var w=Ticker;
            if(w==null || !w.isActiveAndEnabled || w.panel!=panel || w.mainTexture==null)return;
            if(clip==null)clip=new ScrollClip(vertices,uv,colors);
            panel.worldToLocal=panel.transform.worldToLocalMatrix;
            ClearBuffers();
            w.UpdateGeometry(panel,false);
            w.WriteToBuffers(clip.pos,clip.uv,clip.rgba,null,null);
            clip.EmitHorizontal(bounds.x,bounds.y,bounds.z);
            Submit(scene.UiTexture(w.mainTexture));ClearBuffers();
        }
        float halfClip,edge;
        internal void ClipRow(UIWidget widget,float half,float soft){
            if(clip==null)clip=new ScrollClip(vertices,uv,colors);
            clipped.Add(widget);halfClip=half;edge=soft;
        }
        internal void Draw() {
            Platform.Profile(2);
            panel.worldToLocal=panel.transform.worldToLocalMatrix;
            widgets.Clear();
            for(int i=0;i<UIWidget.list.size;i++) {
                var item=UIWidget.list.buffer[i];
                if(!ReferenceEquals(item,Ticker) && item.isActiveAndEnabled && item.panel==panel) widgets.Add(item);
            }
            widgets.Sort(UIWidget.CompareFunc);
            Texture texture=null;
            ClearBuffers();
            bool useWindowClips=false;
            foreach(var window in clipWindows)if(window.activeInHierarchy){useWindowClips=true;break;}
            foreach(var widget in widgets) {
                var next=widget.mainTexture;
                if(next==null)continue;
                if(next!=texture) {
                    if(texture!=null)Submit(scene.UiTexture(texture));
                    ClearBuffers();
                    texture=next;
                }
                widget.UpdateGeometry(panel,false);
                Vector3 bounds;
                if(useWindowClips&&specificClips.TryGetValue(widget,out bounds)){
                    widget.WriteToBuffers(clip.pos,clip.uv,clip.rgba,null,null);
                    clip.Emit(bounds.x,bounds.y,bounds.z);
                }else if(clip!=null&&clipped.Contains(widget)){
                    widget.WriteToBuffers(clip.pos,clip.uv,clip.rgba,null,null);
                    clip.Emit(-272f,halfClip,edge);
                }else widget.WriteToBuffers(vertices,uv,colors,null,null);
            }
            if(texture!=null)Submit(scene.UiTexture(texture));
            Platform.Profile(-1);
        }

        void ClearBuffers() { vertices.Clear();uv.Clear();colors.Clear(); }

        void Submit(Scene.UiPixels texture) {
            if(vertices.size==0)return;
            if(positions.Length<vertices.size*4) {
                positions=new float[vertices.size*4];
                tint=new byte[vertices.size*4];
            }
            for(int i=0;i<vertices.size;i++) {
                var point=vertices.buffer[i];
                var tex=uv.buffer[i];
                var rgba=colors.buffer[i];
                int k=i*4;
                positions[k]=point.x;positions[k+1]=-point.y;
                positions[k+2]=tex.x;positions[k+3]=1-tex.y;
                tint[k]=rgba.r;tint[k+1]=rgba.g;tint[k+2]=rgba.b;tint[k+3]=rgba.a;
            }
            Platform.DrawNgui(texture.Id,texture.Revision,texture.Pixels,texture.Width,texture.Height,positions,tint,vertices.size);
        }
    }

    public sealed partial class Scene {
        internal sealed class UiPixels {
            internal byte[] Pixels;
            internal int Id,Revision,Width,Height;
        }

        readonly Dictionary<int,UiPixels> uiTextures=new Dictionary<int,UiPixels>();

        internal int NewId(){return nextObjectId--;}

        internal UiPixels UiTexture(Texture source){return uiTextures[source.GetInstanceID()];}
        internal Texture UiMaterialTexture(Material source){return State(source).Main;}
        internal Material UiMaterial(int width,int height,byte[] pixels,string shader="Unlit/Transparent Colored") {
            var texture=(Texture2D)FormatterServices.GetUninitializedObject(typeof(Texture2D));
            int textureId=NewId();
            Attach(texture,textureId);
            uiTextures.Add(textureId,new UiPixels {Id=textureId,Width=width,Height=height,Pixels=pixels});
            var material=(Material)FormatterServices.GetUninitializedObject(typeof(Material));
            int materialId=NewId();
            Attach(material,materialId);
            materialStates.Add(materialId,new MaterialState{Main=texture,Program=Program(shader)});
            if(shader.Contains("Premultiplied"))uiTextures[textureId].Revision=1<<30;
            return material;
        }
    }

    public static class UiBindings {
        static readonly Dictionary<string,int> propertyIds=new Dictionary<string,int>();
        [Bind(typeof(Shader),"PropertyToID")] public static int PropertyId(string name) {
            lock(propertyIds){
            int id;
            if(!propertyIds.TryGetValue(name,out id)) {
                id=propertyIds.Count+1;
                propertyIds.Add(name,id);
            }
            return id;
            }
        }
        [Bind(typeof(Material),"get_mainTexture")] public static Texture MainTexture(Material self){
            return Scene.Current.UiMaterialTexture(self);
        }

        [Bind(typeof(Texture),"get_width")] public static int Width(Texture self){return Scene.Current.UiTexture(self).Width;}
        [Bind(typeof(Texture),"get_height")] public static int Height(Texture self){return Scene.Current.UiTexture(self).Height;}
    }
}
