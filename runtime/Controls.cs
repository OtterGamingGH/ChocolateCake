using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using UnityEngine;
using Steamworks;

namespace ChocolateCake {
    public enum GameSound { Menu=1, Evolve, Devolve, Dna, Infect, Cure, Start, DnaSpawn, InfectSpawn, CureSpawn }
    public static class Platform {
        [MethodImpl(MethodImplOptions.InternalCall)] public static extern int WebBegin(string url);
        [MethodImpl(MethodImplOptions.InternalCall)] public static extern byte[] WebPoll(out int status);
        [MethodImpl(MethodImplOptions.InternalCall)] public static extern void WebCancel();
        [MethodImpl(MethodImplOptions.InternalCall)] public static extern void Score(int track);
        [MethodImpl(MethodImplOptions.InternalCall)] public static extern void Overview(int model,int blue);
        [MethodImpl(MethodImplOptions.InternalCall)] public static extern int UiLayer(int operation);
        public const int InvalidateLayer=0,BeginLayer=1,ReuseLayer=2,EndLayer=3;
        [MethodImpl(MethodImplOptions.InternalCall)] public static extern void Preview(int model,int blue);
        [MethodImpl(MethodImplOptions.InternalCall)] public static extern void Volume(int music,int effects);
        [MethodImpl(MethodImplOptions.InternalCall)] public static extern void Camera(float zoom,float x,float y,bool clouds,float phaseA,float phaseB,float period);
        [MethodImpl(MethodImplOptions.InternalCall)] public static extern float Pinch();
        [MethodImpl(MethodImplOptions.InternalCall)] public static extern int Touch(out int x,out int y);
        [MethodImpl(MethodImplOptions.InternalCall)] public static extern int BeginName(string title,string current);
        [MethodImpl(MethodImplOptions.InternalCall)] public static extern int ReadName(char[] buffer);
        [MethodImpl(MethodImplOptions.InternalCall)] private static extern void Phase(int phase);
        [System.Diagnostics.Conditional("CC_PROFILE")] public static void Profile(int phase){Phase(phase);}
        [MethodImpl(MethodImplOptions.InternalCall)] public static extern void PlaySound(GameSound sound);
        [MethodImpl(MethodImplOptions.InternalCall)] public static extern int Poll();
        [MethodImpl(MethodImplOptions.InternalCall)] public static extern void Menu(int page,int row);
        [MethodImpl(MethodImplOptions.InternalCall)] public static extern void OriginalTitle();
        [MethodImpl(MethodImplOptions.InternalCall)] public static extern int PlayIntro();
        [MethodImpl(MethodImplOptions.InternalCall)] public static extern void PresentNgui();
        [MethodImpl(MethodImplOptions.InternalCall)] public static extern bool RasterGlyph(byte[] font,int size,int code,int[] metrics,byte[] bitmap);
        [MethodImpl(MethodImplOptions.InternalCall)] public static extern void DrawNgui(int id,int revision,byte[] texture,int width,int height,float[] xyuv,byte[] tint,int vertices);
        [MethodImpl(MethodImplOptions.InternalCall)] public static extern void Status(string text);
        [MethodImpl(MethodImplOptions.InternalCall)] public static extern int Buttons();
        [MethodImpl(MethodImplOptions.InternalCall)] public static extern void CampaignCanvas(byte[] ids,uint[] colors,short[] markers,int count,int x,int y,int selected);
        [MethodImpl(MethodImplOptions.InternalCall)] public static extern void DrawMap(byte[] ids,int x,int y,int selected);
        [MethodImpl(MethodImplOptions.InternalCall)] public static extern float Stick(int axis);
    }
    public static class Controls {
        static readonly Dictionary<ESteamControllerDigitalAction,int> digital=new Dictionary<ESteamControllerDigitalAction,int>();
        static readonly Dictionary<ESteamControllerAnalogAction,int> analog=new Dictionary<ESteamControllerAnalogAction,int>();
        public static ESteamControllerActionSet Set;
        static string Prefix {
            get {
                switch(Set) {
                    case ESteamControllerActionSet.MainGame: return "main_";
                    case ESteamControllerActionSet.DiseaseScreen: return "disease_";
                    case ESteamControllerActionSet.WorldScreen: return "world_";
                    default: return "menu_";
                }
            }
        }
        public static void Load(string path) {
            foreach(var line in File.ReadAllLines(path)) {
                var p=line.Split('\t');
                if (p[2]=="left_stick" || p[2]=="right_stick") {
                    var action=(ESteamControllerAnalogAction)Enum.Parse(typeof(ESteamControllerAnalogAction),p[1]);
                    analog[action]=p[2]=="left_stick" ? 0 : 2;
                } else {
                    var action=(ESteamControllerDigitalAction)Enum.Parse(typeof(ESteamControllerDigitalAction),p[1]);
                    int old; digital.TryGetValue(action,out old); digital[action]=old | (1<<int.Parse(p[2]));
                }
            }
        }
        [Bind(typeof(SteamInput),"GetDigitalActionData")]
        public static InputDigitalActionData_t Digital(InputHandle_t controller,InputDigitalActionHandle_t handle) {
            var a=(ESteamControllerDigitalAction)(ulong)handle;
            int mask; var data=new InputDigitalActionData_t();
            if((ulong)controller==1 && digital.TryGetValue(a,out mask) && a.ToString().StartsWith(Prefix,StringComparison.Ordinal)) {
                int held=Platform.Buttons();
                if(Set==ESteamControllerActionSet.MainGame) held=(held & ~48) | ((held & 48)<<2);
                data.bActive=1; data.bState=(byte)((mask & held)!=0 ? 1 : 0);
            }
            return data;
        }
        [Bind(typeof(SteamInput),"GetAnalogActionData")]
        public static InputAnalogActionData_t Analog(InputHandle_t controller,InputAnalogActionHandle_t handle) {
            var a=(ESteamControllerAnalogAction)(ulong)handle;
            int axis; var data=new InputAnalogActionData_t();
            if((ulong)controller==1 && analog.TryGetValue(a,out axis) && a.ToString().StartsWith(Prefix,StringComparison.Ordinal)){
                data.bActive=1; data.x=Platform.Stick(axis); data.y=Platform.Stick(axis+1);
                data.eMode=axis==0 ? EInputSourceMode.k_EInputSourceMode_JoystickMove : EInputSourceMode.k_EInputSourceMode_JoystickMouse;
            }
            return data;
        }
        const BindingFlags Fields=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
        public static CSteamControllerManager Open(Scene scene) {
            var manager=new CSteamControllerManager();
            scene.Attach(manager,scene.ControllerId);
            Type t=manager.GetType();
            t.GetMethod("Awake",Fields).Invoke(manager,null);
            // The desktop Initialize() also registers Steam chat with CActionManager.
            // This slice sets up the local controller and the same handle dictionaries.
            t.GetField("controllerDetected",Fields).SetValue(manager,true);
            t.GetField("activeControllerHandle",Fields).SetValue(manager,new InputHandle_t(1));
            var d=(Dictionary<ESteamControllerDigitalAction,InputDigitalActionHandle_t>)t.GetField("digitalActionHandles",Fields).GetValue(manager);
            foreach(ESteamControllerDigitalAction a in Enum.GetValues(typeof(ESteamControllerDigitalAction))) d[a]=new InputDigitalActionHandle_t((ulong)a);
            var b=(Dictionary<ESteamControllerAnalogAction,InputAnalogActionHandle_t>)t.GetField("analogActionHandles",Fields).GetValue(manager);
            foreach(ESteamControllerAnalogAction a in Enum.GetValues(typeof(ESteamControllerAnalogAction))) b[a]=new InputAnalogActionHandle_t((ulong)a);
            return manager;
        }
        public static void Select(CSteamControllerManager m, ESteamControllerActionSet set) {
            Set=set;
            m.GetType().GetProperty("currentActionSet",Fields).GetSetMethod(true).Invoke(m,new object[]{set});
        }
    }
}
