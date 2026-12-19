using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace ChocolateCake {
    // Serialized components are read from the original Unity files. The packaged
    // index identifies the supported prefab subtrees and the files' byte ranges.
    sealed partial class PrefabMenu {
        sealed class TextureRegion {
            internal int Atlas,Stride,Width,Height,Format;
            internal bool Inline,Premultiplied;
            internal long Offset;
            internal string Name;
            internal int[] Edges;
            internal UIAtlas TextureAtlas;
        }

        sealed class FocusSprite {
            internal int Row;
            internal UISprite Widget;
            internal TextureRegion Normal,Hover;
            internal Color Color;
            internal bool Disabled;
        }

        readonly Scene scene;
        readonly GameObject root;
        readonly GameObject[] panels=new GameObject[5];
        UILabel descriptionTitle,descriptionBody;
        RuntimeFont titleFont,bodyFont;
        TitleRoutes routes;
        internal void BindRoutes(TitleRoutes value){
            routes=value;routes.BindLabels(descriptionTitle,descriptionBody);
        }
        readonly NguiPanelRenderer renderer;
        readonly List<FocusSprite>[] focus={new List<FocusSprite>(),new List<FocusSprite>()};
        readonly Dictionary<int,byte[]> fontData=new Dictionary<int,byte[]>();
        readonly Dictionary<long,RuntimeFont> fonts=new Dictionary<long,RuntimeFont>();
        Dictionary<int,Dictionary<string,TextureRegion>> atlas=new Dictionary<int,Dictionary<string,TextureRegion>>();
        int page=-1,row=-1;

        internal static PrefabMenu Open(Scene scene,string index,string source) {
            var assetsPath=Path.Combine(source,"sharedassets0.assets");
            var streamPath=Path.Combine(source,"sharedassets0.assets.resS");
            if(!File.Exists(index) || !File.Exists(assetsPath) || !File.Exists(streamPath)) {
                Platform.Status("Original menu archive is unavailable. Using the Vita layout.");
                return null;
            }
            try {
                using(var spec=new BinaryReader(File.OpenRead(index)))
                using(var assets=File.OpenRead(assetsPath))
                using(var stream=File.OpenRead(streamPath)) {
                    if(spec.ReadUInt32()!=0x31465043 || spec.ReadInt64()!=assets.Length || spec.ReadInt64()!=stream.Length)
                        throw new InvalidDataException("Menu asset build does not match the index");
                    var menu=new PrefabMenu(scene,spec,assets,stream);
                    menu.ReadSidebar(index,source);
                    return menu;
                }
            } catch(IOException ex) {
                Platform.Status("Menu prefab: "+ex.Message);
                return null;
            }
        }

        PrefabMenu(Scene scene,BinaryReader spec,Stream assets,Stream stream) {
            this.scene=scene;
            root=scene.CreateUiObject("Imported front end",null,Vector3.zero);
            root.SetActive(false);
            var panel=new UIPanel();
            scene.AddBehaviour(root,panel);
            renderer=new NguiPanelRenderer(scene,panel);

            ReadResources(spec,assets,0);
            if(Count(spec,5)!=5)throw new InvalidDataException("Menu prefab count");
            panels[0]=LoadTree(spec,assets,stream,0,new Vector3(94.25f,-367f,0),0.5f);
            panels[1]=LoadTree(spec,assets,stream,1,new Vector3(297.5f,-156.5f,0),0.5f);
            panels[2]=LoadTree(spec,assets,stream,2,new Vector3(513.5f,-241.5f,0),0.5f);
            panels[3]=LoadTree(spec,assets,stream,3,new Vector3(480,-241.5f,0),0.5f);
            panels[4]=LoadTree(spec,assets,stream,4,new Vector3(513.5f,-241.5f,0),0.5f);
            Platform.Status("Loaded original menu prefab: "+CountWidgets+" widgets, "+fonts.Count+" dynamic font sizes, "+AnimationCount+" tween.");
        }

        internal int CountWidgets {get;private set;}
        internal int AnimationCount {get;private set;}
        internal string ModeTitle {get{return descriptionTitle.text;}}
        internal string ModeText {get{return descriptionBody.text;}}
        internal bool Animating {get{return page==1 && GameHud.ModePreviewAnimates(row);}}
        internal static bool UsesRows(int page) {return page==0 || page==1;}

        internal void Select(int next,int focusRow) {
            page=next;row=focusRow;
            bool visible=UsesRows(next);
            if(!visible) {
                SelectSidebar(false);
                root.SetActive(false);
                return;
            }
            panels[0].SetActive(next==0);
            panels[1].SetActive(next==1);
            panels[2].SetActive(false);
            panels[3].SetActive(next==1);
            panels[4].SetActive(false);
            if(next==1 && routes!=null) {
                routes.SelectMode(focusRow);
                if(focusRow==2){descriptionTitle.text=Localized("FE_Game_Mode_Cure");descriptionBody.text="Can you save the world?";}
                descriptionTitle.text=titleFont.Request(descriptionTitle.text);
                descriptionBody.text=bodyFont.Request(descriptionBody.text);
            }
            foreach(var sprite in focus[next]) {
                bool selected=sprite.Row==focusRow;
                Apply(sprite.Widget,selected && sprite.Hover!=null?sprite.Hover:sprite.Normal);
                if(sprite.Disabled)
                    sprite.Widget.color=new Color(0.57f,0.57f,0.57f,selected?1f:0.72f);
                else if(selected && sprite.Hover==null)
                    sprite.Widget.color=new Color(1f,0.84f,0.70f,sprite.Color.a);
                else sprite.Widget.color=sprite.Color;
            }
            root.SetActive(true);
            SelectSidebar(page==0);
        }

        internal int Hit(int x,int y){
            if(!UsesRows(page))return -1;
            foreach(var item in focus[page]){
                if(!item.Widget.gameObject.activeInHierarchy)continue;
                var corners=item.Widget.worldCorners;
                if(x>=corners[0].x && x<=corners[2].x && -y>=corners[0].y && -y<=corners[2].y)return item.Row;
            }
            return -1;
        }
        internal void Draw() {
            if(root.activeInHierarchy)renderer.Draw();
        }

        void ReadResources(BinaryReader spec,Stream assets,long offsetBase){
            int count=Count(spec,8);
            for(int i=0;i<count;i++) {
                int id=spec.ReadInt32();
                long offset=spec.ReadInt64()+offsetBase;
                int length=Count(spec,1024*1024);
                uint checksum=spec.ReadUInt32();
                byte[] font;
                if(offsetBase>0 && length==0){
                    if(!fontData.TryGetValue(id,out font))throw new InvalidDataException("Title sidebar font missing in original menu archive");
                }else{
                    font=Read(assets,offset,length);
                    fontData.Add(id,font);
                }
                if(Crc32(font)!=checksum)throw new InvalidDataException("Original menu font checksum");
            }

            count=Count(spec,256);
            for(int i=0;i<count;i++) {
                var region=new TextureRegion {
                    Atlas=spec.ReadInt32(), Name=spec.ReadString(), Offset=spec.ReadInt64()+offsetBase, Stride=spec.ReadInt32(),
                    Width=Count(spec,1024), Height=Count(spec,1024), Format=spec.ReadInt32(), Inline=spec.ReadInt32()!=0,
                    Edges=new int[8]
                };
                for(int j=0;j<region.Edges.Length;j++)region.Edges[j]=spec.ReadInt32();
                region.Premultiplied=region.Atlas==85183||region.Atlas==85266||region.Atlas==110774||
                    offsetBase>0 && region.Atlas==123446;
                if(offsetBase>0 && (region.Width==0||region.Height==0||region.Stride!=region.Width*4||
                   region.Offset-(long)(region.Height-1)*region.Stride<offsetBase||
                   region.Offset>assets.Length-region.Stride||(region.Format!=4&&region.Format!=5)))
                    throw new InvalidDataException("Title sidebar sprite span");
                Dictionary<string,TextureRegion> table;
                if(!atlas.TryGetValue(region.Atlas,out table)) {
                    table=new Dictionary<string,TextureRegion>();
                    atlas.Add(region.Atlas,table);
                }
                table.Add(region.Name,region);
            }

        }

        GameObject LoadTree(BinaryReader spec,Stream assets,Stream stream,int definition,Vector3 position,float scale,List<GameObject> loaded=null,long offsetBase=0) {
            int count=Count(spec,256);
            var nodes=new GameObject[count];
            for(int i=0;i<count;i++) {
                int parent=spec.ReadInt32(),rowIndex=spec.ReadInt32();
                bool button=spec.ReadBoolean();
                int componentCount=Count(spec,8);
                if((i==0 && parent!=-1) || (i>0 && (parent<0 || parent>=i)))
                    throw new InvalidDataException("Menu prefab hierarchy");
                byte[] nativeObject=ReadObject(spec,assets,offsetBase);
                byte[] nativeTransform=ReadObject(spec,assets,offsetBase);
                int cursor=8+Int(nativeObject,0)*12;
                string name=Str(nativeObject,ref cursor);
                bool active=nativeObject[cursor+2]!=0;
                var node=scene.CreateUiObject(name,i==0?root:nodes[parent],Vector3.zero);
                nodes[i]=node;
                if(loaded!=null)loaded.Add(node);
                var t=node.transform;
                if(i!=0) {
                    t.localPosition=Vector(nativeTransform,28);
                    t.localRotation=new Quaternion(Float(nativeTransform,12),Float(nativeTransform,16),
                        Float(nativeTransform,20),Float(nativeTransform,24));
                    t.localScale=Vector(nativeTransform,40);
                }
                node.SetActive(i!=0 && (active || button) && !(definition==0 && rowIndex==2) && !(definition==1 && rowIndex==6) && name!="Controller_Glyph");
                for(int j=0;j<componentCount;j++) {
                    byte kind=spec.ReadByte();
                    byte[] raw=ReadObject(spec,assets,offsetBase);
                    string hover=spec.ReadString(),alternate=spec.ReadString();
                    switch(kind) {
                    case 0: LoadSprite(node,raw,hover,alternate,definition,rowIndex,assets,stream);break;
                    case 1: LoadLabel(node,raw,definition,rowIndex);break;
                    case 2: LoadTween(node,raw);break;
                    default: throw new InvalidDataException("Menu prefab component");
                    }
                }
                if(i==0) {
                    t.localPosition=position;
                    t.localScale=Vector3.one*scale;
                }
            }
            return nodes[0];
        }

        void LoadSprite(GameObject owner,byte[] raw,string hover,string alternate,int page,int rowIndex,
                        Stream assets,Stream stream) {
            int source=Int(raw,72);
            int at=80;
            string name=Str(raw,ref at);
            if(alternate.Length!=0)name=alternate;
            if(alternate=="PS4_Button_Circle")source=121857;
            var normal=LoadRegion(atlas[source][name],assets,stream);
            var sprite=new UISprite();
            scene.AddBehaviour(owner,sprite);
            Apply(sprite,normal);
            Layout(sprite,raw);
            if(alternate=="PS4_Button_Circle")sprite.width=sprite.height;
            sprite.type=(UISprite.Type)Int(raw,at+4);
            sprite.fillCenter=raw[at]!=0;
            sprite.fillDirection=(UISprite.FillDirection)Int(raw,at+8);
            sprite.fillAmount=Float(raw,at+12);
            sprite.invert=raw[at+16]!=0;
            sprite.enabled=raw[12]!=0;
            if(page<2 && rowIndex>=0 && owner.name=="Background") {
                var highlight=hover.Length==0?null:LoadRegion(atlas[source][hover],assets,stream);
                focus[page].Add(new FocusSprite {
                    Row=rowIndex,Widget=sprite,Normal=normal,Hover=highlight,Color=sprite.color,
                    Disabled=false
                });
            }
            CountWidgets++;
        }

        TextureRegion LoadRegion(TextureRegion region,Stream assets,Stream streamed) {
            if(region.TextureAtlas!=null)return region;
            var source=region.Inline?assets:streamed;
            int stride=region.Width*4;
            byte[] pixels=new byte[stride*region.Height];
            for(int y=0;y<region.Height;y++) {
                source.Position=region.Offset-(long)y*region.Stride;
                ReadFully(source,pixels,y*stride,stride);
            }
            if(region.Format==5) {
                for(int i=0;i<pixels.Length;i+=4) {
                    byte alpha=pixels[i];
                    pixels[i]=pixels[i+1];pixels[i+1]=pixels[i+2];
                    pixels[i+2]=pixels[i+3];pixels[i+3]=alpha;
                }
            }
            // Keep the source premultiplication through bilinear filtering.
            // UIAtlas queries the shader name when generating vertex tint.
            var item=new UISpriteData {
                name=region.Name, width=region.Width, height=region.Height,
                borderLeft=region.Edges[0],borderRight=region.Edges[1],borderTop=region.Edges[2],borderBottom=region.Edges[3],
                paddingLeft=region.Edges[4],paddingRight=region.Edges[5],paddingTop=region.Edges[6],paddingBottom=region.Edges[7]
            };
            var ui=new UIAtlas();
            scene.AttachComponent(ui,scene.NewId(),root.GetInstanceID());
            ui.spriteMaterial=scene.UiMaterial(region.Width,region.Height,pixels,
                region.Premultiplied?"Unlit/Premultiplied Colored":"Unlit/Transparent Colored");
            ui.spriteList.Add(item);
            region.TextureAtlas=ui;
            return region;
        }

        static void Apply(UISprite sprite,TextureRegion region) {
            if(sprite.atlas==region.TextureAtlas && sprite.spriteName==region.Name)return;
            sprite.atlas=region.TextureAtlas;
            sprite.spriteName=region.Name;
        }

        static string Localized(string key){
            string value=CLocalisationManager.GetTextFromLanguage("English",key);
            return string.IsNullOrEmpty(value) || value.StartsWith("Cannot find ",StringComparison.Ordinal)?key:value;
        }
        void LoadLabel(GameObject owner,byte[] raw,int page,int rowIndex) {
            int at=96;
            string key=Str(raw,ref at);
            if(key.Length==0)return;
            string text=Localized(key);
            int face=Int(raw,76);
            int size=Math.Max(8,Math.Min(64,Int(raw,at)));
            long id=((long)face<<32)|(uint)size;
            RuntimeFont font;
            if(!fonts.TryGetValue(id,out font)) {
                font=new RuntimeFont(scene,root,fontData[face],size);
                fonts.Add(id,font);
            }
            var label=new UILabel();
            scene.AddBehaviour(owner,label);
            label.bitmapFont=font.Font;
            label.fontSize=size;
            label.supportEncoding=raw[at+8]!=0;
            label.maxLineCount=Int(raw,at+12);
            if(page==4 && owner.name=="Text_GameModeDescription_Title"){descriptionTitle=label;titleFont=font;}
            if(page==4 && owner.name=="Text_GameModeDescription_Details"){descriptionBody=label;bodyFont=font;}
            bool upper=page==0 && owner.name=="Text_Header" ||
                       page==5 && (owner.name=="Text_Outbreak"||owner.name=="Text_Cure_DLC");
            label.text=font.Request(upper?text.ToUpperInvariant():text);
            Layout(label,raw);
            if(page==0 && rowIndex==2)
                label.color=new Color(0.62f,0.63f,0.65f,label.color.a);
            label.enabled=raw[12]!=0;
            CountWidgets++;
        }

        void LoadTween(GameObject owner,byte[] raw) {
            int count=Int(raw,40);
            if(count<2 || count>32 || raw.Length<40+4+28*count+56)
                throw new InvalidDataException("Menu animation curve layout");
            var keys=new Keyframe[count];
            for(int i=0;i<count;i++) {
                int at=44+i*28;
                if(Int(raw,at+16)!=0)throw new InvalidDataException("Weighted menu animation curve");
                keys[i]=new Keyframe(Float(raw,at),Float(raw,at+4),Float(raw,at+8),Float(raw,at+12));
            }
            int offset=44+28*count+12;
            var tween=new TweenAlpha {
                method=(UITweener.Method)Int(raw,32),style=(UITweener.Style)Int(raw,36),
                animationCurve=new AnimationCurve(keys),ignoreTimeScale=raw[offset]!=0,
                delay=Float(raw,offset+4),duration=Float(raw,offset+8),
                steeperCurves=raw[offset+12]!=0,tweenGroup=Int(raw,offset+16),
                from=Float(raw,raw.Length-8),to=Float(raw,raw.Length-4)
            };
            scene.AddBehaviour(owner,tween);
            tween.enabled=raw[12]!=0;
            AnimationCount++;
        }

        internal static void Layout(UIWidget widget,byte[] raw) {
            var saved=widget.transform.localPosition;
            widget.width=Int(raw,52);
            widget.height=Int(raw,56);
            widget.pivot=(UIWidget.Pivot)Int(raw,48);
            widget.depth=Int(raw,60);
            widget.color=new Color(Float(raw,32),Float(raw,36),Float(raw,40),Float(raw,44));
            widget.transform.localPosition=saved;
        }

        static int Count(BinaryReader input,int max) {
            int value=input.ReadInt32();
            if(value<0 || value>max)throw new InvalidDataException("Menu object count");
            return value;
        }
        static byte[] ReadObject(BinaryReader input,Stream file,long offsetBase) {
            long offset=input.ReadInt64();
            if(offset<0 || offset>file.Length-offsetBase)throw new InvalidDataException("Menu object offset");
            return Read(file,offsetBase+offset,Count(input,4096));
        }
        static byte[] Read(Stream file,long offset,int length) {
            if(offset<0 || offset>file.Length-length)throw new InvalidDataException("Menu asset range");
            var pixels=new byte[length];
            file.Position=offset;
            ReadFully(file,pixels,0,length);
            return pixels;
        }
        static void ReadFully(Stream file,byte[] array,int start,int length) {
            while(length>0) {
                int result=file.Read(array,start,length);
                if(result==0)throw new EndOfStreamException();
                start+=result;length-=result;
            }
        }

        static uint Crc32(byte[] input) {
            uint crc=uint.MaxValue;
            foreach(var value in input) {
                crc^=value;
                for(int i=0;i<8;i++)crc=(crc>>1)^((crc&1)!=0?0xedb88320u:0);
            }
            return ~crc;
        }
        internal static int Int(byte[] bytes,int pos){return BitConverter.ToInt32(bytes,pos);}
        internal static float Float(byte[] bytes,int pos){return BitConverter.ToSingle(bytes,pos);}
        static Vector3 Vector(byte[] data,int offset){return new Vector3(Float(data,offset),Float(data,offset+4),Float(data,offset+8));}
        internal static string Str(byte[] bytes,ref int offset) {
            int length=Int(bytes,offset);
            if(length<0 || length>bytes.Length-offset-4)throw new InvalidDataException("Menu string range");
            string result=Encoding.UTF8.GetString(bytes,offset+4,length);
            offset=(offset+4+length+3)&~3;
            return result;
        }
    }
}
