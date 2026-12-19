using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace ChocolateCake {
    public sealed partial class GameHud {
        // Indices follow the original hierarchy table in ui_archive.py.
        public enum Front { About=8,Load,Save,PauseLoad,CureSave,CureLoad,Outbreak,Mission,Origins,Origin,Custom,Guide,PauseGuide,Credits,Help,Official,Speed,Stats,Licenses,Privacy,Report,Achievements,DailyPreview,CurePreview,ModePreview,Statistics }
        Instance PanelView(Front id){
            wantedWindow=(int)id;
            return WindowView(wantedWindow);
        }
        static void SetLabel(Instance v,int id,string text){
            var label=(UILabel)v.Widgets[id];
            if(label.text==text)return;
            label.text=text??"";v.Refresh(label);
        }
        static void HideObjects(Instance v,params string[] names){
            foreach(var go in v.Objects.Values)if(Array.IndexOf(names,go.name)>=0)go.SetActive(false);
        }
        static void HideIds(Instance v,params int[] ids){
            foreach(var id in ids){GameObject go;if(v.Objects.TryGetValue(id,out go))go.SetActive(false);}
        }
        internal static bool ModePreviewAnimates(int index){
            return index==0 || index>=3 && index<=6;
        }
        public void PreviewMode(int index,string heading,string body){
            var id=index==1?Front.DailyPreview:index==2?Front.CurePreview:Front.ModePreview;
            var v=PanelView(id);
            v.Root.transform.localPosition=new Vector3(67,60,0);
            if(index==1)return;
            SetLabel(v,index==2?121909:110647,heading.ToUpperInvariant());
            SetLabel(v,index==2?121244:110649,body);
            if(index==2)return;
            var name=new[]{"Classic","","","Speedrun","Scenario","Custom_Scenario","Tutorial"}[index]+"_Mode_";
            WindowSprite((UISprite)v.Widgets[110659],name+"A");
            WindowSprite((UISprite)v.Widgets[98883],name+"B");
            v.Objects[32731].SetActive(index==0);
            float light=.6f+.35f*Mathf.Sin(Time.unscaledTime*2.5f);
            v.Widgets[98883].color=new Color(1f,1f,1f,light);
        }
        // Buttons and their focus state use the same positions as the rendered prefab.
        static readonly int[] helpButtons={108512,108523,108836,109587,109972,108828};
        public void HelpInfo(int focus){
            var v=PanelView(Front.About);
            SetLabel(v,101658,"Plague Inc : Evolved  01.25");
            for(int i=0;i<helpButtons.Length;i++){
                string name=i<2?"Button_Main_Large_":"Main_Button_Small_";
                WindowSprite((UISprite)v.Widgets[helpButtons[i]],name+(i==focus?"Hover":"Normal"));
            }
        }
        public int HelpHit(int x,int y){
            var v=WindowView((int)Front.About);
            for(int i=0;i<helpButtons.Length;i++){
                var button=v.Widgets[helpButtons[i]];var t=Centre(v,button.transform.parent);
                if(Math.Abs(t.x-x)<74 && Math.Abs(t.y-y)<16)return i;
            }
            return -1;
        }
        public void GuideScreen(bool paused,int topic){
            var v=PanelView(paused?Front.PauseGuide:Front.Guide);
            var table=v.Objects.Values.First(g=>g.name=="UITable" && g.transform.parent.gameObject.name=="DragPanel");
            var header=v.Objects.Values.First(g=>g.name.StartsWith((topic+1).ToString("00")+"_00_Help_Header"));
            var p=table.transform.localPosition;
            table.transform.localPosition=new Vector3(p.x,370-header.transform.localPosition.y,0);
            foreach(var go in v.Objects.Values){
                if(go.transform.parent==table.transform)go.SetActive(go.name.StartsWith((topic+1).ToString("00")+"_"));
                if(go.name.StartsWith("Button_Topic_")){
                    foreach(var bg in v.Widgets.Values.OfType<UISprite>().Where(w=>w.transform.parent==go.transform && w.gameObject.name=="Background"))
                        WindowSprite(bg,go.name.EndsWith((topic+1).ToString("00"))?"Button_Main_Large_Hover":"Button_Main_Large_Normal");
                }
            }
        }
        public void FileWindow(bool pause,bool save,bool cure){
            var v=PanelView(save?(cure?Front.CureSave:Front.Save):!pause?Front.Load:cure?Front.CureLoad:Front.PauseLoad);
            HideObjects(v,"Save_Game_Info","Sprite_Logo","Button_Delete","Button_New","Background_Mode_Info_Outbreak","Button_Load_Outbreak","Button_Save_Outbreak");
            foreach(var go in v.Objects.Values){
                switch(go.name){
                case "Background_Mode_Info":case "Button_Load":case "Button_Save":go.SetActive(!cure);break;
                case "Background_Mode_Info_Cure":case "Button_Load_Cure":case "Button_Save_Cure":go.SetActive(cure);break;
                }
            }
        }
        readonly Dictionary<Front,string[]> readingPages=new Dictionary<Front,string[]>();
        public int CountPages(Front id){
            if(readingPages.ContainsKey(id))return readingPages[id].Length;
            var v=WindowView((int)id);
            var paragraphs=v.Fonts.Keys.Where(l=>l.gameObject.name.StartsWith("Text_0")||l.gameObject.name.StartsWith("Text_1"))
                .OrderBy(l=>l.gameObject.name).ToArray();
            if(paragraphs.Length==0)return 1;
            var text=string.Join("\n\n",paragraphs.Select(l=>l.text).ToArray());
            foreach(var l in paragraphs.Skip(1))l.gameObject.SetActive(false);
            var label=paragraphs[0];
            label.pivot=UIWidget.Pivot.TopLeft;
            label.width=1030;label.maxLineCount=0;label.height=30000;
            label.overflowMethod=UILabel.Overflow.ClampContent;
            label.supportEncoding=false;
            label.text=text;v.Refresh(label);
            var lines=label.processedText.Split('\n');
            const int perPage=21;
            var pages=new List<string>();
            for(int i=0;i<lines.Length;i+=perPage)pages.Add(string.Join("\n",lines.Skip(i).Take(perPage).ToArray()));
            readingPages[id]=pages.ToArray();
            label.height=626;
            label.transform.parent.localPosition=new Vector3(-540,309,0);
            label.transform.localPosition=Vector3.zero;
            Platform.Status("NGUI reader "+id+" paragraphs="+paragraphs.Length+" pages="+pages.Count);
            return pages.Count;
        }
        public void TextWindow(Front id,int position){
            var v=PanelView(id);
            if(id==Front.Report){
                HideIds(v,21053,20592,20759,9298,15844,16031,20993,16216,9650,16029,14707,16085,9645,16360);
            }else if(id==Front.Privacy||id==Front.Licenses){
                int pages=CountPages(id);
                var label=v.Fonts.Keys.First(l=>l.gameObject.name.StartsWith("Text_01_"));
                label.text=readingPages[id][position];v.Refresh(label);
                Center((position+1)+" / "+pages,418,460,124,14,1);
            }
        }
        public void RecordsWindow(bool achievement,int count,int maximum){
            var v=PanelView(achievement?Front.Achievements:Front.Statistics);
            if(achievement){
                HideIds(v,28903,34759);
                SetLabel(v,127413,"ACHIEVEMENTS");
                Text(count+" / "+maximum,700,54,90,14,1);
            }else HideIds(v,12493,21400);
        }
        public void BrowserWindow(bool local,bool busy){
            var v=PanelView(Front.Custom);
            v.Objects[16589].SetActive(!busy);
            SetLabel(v,113732,local?"Play":"Download");
            WindowSprite((UISprite)v.Widgets[113731],"Button_Main_Large_Normal");
        }
        public void ListWindow(Front id,string title){
            var v=PanelView(id);
            if(id==Front.Speed){HideIds(v,33012,20701,21249);SetLabel(v,108708,title);}
            if(id==Front.Official)HideIds(v,16077);
        }
        public void StatsWindow(int row,string heading,string description){
            var v=PanelView(Front.Stats);
            SetLabel(v,108989,heading);
            SetLabel(v,108988,description);
            int i=0;
            foreach(int key in new[]{107269,107270,103942})
                WindowSprite((UISprite)v.Widgets[key],i++==row?"Button_Main_Large_Hover":"Button_Main_Large_Normal");
        }
        readonly Instance[] origins=new Instance[3];
        readonly LoadoutButton[] originButtons=new LoadoutButton[3];
        public void OriginWindow(Mission mission,int selected){
            var title=PanelView(Front.Origins);
            for(int i=0;i<3;i++){
                var v=origins[i];
                if(v==null){
                    v=origins[i]=Instantiate(24+(int)Front.Origin,title.Root,new Vector3((i-1)*500,15,0),2);
                    var button=originButtons[i]=AttachOnly(Bare<LoadoutButton>(),v.Root);
                    button.loadoutTitle=(UILabel)v.Widgets[123980];
                    button.loadoutText=(UILabel)v.Widgets[123636];
                    button.pin=v.Objects[23524];
                }
                var b=originButtons[i];
                b.Setup(mission.loadoutOptions[i],i);
                v.Refresh(b.loadoutTitle);v.Refresh(b.loadoutText);
                v.Objects[16707].SetActive(i==selected);
                WindowSprite((UISprite)v.Widgets[123810],i==selected?"Button_Main_Large_Hover_Outbreak":"Button_Main_Large_Normal_Outbreak");
            }
        }
        readonly Instance[] pins=new Instance[5];
        readonly MissionButton[] pinControllers=new MissionButton[5];
        static Vector3 PinLocation(Mission m){
            // LevelSelection transform and the serialized CGSOutbreakSubScreen
            // size in sharedassets0 (game object 19818, bytes 588 and 592).
            return new Vector3(-820+1000*m.position.x,420-760*m.position.y,0);
        }
        public int MissionHit(Mission[] missions,int x,int y){
            for(int i=0;i<missions.Length;i++){
                var pos=PinLocation(missions[i]);
                if(Math.Abs(480+pos.x*.5f-x)<40 && Math.Abs(272-pos.y*.5f-y)<40)return i;
            }
            return -1;
        }
        void PlacePins(Instance owner,Mission[] missions,int focus){
            for(int i=0;i<pins.Length;i++){
                if(i>=missions.Length){if(pins[i]!=null)pins[i].Root.SetActive(false);continue;}
                var v=pins[i];
                if(v==null){
                    v=pins[i]=Instantiate(24+(int)Front.Mission,owner.Root,Vector3.zero,22);
                    var button=pinControllers[i]=AttachOnly(new MissionButton(),v.Root);
                    button.missionSprite=(UISprite)v.Widgets[119807];
                    button.missionDifficulty=(UILabel)v.Widgets[129911];
                    button.button=AttachOnly(Bare<UIButton>(),v.Objects[32355]);
                    button.timerIcon=(UISprite)v.Widgets[127569];
                    button.bonusIcon=v.Objects[26867];
                    button.clockIcon=(UISprite)v.Widgets[115321];
                    button.background=(UISprite)v.Widgets[129453];
                    button.highlight=(UISprite)v.Widgets[127086];
                    button.highlightButton=AttachOnly(Bare<UIImageButton>(),v.Objects[32355]);
                    button.completedButton=AttachOnly(Bare<UIImageButton>(),v.Objects[38965]);
                    button.completedScore=(UILabel)v.Widgets[127415];
                }
                var m=missions[i];var b=pinControllers[i];
                v.Root.transform.localPosition=PinLocation(m);
                v.Root.transform.localScale=Vector3.one*(i==focus?1.18f:1f);
                string key=CGameManager.TrimGraphic(m.icon);
                var art=extras.GetSprite(key)!=null?extras:sheet.GetSprite(key)!=null?sheet:windows;
                b.missionSprite.atlas=art;
                b.Setup(m);
                if(art.GetSprite(key)==null)WindowSprite(b.missionSprite,CGameManager.GetDiseaseSprite(m.GetDiseaseType()));
                b.highlight.color=new Color(1f,1f,1f,i==focus?1f:.22f);
                v.Refresh(b.missionDifficulty);v.Refresh(b.completedScore);
            }
        }
        static readonly int[] levelLabels={123659,110765,126124};
        static readonly int[] progressBars={129516,115300,104341};
        static readonly int[] projectedBars={121387,127365,104759};
        static void RewardFill(Instance v,int id,float amount){
            var bar=(UISprite)v.Widgets[id];
            bar.type=UISprite.Type.Filled;
            bar.fillDirection=UISprite.FillDirection.Horizontal;
            bar.fillAmount=Mathf.Clamp01(amount);
        }
        public void MissionWindow(Mission[] missions,int row,string details){
            var v=PanelView(Front.Outbreak);
            HideIds(v,23037,29649,32929,16658,34822,40776,30857,33057,33075,28245);
            var active=missions[row];
            SetLabel(v,121935,active.name.ToUpperInvariant());
            var controller=MissionController.Instance;
            SetLabel(v,118839,controller.GetTimeRemainingForSeedAsText(active.seed));
            v.Widgets[118839].width=406;
            string disease=CGameManager.GetDiseaseSprite(active.GetDiseaseType());
            WindowSprite((UISprite)v.Widgets[132845],disease);
            for(int k=0;k<3;k++){
                var values=controller.rewards.CalculateRewardBarParams(k,active.seed);
                RewardFill(v,progressBars[k],values[1]);
                RewardFill(v,projectedBars[k],values[1]+values[2]);
                SetLabel(v,levelLabels[k],controller.rewards.CalculateRewardBarLevelText(k));
            }
            PlacePins(v,missions,row);
            var table=active.GetTable();
            SetLabel(v,123907,table.Count>2?table[1]+" "+table[2]:"");
            Text(details,692,207,230,12,16);
            Center(active.IsPlayable()?"Play":"Preview",720,447,175,15,1);
        }
    }
}
