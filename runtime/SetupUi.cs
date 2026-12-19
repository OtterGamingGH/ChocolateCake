using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using D=Disease.EDiseaseType;
using C=Gene.EGeneCategory;

namespace ChocolateCake {
    public sealed partial class GameHud {
        sealed class CureStyle {
            internal string Value;
            internal Vector3 Position;
            internal int Width,Height;
        }
        readonly Dictionary<int,CureStyle> cures=new Dictionary<int,CureStyle>();
        readonly List<Action<bool>> themed=new List<Action<bool>>();
        bool useCure;
        static bool Uppercase(int widget){
            switch(widget){
            case 85573:case 87401:case 89961:case 87958:case 89045:case 86857:case 95952:return true;
            default:return false;
            }
        }
        void RegisterStyle(Instance view,UIWidget w,CureStyle variant){
            // Only apply prefab differences on mode switches. Keep live labels,
            // controller references and the shared sheets between visits.
            Vector3 position=w.transform.localPosition;
            int width=w.width,height=w.height;
            var sprite=w as UISprite;
            var label=w as UILabel;
            string original=sprite!=null?sprite.spriteName:label.text;
            UIAtlas atlas=sprite!=null?sprite.atlas:null;
            Action<bool> apply=cure=>{
                if(sprite!=null){
                    sprite.atlas=cure?(extras.GetSprite(variant.Value)!=null?extras:sheet):atlas;
                    sprite.spriteName=cure?variant.Value:original;
                }else{
                    string value=cure?CLocalisationManager.GetText(variant.Value):original;
                    label.text=w.gameObject.name=="Text_Title_GeneticModification"?value.ToUpperInvariant():value;
                    view.Refresh(label);
                }
                // Difficulty panels have different parent anchors. Only the
                // clipboard changes the layout of its individual sprite.
                if(variant.Value=="Clipboard"){
                    w.width=cure?variant.Width:width;w.height=cure?variant.Height:height;
                    w.transform.localPosition=cure?variant.Position:position;
                }
            };
            themed.Add(apply);
            if(useCure)apply(true);
        }
        void UseCure(bool active){
            if(useCure==active)return;
            useCure=active;
            foreach(var update in themed)update(active);
        }
        bool wantGenes,wantName,wantSummary;
        GameObject genesRoot,nameRoot,summaryRoot;
        Instance activeGenes,compactGenes,diseaseCard,levelCard,nameView,geneProgress;
        readonly CGSScreen setupModel=new CGSScreen();
        CGSGeneSubScreen genes;
        Gene[][] templateGroups;
        int oldCategory=-1,oldChoice=-1,oldDepth=-1;
        string oldSlot;
        D oldDisease=(D)(-1);
        int oldLevel=-1;
        readonly UISprite[] slots=new UISprite[5],items=new UISprite[5];
        static void SetPrivate<T>(T target,string field,object value){
            typeof(T).GetField(field,BindingFlags.NonPublic|BindingFlags.Instance).SetValue(target,value);
        }
        static void SetText(Instance v,int id,string text){
            var label=(UILabel)v.Widgets[id];
            if(label.text==text)return;
            label.text=text;v.Refresh(label);
        }
        void SyncSetup(){
            if(genesRoot!=null)genesRoot.SetActive(wantGenes);
            if(nameRoot!=null)nameRoot.SetActive(wantName);
            if(summaryRoot!=null)summaryRoot.SetActive(wantSummary);
        }
        public void SetupSummary(D type,int level,bool named,bool compact,bool cure){
            UseCure(cure);
            if(summaryRoot==null){
                OpenUi();
                summaryRoot=Canvas("SetupSummary",new Vector3(960,-272,0));
                diseaseCard=Instantiate(18,summaryRoot,Vector3.zero);
                levelCard=Instantiate(19,summaryRoot,Vector3.zero);
                compactGenes=Instantiate(17,summaryRoot,new Vector3(-1920,0,0));
            }
            wantSummary=true;
            compactGenes.Root.SetActive(compact);
            levelCard.Root.SetActive(named);
            if(oldDisease!=type){
                string key=type.ToString();
                var icon=(UISprite)diseaseCard.Widgets[90141];
                icon.atlas=sheet;icon.spriteName=type==D.DISEASEX?"DiseaseX":key.Substring(0,1)+key.Substring(1).ToLowerInvariant();
                icon.enabled=sheet.GetSprite(icon.spriteName)!=null;
                SetText(diseaseCard,90044,CLocalisationManager.GetText(CGameManager.GetDiseaseName(type)));
                oldDisease=type;
            }
            if(named && level!=oldLevel){
                SetText(levelCard,89076,CLocalisationManager.GetText(CGameManager.DifficultyNames[(uint)level]));
                oldLevel=level;
            }
        }
        void Footer(GameObject parent){
            Instantiate(7,parent,new Vector3(-1920,-540,0));
            Instantiate(8,parent,new Vector3(0,-540,0));
        }
        public void NameSelection(string value,bool editing){
            if(nameRoot==null){
                nameRoot=Canvas("EnterDiseaseName",new Vector3(960,-272,0));
                nameView=Instantiate(16,nameRoot,new Vector3(-960,0,0));
                Footer(nameRoot);
            }
            wantName=true;
            nameView.Objects[6481].SetActive(editing);
            SetText(nameView,87782,value);
        }
        // Hit-test the displayed prefab, including off-centre pivots.
        bool Hit(UIWidget w,int x,int y,int margin=4){
            var p=w.transform.InverseTransformPoint(root.transform.TransformPoint(new Vector3(x,-y,0)));
            var offset=w.pivotOffset;
            return p.x>=-w.width*offset.x-margin && p.x<=w.width*(1-offset.x)+margin &&
                   p.y>=-w.height*offset.y-margin && p.y<=w.height*(1-offset.y)+margin;
        }
        public int NameHit(int x,int y){
            if(nameView==null)return 0;
            return Hit(nameView.Widgets[96141],x,y)?2:Hit(nameView.Widgets[96018],x,y,22)?1:0;
        }
        public int GeneHit(int x,int y,int depth){
            if(genes==null)return -1;
            for(int i=0;i<5;i++){
                if(Hit(slots[i],x,y,10)||Hit(genes.geneTypeButtons[i].iconBase,x,y))return i;
                if(depth>0 && Hit(items[i],x,y,0))return 5+i;
            }
            return depth==2 && (Hit(activeGenes.Widgets[96109],x,y)||Hit(genes.selectedGeneIcon,x,y))?10:-1;
        }
        T Attach<T>(GameObject owner) where T:Component,new(){
            T component=new T();scene.AttachComponent(component,scene.NewId(),owner.GetInstanceID());return component;
        }
        GeneTypeButton Slot(Instance v,int[] ids,int offset,bool active){
            var b=Attach<GeneTypeButton>(v.Objects[ids[offset]]);
            b.icon=(UISprite)v.Widgets[ids[offset+1]];b.icon.atlas=extras;
            b.iconBase=(UISprite)v.Widgets[ids[offset+2]];b.iconBase.atlas=extras;
            b.nameLabel=(UILabel)v.Widgets[ids[offset+3]];b.showAddNew=active;
            return b;
        }
        SelectImage ImageButton(GameObject owner,UISprite sprite,string prefix){
            var image=Attach<SelectImage>(owner);
            image.target=sprite;image.normalSprite=prefix+"_Normal";image.pressedSprite=prefix+"_Selected";
            return image;
        }
        void PrepareGenes(){
            genesRoot=Canvas("GeneticModification",new Vector3(960,-272,0));
            activeGenes=Instantiate(15,genesRoot,new Vector3(-1920,0,0));
            Instantiate(20,genesRoot,Vector3.zero);
            Footer(genesRoot);
            geneProgress=Instantiate(9,genesRoot,new Vector3(-960,-540,0));
            var v=activeGenes;
            genes=Attach<CGSGeneSubScreen>(v.Root);
            SetPrivate(genes,"gameSetupScreen",setupModel);
            SetPrivate<IGameSubScreen>(genes,"gameScreen",setupModel);
            genes.FocusGroupController=new FocusGroupController(EFocusGroupAxis.Horizontal);
            genes.geneTypeButtons=new GeneTypeButton[5];
            genes.selectedGeneButtons=new GeneTypeButton[5];
            genes.geneSelectButtons=new GeneSelectButton[5];
            var ids=templates[15].Links;
            for(int i=0;i<5;i++){
                int k=i*9;
                var b=genes.geneTypeButtons[i]=Slot(v,ids,k,true);
                slots[i]=(UISprite)v.Widgets[ids[k+4]];
                SetPrivate(b,"imageButton",ImageButton(b.gameObject,slots[i],"Genetic_Modification_Table"));
                var item=genes.geneSelectButtons[i]=Attach<GeneSelectButton>(v.Objects[ids[k+5]]);
                item.nameLabel=(UILabel)v.Widgets[ids[k+6]];
                item.locked=v.Objects[ids[k+7]];items[i]=(UISprite)v.Widgets[ids[k+8]];
                SetPrivate(item,"button",ImageButton(item.gameObject,items[i],"Button_Table"));
                genes.selectedGeneButtons[i]=Slot(compactGenes,templates[17].Links,i*4,false);
            }
            genes.geneCategoryLabel=(UILabel)v.Widgets[86982];
            genes.selectedGeneName=(UILabel)v.Widgets[85394];
            genes.selectedGeneDescription=(UILabel)v.Widgets[88345];
            genes.selectedGeneIcon=(UISprite)v.Widgets[85998];genes.selectedGeneIcon.atlas=extras;
            genes.selectedGeneBG=(UISprite)v.Widgets[87996];genes.selectedGeneBG.atlas=extras;
            genes.insertGeneButton=Attach<UIImageButton>(v.Objects[6387]);
            genes.clearGeneButton=Attach<UIImageButton>(v.Objects[4788]);
            genes.lockedGeneButton=v.Objects[5149];
            genes.selectedGenePanel=v.Objects[6441];
            genes.geneListPanel=v.Objects[4955];
        }
        public void GeneSelection(D type,Gene[][] groups,C[] categories,HashSet<string> unlocked,string[] selected,
                                  int category,int choice,int depth,bool open){
            if(genes==null)PrepareGenes();
            wantGenes=open;
            bool reset=templateGroups!=groups;
            if(!reset && oldCategory==category && oldChoice==choice && oldDepth==depth && oldSlot==selected[category])return;
            if(reset){
                setupModel.DiseaseType=type;
                setupModel.AllGenes.Clear();setupModel.UnlockedGenes.Clear();setupModel.SelectedGenes.Clear();
                genes.isCureUIElement=type==D.CURE;
                foreach(var group in groups)foreach(var gene in group){
                    setupModel.AllGenes.Add(gene);
                    if(unlocked.Contains(gene.id))setupModel.UnlockedGenes.Add(gene);
                }
                float fraction=type==D.CURE?setupModel.UnlockedGenes.Count/(float)Math.Max(1,setupModel.AllGenes.Count):genes.GetProgress();
                var bar=(UISprite)geneProgress.Widgets[85322];
                bar.enabled=true;bar.type=UISprite.Type.Filled;bar.fillDirection=UISprite.FillDirection.Horizontal;
                bar.fillAmount=fraction;
                SetText(geneProgress,88467,Math.Round(fraction*100)+"%");
                SetText(geneProgress,85573,CLocalisationManager.GetText(type==D.CURE?"IG_Cure_Team_Unlocked":"FE_Plagues_Genes_Unlocked").ToUpperInvariant());
                templateGroups=groups;
            }
            for(int i=0;i<5;i++){
                if(!reset && i!=category)continue;
                Gene value=Array.Find(groups[i],g=>g.id==selected[i]);
                if(value==null)setupModel.SelectedGenes.Remove(categories[i]);else setupModel.SelectedGenes[categories[i]]=value;
                foreach(var button in new[]{genes.geneTypeButtons[i],genes.selectedGeneButtons[i]}){
                    button.isCureUIElement=type==D.CURE;button.category=categories[i];button.ChooseGene(value);
                    (button.showAddNew?activeGenes:compactGenes).Refresh(button.nameLabel);
                }
            }
            if(reset){
                genes.ChooseCategory(C.NONE);
                for(int i=0;i<5;i++)genes.geneTypeButtons[i].SetSelected(false);
            }
            if(!reset && oldDepth==0 && oldCategory>=0)genes.geneTypeButtons[oldCategory].SetSelected(false);
            if(!reset || depth!=0)genes.ChooseCategory(depth==0?C.NONE:categories[category]);
            if(depth==0)genes.geneTypeButtons[category].SetSelected(true);
            else{
                genes.ViewGene(depth==2 && groups[category].Length>0?groups[category][choice]:setupModel.GetSelectedGene(categories[category]));
                genes.geneCategoryLabel.text=genes.geneCategoryLabel.text.ToUpperInvariant();
                genes.selectedGeneName.text=genes.selectedGeneName.text.ToUpperInvariant();
                activeGenes.Refresh(genes.geneCategoryLabel);
                foreach(var b in genes.geneSelectButtons)activeGenes.Refresh(b.nameLabel);
                activeGenes.Refresh(genes.selectedGeneName);activeGenes.Refresh(genes.selectedGeneDescription);
            }
            oldDepth=depth;oldCategory=category;oldChoice=choice;oldSlot=selected[category];
        }
    }
}
