using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.Serialization;
using UnityEngine;

namespace ChocolateCake {
    // The game owns breadcrumb capture, screen lookup, category selection and click handling.
    // FadeIn is the presentation boundary for the Vita's prepared title surfaces.
    public sealed class TitleRoutes {
        public enum Route { SinglePlayer, Load, Options, Leaderboards, Speed, Official, Custom, Credits, Licenses, Guide }
        sealed class Surface : IGameSubScreen {
            internal Action Show;
            public override void FadeIn() {Show();}
            public override void FadeOut() {}
        }
        const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
        internal readonly CMainStartSubScreen start;
        readonly IGameScreen screen;
        readonly ButtonBinding[] buttons;
        sealed class NewScreen:CMainNewSubScreen {
            internal bool Preview;
            protected override void Forward(){if(!Preview)base.Forward();}
        }
        readonly NewScreen single;
        readonly ButtonBinding forward;
        readonly Action<IGame.GameType> setMode;
        readonly Func<string,int,char,char> validate;

        internal void BindLabels(UILabel title,UILabel text){

            foreach(string k in new[]{"textTypeTitle","textTypeTitleCure"})Set(k,title);
            foreach(string k in new[]{"textTypeDescription","textTypeDescriptionCure"})Set(k,text);
        }
        void Set(string key,object value){
            typeof(CMainNewSubScreen).GetField(key,Private|BindingFlags.Public).SetValue(single,value);
        }
        static readonly IGame.GameType[] modes={IGame.GameType.Classic,IGame.GameType.Outbreak,IGame.GameType.Cure,
            IGame.GameType.SpeedRun,IGame.GameType.Official,IGame.GameType.Custom,IGame.GameType.Tutorial};
        public IGame.GameType SelectMode(int index){
            // Preserve a running campaign's type when browsing a menu.
            // Cure calls into Steam during preview, even before pressing Play.
            if(modes[index]==IGame.GameType.Cure){
                Platform.Status("Menu preview Cure offline");
                return IGame.GameType.Cure;
            }
            var before=CGameManager.gameType;
            try {
                single.Preview=true;setMode(modes[index]);
                Platform.Status("Original menu CMainNewSubScreen.SetGameType row="+index+" type="+CGameManager.gameType);
                return CGameManager.gameType;
            } finally {single.Preview=false;CGameManager.gameType=before;}
        }
        public void Forward(IGame.GameType mode){
            CGameManager.gameType=mode;
            EventDelegate.Execute(forward.Events);
        }
        public string Validate(string value){
            string output="";
            for(int i=0;i<value.Length;i++){
                char c=validate(output,output.Length,value[i]);
                if(c==0)break;
                output+=c;
            }
            if(output.Length>0 && char.IsHighSurrogate(output[output.Length-1]))output=output.Substring(0,output.Length-1);
            return output;
        }
        readonly IDictionary<string,IGameSubScreen> active;
        readonly IList history;
        static FieldInfo Field(Type t,string name){return t.GetField(name,Private);}
        static T Blank<T>() {return (T)FormatterServices.GetUninitializedObject(typeof(T));}
        sealed class ButtonBinding {
            internal readonly List<EventDelegate> Events=new List<EventDelegate>();
            internal ButtonBinding(IGameSubScreen source,string method){
                var callback=(EventDelegate.Callback)Delegate.CreateDelegate(typeof(EventDelegate.Callback),source,
                    source.GetType().GetMethod(method,Private|BindingFlags.Public|BindingFlags.DeclaredOnly,null,Type.EmptyTypes,null));
                EventDelegate.Set(Events,callback);
            }
        }
        public TitleRoutes(Scene scene,Action<Route> show) {
            screen=Blank<IGameScreen>();start=Blank<CMainStartSubScreen>();
            CUIManager.instance=Blank<CUIManager>();CActionManager.instance=Blank<CActionManager>();
            var ui=CUIManager.instance;
            Field(typeof(CUIManager),"mpCurrentScreen").SetValue(ui,screen);
            Field(typeof(CUIManager),"screenSubstitutions").SetValue(ui,new Dictionary<string,string>());
            // PostEventUpdate looks up this screen when an automatic mutation occurs.
            Field(typeof(CUIManager),"mGameScreens").SetValue(ui,new Dictionary<string,IGameScreen>{
                {"DiseaseScreen",Blank<CDiseaseScreen>()}});
            var historyField=Field(typeof(CUIManager),"screenHistory");
            history=(IList)Activator.CreateInstance(historyField.FieldType);historyField.SetValue(ui,history);
            screen.subScreens=new List<IGameSubScreen>{start};
            var lookup=new Dictionary<string,IGameSubScreen>();
            active=new Dictionary<string,IGameSubScreen>();
            Field(typeof(IGameScreen),"currentSubScreen").SetValue(screen,active);
            Field(typeof(IGameScreen),"subScreenLookup").SetValue(screen,lookup);
            Field(typeof(IGameScreen),"subScreenSubstitutions").SetValue(screen,new Dictionary<string,string>());
            Field(typeof(IGameSubScreen),"gameScreen").SetValue(start,screen);
            int owner=GameObject.Find("/UIRoot/NGUICamera/Panel").GetInstanceID();
            scene.AttachComponent(start,-90000,owner);
            single=Blank<NewScreen>();
            var help=Blank<CMainHelpSubScreen>();
            var about=Blank<CMainAboutSubScreen>();
            var name=Blank<CGSNameSubScreen>();
            foreach(var component in new IGameSubScreen[]{single,help,about,name}){
                Field(typeof(IGameSubScreen),"gameScreen").SetValue(component,screen);
                scene.AttachComponent(component,scene.NewId(),owner);
            }
            var group=scene.CreateUiObject("New Game bindings",null,Vector3.zero);
            group.SetActive(false);
            foreach(string key in new[]{"standardPanel","scenarioPanelSTW","outbreakPanel","curePanel"})
                Set(key,scene.CreateUiObject(key,group,Vector3.zero));
            foreach(string key in new[]{"spriteTypeGlow","spriteTypeImage","cureStartButtonText","buttonStartTutorial","textTypeTitle","textTypeDescription","textTypeTitleCure","textTypeDescriptionCure"}){
                var widget=(MonoBehaviour)Activator.CreateInstance(typeof(CMainNewSubScreen).GetField(key,Private|BindingFlags.Public).FieldType);
                scene.AttachComponent(widget,scene.NewId(),scene.CreateUiObject(key,group,Vector3.zero).GetInstanceID());
                Set(key,widget);
            }
            forward=new ButtonBinding(single,"Forward");
            setMode=(Action<IGame.GameType>)Delegate.CreateDelegate(typeof(Action<IGame.GameType>),single,
                typeof(CMainNewSubScreen).GetMethod("SetGameType",Private|BindingFlags.Public));
            validate=(Func<string,int,char,char>)Delegate.CreateDelegate(typeof(Func<string,int,char,char>),name,
                name.GetType().GetMethod("ValidateName",Private|BindingFlags.Public));
            var keys=new[]{"Main_Sub_NewGame","Menu_Sub_Load","Main_Sub_Options","Main_Sub_Stats_Select",
                "Menu_Sub_Speedrun","Menu_Sub_Official","Menu_Sub_Custom","Menu_Sub_Credits","Menu_Sub_Licenses","Main_Sub_HowToPlay"};
            var methods=new[]{"SinglePlayer","Load","Options","Leaderboard",null,null,null,"Credits","Licenses","HowToPlay"};
            buttons=new ButtonBinding[keys.Length];
            for(int i=0;i<keys.Length;i++){
                var surface=Blank<Surface>();Route route=(Route)i;
                surface.Show=()=>{Platform.Status("Original menu CUIManager.SetSubScreen target="+keys[(int)route]);show(route);};
                scene.AttachComponent(surface,scene.NewId(),owner);lookup.Add(keys[i],surface);
                if(methods[i]!=null)buttons[i]=new ButtonBinding(i<4?(IGameSubScreen)start:route==Route.Guide?(IGameSubScreen)help:about,methods[i]);
            }
        }
        public void Press(Route route){EventDelegate.Execute(buttons[(int)route].Events);}
        public void ReturnToTitle(){active.Clear();history.Clear();}
    }
}
