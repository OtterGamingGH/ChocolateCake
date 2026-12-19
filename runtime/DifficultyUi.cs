using System;
using System.IO;
using System.Reflection;
using UnityEngine;

namespace ChocolateCake {
    public sealed partial class GameHud {
        readonly string[] difficultyNames=new string[4];
        bool wantDifficulty,difficultyCure;
        GameObject difficultyRoot;
        Instance difficultyView;
        CGSDifficultySubScreen difficulty;
        int difficultyIndex=-1;
        static string prefsPath;
        // Only the difficulty preference is used by this screen. Other
        // preferences keep their existing storage in the player.
        public static int LastDifficulty(string rootPath){
            string path=Path.Combine(rootPath,"difficulty.cfg");
            int value;
            return File.Exists(path)&&int.TryParse(File.ReadAllText(path),out value)&&value>=0&&value<=3?value:1;
        }
        [Bind(typeof(PlayerPrefs),"SetInt")]
        public static void SetPreference(string key,int value){
            if(key=="CGSDifficulty-last"&&prefsPath!=null && value>=0 && value<4 && LastDifficulty(prefsPath)!=value)
                File.WriteAllText(Path.Combine(prefsPath,"difficulty.cfg"),value.ToString());
        }
        // The PC component gates its image on a mouse collider. Both Vita
        // input paths already resolve a specific button before selection.
        sealed class SelectImage:UIImageButton {
            public override void OnSelected(bool selected){
                string name=selected?pressedSprite:normalSprite;
                target.spriteName=target.spriteName.EndsWith("_Cure",StringComparison.Ordinal)?name+"_Cure":name;
            }
        }
        void PrepareDifficulty(){
            OpenUi();
            difficultyRoot=Canvas("DifficultyMenu",new Vector3(960,-272,0));
            difficultyView=Instantiate(14,difficultyRoot,Vector3.zero);
            Instantiate(7,difficultyRoot,new Vector3(-1920,-540,0));
            Instantiate(8,difficultyRoot,new Vector3(0,-540,0));
            var v=difficultyView;
            difficulty=new CGSDifficultySubScreen();
            scene.AttachComponent(difficulty,scene.NewId(),v.Root.GetInstanceID());
            var setup=new CGSScreen();
            scene.AttachComponent(setup,scene.NewId(),difficultyRoot.GetInstanceID());
            typeof(CGSDifficultySubScreen).GetField("cgsScreen",BindingFlags.NonPublic|BindingFlags.Instance).SetValue(difficulty,setup);
            var ids=templates[14].Links;
            difficulty.difficultyDescriptionLabel=(UILabel)v.Widgets[ids[0]];
            difficulty.difficultyBullets=new UILabel[3];
            for(int i=0;i<3;i++)difficulty.difficultyBullets[i]=(UILabel)v.Widgets[ids[i+1]];
            difficulty.difficultyIcon=(UISprite)v.Widgets[ids[4]];
            difficulty.difficultySprites=difficultyNames;
            // This caption belongs to the collapsed summary, outside the active panel.
            var hidden=scene.CreateUiObject("Text_Difficulty",difficultyRoot,Vector3.zero);
            hidden.SetActive(false);
            difficulty.difficultySelectedLabel=new UILabel();
            scene.AddBehaviour(hidden,difficulty.difficultySelectedLabel);
            difficulty.buttons=new DifficultySelectButton[4];
            var targets=new[]{94980,96014,96028,96011};
            for(int i=0;i<4;i++){
                var button=difficulty.buttons[i]=new DifficultySelectButton();
                var bg=(UISprite)v.Widgets[targets[i]];
                int owner=bg.transform.parent.gameObject.GetInstanceID();
                scene.AttachComponent(button,scene.NewId(),owner);
                button.difficulty=i;
                button.button=new SelectImage{target=bg,normalSprite="Button_Table_Normal",pressedSprite="Button_Table_Selected"};
                scene.AttachComponent(button.button,scene.NewId(),owner);
                button.SetSelected(false);
            }
        }
        public int DifficultyHit(int x,int y){
            if(difficulty==null)return -1;
            foreach(var b in difficulty.buttons){
                var w=b.button.target;
                var point=w.transform.InverseTransformPoint(root.transform.TransformPoint(new Vector3(x,-y,0)));
                if(Math.Abs(point.x)<=w.width*.5f&&Math.Abs(point.y)<=w.height*.5f)return b.difficulty;
            }
            return -1;
        }
        public void OriginalDifficulty(int index,bool cure,string path){
            if(difficultyRoot==null)PrepareDifficulty();
            wantDifficulty=true;
            if(difficultyIndex==index && difficultyCure==cure)return;
            prefsPath=path;
            if(!cure){
                difficulty.ChooseDifficulty(difficulty.buttons[index],false);
            }else{
                // The original Cure handler also requires the separate authority
                // controller. Supply its localized labels until that panel is loaded.
                for(int i=0;i<4;i++)difficulty.buttons[i].SetSelected(i==index);
                SetPreference("CGSDifficulty-last",index);
                difficulty.difficultyDescriptionLabel.text=CLocalisationManager.GetText(CGameManager.CureDifficultyLabel[index]);
                var keys=CGameManager.CureDifficultyBullets[index];
                for(int j=0;j<3;j++)difficulty.difficultyBullets[j].text=j<keys.Length?CLocalisationManager.GetText(keys[j]):"";
                difficulty.difficultyIcon.spriteName=difficultyNames[index];
                difficulty.difficultyIcon.MakePixelPerfect();
            }
            difficultyView.Refresh(difficulty.difficultyDescriptionLabel);
            foreach(var b in difficulty.difficultyBullets){
                difficultyView.Refresh(b);
                b.gameObject.SetActive(!string.IsNullOrEmpty(b.text));
            }
            difficultyIndex=index;difficultyCure=cure;
            Platform.Status("NGUI difficulty "+index+" "+difficulty.difficultyIcon.spriteName);
        }
    }
}
