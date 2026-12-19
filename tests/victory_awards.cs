// Isolated Linux test only. Use temporary profiles, never a real player's saves.
using System;
using System.IO;
using System.Linq;
using ChocolateCake;
using D=Disease.EDiseaseType;
using A=EAchievement;
using M=IGame.GameType;
class AwardTests {
    static Scene scene;
    static string[] countries;
    static string root;
    static void Check(bool condition,string key){if(!condition)throw new Exception(key);}
    static void Test(string name,D kind,uint level,bool won,M mode,string scenario,params A[] expected){
        Trophies.Open(Path.Combine(root,name));
        using(var session=new ClassicSession(scene,countries,kind,level,"Probe",mode,scenario)){
            if(!session.Started)Check(session.ChooseCountry("china"),"country");
            session.World.gameWon=won;
            CGameManager.game.EndGame(0);
            Check(session.Finished,name+" did not finish");
            foreach(A achievement in expected)Check(Trophies.Earned(achievement),name+" missing "+achievement);
            if(scenario=="antivax")Check(!Trophies.Earned(A.A_coopmode),"excluded scenario trophy");
            if(!won)Check(!Trophies.Earned(A.A_TheEndPlague),"Defeat awarded a win");
            if(level==0)Check(!Trophies.Earned(A.A_CompleteBacteria),"Casual granted Normal win");
            Console.WriteLine("Passed "+name);
        }
    }
    static void CheckPlatinum(){
        string path=Path.Combine(root,"all");
        string dir=Directory.CreateDirectory(Path.Combine(path,"trophies")).FullName;
        foreach(var row in File.ReadAllLines("eligible.txt"))File.WriteAllText(Path.Combine(dir,row+".award"),"");
        File.Delete(Path.Combine(dir,"255.award"));
        File.WriteAllText(Path.Combine(dir,"250.award"),"");
        Trophies.Open(path);
        Check(!Trophies.Earned(A.A_coopmode) && !Trophies.Award(A.A_coopmode),"excluded award leaked");
        Check(!Trophies.Earned(A.A_Fully_Evolved) && !Trophies.Award(A.A_Fully_Evolved),"premature local platinum");
        Check(Trophies.Award((A)255),"missing final award");
        Check(Trophies.Earned(A.A_Fully_Evolved),"missing local platinum");
        Trophies.Open(path);
        Check(Trophies.Earned(A.A_Fully_Evolved),"missing platinum at restart");
        Console.WriteLine("Passed local platinum");
    }
    static void CheckLegacyImport(){
        string current=Path.Combine(root,"aot"),legacy=Path.Combine(root,"mono");
        string activeAwards=Directory.CreateDirectory(Path.Combine(current,"trophies")).FullName;
        string legacyAwards=Directory.CreateDirectory(Path.Combine(legacy,"trophies")).FullName;
        File.WriteAllText(Path.Combine(activeAwards,"27.award"),"keep current");
        File.WriteAllText(Path.Combine(legacyAwards,"27.award"),"keep legacy");
        foreach(string name in new[]{"006.award","6.award","145.award","250.award","-1.award","65542.award","xyz.award","stars-measles","lucky1.streak"})
            File.WriteAllText(Path.Combine(legacyAwards,name),"unchanged");
        File.WriteAllText(Path.Combine(legacy,"campaign-save.xml"),"do not migrate");
        Trophies.Open(current,legacy);
        Check(Trophies.Earned(A.A_EvolveYourDisease) && Trophies.Earned(A.A_CompleteBacteria),"missing imported or current award");
        Check(Directory.GetFiles(activeAwards).Select(Path.GetFileName).OrderBy(n=>n).SequenceEqual(new[]{"27.award","6.award"}),"invalid or unrelated file imported");
        Check(File.ReadAllText(Path.Combine(activeAwards,"27.award"))=="keep current","current marker overwritten");
        Check(File.ReadAllText(Path.Combine(legacyAwards,"27.award"))=="keep legacy","legacy marker overwritten");
        Check(File.ReadAllText(Path.Combine(legacyAwards,"6.award"))=="unchanged","legacy award changed");
        Check(!File.Exists(Path.Combine(current,"campaign-save.xml")),"migrated campaign file");
        Trophies.Open(current);
        Check(Trophies.Earned(A.A_CompleteBacteria),"imported award did not persist independently of legacy");
        Check(!Trophies.Earned(A.A_Fully_Evolved) && !Trophies.Earned(A.A_coopmode),"invalid award imported");
        Trophies.Open(current,legacy);
        Check(Directory.GetFiles(activeAwards).Length==2,"import not idempotent");
        Console.WriteLine("Passed legacy import, eligibility, restart and isolation");
    }
    static void Strain(Disease.ECheatType opt){
        Trophies.Open(Path.Combine(root,"strain-"+opt));
        bool shuffle=opt==Disease.ECheatType.SHUFFLE;
        A normal=shuffle?A.A_NormalShuffle:A.A_Bingo,mega=shuffle?A.A_MegabrutalShuffle:A.A_LotteryWinner;
        for(int i=0;i<7;i++)using(var session=new ClassicSession(scene,countries,D.BACTERIA,shuffle?1u:3u,"Probe",M.Classic,null,null,opt)){
            if(!session.Started)Check(session.ChooseCountry("china"),"country");

            Check(session.Disease.numCheats==1 && session.Disease.GetCheats().Contains(opt),"strain did not apply");
            session.World.gameWon=i!=1;
            CGameManager.game.EndGame(0);
            Trophies.Open(Path.Combine(root,"strain-"+opt));
            Check(Trophies.Earned(normal)==(i==6) && Trophies.Earned(mega)==(i==6 && !shuffle),"streak "+i);
            Check(!Trophies.Earned(A.A_TheEndPlague),"cheat mode awarded normal victory");
        }
        Console.WriteLine("Passed "+opt+" streak and reset");
    }
    static int Main(string[] args){
        root=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString());
        try {
            string data=args[0];
            using(scene=new Scene(Path.Combine(data,"level0.bin"))){
                TextStore.Load(scene,data);CLocalisationManager.Initialise();
                CLocalisationManager.ActiveLanguage="English";
                new TitleRoutes(scene,_=>{});SPPluginManager.InitialisePluginCallbacks();
                countries=File.ReadAllLines(Path.Combine(data,"countries.txt"));
                CheckPlatinum();
                CheckLegacyImport();
                Strain(Disease.ECheatType.SHUFFLE);
                Strain(Disease.ECheatType.LUCKY_DIP);
                Test("loss",D.BACTERIA,1,false,M.Classic,null);
                Test("casual",D.BACTERIA,0,true,M.Classic,null,A.A_TheEndPlague);
                Test("normal",D.BACTERIA,1,true,M.Classic,null,A.A_TheEndPlague,A.A_CompleteBacteria);
                Test("mega",D.BACTERIA,3,true,M.Classic,null,A.A_BacteriaMaster,A.A_CompleteBacteria);
                Test("xenolith",D.XENOLITH_TYPE,3,true,M.Classic,null,A.A_onevisiononepurpose,A.A_therecanbeonlyone);
                Test("official",D.VIRUS,1,true,M.Official,"measles",A.A_connectthedots);
                Test("anti-vax exclusion",D.BACTERIA,1,true,M.Official,"antivax");
                Test("highway",D.VIRUS,1,true,M.Official,"hell_on_earth",A.A_highwaytohell);
                Test("cure",D.CURE,0,true,M.Cure,"cure",A.A_bacteriacured);
            }
            return 0;
        }catch(Exception e){Console.Error.WriteLine(e);return 1;}
        finally{if(Directory.Exists(root))Directory.Delete(root,true);}
    }
}
