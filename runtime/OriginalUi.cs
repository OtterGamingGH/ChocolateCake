using System;
using System.IO;
using System.Text;
using System.Collections.Generic;
using UnityEngine;
using D=Disease.EDiseaseType;
using static ChocolateCake.PrefabMenu;

namespace ChocolateCake {
    public sealed partial class GameHud {
        // Original widget IDs are scoped to a prefab instance. Cloning the
        // standard button must never bind a label belonging to another row.
        sealed class Record {
            internal string Name;
            internal bool Active;
            internal int Id,Parent;
            internal Vector3 Position,Scale;
            internal Quaternion Rotation;
            internal int Widget;
            internal bool Label;
            internal byte[] Data;
        }
        sealed class Tree {
            internal int[] Links,Targets;
            internal Color[] Pressed;
            internal float[] Duration;
            internal Record[] Nodes;
        }
        sealed class Instance {
            internal GameObject Root;
            internal Dictionary<int,GameObject> Objects=new Dictionary<int,GameObject>();
            internal Dictionary<int,UIWidget> Widgets=new Dictionary<int,UIWidget>();
            internal Dictionary<UILabel,RuntimeFont> Fonts=new Dictionary<UILabel,RuntimeFont>();
            internal void Refresh(UILabel label) {Fonts[label].Request(label.text??"");label.MarkAsChanged();}
        }
        sealed class Choice {
            internal Instance View;
            internal CGSDiseaseSelectButton Button;
            internal bool Initialized,Selected;
            internal ColorTarget[] Tints;
            internal int Level,Frame;
            internal float Offset=float.NaN;
        }
        // Supply the same per-instance button list that Unity's component query
        // would populate. The game owns SetSelected and the locked text branch.
        static readonly System.Reflection.FieldInfo Attached=typeof(UIButtonColor).GetField("attachedButtons",
            System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
        sealed class ColorTarget: UIButtonColor {
            internal UIWidget Widget;
            internal Color Normal,From,To;
            internal float Started;
            internal bool Ready;
            public override void OnSelected(bool selected){
                From=Widget.color;To=selected?pressed:Normal;
                Started=Time.unscaledTime;
                if(!Ready||Time.unscaledDeltaTime>=duration)Started-=duration;
                Ready=true;
            }
            internal bool Advance(){
                float t=duration<=0?1:Mathf.Clamp01((Time.unscaledTime-Started)/duration);
                Widget.color=Color.Lerp(From,To,t);return t<1;
            }
        }
        readonly Dictionary<int,Tree> templates=new Dictionary<int,Tree>();
        readonly Dictionary<int,Choice> choices=new Dictionary<int,Choice>();
        readonly Dictionary<int,RuntimeFont> typefaces=new Dictionary<int,RuntimeFont>();
        UIAtlas sheet,extras,events,windows;
        Scene.UiPixels eventTexture;
        const int EventSide=92,EventBytes=EventSide*EventSide*4;
        readonly Dictionary<string,long> eventOffsets=new Dictionary<string,long>(StringComparer.OrdinalIgnoreCase);
        string archivePath;
        byte[][] sources;
        GameObject pickerRoot,popupRoot;
        UIDraggablePanel scroll;
        Instance progress,forward,scrollbar,popup;
        CHUDPopupSubScreen message;
        string[] lastMessage;
        bool wantPicker,wantMessage;
        int viewFrame,lastCount=-1,lastTotal=-1,lastIndex=-1;
        float padding,range,softness,anchor;
        public float RowPitch {get;private set;}
        static byte[] Bytes(BinaryReader r){
            int n=r.ReadInt32();
            if(n<0||n>4194304)throw new InvalidDataException("NGUI block length");
            var bytes=r.ReadBytes(n);
            if(bytes.Length!=n)throw new EndOfStreamException();
            return bytes;
        }
        static Vector3 Vec(BinaryReader r){return new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());}
        UIAtlas ReadSheet(BinaryReader r,bool pma=false,int maxSprites=int.MaxValue){
            int w=r.ReadInt32(),h=r.ReadInt32();
            if(w!=1024||h<1||h>2048)throw new InvalidDataException("NGUI atlas dimensions");
            var pixels=r.ReadBytes(w*h*4);
            if(pixels.Length!=w*h*4)throw new EndOfStreamException();
            var sheet=new UIAtlas();
            scene.AttachComponent(sheet,scene.NewId(),root.GetInstanceID());
            sheet.spriteMaterial=scene.UiMaterial(w,h,pixels,pma?"Unlit/Premultiplied Colored":"Unlit/Transparent Colored");
            // UIAtlas assumes straight alpha on its first material assignment.
            // Re-evaluate the shader like deserialization of an existing atlas.
            if(pma)Wire(sheet,"mPMA",-1);
            int total=r.ReadInt32();
            if(total<0||total>maxSprites)throw new InvalidDataException("NGUI sprite count");
            for(int j=0;j<total;j++)sheet.spriteList.Add(new UISpriteData{
                name=Encoding.UTF8.GetString(Bytes(r)),x=r.ReadInt32(),y=r.ReadInt32(),
                width=r.ReadInt32(),height=r.ReadInt32(),borderLeft=r.ReadInt32(),borderRight=r.ReadInt32(),
                borderTop=r.ReadInt32(),borderBottom=r.ReadInt32(),paddingLeft=r.ReadInt32(),
                paddingRight=r.ReadInt32(),paddingTop=r.ReadInt32(),paddingBottom=r.ReadInt32()});
            return sheet;
        }
        void ReadNodes(BinaryReader r,Tree t,bool isMap,int maxNodes=int.MaxValue){
            int count=r.ReadInt32();
            if(count<0||count>maxNodes)throw new InvalidDataException("NGUI node count");
            t.Nodes=new Record[count];
            for(int i=0;i<t.Nodes.Length;i++){
                var n=t.Nodes[i]=new Record{Id=r.ReadInt32(),Parent=r.ReadInt32(),Active=r.ReadBoolean(),
                    Name=Encoding.UTF8.GetString(Bytes(r)),Position=Vec(r),Scale=Vec(r),
                    Rotation=new Quaternion(r.ReadSingle(),r.ReadSingle(),r.ReadSingle(),r.ReadSingle())};
                int widgets=r.ReadInt32();
                if(widgets>1)throw new InvalidDataException(n.Name+" has multiple widgets");
                if(widgets==1){n.Widget=r.ReadInt32();n.Label=r.ReadBoolean();n.Data=Bytes(r);}
                if(isMap)ReadMapLinks(r,n);
            }
        }
        void OpenUi(){
            if(sheet!=null)return;
            archivePath=Path.Combine(assets,"controllers.bin");
            using(var r=new BinaryReader(File.OpenRead(archivePath))){
                if(r.ReadUInt32()!=0x3831474e)throw new InvalidDataException("NGUI controllers format");
                sheet=ReadSheet(r);
                extras=ReadSheet(r);
                windows=ReadSheet(r);
                int styles=r.ReadInt32();
                for(int i=0;i<styles;i++){
                    int id=r.ReadInt32();
                    cures[id]=new CureStyle{Value=Encoding.UTF8.GetString(Bytes(r)),Position=Vec(r),
                        Width=r.ReadInt32(),Height=r.ReadInt32()};
                }
                for(int i=0;i<4;i++)trendColours[i]=new Color(r.ReadSingle(),r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
                sources=new[]{Bytes(r),Bytes(r),Bytes(r)};
                padding=r.ReadSingle();range=r.ReadSingle();softness=r.ReadSingle();
                for(int d=0;d<4;d++)difficultyNames[d]=Encoding.UTF8.GetString(Bytes(r));
                int count=r.ReadInt32();
                for(int k=0;k<count;k++){
                    int id=r.ReadInt32();
                    var t=templates[id]=new Tree{Links=new int[r.ReadInt32()]};
                    for(int i=0;i<t.Links.Length;i++)t.Links[i]=r.ReadInt32();
                    int num=r.ReadInt32();
                    t.Targets=new int[num];t.Pressed=new Color[num];t.Duration=new float[num];
                    for(int i=0;i<num;i++){
                        t.Targets[i]=r.ReadInt32();
                        t.Pressed[i]=new Color(r.ReadSingle(),r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
                        t.Duration[i]=r.ReadSingle();
                    }
                    ReadNodes(r,t,false);
                }
                var keys=new string[r.ReadInt32()];
                for(int i=0;i<keys.Length;i++)keys[i]=Encoding.UTF8.GetString(Bytes(r));
                for(int i=0;i<keys.Length;i++)eventOffsets.Add(keys[i],r.BaseStream.Position+i*EventBytes);
                if(r.BaseStream.Position+keys.Length*EventBytes!=r.BaseStream.Length)
                    throw new InvalidDataException("Event artwork length");
            }
            // Original 1080-unit UIRoot, seen through the panel's inverse matrix.
            root.transform.localScale=Vector3.one/270f;
            Platform.Status("NGUI archive "+templates.Count+" trees, "+sheet.spriteList.Count+" sprites");
        }
        Instance Instantiate(int key,GameObject parent,Vector3 origin,int layer=0,UIAtlas companionAtlas=null){
            var v=new Instance();
            foreach(var n in templates[key].Nodes){
                bool first=n.Parent==0;
                var go=scene.CreateUiObject(n.Name,first?parent:v.Objects[n.Parent],first?n.Position+origin:n.Position);
                if(first){v.Root=go;go.SetActive(false);}else go.SetActive(n.Active);
                v.Objects.Add(n.Id,go);
                go.transform.localScale=n.Scale;go.transform.localRotation=n.Rotation;
                byte[] raw=n.Data;
                if(raw==null)continue;
                UIWidget widget;
                if(n.Label){
                    var label=new UILabel();
                    scene.AddBehaviour(go,label);
                    int pos=96;
                    string value=Str(raw,ref pos);
                    int size=Int(raw,pos),face=Int(raw,76)-2478;
                    // Compact gene rows use a legacy bitmap chevron instead of a TrueType face.
                    if(face==-2478 && n.Name=="Icon_Selected"){face=0;size=22;}
                    if(face<0||face>=sources.Length)throw new InvalidDataException("Unknown font for "+n.Name);
                    int id=face*256+size;
                    RuntimeFont f;
                    if(!typefaces.TryGetValue(id,out f))typefaces[id]=f=new RuntimeFont(scene,root,sources[face],size);
                    v.Fonts.Add(label,f);
                    label.bitmapFont=f.Font;label.fontSize=size;
                    label.supportEncoding=raw[pos+8]!=0;
                    label.maxLineCount=Int(raw,pos+12);
                    label.overflowMethod=(UILabel.Overflow)Int(raw,pos+48);
                    if(key>=7 || key==6 && value=="OK"){
                        string text=CLocalisationManager.GetTextFromLanguage("English",value);
                        if(!string.IsNullOrEmpty(text)&&!text.StartsWith("Cannot find "))value=text;
                        label.text=f.Request((uppercaseMap.Contains(n.Widget) || Uppercase(n.Widget) || key>=21 && (n.Name.EndsWith("_SubTitle")||n.Name.EndsWith("_Title")))?value.ToUpperInvariant():value);
                    }
                    widget=label;
                }else{
                    var sprite=new UISprite();scene.AddBehaviour(go,sprite);
                    int pos=80;
                    string name=Str(raw,ref pos);
                    sprite.atlas=companionAtlas!=null&&companionAtlas.GetSprite(name)!=null?companionAtlas:
                        key>=MapKey?mapSheet:key>=FileRowKey&&key<FileRowKey+fileTheme.Length&&fileAtlas.GetSprite(name)!=null?fileAtlas:
                        key>=24&&windows.GetSprite(name)!=null?windows:key>=15&&extras.GetSprite(name)!=null?extras:sheet;
                    sprite.spriteName=name;
                    sprite.fillCenter=raw[pos]!=0;
                    sprite.type=(UISprite.Type)Int(raw,pos+4);
                    sprite.fillDirection=(UISprite.FillDirection)Int(raw,pos+8);
                    sprite.fillAmount=Float(raw,pos+12);
                    sprite.invert=raw[pos+16]!=0;
                    widget=sprite;
                }
                Layout(widget,raw);
                widget.depth+=layer;
                widget.enabled=raw[12]!=0;
                v.Widgets.Add(n.Widget,widget);
                CureStyle variant;
                if(cures.TryGetValue(n.Widget,out variant))RegisterStyle(v,widget,variant);
                if(key<6)renderer.ClipRow(widget,range*.25f,softness*.5f);
            }
            if(key>=6)v.Root.SetActive(true);
            return v;
        }
        GameObject Canvas(string name,Vector3 pos){
            var go=scene.CreateUiObject(name,root,pos);
            go.SetActive(false);
            go.transform.localScale=Vector3.one*.5f;
            return go;
        }
        public void PreparePicker(){
            if(pickerRoot!=null)return;
            OpenUi();
            pickerRoot=Canvas("DiseaseSelection",new Vector3(960,-272,0));
            var area=Instantiate(10,pickerRoot,Vector3.zero);
            scroll=new UIDraggablePanel();
            scene.AttachComponent(scroll,scene.NewId(),area.Objects[6193].GetInstanceID());
            float left=0,height=0;
            foreach(var n in templates[0].Nodes){
                if(n.Parent!=templates[0].Nodes[0].Id||n.Data==null||!n.Active)continue;
                int pivot=Int(n.Data,48);
                left=Math.Min(left,n.Position.x-(pivot%3)*.5f*Int(n.Data,52));
                height=Math.Max(height,Int(n.Data,56));
            }
            anchor=area.Root.transform.localPosition.x+area.Objects[6664].transform.localPosition.x-left;
            RowPitch=(height+2*padding)*.5f;
            var bottom=new Vector3(0,-540,0);
            Instantiate(7,pickerRoot,bottom+Vector3.left*1920);
            forward=Instantiate(8,pickerRoot,bottom);
            progress=Instantiate(9,pickerRoot,bottom+Vector3.left*960);
            scrollbar=Instantiate(11,pickerRoot,Vector3.zero);
            scrollbar.Widgets[96065].alpha=scrollbar.Widgets[96066].alpha=1;
            Instantiate(12,pickerRoot,Vector3.zero);Instantiate(13,pickerRoot,Vector3.zero);
            Platform.Status("NGUI original selector pitch="+RowPitch+" clip="+range+" softness="+softness);
        }
        public bool ChangingTint {get;private set;}
        public void BeginPicker(int selected,int total,int count,bool locked,bool cure){
            UseCure(cure);
            PreparePicker();
            wantPicker=true;viewFrame++;ChangingTint=false;
            if(count!=lastCount||total!=lastTotal){
                var pct=(UILabel)progress.Widgets[88467];
                pct.text=Math.Round(count*100.0/total)+"%";progress.Refresh(pct);
                var bar=(UISprite)progress.Widgets[85322];
                bar.enabled=true;
                bar.type=UISprite.Type.Filled;bar.fillDirection=UISprite.FillDirection.Horizontal;
                bar.fillAmount=count/(float)total;
            }
            if(selected!=lastIndex||total!=lastTotal){
                var thumb=scrollbar.Widgets[96066];
                int track=scrollbar.Widgets[96065].height;
                thumb.height=(int)Math.Min(track,track*range/(total*RowPitch*2+range));
                thumb.transform.localPosition=new Vector3(0,-(track-thumb.height)*selected/Math.Max(1,total-1),0);
            }
            forward.Widgets[96121].alpha=locked?.4f:1f;
            lastCount=count;lastTotal=total;lastIndex=selected;
        }
        Choice MakeChoice(int model,D kind,bool cure){
            int k=model>=7&&model<=11?model-6:0;
            var v=Instantiate(k,pickerRoot,Vector3.zero);
            var ids=templates[k].Links;
            var b=new CGSDiseaseSelectButton();
            scene.AttachComponent(b,scene.NewId(),v.Root.GetInstanceID());
            b.scrollPanel=scroll;b.isCure=cure;
            b.diseaseName=(UILabel)v.Widgets[ids[0]];
            b.diseaseOverlayName=(UILabel)v.Widgets[ids[1]];
            b.diseaseDescription=(UILabel)v.Widgets[ids[2]];
            b.diseaseSprite=(UISprite)v.Widgets[ids[3]];
            b.selectedSprite=(UISprite)v.Widgets[ids[4]];
            b.lockSprite=(UISprite)v.Widgets[ids[5]];
            b.completionSprite=(UISprite)v.Widgets[ids[6]];
            b.scenarioRatingsContainer=v.Objects[ids[7]];
            b.normalRatingContainer=v.Objects[ids[8]];
            if(cure)foreach(var obj in v.Objects.Values){
                if(obj.name=="Background_Cure")obj.SetActive(true);
                if(obj.name=="Background")obj.SetActive(false);
            }
            // The icon and selected background share a source depth but
            // different materials. Retain the draw order after atlas packing.
            b.diseaseSprite.depth=b.selectedSprite.depth+1;
            b.lockSprite.depth=b.diseaseSprite.depth+1;
            b.uiButton=new UIImageButton();
            scene.AttachComponent(b.uiButton,scene.NewId(),v.Root.GetInstanceID());
            var tree=templates[k];
            var tints=new List<ColorTarget>();
            for(int i=0;i<tree.Targets.Length;i++){
                GameObject target;
                if(!v.Objects.TryGetValue(tree.Targets[i],out target))continue;
                foreach(var w in v.Widgets.Values)if(w.gameObject==target){
                    var effect=new ColorTarget{Widget=w,Normal=w.color,pressed=tree.Pressed[i],duration=tree.Duration[i]};
                    scene.AttachComponent(effect,scene.NewId(),v.Root.GetInstanceID());
                    tints.Add(effect);
                }
            }
            var effects=tints.ToArray();
            Attached.SetValue(b.uiButton,effects);
            b.SetDisease(kind);
            v.Refresh(b.diseaseOverlayName);
            v.Refresh(b.diseaseName);
            return new Choice{Button=b,View=v,Tints=effects};
        }
        public void OriginalChoice(int model,D kind,bool cure,bool selected,bool locked,int level,float offset,bool gateway=false){
            if(Math.Abs(offset)>range*.25f+RowPitch*.5f)return;
            int id=gateway?64:model+(cure?32:0);
            Choice row;
            if(!choices.TryGetValue(id,out row))choices[id]=row=MakeChoice(model,kind,cure);
            var b=row.Button;
            if(!row.Initialized||row.Level!=level){b.SetCompletion(level);row.Level=level;}
            if(!row.Initialized||row.Selected!=selected||b.locked!=locked){
                b.SetLocked(locked);
                b.SetSelected(selected);
                b.selectedSprite.alpha=selected?1:0;

                if(gateway){
                    b.diseaseOverlayName.text="Special Plagues";
                    b.diseaseDescription.text="Select a special plague for this scenario.";
                    row.View.Refresh(b.diseaseOverlayName);
                }
                row.View.Refresh(b.diseaseDescription);
                row.Selected=selected;
            }
            foreach(var tint in row.Tints)ChangingTint|=tint.Advance();
            if(row.Offset!=offset){
                b.transform.localPosition=new Vector3(anchor,-offset*2,0);
                b.UpdateScale(true);
                row.Offset=offset;
            }
            row.Initialized=true;row.Frame=viewFrame;
            row.View.Root.SetActive(true);
        }
        UIAtlas PopupAtlas(string name){
            long offset;
            if(string.IsNullOrEmpty(name)||!eventOffsets.TryGetValue(name,out offset))return sheet;
            if(events==null){
                events=new UIAtlas();
                scene.AttachComponent(events,scene.NewId(),root.GetInstanceID());
                events.spriteMaterial=scene.UiMaterial(EventSide,EventSide,new byte[EventBytes]);
                eventTexture=scene.UiTexture(scene.UiMaterialTexture(events.spriteMaterial));
                foreach(string key in eventOffsets.Keys)events.spriteList.Add(new UISpriteData{name=key,width=EventSide,height=EventSide});
            }
            using(var f=File.OpenRead(archivePath)){
                f.Position=offset;
                for(int read=0;read<EventBytes;){
                    int n=f.Read(eventTexture.Pixels,read,EventBytes-read);
                    if(n==0)throw new EndOfStreamException();
                    read+=n;
                }
            }
            eventTexture.Revision++;
            return events;
        }
        public void OriginalPopup(string[] a){
            wantMessage=true;
            if(message==null){
                OpenUi();
                popupRoot=Canvas("Notifications",new Vector3(480,-272,0));
                popup=Instantiate(6,popupRoot,Vector3.zero,100);
                var links=templates[6].Links;
                message=new CHUDPopupSubScreen();
                scene.AttachComponent(message,scene.NewId(),popup.Root.GetInstanceID());
                message.title=(UILabel)popup.Widgets[links[0]];
                message.description=(UILabel)popup.Widgets[links[1]];
                message.image=(UISprite)popup.Widgets[links[2]];
            }
            if(!object.ReferenceEquals(lastMessage,a)){
                message.image.atlas=PopupAtlas(a[2]);
                message.SetMessageLegacy(a[0],a[1],a[2]);
                if(!string.IsNullOrEmpty(a[2]) && message.image.atlas.GetSprite(a[2])==null){
                    Platform.Status("Missing popup region "+a[2]);
                    message.image.spriteName="popup_disease";
                }
                popup.Refresh(message.title);popup.Refresh(message.description);
                lastMessage=a;
                Platform.Status("NGUI CHUDPopupSubScreen "+a[2]);
            }
        }
        void SyncOriginal(){
            SyncSetup();
            SyncWindows();
            if(statsRoot!=null)statsRoot.SetActive(wantStats);
            if(pickerRoot!=null){
                if(wantPicker)foreach(var pair in choices)
                    if(pair.Value.Frame!=viewFrame)pair.Value.View.Root.SetActive(false);
                pickerRoot.SetActive(wantPicker);
            }
            if(popupRoot!=null)popupRoot.SetActive(wantMessage);
            if(difficultyRoot!=null)difficultyRoot.SetActive(wantDifficulty);
        }
    }
}
