using System;
using System.Collections.Generic;
using UnityEngine;
using static ChocolateCake.PrefabMenu;

namespace ChocolateCake {
    public sealed partial class GameHud {
        public enum MapAction {None,News,Options,Disease,World,Context,Zoom,Pause,Play,Fast,Faster,
            NewsUp,NewsDown,NewsScroll,NewsPanel,Ability}
        sealed class HudHit {
            internal Transform Node;
            internal MapAction Action;
            internal Vector2 Center,Half;
            internal bool Contains(Vector3 point,out float fraction){
                fraction=0;
                if(!Node.gameObject.activeInHierarchy)return false;
                Vector3 p=Node.InverseTransformPoint(point);
                if(Mathf.Abs(p.x-Center.x)>Half.x||Mathf.Abs(p.y-Center.y)>Half.y)return false;
                fraction=Mathf.Clamp01(.5f+(p.y-Center.y)/Mathf.Max(1f,2*Half.y));
                return true;
            }
        }
        // Keep the prefab's collider centres in widget space. A scaled child,
        // shifted panel or a different Cure layout needs no separate touch map.
        void AddTargets(HudView h,Instance group){
            foreach(var info in mapLinks.Values){
                GameObject go;
                if(info.Kind!="Box"||!group.Objects.TryGetValue(info.Owner,out go))continue;
                MapAction action;
                switch(go.name){
                case "Button_Context":case "Button_Context_Box":action=MapAction.Context;break;
                case "Button_World":case "Button_World_Box":action=MapAction.World;break;
                case "Button_Disease":case "Button_Disease_Box":case "Button_Disease_Outbreak":action=MapAction.Disease;break;
                case "Button_News":case "Button_News_Box":action=MapAction.News;break;
                case "Button_Exit":action=MapAction.Options;break;
                case "Toggle_Pause":action=MapAction.Pause;break;
                case "Toggle_Play":action=MapAction.Play;break;
                case "Toggle_FF":action=MapAction.Fast;break;
                case "Toggle_FFF":action=MapAction.Faster;break;
                case "Button_ScrollBar_Down":action=MapAction.NewsDown;break;
                case "Button_ScrollBar_Up":action=MapAction.NewsUp;break;
                case "Background":action=group==h.Zoom?MapAction.Zoom:MapAction.NewsScroll;break;
                case "Frame_NewsExpanded":action=MapAction.NewsPanel;break;
                default:continue;
                }
                h.Targets.Add(new HudHit{Node=go.transform,Action=action,
                    Center=new Vector2(Float(info.Data,0),Float(info.Data,4)),
                    Half=new Vector2(Float(info.Data,8)*.5f,Float(info.Data,12)*.5f)});
            }
        }
        public MapAction MapTouch(int x,int y,out float value){
            value=0;
            var h=activeHud;
            if(h==null||!mapRoot.activeInHierarchy)return MapAction.None;
            var point=root.transform.TransformPoint(new Vector3(x,-y,0));
            foreach(var hit in h.Targets){
                if(!hit.Contains(point,out value))continue;
                if(hit.Action==MapAction.Zoom){
                    var border=h.ZoomTrack.border;
                    float length=h.ZoomTrack.height-border.y-border.w;
                    float travel=length*(1-h.Slider.barSize);
                    float top=border.y-h.ZoomKnob.border.y+h.ZoomKnob.height*.5f;
                    value=Mathf.Clamp01(1-((1-value)*h.ZoomTrack.height-top)/Mathf.Max(travel,1));
                }
                Platform.Status("HUD tap "+hit.Node.name+" "+hit.Action+" "+value.ToString("0.000",System.Globalization.CultureInfo.InvariantCulture));
                return hit.Action;
            }
            return MapAction.None;
        }
        public bool AcceptPopup(int x,int y){
            if(popup==null||!popup.Root.activeInHierarchy)return false;
            UIWidget w;
            if(!popup.Widgets.TryGetValue(87799,out w))return false;
            var p=w.transform.InverseTransformPoint(root.transform.TransformPoint(new Vector3(x,-y,0)));
            var c=w.localCorners;
            return p.x>=c[0].x&&p.x<=c[2].x&&p.y>=c[0].y&&p.y<=c[2].y;
        }
    }
}
