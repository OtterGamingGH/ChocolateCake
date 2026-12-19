using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using ChocolateCake;
using D=Disease.EDiseaseType;
using C=Gene.EGeneCategory;
using A=ESteamControllerDigitalAction;

sealed partial class Menu {
    bool skipGenes,lockedLevel;
    string[][] setupRules;
    int levelIndex,category,choice,geneDepth;
    bool editing;
    string draft;
    readonly char[] nameBuffer=new char[21];
    string chosenName;
    string[] slots;
    C[] categories;
    Gene[][] groups;
    HashSet<string> unlocked;
    RandomNameGenerator generator;
    string Pref {get{return Path.Combine(root,(type==D.CURE?"Cure_":"")+"CGSName-last"+type);}}
    string SlotFile {get{return Path.Combine(root,"CGSGene-"+type);}}
    static C[] Categories(D t){
        if(t==D.CURE)return new[]{C.cure_abilities,C.cure_country,C.cure_operation,C.cure_quarantine,C.cure_transmission};
        if(t==D.XENOLITH_TYPE)return new[]{C.dna,C.outer_space,C.network,C.structure,C.environmental};
        if(t==D.NECROA)return new[]{C.dna,C.mutation,C.travel,C.environmental,C.zombie};
        if(t==D.SIMIAN_FLU)return new[]{C.dna,C.simian1,C.travel,C.environmental,C.simian2};
        if(t==D.VAMPIRE)return new[]{C.blood,C.flight,C.travel,C.environmental,C.shadow};
        return new[]{C.dna,C.mutation,C.travel,C.environmental,C.evolve};
    }
    static Gene[][] Catalog(C[] cats){
        var all=DataImporter.ImportGenes(CGameManager.LoadGameText("Genes/genes"));
        return cats.Select(c=>all.Where(g=>g.geneCategory==c).OrderBy(g=>g.techLevel).ToArray()).ToArray();
    }
    static HashSet<string> Progress(string path){
        string f=Path.Combine(path,"genes.cfg");
        return new HashSet<string>(File.Exists(f)?File.ReadAllLines(f):new string[0]);
    }
    internal static void UnlockGene(string path,D t){
        var known=Progress(path);
        var candidates=Catalog(Categories(t)).Select(group=>group.FirstOrDefault(g=>!known.Contains(g.id))).Where(g=>g!=null).ToArray();
        if(candidates.Length==0)return;
        var reward=candidates[new Random().Next(candidates.Length)];
        known.Add(reward.id);
        File.WriteAllLines(Path.Combine(path,"genes.cfg"),known.ToArray());
        Platform.Status("Unlocked "+Local(reward.geneName));
    }
    string Limit(string name){return title.Validate(name);}
    Disease.ECheatType strain;
    bool Strains {get{return mode==IGame.GameType.Classic && Trophies.Earned(EAchievement.A_UnlockCheats);}}
    void PrepareSetup(){
        strain=Disease.ECheatType.NONE;
        levelIndex=mode==IGame.GameType.SpeedRun?1:GameHud.LastDifficulty(root);category=choice=geneDepth=0;editing=false;groups=null;slots=null;
        chosenName=type==D.XENOLITH_TYPE?"Object Xj4rTL":type==D.SIMIAN_FLU?"ALZ-113":type==D.VAMPIRE?"Nox Eternis":
            Local(type==D.CURE?"FE_Plagues_Default_Cure_Name":"FE_Plagues_Default_Name");
        if(File.Exists(Pref) && mode!=IGame.GameType.Official && mode!=IGame.GameType.Custom){
            string saved=File.ReadAllText(Pref).Trim();
            if(saved.Length>0)chosenName=Limit(saved);
        }
        var rule=mode==IGame.GameType.Custom?new[]{scenarioId,localRows[scenarioRow][5],localRows[scenarioRow][6],localRows[scenarioRow][7]}:setupRules.FirstOrDefault(r=>r[0]==scenarioId);
        lockedLevel=mode==IGame.GameType.SpeedRun;
        if(rule!=null && !string.IsNullOrEmpty(rule[3]) && rule[3]!="0"){
            int index=Array.IndexOf(new[]{"casual","normal","brutal","megabrutal"},rule[3].ToLowerInvariant().Replace(" ","").Replace("_",""));
            if(index>=0){levelIndex=index;lockedLevel=true;}
        }
        if(rule!=null && rule[2]!="" && rule[2]!="0")chosenName=Limit(Local(rule[2]));
        skipGenes=rule!=null && rule[1]=="-1";
        if(skipGenes){if(lockedLevel)Open(Page.Name);else Open(Page.Difficulty,levelIndex);return;}
        categories=Categories(type);groups=Catalog(categories);unlocked=Progress(root);
        slots=new string[5];
        var old=File.Exists(SlotFile)?File.ReadAllLines(SlotFile):new string[0];
        for(int i=0;i<5 && i<old.Length;i++)
            if(unlocked.Contains(old[i]) && groups[i].Any(g=>g.id==old[i]))slots[i]=old[i];
        Open(Page.Genes);
    }
    void Shuffle(){
        if(generator==null){
            generator=new RandomNameGenerator();
            typeof(RandomNameGenerator).GetMethod("Awake",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(generator,null);
        }
        chosenName=Limit(generator.GenerateName());
    }
    void EditName(){
        editing=Platform.BeginName(Local(type==D.CURE?"Name The Plague":"FE_Plagues_Name_Title"),chosenName)!=0;
        draft=chosenName;
        if(!editing)notice="Unable to open the keyboard.";
    }
    void ReadName(){
        int result=Platform.ReadName(nameBuffer);
        if(result==0)return;
        if(result>0){
            int n=Array.IndexOf(nameBuffer,'\0');
            draft=Limit(new string(nameBuffer,0,n<0?nameBuffer.Length:n));
            if(result==2 && draft.Trim().Length!=0)chosenName=draft.Trim();
        }
        editing=result==1;dirty=true;
    }
    void InsertGene(){
        if(groups[category].Length==0)return;
        var g=groups[category][choice];
        if(unlocked.Contains(g.id))slots[category]=slots[category]==g.id?null:g.id;
    }
    void NextSetup(){
        if(page==Page.Genes){
            geneDepth=0;
            File.WriteAllLines(SlotFile,slots);
            if(lockedLevel)Open(Page.Name);else Open(Page.Difficulty,levelIndex);
        }else if(chosenName.Trim().Length>0){
            chosenName=chosenName.Trim();if(mode!=IGame.GameType.Official && mode!=IGame.GameType.Custom)File.WriteAllText(Pref,chosenName);Start();
        }else notice="Enter a name to continue.";
    }
    bool SetupInput(){
        if(editing){ReadName();return true;}
        int x,y;
        bool tap=Platform.Touch(out x,out y)!=0;
        int dx=Press(A.menu_right)?1:Press(A.menu_left)?-1:0;
        int dy=Press(A.menu_down)?1:Press(A.menu_up)?-1:0;
        bool select=Press(A.menu_select);
        if(Press(A.menu_back)||tap && x<160 && y>=492){
            if(page==Page.Genes && geneDepth>0)geneDepth--;
            else if(page==Page.Genes || lockedLevel && skipGenes)Open(origin,originRow);
            else if(lockedLevel)Open(Page.Genes);else Open(Page.Difficulty,levelIndex);
        }else if(Press(A.menu_continue)||tap && y>=492 && x>=800)NextSetup();
        else if(page==Page.Genes){
            int count=groups[category].Length;
            int hit=tap?hud.GeneHit(x,y,geneDepth):-1;
            if(hit>=0 && hit<5 || dx!=0 || geneDepth==0 && dy!=0){
                category=hit>=0?hit:(category+dx+dy+5)%5;
                choice=Math.Max(0,Array.FindIndex(groups[category],g=>g.id==slots[category]));
                geneDepth=1;
            }else if(hit>=5 && hit<10 && hit-5<count){
                choice=hit-5;geneDepth=2;
            }else if(dy!=0 && count>0){
                choice=(choice+dy+count)%count;geneDepth=2;
            }else if(select && geneDepth<2)geneDepth++;
            else if(select || hit==10)InsertGene();
            else return true;
        }else if(Press(A.menu_altsubmit)||tap && hud.NameHit(x,y)==1)Shuffle();
        else if(dx!=0||dy!=0||tap && hud.NameHit(x,y)==2)EditName();
        else if(select)NextSetup();
        else return true;
        dirty=true;return true;
    }
    bool SetupView {get{return page==Page.Genes||page==Page.Difficulty||page==Page.Name;}}
    int SetupModel(){
        if(type==D.CURE){int idx=Array.FindIndex(cures,c=>c[0]==scenarioId);return idx==7?12:Math.Max(0,idx);}
        int special=Array.IndexOf(specialTypes,type);
        return special>=0?7+special:(int)type>=0 && (int)type<7?(int)type:0;
    }
    void BottomButtons(string forward){
        bool blue=mode==IGame.GameType.Cure;
        hud.Button("Back",26,482,152,42,false,blue);
        hud.Button(forward,780,482,154,42,true,blue);
        hud.Skin("Next_Icon",901,495,13,17,blue);
    }
    bool DifficultyInput(){
        int x,y;
        bool tap=Platform.Touch(out x,out y)!=0;
        if(Strains && (Press(A.menu_altsubmit) || tap && x>=350 && x<=610 && y>=478 && y<=529)){
            strain=strain==Disease.ECheatType.NONE?Disease.ECheatType.SHUFFLE:
                strain==Disease.ECheatType.SHUFFLE?Disease.ECheatType.LUCKY_DIP:Disease.ECheatType.NONE;
            dirty=true;return true;
        }
        if(tap){
            if(x<=185&&y>=480){Back();return true;}
            if(x>=775&&y>=480)return Activate();
            int hit=hud.DifficultyHit(x,y);
            if(hit>=0){row=hit;dirty=true;}
        }
        int move=Press(A.menu_up)?-1:Press(A.menu_down)?1:0;
        if(move!=0){row=(row+move+4)%4;dirty=true;}
        return !(Press(A.menu_select)||Press(A.menu_continue))||Activate();
    }
    void DrawSetup(){
        int model=SetupModel();
        D summary=type==D.CURE?(model==12?D.DISEASEX:(D)model):type;
        hud.SetupSummary(summary,levelIndex,page==Page.Name,!skipGenes && page!=Page.Genes,type==D.CURE);
        if(!skipGenes)hud.GeneSelection(type,groups,categories,unlocked,slots,category,choice,geneDepth,page==Page.Genes);
        if(page==Page.Difficulty)hud.OriginalDifficulty(row,type==D.CURE,root);
        if(page==Page.Difficulty && Strains)
            hud.Button(strain==Disease.ECheatType.NONE?"Cheats: Off":strain==Disease.ECheatType.SHUFFLE?
                "Shuffle Strain":"Lucky Dip Strain",350,482,260,42,strain!=Disease.ECheatType.NONE,false);
        if(page==Page.Name)hud.NameSelection(editing?draft:chosenName,editing);
        if(notice!="")hud.Text(notice,305,400,358,16,3);
    }
}
