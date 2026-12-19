using System;
using System.IO;
using System.Reflection;
using System.Runtime.Serialization;
using UnityEngine;

namespace ChocolateCake {
    // Bind only the material/scene boundary. Advance the original Flow.dll
    // and Evolved's game-speed component, including the half-cycle offset.
    public sealed class SeaFlow {
        readonly Material water;
        readonly GameObject owner;
        bool first=true;
        public void Close(){UnityEngine.Object.Destroy(owner);}
        readonly Action tick,changeSpeed;
        readonly int offset=Shader.PropertyToID("_FlowMapOffset");
        readonly int length=Shader.PropertyToID("_PhaseLength");
        int lastSpeed=-1;
        const BindingFlags Members=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
        static Action Callback(object self,string name){
            return (Action)Delegate.CreateDelegate(typeof(Action),self,self.GetType().GetMethod(name,Members));
        }
        public SeaFlow(Scene scene,string content){
            string path=Path.Combine(content,"media","flow.bin");
            if(!File.Exists(path))path=Path.Combine("app0:","sce_sys","media","flow.bin");
            float speed,period;
            using(var r=new BinaryReader(File.OpenRead(path))){
                if(r.ReadUInt32()!=0x31304c46)throw new InvalidDataException("Flow material");
                speed=r.ReadSingle();period=r.ReadSingle();
                if(!(speed>0&&speed<10&&period>0&&period<20))throw new InvalidDataException("Flow settings");
            }
            owner=scene.CreateUiObject("world_planeSea_Flow",null,Vector3.zero);
            var controller=(FlowController)FormatterServices.GetUninitializedObject(typeof(FlowController));
            var adapter=(FlowSpeedController)FormatterServices.GetUninitializedObject(typeof(FlowSpeedController));
            scene.AttachComponent(controller,scene.NewId(),owner.GetInstanceID());
            scene.AttachComponent(adapter,scene.NewId(),owner.GetInstanceID());
            water=scene.UiMaterial(1,1,new byte[4],"Vacuum/Flow/No_Base/Flow_BumpSpecular");
            controller.speed=speed;controller.phaseLength=period;
            typeof(FlowController).GetField("material",Members).SetValue(controller,water);
            typeof(FlowSpeedController).GetField("system",Members).SetValue(adapter,controller);
            typeof(FlowSpeedController).GetField("baseSpeed",Members).SetValue(adapter,speed);
            tick=Callback(controller,"Update");changeSpeed=Callback(adapter,"UpdateSpeed");
            Platform.Status("Original Flow.dll speed="+speed+" phaseLength="+period);
        }
        public void Update(int actualSpeed){
            if(lastSpeed!=actualSpeed){lastSpeed=actualSpeed;changeSpeed();}
            tick();
        }
        public void Draw(float zoom,float x,float y,bool clouds){
            var v=water.GetVector(offset);
            // The original shader receives HALF the cycle in _PhaseLength.
            float half=water.GetFloat(length);
            if(first){
                if(!(half>0 && Math.Abs(Math.Abs(v.y-v.x)-half)<.0001f))
                    throw new InvalidDataException("Invalid water phases");
                Platform.Status("Sea flow uniforms phaseA="+v.x+" phaseB="+v.y+" half="+half);
                first=false;
            }
            Platform.Camera(zoom,x,y,clouds,v.x,v.y,half*2);
        }
    }
}
