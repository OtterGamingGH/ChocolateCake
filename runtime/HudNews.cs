using System;
using System.Collections.Generic;
using UnityEngine;
using static ChocolateCake.PrefabMenu;

namespace ChocolateCake {
    public sealed partial class GameHud {
        // The serialized NewsHistory has separate date and headline templates.
        // Recycle visible rows instead of instantiating the whole news archive.
        const int VisibleNewsRows=12;
        sealed class FeedRow {
            public Instance View;
            public NewsDateObject Date;
            public NewsHistoryObject Story;
        }
        sealed class NewsFeed {
            public GameObject Panel,Parent,Expand,Collapse;
            public UIScrollBar Scroll;
            public readonly List<FeedRow> Dates=new List<FeedRow>(),Stories=new List<FeedRow>();
        }
        NewsFeed BindFeed(HudView h){
            var v=h.News;bool c=h.Cure;
            var feed=new NewsFeed{Panel=v.Objects[c?35319:15128],Parent=v.Objects[c?35278:12776],
                Expand=v.Objects[c?35283:12778],Collapse=v.Objects[c?35277:12777]};
            foreach(var info in mapLinks.Values){
                if(info.Kind!="UIScrollBar"||!v.Objects.ContainsKey(info.Owner))continue;
                var s=feed.Scroll=AttachOnly(new UIScrollBar(),v.Objects[info.Owner]);
                s.direction=(UIScrollBar.Direction)info.Link(60);
                s.background=(UISprite)v.Widgets[info.Link(40)];
                s.foreground=(UISprite)v.Widgets[info.Link(52)];
                s.foregroundFixedSize=info.Data[76]!=0;s.inverted=info.Data[64]!=0;
                break;
            }
            feed.Panel.SetActive(false);
            return feed;
        }
        public int NewsLimit(ClassicSession session){
            return Math.Max(0,session.Bulletin.Count+session.NewsDates-VisibleNewsRows);
        }
        FeedRow FeedItem(NewsFeed feed,int index,bool heading,int row){
            var pool=heading?feed.Dates:feed.Stories;
            if(index==pool.Count){
                var v=Instantiate(MapKey+(heading?2794:2781),feed.Parent,Vector3.zero,55);
                var item=new FeedRow{View=v};
                if(heading)item.Date=AttachOnly(new NewsDateObject{dateText=(UILabel)v.Widgets[85584]},v.Root);
                else item.Story=AttachOnly(new NewsHistoryObject{
                    newsText=(UILabel)v.Widgets[85327],newsSprite=(UISprite)v.Widgets[85227]},v.Root);
                pool.Add(item);
            }
            var result=pool[index];
            result.View.Root.transform.localPosition=new Vector3(0,-34*row,0);
            result.View.Root.SetActive(true);
            return result;
        }
        void ShowFeed(HudView h,ClassicSession game,int offset){
            var f=h.Feed;bool open=offset>=0;
            if(open!=f.Panel.activeSelf){
                f.Panel.SetActive(open);f.Expand.SetActive(!open);f.Collapse.SetActive(open);
            }
            if(!open)return;
            int dates=0,stories=0,pos=-offset;
            string prev=null;
            for(int i=game.Bulletin.Count-1;i>=0 && pos<VisibleNewsRows;i--){
                var e=game.Bulletin[i];
                if(e.Date!=prev){
                    prev=e.Date;
                    if(pos>=0){
                        var r=FeedItem(f,dates++,true,pos);
                        r.Date.SetData(e.Date);r.View.Refresh(r.Date.dateText);
                    }
                    if(++pos==VisibleNewsRows)break;
                }
                if(pos>=0){
                    var r=FeedItem(f,stories++,false,pos);
                    if(e.Item!=null)r.Story.News=e.Item;
                    else{
                        r.Story.newsSprite.spriteName="News_Bar_Normal";
                        r.Story.newsText.text=e.Title;
                    }
                    r.View.Refresh(r.Story.newsText);
                }
                pos++;
            }
            for(int i=dates;i<f.Dates.Count;i++)f.Dates[i].View.Root.SetActive(false);
            for(int i=stories;i<f.Stories.Count;i++)f.Stories[i].View.Root.SetActive(false);
            int end=NewsLimit(game);
            if(f.Scroll!=null){
                f.Scroll.barSize=VisibleNewsRows/(float)(VisibleNewsRows+end);
                f.Scroll.value=end==0?0:offset/(float)end;
                f.Scroll.ForceUpdate();
            }
            Platform.Status("NGUI NewsHistory dates="+dates+" stories="+stories+" offset="+offset);
        }
    }
}
