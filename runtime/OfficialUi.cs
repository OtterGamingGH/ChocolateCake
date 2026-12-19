using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using ICSharpCode.SharpZipLib.GZip;
using UnityEngine;

namespace ChocolateCake {
    public sealed partial class GameHud {
        const int OfficialRowKey=1060,OfficialDetailsKey=1061,OfficialProgressKey=1062,OfficialTableKey=1063;
        const int OfficialIconSide=184,OfficialIconBytes=OfficialIconSide*OfficialIconSide*4;
        sealed class ScenarioArt {
            internal string Name;
            internal int Date,Length;
            internal long Start;
            internal int[] Edges;
        }
        sealed class OfficialRow {
            internal Instance View;
            internal UIAtlas Art;
            internal Scene.UiPixels Pixels;
            internal int Index=-1,Rating=-1;
        }
        readonly Dictionary<string,ScenarioArt> officialArt=new Dictionary<string,ScenarioArt>(StringComparer.Ordinal);
        bool triedOfficial;
        string officialArchive;
        UIAtlas officialStyle;
        int[] officialRowLinks,officialFields,officialControls;
        Vector3 officialClip,officialBodyClip;
        float officialPadding;
        Instance officialWindow,officialDetails,officialProgress,officialTable;
        OfficialRow[] officialRows,officialVisibleRows;
        int officialStart=-1,officialFocus=-1,officialTotal;
        float officialTextScroll;
        float officialRowPitch,officialRowStart;
        float officialBodyStart;
        bool officialPlay,officialBodyHasScroll;
        int officialFillWidth,officialPortraitLoads;
        static readonly string[] officialMedals={"Rating_Empty","Rating_Copper","Rating_Silver"};
        static int[] OfficialLinks(BinaryReader r,int length){
            var links=new int[length];
            for(int i=0;i<links.Length;i++)links[i]=r.ReadInt32();
            return links;
        }
        static bool ScenarioKey(string value){
            return value.Length>0&&value.Length<=60&&value.All(c=>(c>='a'&&c<='z')||(c>='0'&&c<='9')||c=='_');
        }
        public bool OriginalOfficialAvailable(){
            if(triedOfficial)return officialArchive!=null;
            triedOfficial=true;OpenUi();
            var app=(assets.StartsWith("/ux0:",StringComparison.Ordinal)?"/":"")+"app0:/";
            foreach(string path in new[]{app+"frontend/official-scenarios.bin",Path.Combine(assets,"official-scenarios.bin"),app+"sce_sys/frontend/official-scenarios.bin"}){
                if(!File.Exists(path))continue;
                try{
                    using(var s=File.OpenRead(path))
                    using(var r=new BinaryReader(s)){
                        if(s.Length>5000000||r.ReadUInt32()!=0x31534f43)throw new InvalidDataException("official scenario companion format");
                        officialRowLinks=OfficialLinks(r,8);officialFields=OfficialLinks(r,11);
                        officialClip=Vec(r);officialBodyClip=Vec(r);officialPadding=r.ReadSingle();
                        if(!(officialPadding>=0&&officialPadding<=24) || !(officialClip.y>=200&&officialClip.y<1000) ||
                           !(officialBodyClip.y>=100&&officialBodyClip.y<1000))
                            throw new InvalidDataException("official scenario table/description clip");
                        officialControls=OfficialLinks(r,3);
                        officialStyle=ReadSheet(r,maxSprites:32);
                        var style=new Tree[4];
                        for(int i=0;i<style.Length;i++){style[i]=new Tree();ReadNodes(r,style[i],false,96);}
                        int count=r.ReadInt32();
                        if(count<1||count>128)throw new InvalidDataException("official scenario art count");
                        for(int i=0;i<count;i++){
                            var id=Encoding.UTF8.GetString(Bytes(r));
                            var name=Encoding.UTF8.GetString(Bytes(r));
                            var item=new ScenarioArt{Name=name,Date=r.ReadInt32(),Edges=OfficialLinks(r,8),Length=r.ReadInt32(),Start=s.Position};
                            if(!ScenarioKey(id)||!ScenarioKey(name)||item.Length<20||item.Length>OfficialIconBytes+4096||item.Length>s.Length-s.Position||
                               officialArt.ContainsKey(id))throw new InvalidDataException("official scenario art span");
                            officialArt.Add(id,item);s.Position+=item.Length;
                        }
                        if(s.Position!=s.Length)throw new InvalidDataException("official scenario companion trailing data");
                        for(int i=0;i<style.Length;i++)templates.Add(OfficialRowKey+i,style[i]);
                    }
                    officialArchive=path;
                    Platform.Status("NGUI original Official Scenarios prefab ready");
                    return true;
                }catch(IOException e){Platform.Status("NGUI original Official Scenarios: "+e.Message);}
                 catch(InvalidDataException e){Platform.Status("NGUI original Official Scenarios: "+e.Message);}
                officialArt.Clear();
            }
            return false;
        }
        public int OfficialCreatedOrder(string id){
            ScenarioArt item;
            return officialArt.TryGetValue(id,out item)?item.Date:0;
        }
        OfficialRow MakeOfficialRow(int slot){
            var view=Instantiate(OfficialRowKey,officialTable.Objects[officialFields[5]],Vector3.zero,0,officialStyle);
            var clipOrigin=Centre(officialWindow,officialTable.Objects[officialFields[6]].transform);
            var clip=new Vector3(-clipOrigin.y+officialClip.x*.5f,officialClip.y*.25f,officialClip.z*.5f);
            foreach(var widget in view.Widgets.Values)renderer.ClipWidget(widget,clip,officialWindow.Root);
            var face=view.Widgets[85360];
            officialRowPitch=face.height+2*officialPadding;
            // UIDraggablePanel/UITable restack from the clip's top, not
            // the template's parked editor position underneath the table.
            float faceTop=Centre(officialWindow,face.transform).y-(1-face.pivotOffset.y)*face.height*.5f;
            float listTop=-clip.x-clip.y+officialPadding*.5f;
            officialRowStart=view.Root.transform.localPosition.y+2*(faceTop-listTop);
            return new OfficialRow{View=view};
        }
        void BindOfficial(){
            officialWindow=WindowView((int)Front.Official);
            officialDetails=Instantiate(OfficialDetailsKey,officialWindow.Root,Vector3.zero,0,officialStyle);
            officialProgress=Instantiate(OfficialProgressKey,officialWindow.Root,Vector3.zero,0,officialStyle);
            officialTable=Instantiate(OfficialTableKey,officialWindow.Root,Vector3.zero,0,officialStyle);
            officialFillWidth=officialProgress.Widgets[officialControls[2]].width;
            officialDetails.Objects[officialFields[4]].SetActive(false); // External Learn More is offline.
            var label=(UILabel)officialDetails.Widgets[officialFields[1]];
            officialBodyStart=label.transform.localPosition.y;
            label.maxLineCount=0;label.height=2400;
            label.overflowMethod=UILabel.Overflow.ResizeHeight;
            var clipOrigin=Centre(officialWindow,officialDetails.Objects[officialFields[7]].transform);
            var clip=new Vector3(-clipOrigin.y+officialBodyClip.x*.5f,officialBodyClip.y*.25f,officialBodyClip.z*.5f);
            renderer.ClipWidget(label,clip,officialWindow.Root);
            var first=MakeOfficialRow(0);
            int cap=Mathf.Clamp(Mathf.CeilToInt(officialClip.y/officialRowPitch),1,7);
            officialRows=new OfficialRow[cap];officialRows[0]=first;officialVisibleRows=new OfficialRow[cap];
            Platform.Status("NGUI official row pool="+cap+" view="+officialClip.y+" row="+officialRowPitch);
        }
        bool BindOfficialImage(string id,OfficialRow row,UISprite sprite){
            ScenarioArt item;
            if(!officialArt.TryGetValue(id,out item)){sprite.gameObject.SetActive(false);return false;}
            if(row.Art==null){
                row.Art=new UIAtlas();
                scene.AttachComponent(row.Art,scene.NewId(),row.View.Root.GetInstanceID());
                row.Art.spriteMaterial=scene.UiMaterial(OfficialIconSide,OfficialIconSide,new byte[OfficialIconBytes],"Unlit/Premultiplied Colored");
                Wire(row.Art,"mPMA",-1);
                row.Art.spriteList.Add(new UISpriteData{width=OfficialIconSide,height=OfficialIconSide,name="OriginalScenario"});
                row.Pixels=scene.UiTexture(scene.UiMaterialTexture(row.Art.spriteMaterial));
            }
            using(var f=File.OpenRead(officialArchive)){
                f.Position=item.Start;
                using(var r=new BinaryReader(f)){
                    byte[] compressed=r.ReadBytes(item.Length);
                    if(compressed.Length!=item.Length)throw new EndOfStreamException("official scenario portrait");
                    using(var z=new GZipInputStream(new MemoryStream(compressed))){
                        int at=0;
                        while(at<OfficialIconBytes){
                            int n=z.Read(row.Pixels.Pixels,at,OfficialIconBytes-at);
                            if(n<=0)throw new EndOfStreamException("official scenario portrait pixels");
                            at+=n;
                        }
                        if(z.ReadByte()!=-1)throw new InvalidDataException("official scenario portrait length");
                    }
                }
            }
            row.Pixels.Revision++;officialPortraitLoads++;
            var region=row.Art.spriteList[0];
            region.borderLeft=item.Edges[0];region.borderRight=item.Edges[1];region.borderTop=item.Edges[2];region.borderBottom=item.Edges[3];
            region.paddingLeft=item.Edges[4];region.paddingRight=item.Edges[5];region.paddingTop=item.Edges[6];region.paddingBottom=item.Edges[7];
            sprite.atlas=row.Art;sprite.spriteName=region.name;sprite.gameObject.SetActive(true);sprite.MarkAsChanged();
            return true;
        }
        public void EnterOfficialScenarios(){
            officialFocus=officialStart=-1;
        }
        public bool OfficialScenariosWindow(string[][] catalog,int focus,int[] recorded){
            if(!OriginalOfficialAvailable())return false;
            PanelView(Front.Official);
            if(officialWindow==null)BindOfficial();
            if(catalog.Length==0)return true;
            officialTotal=catalog.Length;
            int first=Math.Max(0,Math.Min(focus-officialRows.Length/2,catalog.Length-officialRows.Length));
            var selected=catalog[focus];
            for(int i=0;i<officialRows.Length;i++){
                int at=first+i;
                officialVisibleRows[i]=null;
                if(at>=catalog.Length)continue;
                OfficialRow row=null;
                for(int j=0;j<officialRows.Length;j++){
                    var candidate=officialRows[j];
                    if(candidate!=null&&candidate.Index==at){row=candidate;break;}
                }
                if(row==null)for(int j=0;j<officialRows.Length;j++){
                    var candidate=officialRows[j];
                    if(candidate==null||candidate.Index<first||candidate.Index>=first+officialRows.Length){
                        if(candidate==null)officialRows[j]=candidate=MakeOfficialRow(j);
                        row=candidate;break;
                    }
                }
                officialVisibleRows[i]=row;
                row.View.Root.SetActive(true);
                var position=row.View.Root.transform.localPosition;
                row.View.Root.transform.localPosition=new Vector3(position.x,officialRowStart-i*officialRowPitch,position.z);
                row.View.Objects[3362].SetActive(at==focus);
                if(row.Index!=at){
                    row.Index=at;
                    var scenario=catalog[at];
                    // The verified local catalog is already playable in the port.
                    // Don't infer Steam progression or ownership from a display icon.
                    row.View.Objects[officialRowLinks[5]].SetActive(false);
                    row.View.Objects[officialRowLinks[6]].SetActive(true);
                    ((UILabel)row.View.Widgets[officialRowLinks[7]]).gameObject.SetActive(false);
                    SetLabel(row.View,officialRowLinks[3],scenario[1]);
                    BindOfficialImage(scenario[0],row,(UISprite)row.View.Widgets[officialRowLinks[4]]);
                }
                if(row.Rating!=recorded[at]){
                    row.Rating=recorded[at];
                    for(int j=0;j<3;j++)
                        ((UISprite)row.View.Widgets[officialRowLinks[j]]).spriteName=officialMedals[row.Rating];
                }
            }
            foreach(var row in officialRows)
                if(row!=null&&(row.Index<first||row.Index>=first+officialRows.Length))row.View.Root.SetActive(false);
            if(focus!=officialFocus||first!=officialStart){
                officialTextScroll=0;
                officialFocus=focus;officialStart=first;
                SetLabel(officialDetails,officialFields[0],selected[1].ToUpperInvariant());
                SetLabel(officialDetails,officialFields[1],selected[4]);
                var preview=(UISprite)officialDetails.Widgets[officialFields[2]];
                var row=officialVisibleRows[focus-first];
                preview.atlas=row.Art;
                if(row.Art!=null){preview.spriteName="OriginalScenario";preview.MarkAsChanged();}
                preview.gameObject.SetActive(row.Art!=null);
                officialPlay=true;
                officialDetails.Objects[officialFields[3]].SetActive(officialPlay);
                float progress=recorded.Sum()/(4f*catalog.Length);
                // The Progress panel displays only verified 3-star markers; old
                // 1/2-star outcomes leave no trustworthy tier record here.
                SetLabel(officialProgress,officialFields[10],Mathf.RoundToInt(progress*100)+"%");
                var fill=(UISprite)officialProgress.Widgets[officialControls[2]];
                fill.width=Mathf.Max(1,Mathf.RoundToInt(officialFillWidth*progress));
                fill.gameObject.SetActive(progress>0);
                MoveOfficialThumb(officialWindow.Widgets[108651],officialWindow.Widgets[127460],
                    catalog.Length<=officialRows.Length?0:first/(float)(catalog.Length-officialRows.Length));
                Platform.Status("NGUI official scenario "+selected[0]+" focus="+focus+" first="+first+" portrait_loads="+officialPortraitLoads);
            }
            LayoutOfficialBody();
            return true;
        }
        void LayoutOfficialBody(){
            var label=(UILabel)officialDetails.Widgets[officialFields[1]];
            var at=label.transform.localPosition;
            float overflow=Math.Max(0,label.printedSize.y-officialBodyClip.y);
            officialBodyHasScroll=overflow>0;
            officialDetails.Objects[officialFields[8]].SetActive(officialBodyHasScroll);
            label.transform.localPosition=new Vector3(at.x,officialBodyStart+overflow*officialTextScroll,at.z);
            MoveOfficialThumb(officialDetails.Widgets[officialControls[0]],officialDetails.Widgets[officialControls[1]],officialTextScroll);
        }
        static void MoveOfficialThumb(UIWidget frame,UIWidget thumb,float value){
            var p=thumb.transform.localPosition;
            float top=frame.transform.localPosition.y+(1-frame.pivotOffset.y)*frame.height;
            float y=top-(1-thumb.pivotOffset.y)*thumb.height-(frame.height-thumb.height)*value;
            thumb.transform.localPosition=new Vector3(p.x,y,p.z);
        }
        static float OfficialFraction(Instance root,UIWidget frame,int y){
            float h=frame.height*.5f;
            float top=Centre(root,frame.transform).y-(1-frame.pivotOffset.y)*h;
            return Mathf.Clamp01((y-top)/h);
        }
        // -1 outside, -2 Back, -3 Play, -4/-5 arrows, -6 changed description.
        public int OfficialScenarioHit(int x,int y){
            if(officialWindow==null)return -1;
            if(AwardHit(officialWindow,officialWindow.Widgets[108431],x,y))return -2;
            if(officialPlay&&AwardHit(officialWindow,officialDetails.Widgets[108424],x,y))return -3;
            if(AwardHit(officialWindow,officialWindow.Widgets[108601],x,y))return -4;
            if(AwardHit(officialWindow,officialWindow.Widgets[108449],x,y))return -5;
            if(officialBodyHasScroll&&AwardHit(officialWindow,officialDetails.Widgets[officialControls[0]],x,y)){
                officialTextScroll=OfficialFraction(officialWindow,officialDetails.Widgets[officialControls[0]],y);return -6;
            }
            if(AwardHit(officialWindow,officialWindow.Widgets[108651],x,y))
                return Mathf.RoundToInt((officialTotal-1)*OfficialFraction(officialWindow,officialWindow.Widgets[108651],y));
            var origin=Centre(officialWindow,officialTable.Objects[officialFields[6]].transform);
            if(Math.Abs(y-origin.y+officialClip.x*.5f)>officialClip.y*.25f)return -1;
            foreach(var row in officialRows)
                if(row!=null&&row.View.Root.activeSelf&&AwardHit(officialWindow,row.View.Widgets[85360],x,y))return row.Index;
            return -1;
        }
        public void AdvanceOfficialDescription(){
            officialTextScroll=officialTextScroll>=1?0:Math.Min(1,officialTextScroll+.5f);
        }
    }
}
