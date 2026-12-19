using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

namespace ChocolateCake {
    public sealed partial class GameHud {
        const int AutoPauseKey=1040;
        const string CureArrow="Drop_Down_Button_Normal_Cure";
        sealed class AutoPauseView {
            public Instance View;
            public OptionsSelector Selector;
            public UILabel Value;
            public int Last=-1;
        }
        readonly AutoPauseView[] autoPauseViews=new AutoPauseView[2];
        string[][] autoPauseWords;
        UIAtlas autoPauseAtlas;
        bool triedAutoPause;
        public bool OriginalAutoPauseAvailable(){
            if(triedAutoPause)return autoPauseWords!=null;
            triedAutoPause=true;
            OpenUi();
            var mount=(assets.StartsWith("/ux0:",StringComparison.Ordinal)?"/":"")+"app0:/";
            string path=mount+"frontend/auto-pause.bin";
            if(!File.Exists(path))return false;
            try{
                using(var s=File.OpenRead(path))
                using(var r=new BinaryReader(s)){
                    if(s.Length>32768||r.ReadUInt32()!=0x31504f43)throw new InvalidDataException("options companion format");
                    int w=r.ReadInt32(),h=r.ReadInt32();
                    if(w!=61||h!=47)throw new InvalidDataException("options crop dimensions");
                    var crop=new UISpriteData{name=CureArrow,width=w,height=h,
                        borderLeft=r.ReadInt32(),borderRight=r.ReadInt32(),borderTop=r.ReadInt32(),borderBottom=r.ReadInt32(),
                        paddingLeft=r.ReadInt32(),paddingRight=r.ReadInt32(),paddingTop=r.ReadInt32(),paddingBottom=r.ReadInt32()};
                    var pixels=r.ReadBytes(w*h*4);
                    var words=new string[2][];
                    var rows=new Tree[2];
                    for(int i=0;i<2;i++){
                        var t=rows[i]=new Tree{Links=new int[4]};
                        for(int j=0;j<t.Links.Length;j++)t.Links[j]=r.ReadInt32();
                        words[i]=new string[4];
                        for(int j=0;j<4;j++)words[i][j]=Encoding.UTF8.GetString(Bytes(r));
                        if(words[i][0]!="Off"||words[i][1]!="On"||words[i][2]!="Off"||words[i][3]!="On")
                            throw new InvalidDataException("AutoPause selector options");
                        ReadNodes(r,t,false,32);
                        if(t.Nodes.Length==0||!t.Nodes.Any(n=>n.Id==t.Links[0])||
                           !t.Nodes.Any(n=>n.Widget==t.Links[1]&&n.Label)||
                           !t.Nodes.Any(n=>n.Widget==t.Links[2]&&!n.Label)||
                           !t.Nodes.Any(n=>n.Widget==t.Links[3]&&!n.Label))
                            throw new InvalidDataException("AutoPause selector widget links");
                    }
                    if(s.Position!=s.Length||pixels.Length!=w*h*4)throw new InvalidDataException("options companion length");
                    autoPauseAtlas=new UIAtlas();
                    scene.AttachComponent(autoPauseAtlas,scene.NewId(),root.GetInstanceID());
                    autoPauseAtlas.spriteMaterial=scene.UiMaterial(w,h,pixels);
                    autoPauseAtlas.spriteList.Add(crop);
                    for(int i=0;i<2;i++)templates.Add(AutoPauseKey+i,rows[i]);
                    autoPauseWords=words;
                }
                Platform.Status("NGUI app-local original AutoPause selectors ready");
                return true;
            }catch(IOException e){Platform.Status("NGUI original AutoPause: "+e.Message);}
             catch(InvalidDataException e){Platform.Status("NGUI original AutoPause: "+e.Message);}
            return false;
        }
        AutoPauseView AutoPauseWidgets(int theme){
            var v=autoPauseViews[theme];
            if(v!=null)return v;
            int index=4+theme*2,key=AutoPauseKey+theme;
            WindowView(index);
            var view=Instantiate(key,windowParents[index],Vector3.zero,2,autoPauseAtlas);
            var links=templates[key].Links;
            var label=(UILabel)view.Widgets[links[1]];
            var translated=AttachOnly(Bare<UILabelAutotranslate>(),label.gameObject);
            Wire(translated,"label",label);
            var selector=AttachOnly(Bare<OptionsSelector>(),view.Objects[links[0]]);
            var words=autoPauseWords[theme];
            Wire(selector,"optionCurrent",translated);
            Wire(selector,"optionEnum",new List<string>{words[0],words[1]});
            Wire(selector,"optionLoc",new List<string>{words[2],words[3]});
            return autoPauseViews[theme]=new AutoPauseView{View=view,Value=label,Selector=selector};
        }
        public bool AutoPauseWindow(bool cure,int tab,bool current){
            int theme=cure?1:0;
            for(int i=0;i<2;i++)
                if(autoPauseViews[i]!=null)autoPauseViews[i].View.Root.SetActive(tab==3&&i==theme);
            if(tab!=3||!OriginalAutoPauseAvailable())return false;
            var v=AutoPauseWidgets(theme);
            int next=current?1:0;
            if(v.Last!=next){
                v.Last=next;
                v.Selector.Set(next);
                v.View.Refresh(v.Value);
                Platform.Status("NGUI original AutoPause "+(cure?"Cure":"Classic")+" "+v.Value.text);
            }
            return true;
        }
        public bool MoveAutoPause(bool cure,int direction,bool current){
            if(!OriginalAutoPauseAvailable())return !current;
            var v=AutoPauseWidgets(cure?1:0);
            v.Selector.Set(current?1:0);
            return v.Selector.Move(direction>0)=="On";
        }
        public int AutoPauseHit(bool cure,int x,int y){
            if(!OriginalAutoPauseAvailable())return 0;
            int theme=cure?1:0;
            var v=AutoPauseWidgets(theme).View;
            var links=templates[AutoPauseKey+theme].Links;
            for(int i=2;i<=3;i++){
                var face=v.Widgets[links[i]];
                var p=Centre(v,face.transform);
                if(Math.Abs(p.x-x)<=face.width*.25f&&Math.Abs(p.y-y)<=face.height*.25f)
                    return i==2?-1:1;
            }
            return 0;
        }
    }
}
