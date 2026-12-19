using System;
using System.Collections.Generic;
using UnityEngine;

namespace ChocolateCake {
    public static class AnimationBindings {
        static readonly Dictionary<IntPtr,Keyframe[]> curves=new Dictionary<IntPtr,Keyframe[]>();
        static int id;

        [Bind(typeof(AnimationCurve),"Internal_Create")]
        public static IntPtr Create(Keyframe[] keys) {
            var ordered=keys==null?new Keyframe[0]:(Keyframe[])keys.Clone();
            Array.Sort(ordered,(a,b)=>a.time.CompareTo(b.time));
            lock(curves) {
                var handle=new IntPtr(++id);
                curves.Add(handle,ordered);
                return handle;
            }
        }

        [Bind(typeof(AnimationCurve),"Internal_Destroy")]
        public static void Destroy(IntPtr handle) {
            lock(curves)curves.Remove(handle);
        }

        [Bind(typeof(AnimationCurve),"Evaluate_Injected")]
        public static float Evaluate(IntPtr handle,float at) {
            Keyframe[] keys;
            lock(curves)keys=curves[handle];
            if(keys.Length==0)return 0;
            if(at<=keys[0].time)return keys[0].value;
            for(int i=1;i<keys.Length;i++) {
                var right=keys[i];
                if(at>right.time)continue;
                var left=keys[i-1];
                if(at==right.time)return right.value;
                if(float.IsInfinity(left.outTangent) || float.IsInfinity(right.inTangent))return left.value;
                float interval=right.time-left.time;
                float t=(at-left.time)/interval;
                float a=t*t*(3-2*t),b=1-t;
                return (1-a)*left.value+a*right.value+
                    interval*(t*b*b*left.outTangent-t*t*b*right.inTangent);
            }
            return keys[keys.Length-1].value;
        }

        [Bind(typeof(RealTime),"get_time")]
        public static float Realtime(){return Time.unscaledTime;}
        [Bind(typeof(RealTime),"get_deltaTime")]
        public static float RealtimeDelta(){return Time.unscaledDeltaTime;}
    }
}
