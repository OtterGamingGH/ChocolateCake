using System;
using System.IO;
using System.Linq;
using UnityEngine;

namespace ChocolateCake {
    public sealed partial class GameHud {
        const int FileRowKey=1024,FileSlots=3,FileWindows=5;
        static readonly string[] rowLabels={"gameName","diseaseType","difficulty","diseaseName","saveDate","saveTime","textDash1","textDash2","textDash3"};
        static readonly string[] fileTheme={"","_Cure","_Outbreak"};
        sealed class FileRow {
            internal Instance View;
            internal CMainLoadGameButton Button;
            internal UIWidget Face;
            internal GameObject Selected;
            internal ISaves.SaveMetaData Data;
            internal bool Bound;
        }
        sealed class FilePanel {
            internal int Table,Info;
            internal readonly int[] Text=new int[8],Button=new int[4];
            internal readonly FileRow[,] Rows=new FileRow[FileSlots,3];
            internal readonly FileRow[] Active=new FileRow[FileSlots];
            internal float Padding;
            internal int Theme;
            internal bool Confirm;
        }
        FilePanel[] filePanels;
        UIAtlas fileAtlas;
        bool triedFileRows;
        bool OpenFileRows(){
            if(triedFileRows)return filePanels!=null;
            triedFileRows=true;
            var mount=(assets.StartsWith("/ux0:",StringComparison.Ordinal)?"/":"")+"app0:/";
            var paths=new[]{mount+"frontend/file-rows.bin",Path.Combine(assets,"file-rows.bin"),mount+"sce_sys/frontend/file-rows.bin"};
            foreach(string path in paths){
                if(!File.Exists(path))continue;
                try{
                    using(var s=File.OpenRead(path))
                    using(var r=new BinaryReader(s)){
                        if(s.Length>2200000 || r.ReadUInt32()!=0x31534643)throw new InvalidDataException("original file rows format");
                        var views=new FilePanel[FileWindows];
                        for(int i=0;i<views.Length;i++){
                            var v=views[i]=new FilePanel{Table=r.ReadInt32(),Info=r.ReadInt32()};
                            for(int j=0;j<v.Text.Length;j++)v.Text[j]=r.ReadInt32();
                            for(int j=0;j<v.Button.Length;j++)v.Button[j]=r.ReadInt32();
                            v.Padding=r.ReadSingle();
                            if(v.Padding<0||v.Padding>32||float.IsNaN(v.Padding))throw new InvalidDataException("file row padding");
                            var t=templates[24+(int)Front.Load+i];
                            if(!t.Nodes.Any(n=>n.Id==v.Table)||!t.Nodes.Any(n=>n.Id==v.Info)||
                               v.Text.Any(id=>!t.Nodes.Any(n=>n.Widget==id&&n.Label))||
                               v.Button.Any(id=>!t.Nodes.Any(n=>n.Id==id)))
                                throw new InvalidDataException("original file window links");
                        }
                        fileAtlas=ReadSheet(r,maxSprites:16);
                        var rows=new Tree[fileTheme.Length];
                        for(int i=0;i<rows.Length;i++){
                            var t=rows[i]=new Tree{Links=new int[rowLabels.Length]};
                            for(int j=0;j<t.Links.Length;j++)t.Links[j]=r.ReadInt32();
                            ReadNodes(r,t,false,32);
                            if(t.Nodes.Length==0||t.Links.Any(id=>!t.Nodes.Any(n=>n.Widget==id&&n.Label))||
                               !t.Nodes.Any(n=>n.Name=="Checkmark")||!t.Nodes.Any(n=>n.Name=="UIButton"&&n.Widget!=0))
                                throw new InvalidDataException("original file row links");
                        }
                        if(s.Position!=s.Length)throw new InvalidDataException("original file rows trailing data");
                        for(int i=0;i<rows.Length;i++)templates.Add(FileRowKey+i,rows[i]);
                        filePanels=views;
                    }
                    Platform.Status("NGUI original Save/Load prefab slots ready");
                    return true;
                }catch(IOException e){Platform.Status("NGUI original file slots: "+e.Message);}
                 catch(InvalidDataException e){Platform.Status("NGUI original file slots: "+e.Message);}
            }
            Platform.Status("NGUI original file slots companion unavailable");
            return false;
        }
        static Front FileFront(bool pause,bool save,bool cure){
            return save?(cure?Front.CureSave:Front.Save):!pause?Front.Load:cure?Front.CureLoad:Front.PauseLoad;
        }
        static int SaveTheme(IGame.GameType mode){
            return mode==IGame.GameType.Outbreak?2:mode==IGame.GameType.Cure||mode==IGame.GameType.CureTutorial?1:0;
        }
        FileRow BindFileRow(Instance parent,FilePanel panel,int index,int theme,ISaves.SaveMetaData data,bool selected){
            var row=panel.Rows[index,theme];
            if(row==null){
                int key=FileRowKey+theme;
                var v=Instantiate(key,parent.Objects[panel.Table],Vector3.zero);
                var button=AttachOnly(Bare<CMainLoadGameButton>(),v.Root);
                var links=templates[key].Links;
                for(int j=0;j<links.Length;j++)Wire(button,rowLabels[j],v.Widgets[links[j]]);
                row=panel.Rows[index,theme]=new FileRow{View=v,Button=button,
                    Face=v.Widgets.Values.First(w=>w.gameObject.name=="UIButton"),
                    Selected=v.Objects.Values.First(g=>g.name=="Checkmark")};
                v.Root.transform.localPosition=new Vector3(0,-panel.Padding-index*(row.Face.height+2*panel.Padding),0);
            }
            if(panel.Active[index]!=row && panel.Active[index]!=null)panel.Active[index].View.Root.SetActive(false);
            panel.Active[index]=row;row.View.Root.SetActive(true);
            row.Selected.SetActive(selected);
            if(!row.Bound || row.Data!=data){
                row.Button.SetSave(data);
                if(data!=null){
                    var links=templates[FileRowKey+theme].Links;
                    var date=(UILabel)row.View.Widgets[links[4]];
                    if(data.date==DateTime.MinValue)
                        foreach(int j in new[]{4,5,6})((UILabel)row.View.Widgets[links[j]]).text="";
                    else if(date.text.Length>8){
                        // This prefab has room for the original eight-position
                        // date, not a four-digit year on hosts that default to it.
                        var format=System.Globalization.CultureInfo.CurrentCulture.DateTimeFormat;
                        date.text=data.date.ToString(format.ShortDatePattern.Replace("yyyy","yy"),format);
                    }
                }
                foreach(var label in row.View.Fonts.Keys)row.View.Refresh(label);
                row.Data=data;row.Bound=true;
            }
            return row;
        }
        static string FileLocal(string key){return CLocalisationManager.GetText(key);}
        public bool OriginalFileWindow(bool pause,bool save,IGame.GameType mode,int focus,ISaves.SaveMetaData[] slots){
            OpenUi();
            if(!OpenFileRows())return false;
            var front=FileFront(pause,save,SaveTheme(mode)==1);
            var view=PanelView(front);
            var panel=filePanels[(int)front-(int)Front.Load];
            var selection=slots[focus];
            int fallback=pause?SaveTheme(mode):0;
            panel.Theme=save||selection==null?fallback:SaveTheme(selection.gameType);
            panel.Confirm=save||selection!=null;
            HideObjects(view,"Button_Delete","Button_New","ScrollUp","ScrollDown","ScrollWheel_Detector");
            foreach(var go in view.Objects.Values){
                string name=go.name;
                for(int i=0;i<fileTheme.Length;i++){
                    string tail=fileTheme[i];
                    if(name=="Background_Mode_Info"+tail || go.transform.parent==view.Objects[panel.Info].transform &&
                       (name=="Background"+tail||name=="Div"+tail||name=="Div_Top"+tail||name=="Div_Bottom"+tail))
                        go.SetActive(i==panel.Theme);
                }
                if(name=="Sprite_Logo")go.SetActive(selection==null);
            }
            for(int i=0;i<fileTheme.Length;i++)view.Objects[panel.Button[i+1]].SetActive(i==panel.Theme);
            var confirm=FileButtonFace(view,view.Objects[panel.Button[panel.Theme+1]]);
            if(confirm!=null)confirm.alpha=panel.Confirm?1f:.45f;
            view.Objects[panel.Info].SetActive(selection!=null);
            for(int i=0;i<FileSlots;i++)BindFileRow(view,panel,i,slots[i]==null?fallback:SaveTheme(slots[i].gameType),slots[i],i==focus);
            if(selection!=null){
                var text=panel.Text;
                var selected=panel.Active[focus];
                SetLabel(view,text[0],selection.curePercent+"%");
                SetLabel(view,text[1],selection.deadPercent+"%");
                SetLabel(view,text[2],selection.infectedPercent+"%");
                SetLabel(view,text[3],FileLocal(CGameManager.DifficultyNames[(uint)selection.difficulty]));
                SetLabel(view,text[4],FileLocal("Save")+" "+selection.saveSlot);
                SetLabel(view,text[5],selection.diseaseName);
                SetLabel(view,text[6],((UILabel)selected.View.Widgets[templates[FileRowKey+SaveTheme(selection.gameType)].Links[1]]).text);
                string type;
                SetLabel(view,text[7],CGameManager.GameTypeNames.TryGetValue(selection.gameType,out type)?FileLocal(type):"");
            }
            return true;
        }
        static UIWidget FileButtonFace(Instance view,GameObject button){
            return view.Widgets.Values.FirstOrDefault(w=>w.transform.parent==button.transform&&w.gameObject.name=="Background");
        }
        static bool FileBounds(Instance view,UIWidget widget,int x,int y){
            if(widget==null)return false;
            var at=Centre(view,widget.transform);
            return Math.Abs(at.x-x)<=widget.width*.25f && Math.Abs(at.y-y)<=widget.height*.25f;
        }
        public bool OriginalFileHit(bool pause,bool save,IGame.GameType mode,int x,int y,out int action){
            action=-1;
            if(filePanels==null)return false;
            var front=FileFront(pause,save,SaveTheme(mode)==1);
            var panel=filePanels[(int)front-(int)Front.Load];
            var v=WindowView((int)front);
            if(FileBounds(v,FileButtonFace(v,v.Objects[panel.Button[0]]),x,y))action=FileSlots;
            else if(panel.Confirm&&FileBounds(v,FileButtonFace(v,v.Objects[panel.Button[panel.Theme+1]]),x,y))action=FileSlots+1;
            else for(int i=0;i<FileSlots;i++){
                var row=panel.Active[i];
                if(row!=null&&FileBounds(v,row.Face,x,y)){action=i;break;}
            }
            return true;
        }
    }
}
