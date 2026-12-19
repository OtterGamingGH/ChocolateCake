using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.Serialization;
using UnityEngine;

namespace ChocolateCake {
    public sealed partial class GameHud {
        const BindingFlags Fields=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
        static T Bare<T>(){return (T)FormatterServices.GetUninitializedObject(typeof(T));}
        static void Wire(object host,string name,object value){
            host.GetType().GetField(name,Fields).SetValue(host,value);
        }
        T AttachOnly<T>(T component,GameObject go) where T:Component {
            scene.AttachComponent(component,scene.NewId(),go.GetInstanceID());
            return component;
        }
        readonly Instance[] windowViews=new Instance[34];
        readonly GameObject[] windowParents=new GameObject[34];
        int wantedWindow=-1;
        Instance WindowView(int index){
            if(windowViews[index]!=null)return windowViews[index];
            OpenUi();
            var canvas=windowParents[index]=Canvas(templates[24+index].Nodes[0].Name,new Vector3(480,-272,0));
            return windowViews[index]=Instantiate(24+index,canvas,Vector3.zero);
        }
        void SyncWindows(){
            for(int i=0;i<windowParents.Length;i++)
                if(windowParents[i]!=null)windowParents[i].SetActive(i==wantedWindow||i==audioWindow);
        }
        // These windows use centre-pivot widgets on unscaled parent rows.
        // Match their actual hierarchy on the 960 x 544 framebuffer.
        static Vector3 Centre(Instance view,Transform node){
            Vector3 p=Vector3.zero;
            while(node!=null){
                p+=node.localPosition;
                if(node==view.Root.transform)break;
                node=node.parent;
            }
            return new Vector3(480f+p.x*.5f,272f-p.y*.5f,0f);
        }
        static readonly int[][] rowIds={
            new[]{94453,88161,86629,97151,94419,90081,94449},
            new[]{125382,125839,125877,124723,125353,125850,125368},
            new[]{86253,85480},new[]{132786,132801}
        };
        public int PauseHit(bool cure,bool confirm,int x,int y){
            int index=(cure?1:0)+(confirm?2:0);
            var view=WindowView(index);
            var ids=rowIds[index];
            for(int i=0;i<ids.Length;i++){
                var button=view.Widgets[ids[i]];
                if(!button.gameObject.activeInHierarchy)continue;
                var point=Centre(view,button.transform);
                if(Math.Abs(point.x-x)<=button.width*.25f && Math.Abs(point.y-y)<=button.height*.25f)return i;
            }
            return -1;
        }
        void WindowSprite(UISprite sprite,string name){
            if(sprite.spriteName==name)return;
            sprite.atlas=windows.GetSprite(name)!=null?windows:extras.GetSprite(name)!=null?extras:sheet;
            sprite.spriteName=name;
        }
        public void PauseWindow(bool cure,bool confirm,int choice){
            int index=wantedWindow=(cure?1:0)+(confirm?2:0);
            var view=WindowView(index);
            var ids=rowIds[index];
            if(!confirm){
                var title=(UILabel)view.Widgets[cure?125372:94441];
                view.Widgets[cure?125370:94445].width=Math.Min(330,title.width+30);
            }
            for(int i=0;i<ids.Length;i++){
                if(cure&&i==5)continue;
                string name=i==choice?"Button_Main_Large_Hover":"Button_Main_Large_Normal";
                WindowSprite((UISprite)view.Widgets[ids[i]],cure?name+"_Cure":name);
            }
        }

        // CPauseMainSubScreen selects the prompt based on save history.
        // Run its real ShowLocalised/SetupLocalised path. The native session
        // still owns save I/O, restarting the simulation and returning home.
        readonly CConfirmOverlay[] prompts=new CConfirmOverlay[2];
        CPauseMainSubScreen pauseController;
        CPauseSaveSubScreen saveController;
        CMainLoadSubScreen loadController;
        public enum Prompt { Restart, Quit, Exit, Overwrite, Load }
        public void RequestConfirm(bool cure,Prompt prompt,bool saved=false,TitleRoutes titleRoutes=null){
            int index=cure?1:0;
            var view=WindowView(2+index);
            var ui=CUIManager.instance;
            if(pauseController==null){
                pauseController=AttachOnly(Bare<CPauseMainSubScreen>(),root);
                saveController=AttachOnly(Bare<CPauseSaveSubScreen>(),root);
                Wire(pauseController,"saveSubscreen",saveController);
                loadController=AttachOnly(Bare<CMainLoadSubScreen>(),root);
            }
            var overlay=prompts[index];
            if(overlay==null){
                // Keep the overlay's UIPanel separate from the shared draw panel.
                var owner=scene.CreateUiObject("Confirm panel",null,Vector3.zero);
                AttachOnly(new UIPanel(),owner);
                overlay=prompts[index]=AttachOnly(Bare<CConfirmOverlay>(),owner);
                Wire(overlay,"msgTitle",view.Widgets[cure?132814:85963]);
                Wire(overlay,"msgText",view.Widgets[cure?132811:85808]);
                Wire(overlay,"buttonAText",view.Widgets[cure?132792:86324]);
                Wire(overlay,"buttonBText",view.Widgets[cure?132791:86290]);
                Wire(overlay,"buttonA",AttachOnly(Bare<UIButton>(),view.Objects[cure?39826:3355]));
                Wire(overlay,"buttonB",AttachOnly(Bare<UIButton>(),view.Objects[cure?39820:3230]));
            }
            var list=typeof(CUIManager).GetField("mlCurrentOverlays",Fields);
            var current=(List<CGameOverlay>)list.GetValue(ui);
            if(current==null)list.SetValue(ui,current=new List<CGameOverlay>());
            Wire(ui,cure?"redConfirmOverlayCure":"redConfirmOverlay",overlay);
            Wire(saveController,"isGameSavedDuringThisPlaythrough",saved);
            object source=pauseController;
            string method=prompt.ToString();
            if(prompt==Prompt.Exit){
                source=titleRoutes.start;method="Quit";
            }else if(prompt==Prompt.Load||prompt==Prompt.Overwrite){
                source=prompt==Prompt.Load?(object)loadController:saveController;
                method="OnClickConfirm";
                // The port's save picker enters this path only for an occupied
                // slot. The original controller tests the metadata for null.
                var baseType=typeof(CLoadSaveSubScreen);
                baseType.GetField(cure?"mpConfirmCure":"mpConfirm",Fields).SetValue(source,overlay);
                var selection=baseType.GetField("selectedSave",Fields);
                if(selection.GetValue(source)==null)
                    selection.SetValue(source,FormatterServices.GetUninitializedObject(selection.FieldType));
            }
            try {
                source.GetType().GetMethod(method,Fields).Invoke(source,null);
                if(!current.Contains(overlay))throw new InvalidOperationException("Confirm panel not selected");
                var title=(UILabel)view.Widgets[cure?132814:85963];
                title.text=title.text.ToUpperInvariant();
                var body=(UILabel)view.Widgets[cure?132811:85808];
                body.overflowMethod=UILabel.Overflow.ShrinkContent;
                body.height=104;body.maxLineCount=4;
                foreach(var label in view.Fonts.Keys)view.Refresh(label);
                view.Widgets[cure?132785:86217].width=Math.Min(800,title.width+30);
                Platform.Status("Original "+source.GetType().Name+"."+method+" saved="+saved+" title="+title.text);
            }finally{
                current.Remove(overlay);
                overlay.SetActive(false);
            }
        }
    }
}
