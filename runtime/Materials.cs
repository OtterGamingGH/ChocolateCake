using System.Collections.Generic;
using UnityEngine;

namespace ChocolateCake {
    public sealed partial class Scene {
        internal sealed class MaterialState {
            internal Shader Program;
            internal Texture Main;
            internal Dictionary<int,float> Scalars;
            internal Dictionary<int,Color> Colors;
            internal Dictionary<int,Texture> Textures;
        }
        readonly Dictionary<int,MaterialState> materialStates=new Dictionary<int,MaterialState>();
        readonly Dictionary<string,Shader> programs=new Dictionary<string,Shader>();
        readonly Dictionary<int,string> shaderNames=new Dictionary<int,string>();
        internal string ShaderName(Shader shader){return shaderNames[shader.GetInstanceID()];}
        internal Shader Program(string name){
            Shader shader;
            if(!programs.TryGetValue(name,out shader)){
                int key=NewId();
                shader=Wrap<Shader>(key);
                programs.Add(name,shader);
                shaderNames.Add(key,name);
                Platform.Status("NGUI shader="+name+" pass="+(name.Contains("Premultiplied")?"One":"SrcAlpha")+"/OneMinusSrcAlpha");
            }
            return shader;
        }
        internal MaterialState State(Material material){return materialStates[material.GetInstanceID()];}
    }

    // UnityPlayer's native property setters operate on the material instance,
    // with an interned key. Retain the same isolation across shared programs.
    public static class MaterialBindings {
        [Bind(typeof(ColorUtility),"TryParseHtmlString")]
        public static bool ParseHtml(string value,out Color color){
            color=Color.clear;
            if(string.IsNullOrEmpty(value)||value[0]!='#')return false;
            string hex=value.Substring(1);
            if(hex.Length==3||hex.Length==4){
                var expanded=new System.Text.StringBuilder(8);
                foreach(char c in hex)expanded.Append(c).Append(c);
                hex=expanded.ToString();
            }
            if(hex.Length==6)hex+="ff";
            uint n;
            if(hex.Length!=8||!uint.TryParse(hex,System.Globalization.NumberStyles.AllowHexSpecifier,
                System.Globalization.CultureInfo.InvariantCulture,out n))return false;
            color=new Color32((byte)(n>>24),(byte)(n>>16),(byte)(n>>8),(byte)n);
            return true;
        }
        static readonly int MainTex=UiBindings.PropertyId("_MainTex");
        static readonly int Tint=UiBindings.PropertyId("_Color");
        static Scene.MaterialState Of(Material self){return Scene.Current.State(self);}
        [Bind(typeof(Material),"get_shader")]
        public static Shader ShaderOf(Material self){return Of(self).Program;}
        [Bind(typeof(Material),"get_color")]
        public static Color ColorOf(Material self){return ReadColor(self,Tint);}
        [Bind(typeof(Material),"set_color")]
        public static void SetColor(Material self,Color color){WriteColor(self,Tint,color);}
        [Bind(typeof(Material),"set_mainTexture")]
        public static void Main(Material self,Texture texture){Of(self).Main=texture;}
        [Bind(typeof(Material),"GetTextureImpl")]
        public static Texture ReadTexture(Material self,int id){
            var s=Of(self);Texture value;
            if(id==MainTex)return s.Main;
            return s.Textures!=null && s.Textures.TryGetValue(id,out value)?value:null;
        }
        [Bind(typeof(Material),"SetTextureImpl")]
        public static void WriteTexture(Material self,int id,Texture value){
            var s=Of(self);
            if(id==MainTex){s.Main=value;return;}
            if(s.Textures==null)s.Textures=new Dictionary<int,Texture>();
            s.Textures[id]=value;
        }
        [Bind(typeof(Material),"GetColorImpl")]
        public static Color ReadColor(Material self,int id){
            var s=Of(self);Color value;
            return s.Colors!=null && s.Colors.TryGetValue(id,out value)?value:id==Tint?Color.white:Color.clear;
        }
        [Bind(typeof(Material),"SetColorImpl")]
        public static void WriteColor(Material self,int id,Color value){
            var s=Of(self);
            if(s.Colors==null)s.Colors=new Dictionary<int,Color>();
            s.Colors[id]=value;
        }
        [Bind(typeof(Material),"GetFloatImpl")]
        public static float ReadFloat(Material self,int id){
            var s=Of(self);float value;
            return s.Scalars!=null && s.Scalars.TryGetValue(id,out value)?value:0;
        }
        [Bind(typeof(Material),"SetFloatImpl")]
        public static void WriteFloat(Material self,int id,float value){
            var s=Of(self);
            if(s.Scalars==null)s.Scalars=new Dictionary<int,float>();
            s.Scalars[id]=value;
        }
    }
}
