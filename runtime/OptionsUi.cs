using System;
using UnityEngine;

namespace ChocolateCake {
    public sealed partial class GameHud {
        // IDs in logical order Audio, Video, Controls, General, Accessibility.
        static readonly int[][] marks={
            new[]{109037,109474,109039,109038,115913},
            new[]{125295,125285,125281,125283,125293}
        };
        static readonly int[][] fills={
            new[]{109170,109173,109174},new[]{124688,124703,124698}
        };
        static readonly int[][] thumbs={
            new[]{115926,109172,109177},new[]{124689,124700,124699}
        };
        static readonly int[][] amounts={
            new[]{115915,115800,115806},new[]{125235,125236,125225}
        };
        static readonly int[][] captions={
            new[]{115968,110371,115856},new[]{125586,125567,125774}
        };
        static readonly string[] channels={"Master","Music","SFX"};
        readonly UISlider[,] sliders=new UISlider[2,3];
        readonly float[,] sliderWidths=new float[2,3];
        int audioWindow=-1;
        void PrepareAudio(int theme,Instance view){
            var controller=AttachOnly(Bare<CMainOptionsSubScreen>(),view.Root);
            for(int i=0;i<3;i++){
                var fill=view.Widgets[fills[theme][i]];
                var percentage=(UILabel)view.Widgets[amounts[theme][i]];
                var parent=fill.transform.parent;
                var slider=sliders[theme,i]=AttachOnly(new UISlider(),parent.gameObject);
                slider.foreground=fill.transform;
                sliderWidths[theme,i]=fill.width*.5f;
                slider.thumb=view.Widgets[thumbs[theme][i]].transform;
                var control=AttachOnly(Bare<PercentageSlider>(),parent.parent.gameObject);
                Wire(control,"text",percentage);
                Wire(control,"slider",slider);
                Wire(controller,"audio"+channels[i]+"Slider",control);
                var method=typeof(CMainOptionsSubScreen).GetMethod("Change"+channels[i]+"Volume",Fields);
                EventDelegate.Set(slider.onChange,(EventDelegate.Callback)
                    Delegate.CreateDelegate(typeof(EventDelegate.Callback),controller,method));
                // Force the first change even for full volume (the prefab default).
                Wire(slider,"rawValue",-1f);
                view.Fonts[percentage].Request("0123456789%");
                var detector=parent.parent;
                for(int j=0;j<detector.childCount;j++){
                    var child=detector.GetChild(j);
                    if(child.name=="TooltipDetector")child.gameObject.SetActive(false);
                }
            }
        }
        // Keep the Vita mixer at the output boundary.
        // The game computes the effective volumes, including master gain.
        public void SetVolumes(int master,int music,int effects){
            if(CSoundManager.instance==null)CSoundManager.instance=AttachOnly(new CSoundManager(),root);
            var mixer=CSoundManager.instance;
            mixer.SetVolumeMaster(master*.01f);
            mixer.SetVolumeMusic(music*.01f);
            mixer.SetVolumeSFX(effects*.01f);
            Platform.Volume(Mathf.RoundToInt(mixer.MusicVolume*100),Mathf.RoundToInt(mixer.SFXVolume*100));
        }
        public void OptionsWindow(bool cure,int tab,int selected,int master,int music,int effects){
            int theme=cure?1:0;
            wantedWindow=4+theme*2;
            var panel=WindowView(wantedWindow);
            for(int i=0;i<5;i++)panel.Widgets[marks[theme][i]].gameObject.SetActive(tab==i);
            // This English build only exposes text size on the PC language tab.
            var access=(UILabel)panel.Widgets[cure?124609:115728];
            if(access.text!="Accessibility"){
                access.text="Accessibility";
                panel.Refresh(access);
            }
            if(tab!=0)return;
            audioWindow=wantedWindow+1;
            var view=WindowView(audioWindow);
            if(sliders[theme,0]==null)PrepareAudio(theme,view);
            for(int i=0;i<3;i++){
                int level=i==0?master:i==1?music:effects;
                var slider=sliders[theme,i];
                if(Math.Abs(slider.value-level*.01f)>.0001f){
                    slider.value=level/100f;
                    var percent=(UILabel)view.Widgets[amounts[theme][i]];
                    view.Refresh(percent);
                    Platform.Status("Original audio "+channels[i]+" "+percent.text+" thumb="+slider.thumb.localPosition.x);
                }
                view.Widgets[captions[theme][i]].color=selected==i?new Color32(255,215,132,255):new Color32(255,255,255,255);
            }
        }
        public int OptionsHit(bool cure,int x,int y,out int value){
            int theme=cure?1:0;
            var panel=WindowView(4+theme*2);
            value=-1;
            var back=Centre(panel,panel.Objects[cure?33917:26711].transform);
            if(Math.Abs(back.x-x)<=70&&Math.Abs(back.y-y)<=14)return -2;
            float best=float.MaxValue;
            int tab=-1;
            for(int i=0;i<5;i++){
                var mark=panel.Widgets[marks[theme][i]];
                var p=Centre(panel,mark.transform);
                float dx=Math.Abs(x-p.x);
                if(dx<=mark.width*.25f && Math.Abs(y-p.y)<=mark.height*.25f && dx<best){best=dx;tab=i;}
            }
            if(tab>=0||audioWindow<0)return tab;
            var view=windowViews[audioWindow];
            for(int i=0;i<3;i++){
                var slider=sliders[theme,i];
                var p=Centre(view,slider.foreground.parent);
                float w=sliderWidths[theme,i];
                if(x>=p.x-15&&x<=p.x+w+15&&Math.Abs(y-p.y)<=13){
                    value=Mathf.RoundToInt(Mathf.Clamp01((x-p.x)/w)*100);
                    return i;
                }
            }
            return -1;
        }
    }
}
