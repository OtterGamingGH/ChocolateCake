using System;
using System.IO;
using System.Linq;
using UnityEngine;

namespace ChocolateCake {
    public sealed partial class GameHud {
        const int AchievementTemplate=1032;
        const string AwardThumb="MP_Scrollbar_Thumb";
        struct AwardRow {
            internal Instance View;
            internal CAchievementObject Controller;
            internal UIAtlas Art;
            internal Scene.UiPixels Pixels;
            internal int AwardIndex;
            internal EAchievement Award;
        }
        Instance awardWindow;
        UIScrollBar awardBar;
        Vector3 awardClip;
        AwardRow[] awardRows;
        int previousAwardFilter=-1,previousAwardStart=-1;
        EAchievement[] previousAwards;
        bool triedAwardRows;
        int[] awardLinks;
        Vector3 archiveClip;
        UIAtlas awardAtlas;
        GameObject AwardObject(int index){return awardWindow.Objects[awardLinks[index]];}

        public bool OriginalAwardsAvailable(){
            if(triedAwardRows)return awardLinks!=null;
            triedAwardRows=true;
            OpenUi();
            var mount=(assets.StartsWith("/ux0:",StringComparison.Ordinal)?"/":"")+"app0:/";
            foreach(string path in new[]{mount+"frontend/achievements.bin",mount+"sce_sys/frontend/achievements.bin"}){
                if(!File.Exists(path))continue;
                try{
                    using(var s=File.OpenRead(path))
                    using(var r=new BinaryReader(s)){
                        if(s.Length>16384||r.ReadUInt32()!=0x31574143)
                            throw new InvalidDataException("achievement companion format");
                        var links=new int[12];
                        for(int i=0;i<links.Length;i++)links[i]=r.ReadInt32();
                        var window=templates[24+(int)Front.Achievements];
                        for(int i=0;i<links.Length;i++){
                            int id=links[i];
                            bool widget=i==5||i==6||i>=10;
                            if(!window.Nodes.Any(n=>widget?n.Widget==id&&!n.Label:n.Id==id))
                                throw new InvalidDataException("achievement window links");
                        }
                        var clip=Vec(r);
                        if(float.IsNaN(clip.x)||Math.Abs(clip.x)>1024||!(clip.y>128&&clip.y<=2048)||!(clip.z>=0&&clip.z<=32))
                            throw new InvalidDataException("achievement clip rectangle");
                        int w=r.ReadInt32(),h=r.ReadInt32();
                        if(w!=8||h!=8)throw new InvalidDataException("achievement crop dimensions");
                        var thumb=new UISpriteData{name=AwardThumb,width=w,height=h,
                            borderLeft=r.ReadInt32(),borderRight=r.ReadInt32(),borderTop=r.ReadInt32(),borderBottom=r.ReadInt32(),
                            paddingLeft=r.ReadInt32(),paddingRight=r.ReadInt32(),paddingTop=r.ReadInt32(),paddingBottom=r.ReadInt32()};
                        var pixels=r.ReadBytes(w*h*4);
                        var row=new Tree{Links=new int[4]};
                        for(int i=0;i<row.Links.Length;i++)row.Links[i]=r.ReadInt32();
                        ReadNodes(r,row,false,16);
                        if(s.Position!=s.Length||pixels.Length!=w*h*4||row.Nodes.Length==0||
                           !row.Nodes.Any(n=>n.Widget==row.Links[0]&&!n.Label)||
                           !row.Nodes.Any(n=>n.Widget==row.Links[1]&&n.Label)||
                           !row.Nodes.Any(n=>n.Widget==row.Links[2]&&n.Label)||
                           !row.Nodes.Any(n=>n.Id==row.Links[3]))
                            throw new InvalidDataException("achievement row links");
                        awardAtlas=new UIAtlas();
                        scene.AttachComponent(awardAtlas,scene.NewId(),root.GetInstanceID());
                        awardAtlas.spriteMaterial=scene.UiMaterial(w,h,pixels);
                        awardAtlas.spriteList.Add(thumb);
                        templates.Add(AchievementTemplate,row);
                        archiveClip=clip;
                        awardLinks=links;
                    }
                    Platform.Status("NGUI app-local original achievement companion ready");
                    return true;
                }catch(IOException e){Platform.Status("NGUI achievement companion: "+e.Message);}
                 catch(InvalidDataException e){Platform.Status("NGUI achievement companion: "+e.Message);}
            }
            Platform.Status("NGUI original achievement companion unavailable");
            return false;
        }

        void BindAchievements(Instance window) {
            awardWindow=window;
            var links=awardLinks;
            var clipOrigin=Centre(window,AwardObject(7).transform);
            awardClip=new Vector3(-clipOrigin.y+archiveClip.x*.5f,archiveClip.y*.25f,archiveClip.z*.5f);
            var view=Instantiate(AchievementTemplate,AwardObject(3),Vector3.zero,2,awardAtlas);
            var first=BindAwardRow(view);
            // UITable advances by the widest/tallest bounds in each row.
            // Here its one column has zero padding on the pinned original.
            int visible=Mathf.CeilToInt(awardClip.y*4/AwardHeight(first));
            awardRows=new AwardRow[visible];
            awardRows[0]=first;
            // The complete tab can be empty in a new profile. Grow the
            // pool only when the visible rows actually use those entries.
            awardBar=AttachOnly(new UIScrollBar(),AwardObject(4));
            awardBar.direction=UIScrollBar.Direction.Vertical;
            awardBar.background=(UISprite)window.Widgets[links[5]];
            awardBar.foreground=(UISprite)window.Widgets[links[6]];
        }
        AwardRow BindAwardRow(Instance view){
            var links=templates[AchievementTemplate].Links;
            var controller=AttachOnly(new CAchievementObject(),view.Root);
            Wire(controller,"icon",view.Widgets[links[0]]);
            Wire(controller,"title",view.Widgets[links[1]]);
            Wire(controller,"description",view.Widgets[links[2]]);
            Wire(controller,"highlight",view.Objects[links[3]]);
            Wire(controller,"lockedSprite",((UISprite)view.Widgets[links[0]]).spriteName);
            foreach(var w in view.Widgets.Values)renderer.ClipWidget(w,awardClip,awardWindow.Root);
            return new AwardRow{View=view,Controller=controller,AwardIndex=-1};
        }
        int AwardHeight(AwardRow row) {
            return row.View.Widgets[133205].height;
        }
        public int AwardScrollLimit(int total){
            var window=WindowView((int)Front.Achievements);
            if(!OriginalAwardsAvailable())return 0;
            if(awardWindow==null)BindAchievements(window);
            return Math.Max(0,total-awardRows.Length+1);
        }
        bool BindAwardIcon(ref AwardRow row,EAchievement id,UISprite icon){
            // The console catalog supplements some absent PC tiles. Existing
            // local artwork stays available, except the PC Fully Evolved tile
            // is kept separately from the native system platinum artwork.
            string name=id.ToString();
            string key=id==EAchievement.A_Fully_Evolved?"PACK1_COMPLETE":name;
            int index;
            if(!icons.TryGetValue(key,out index))return false;
            if(row.Art==null){
                row.Art=new UIAtlas();
                scene.AttachComponent(row.Art,scene.NewId(),row.View.Root.GetInstanceID());
                row.Art.spriteMaterial=scene.UiMaterial(64,64,new byte[64*64*4]);
                row.Art.spriteList.Add(new UISpriteData{width=64,height=64,name=name});
                row.Pixels=scene.UiTexture(scene.UiMaterialTexture(row.Art.spriteMaterial));
            }
            using(var f=File.OpenRead(Path.Combine(assets,"icons.rgba"))){
                f.Position=index*16384L;
                if(f.Read(row.Pixels.Pixels,0,16384)!=16384)throw new EndOfStreamException("Achievement icon");
            }
            row.Pixels.Revision++;
            row.Art.spriteList[0].name=name;
            icon.atlas=row.Art;
            icon.spriteName=name;
            return true;
        }
        public bool AchievementsWindow(EAchievement[] awards,int filter,int start){
            var window=PanelView(Front.Achievements);
            if(!OriginalAwardsAvailable())return false;
            if(awardWindow==null)BindAchievements(window);
            if(previousAwardFilter==filter&&previousAwardStart==start&&ReferenceEquals(previousAwards,awards))return true;
            previousAwardFilter=filter;previousAwardStart=start;previousAwards=awards;
            var links=awardLinks;
            window.Widgets[links[10]].gameObject.SetActive(filter==0);
            window.Widgets[links[11]].gameObject.SetActive(filter==1);
            int visible=0;
            for(int i=0;i<awardRows.Length;i++){
                int index=start+i;
                var row=awardRows[i];
                if(index>=awards.Length){
                    if(row.View!=null)row.View.Root.SetActive(false);
                    continue;
                }
                if(row.View==null)awardRows[i]=row=BindAwardRow(Instantiate(AchievementTemplate,AwardObject(3),Vector3.zero,2,awardAtlas));
                row.View.Root.SetActive(true);
                row.View.Root.transform.localPosition=new Vector3(0,-i*AwardHeight(row),0);
                if(row.AwardIndex!=index||row.Award!=awards[index]){
                    row.AwardIndex=index;row.Award=awards[index];
                    var fields=templates[AchievementTemplate].Links;
                    var icon=(UISprite)row.View.Widgets[fields[0]];
                    bool earned=filter==0&&BindAwardIcon(ref row,row.Award,icon);
                    if(!earned)WindowSprite(icon,"Locked_Icon");
                    row.Controller.Setup(row.Award,earned);
                    row.View.Refresh((UILabel)row.View.Widgets[fields[1]]);
                    row.View.Refresh((UILabel)row.View.Widgets[fields[2]]);
                    row.View.Objects[fields[3]].SetActive((index&1)!=0);
                    awardRows[i]=row;
                }
                visible++;
            }
            int end=AwardScrollLimit(awards.Length);
            awardBar.barSize=awards.Length==0?1:Mathf.Min(1,awardClip.y*4/(awards.Length*AwardHeight(awardRows[0])));
            awardBar.value=end==0?0:(float)start/end;
            awardBar.ForceUpdate();
            Platform.Status("NGUI original achievements filter="+filter+" start="+start+
                " visible="+visible+" total="+awards.Length+" pool="+awardRows.Length);
            return true;
        }

        public enum AchievementAction { None,Complete,Incomplete,Back,Up,Down,Scroll }
        static bool AwardHit(Instance view,UIWidget widget,int x,int y){
            var p=Centre(view,widget.transform);
            var pivot=widget.pivotOffset;
            return x>=p.x-pivot.x*widget.width*.5f && x<=p.x+(1-pivot.x)*widget.width*.5f &&
                y>=p.y-(1-pivot.y)*widget.height*.5f && y<=p.y+pivot.y*widget.height*.5f;
        }
        static readonly int[] AwardButtons={110469,127540,115646,104071,126213};
        public AchievementAction AchievementsHit(int x,int y,out float fraction){
            fraction=0;
            if(awardWindow==null)return AchievementAction.None;
            var v=awardWindow;
            for(int i=0;i<AwardButtons.Length;i++)
                if(AwardHit(v,v.Widgets[AwardButtons[i]],x,y))return (AchievementAction)(i+1);
            var track=awardBar.background;
            if(AwardHit(v,track,x,y)){
                var p=Centre(v,track.transform);
                fraction=Mathf.Clamp01((y-p.y)/(track.height*.5f));
                return AchievementAction.Scroll;
            }
            return AchievementAction.None;
        }
    }
}
