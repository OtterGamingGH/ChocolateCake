using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;
using ChocolateCake;

class Player {
    static void Check(bool condition,string detail) {
        if(!condition)throw new InvalidOperationException(detail);
    }
    static void CheckScene(Scene scene,CSteamControllerManager controller) {
        var obj=GameObject.Find("SteamControllerManager");
        Check(obj!=null && obj.GetInstanceID()==5929,"level0 controller lookup");
        Check(object.ReferenceEquals(controller.gameObject,obj),"component owner");
        Check(object.ReferenceEquals(controller.transform,obj.transform),"transform identity");
        var tr=obj.transform;
        var nested=GameObject.Find("/UIRoot/NGUICamera/Panel");
        var parent=nested.transform.parent;
        if(parent!=null) {
            Check(object.ReferenceEquals(parent.Find(nested.name),nested.transform),"relative lookup");
            parent.gameObject.SetActive(false);
            Check(!nested.activeInHierarchy && GameObject.Find("/UIRoot/NGUICamera/Panel")==null,"inactive ancestor");
            parent.gameObject.SetActive(true);
        }
        var mesh=GameObject.Find("/WorldMap/LowPolyCountries/iceland").transform;
        var sample=new Vector3(5,2,-3);
        var world=mesh.TransformPoint(sample);
        Check((mesh.InverseTransformPoint(world)-sample).sqrMagnitude<0.00001f,"country inverse transform");
        Check((mesh.localToWorldMatrix.MultiplyPoint3x4(sample)-world).sqrMagnitude<0.00001f,"country world matrix");
        var saved=tr.localPosition;
        tr.localPosition=new Vector3(3,4,5);
        Check(tr.localPosition.y==4,"transform write"); tr.localPosition=saved;
        var t=controller.GetType();
        const BindingFlags flags=BindingFlags.Static|BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
        var centre=(Vector3)t.GetProperty("ScreenCenter",flags).GetValue(controller,null);
        Check(centre.x==480 && centre.y==272,"game screen centre");
        var hit=t.GetMethod("IsPositionOnScreen",flags);
        Check((bool)hit.Invoke(controller,new object[]{centre}) &&
            !(bool)hit.Invoke(controller,new object[]{new Vector3(961,0,0)}),"game cursor bounds");
        float spring=NGUIMath.SpringLerp(10f,0.1f);
        Check(spring>0.633f && spring<0.635f,"NGUI spring");
        Platform.Status("Loaded "+scene.Count+" level0 objects. Original controller Awake and cursor checks passed.");
    }
    static int Main(string[] args) {
        try {
            Platform.Status("Managed startup scene=level0.bin runtime="+Environment.Version);
            using(var scene=new Scene(Path.Combine(args[0],"level0.bin"))) {
                TextStore.Load(scene,args[0]);
                CLocalisationManager.Initialise();
                CLocalisationManager.ActiveLanguage="English";
                Check(CLocalisationManager.GetTextFromLanguage("English","Algeria")=="Algeria","original localisation table");
                Controls.Load(Path.Combine(args[0],"bindings.tsv"));
                var manager=Controls.Open(scene);
                CheckScene(scene,manager);
                if(Environment.GetEnvironmentVariable("CC_MATRIX_TEST")=="1")MatrixProbe.Run(scene);
                SPPluginManager.InitialisePluginCallbacks();
                var probe=new SPDiseaseData();
                SPDiseaseExternal.SetEvoPoints(probe,37);
                SPDiseaseExternal.SetTurn(probe,9);
                Check(probe._evoPoints==37 && probe._turnNumber==9,"single-player plugin record layout");
                Platform.Status("Single-player plugin connected.");
                using(var menu=new Menu(scene,manager,args.Length>2?args[2]:args[0],args[1],args[0])) {
                    menu.Warmup();
                    int playback=Platform.PlayIntro();
                    if(playback<0)return playback==-1?0:12;
                    menu.Present();
                    Platform.Status("Title presented. Waiting for input.");
                    while(Platform.Poll()!=0){
                        Platform.Profile(0);
                        if(Time.frameCount%600==0)Platform.Status("Managed frame="+Time.frameCount+
                            " heap="+GC.GetTotalMemory(false)+" collections="+GC.CollectionCount(0)+
                            " widgets="+UIWidget.list.size+" panels="+UIPanel.list.size);
                        bool running=menu.Update();
                        scene.FlushRemovals();
                        if(running)menu.Present();
                        Platform.Profile(-1);
                        if(!running)break;
                    }
                }

            }
            if(args.Length>2 && args[2]=="--check-ngui")
                Check(UIWidget.list.size==0 && UIPanel.list.size==0,"NGUI lifecycle cleanup");
            Platform.Status("ChocolateCake checks passed."); return 0;
        } catch(Exception e) {Platform.Status(e.ToString()); return 1;}
    }
}
