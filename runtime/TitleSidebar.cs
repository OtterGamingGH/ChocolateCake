using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace ChocolateCake {
    public enum TitleSideAction { None, Changed, Discord, Mobile, Soundtrack, Feedback, Cure, Outbreak, Xenolith, Card }

    // Bind.cs connects these three entry points directly to the matched
    // original controller in the staged assemblies. Keeping them ordinary
    // managed calls also makes each target visible to the AOT compiler.
    static class PromoTransitions {
        internal static void Select(UIPromoRotation target,int index){throw new InvalidOperationException("Unbound promo controller");}
        internal static void Previous(UIPromoRotation target){throw new InvalidOperationException("Unbound promo controller");}
        internal static void Next(UIPromoRotation target){throw new InvalidOperationException("Unbound promo controller");}
    }

    sealed partial class PrefabMenu {
        // The serialized UIImageButton uses a Unity Collider to select its
        // enabled/disabled sprite. The port's touch path already hit-tests
        // the widget, so supply just that state transition to the controller.
        sealed class PromoSelector: UIImageButton {
            internal TextureRegion Normal,Disabled;
            bool selected;
            public override bool isEnabled {
                get {return selected;}
                set {selected=value;Apply(target,value?Normal:Disabled);}
            }
        }
        GameObject sidebar;
        UIWidget[] promoHit;
        GameObject[] promoCards;
        UIPromoRotation promo;
        System.Random promoRandom;
        int promoIndex;
        internal bool SidebarInstalled {get;private set;}
        static readonly TitleSideAction[] socialActions={TitleSideAction.Discord,TitleSideAction.Mobile,TitleSideAction.Soundtrack,
            TitleSideAction.Feedback,TitleSideAction.Cure,TitleSideAction.Outbreak,TitleSideAction.Xenolith};

        void ReadSidebar(string mainIndex,string source){
            string mount=(source.StartsWith("/ux0:",StringComparison.Ordinal)?"/":"")+"app0:/";
            var paths=new[]{mount+"frontend/title-sidebar.bin",Path.Combine(Path.GetDirectoryName(mainIndex),"title-sidebar.bin"),
                            mount+"sce_sys/frontend/title-sidebar.bin"};
            foreach(string path in paths){
                if(!File.Exists(path))continue;
                SidebarInstalled=true;
                var shared=atlas;
                atlas=new Dictionary<int,Dictionary<string,TextureRegion>>();
                try{
                    using(var file=File.OpenRead(path))
                    using(var head=new BinaryReader(file)){
                        if(file.Length>4500000||head.ReadUInt32()!=0x31525043)throw new InvalidDataException("Title sidebar format");
                        long assetBase=head.ReadInt64(),payload=head.ReadInt64();
                        if(assetBase<24||assetBase>65536||payload<=0||assetBase!=file.Length-payload)
                            throw new InvalidDataException("Title sidebar range");
                        byte[] index=head.ReadBytes((int)assetBase-20);
                        using(var spec=new BinaryReader(new MemoryStream(index))){
                            ReadResources(spec,file,assetBase);
                            if(Count(spec,1)!=1)throw new InvalidDataException("Title sidebar tree count");
                            var nodes=new List<GameObject>();
                            sidebar=LoadTree(spec,file,file,5,Vector3.zero,.5f,nodes,assetBase);
                            var links=new GameObject[21];
                            for(int i=0;i<links.Length;i++)links[i]=nodes[Count(spec,nodes.Count-1)];
                            // Match the source UIAnchor's top-right and bottom-right
                            // viewport corners at 2 original UI units per pixel.
                            links[0].transform.localPosition=new Vector3(1920,0,0);
                            links[1].transform.localPosition=new Vector3(1920,-1088,0);
                            promo=AttachPromo(new UIPromoRotation(),links[2]);
                            promo.panels=new UIPromoRotation.PanelInfo[3];
                            promoCards=new GameObject[3];
                            promoHit=new UIWidget[links.Length-6];
                            for(int i=0;i<promoHit.Length;i++){
                                promoHit[i]=links[i+6].GetComponent<UISprite>();
                                if(promoHit[i]==null)throw new InvalidDataException("Title sidebar widget link");
                            }
                            for(int i=0;i<3;i++){
                                var card=promoCards[i]=links[3+i];
                                var face=AttachPromo(new UIImageButton(),card);
                                var dot=AttachPromo(new PromoSelector(),links[11+i].transform.parent.gameObject);
                                dot.target=(UISprite)promoHit[5+i];
                                var regions=atlas[spec.ReadInt32()];
                                dot.Normal=LoadRegion(regions[spec.ReadString()],file,file);
                                dot.Disabled=LoadRegion(regions[spec.ReadString()],file,file);
                                dot.isEnabled=i==0;
                                card.SetActive(i==0);
                                promo.panels[i]=new UIPromoRotation.PanelInfo{panel=face,selectionButton=dot};
                            }
                            if(spec.BaseStream.Position!=spec.BaseStream.Length)throw new InvalidDataException("Title sidebar trailing data");
                        }
                    }
                    int seed;
                    promoRandom=int.TryParse(Environment.GetEnvironmentVariable("CC_TITLE_PROMO_SEED"),out seed)?
                        new System.Random(seed):new System.Random();
                    Platform.Status("NGUI original Title sidebar ready");
                }catch(IOException e){DiscardSidebar(e);}
                 catch(InvalidDataException e){DiscardSidebar(e);}
                 catch(ArgumentException e){DiscardSidebar(e);}
                 catch(KeyNotFoundException e){DiscardSidebar(e);}
                finally{atlas=shared;}
                return;
            }
        }
        void DiscardSidebar(Exception e){
            sidebar?.SetActive(false);sidebar=null;
            Platform.Status("NGUI original Title sidebar unavailable: "+e.Message);
        }
        T AttachPromo<T>(T component,GameObject owner) where T:Component {
            scene.AttachComponent(component,scene.NewId(),owner.GetInstanceID());
            return component;
        }
        void SelectSidebar(bool active){
            if(sidebar==null||sidebar.activeSelf==active)return;
            sidebar.SetActive(active);
            if(!active)return;
            // Do not perturb the campaign RNG and do not schedule any Update:
            // the stock controller samples once on enable, then waits for input.
            PromoTransitions.Select(promo,promoRandom.Next(promoCards.Length));
            SidebarState("enable");
        }
        TitleSideAction SidebarState(string input){
            for(int i=0;i<promoCards.Length;i++)
                if(promoCards[i].activeSelf){promoIndex=i;break;}
            Platform.Status("NGUI title promo "+input+" card="+promoIndex);
            return TitleSideAction.Changed;
        }
        bool PromoContains(UIWidget widget,int x,int y){
            if(!widget.gameObject.activeInHierarchy)return false;
            var corners=widget.worldCorners;
            return x>=corners[0].x&&x<=corners[2].x&&-y>=corners[0].y&&-y<=corners[2].y;
        }
        internal TitleSideAction TouchSidebar(int x,int y){
            if(sidebar==null||!sidebar.activeInHierarchy)return TitleSideAction.None;
            if(PromoContains(promoHit[3],x,y)){PromoTransitions.Previous(promo);return SidebarState("previous");}
            if(PromoContains(promoHit[4],x,y)){PromoTransitions.Next(promo);return SidebarState("next");}
            for(int i=0;i<3;i++){
                if(i==promoIndex||!PromoContains(promoHit[5+i],x,y))continue;
                PromoTransitions.Select(promo,i);return SidebarState("dot");
            }
            for(int i=0;i<socialActions.Length;i++)
                if(PromoContains(promoHit[8+i],x,y))return socialActions[i];
            return PromoContains(promoHit[promoIndex],x,y)?TitleSideAction.Card:TitleSideAction.None;
        }
    }
}
