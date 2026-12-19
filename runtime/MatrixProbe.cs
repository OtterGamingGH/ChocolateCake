using System;
using UnityEngine;

namespace ChocolateCake {
    public static class MatrixProbe {
        // Use the independent, point-by-point transform path as a numerical oracle.
        public static void Run(Scene scene) {
            ScrollClip.Verify();
            var m1=scene.UiMaterial(1,1,new byte[4]);
            var m2=scene.UiMaterial(1,1,new byte[4]);
            var tint=new Color(.2f,.4f,.6f,.8f);
            int key=Shader.PropertyToID("_Strength");
            m1.SetFloat(key,.25f);m1.color=tint;
            m1.SetTexture("_Mask",m2.mainTexture);
            if(m1.shader!=m2.shader || m1.shader.name!="Unlit/Transparent Colored" ||
                m1.GetFloat("_Strength")!=.25f || m2.GetFloat(key)!=0 || m1.color!=tint ||
                m1.GetTexture("_Mask")!=m2.mainTexture || m1.mainTexture==m2.mainTexture)
                throw new Exception("material state isolation");
            Platform.Status("Material checks passed for shader identity, floats, colors and textures");
            var a=scene.CreateUiObject("matrix test",null,Vector3.zero);
            var b=scene.CreateUiObject("child",a,new Vector3(31,-3,27));
            var c=scene.CreateUiObject("grandchild",b,new Vector3(0,0,-1));
            var t=c.transform;
            a.transform.localRotation=new Quaternion(0,0,.6f,.8f);
            b.transform.localRotation=new Quaternion(.8f,0,0,.6f);
            b.transform.localScale=new Vector3(.75f,-2,1.25f);
            var sample=new Vector3(43,27,15);
            float max=0;
            for(int i=0;i<64;i++){
                t.hasChanged=false;
                a.transform.localScale=new Vector3(1+i/32f,2f,-1f);
                a.transform.localPosition=new Vector3(600-i,400,i*.5f);
                if(!t.hasChanged)throw new Exception("child change flag");
                t.hasChanged=false;
                var point=t.TransformPoint(sample);
                var mapped=t.localToWorldMatrix.MultiplyPoint3x4(sample);
                var back=t.worldToLocalMatrix.MultiplyPoint3x4(point);
                max=Math.Max(max,Math.Max((mapped-point).magnitude,(back-t.InverseTransformPoint(point)).magnitude));
                if(t.hasChanged)throw new Exception("read changed public flag");
            }
            t.localPosition=t.localPosition;
            if(!t.hasChanged)throw new Exception("same-value assignment lost flag");
            double sum=0;
            var watch=System.Diagnostics.Stopwatch.StartNew();
            for(int i=0;i<100000;i++)sum+=t.localToWorldMatrix.m03+t.worldToLocalMatrix.m03;
            watch.Stop();
            Platform.Status("Matrix checks=64 maxError="+max+" pairs=100000 us="+
                (watch.ElapsedTicks*1000000/System.Diagnostics.Stopwatch.Frequency)+" checksum="+sum);
            UnityEngine.Object.Destroy(a);
            if(scene.Find("matrix test")==null)throw new Exception("Destroy ran too early");
            scene.FlushRemovals();
            if(scene.Find("matrix test")!=null || scene.Find("grandchild")!=null)throw new Exception("Destroy hierarchy");
            if(!(max<.001f))throw new Exception("matrix precision");
        }
    }
}
