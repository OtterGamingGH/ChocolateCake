using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using D=Disease.EDiseaseType;
namespace ChocolateCake {
    public sealed partial class GameHud {
        CGSScreen setupScreen;
        CGSDiseaseSubScreen diseaseScreen;
        readonly List<CGSDiseaseSelectButton> livingChoices=new List<CGSDiseaseSelectButton>();
        readonly List<D> unlockedTypes=new List<D>();
        Func<D,CGSDiseaseSelectButton> buttonFor;
        Func<bool> confirm;
        Func<float> calculate;
        Func<D[]> activeTypes;
        const BindingFlags instanceFields=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
        void Link(string name,object value){
            typeof(CGSDiseaseSubScreen).GetField(name,instanceFields).SetValue(diseaseScreen,value);
        }
        T Original<T>(string name) where T:class{
            return Delegate.CreateDelegate(typeof(T),diseaseScreen,typeof(CGSDiseaseSubScreen).GetMethod(name,instanceFields)) as T;
        }
        void ConnectDiseaseScreen(){
            if(diseaseScreen!=null)return;
            PreparePicker();
            setupScreen=new CGSScreen();
            diseaseScreen=new CGSDiseaseSubScreen();
            scene.AttachComponent(setupScreen,scene.NewId(),pickerRoot.GetInstanceID());
            scene.AttachComponent(diseaseScreen,scene.NewId(),pickerRoot.GetInstanceID());
            Link("gameSetupScreen",setupScreen);
            Link("buttons",livingChoices);
            typeof(CGSScreen).GetField("<DiseaseTypesUnlocked>k__BackingField",instanceFields).SetValue(setupScreen,unlockedTypes);
            buttonFor=Original<Func<D,CGSDiseaseSelectButton>>("GetButton");
            activeTypes=Original<Func<D[]>>("get_allDiseases");
            confirm=Original<Func<bool>>("ChooseOption");
            calculate=Original<Func<float>>("GetProgress");
        }
        public D[] ActiveTypes(bool cure){
            ConnectDiseaseScreen();
            Link("isCureScreen",cure);
            return activeTypes();
        }
        public float DiseaseProgress(bool[] locked){
            var diseases=ActiveTypes(false);
            if(diseases.Length!=locked.Length)throw new InvalidOperationException("Selector size");
            unlockedTypes.Clear();
            for(int i=0;i<locked.Length;i++)if(!locked[i])unlockedTypes.Add(diseases[i]);
            float value=calculate();
            Platform.Status("Original CGSDiseaseSubScreen.GetProgress "+unlockedTypes.Count+"/"+diseases.Length);
            return value;
        }
        public bool AcceptDisease(int model,D kind,bool locked,out D result){
            ConnectDiseaseScreen();
            Link("isCureScreen",false);
            Choice view;
            if(!choices.TryGetValue(model,out view))choices[model]=view=MakeChoice(model,kind,false);
            var b=view.Button;
            if(!view.Initialized || b.locked!=locked)b.SetLocked(locked);
            // The virtualized list keeps only the instantiated disease rows.
            // Exclude the scenario gateway and duplicate Cure entries.
            livingChoices.Clear();
            foreach(var pair in choices)if(pair.Key<32)livingChoices.Add(pair.Value.Button);
            var target=buttonFor(kind);
            if(!ReferenceEquals(target,b))throw new InvalidOperationException("Wrong disease prefab "+kind);
            Link("selected",target);
            Link("selectedType",kind);
            // Geometry has already been selected by the native preview pass.
            Link("backgroundType",(D?)kind);
            bool ok=confirm();
            result=setupScreen.DiseaseType;
            Platform.Status("Original CGSDiseaseSubScreen.ChooseOption disease="+kind+" accepted="+ok);
            return ok;
        }
    }
}
