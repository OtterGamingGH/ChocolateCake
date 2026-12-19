using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.Serialization;
using UnityEngine;

namespace ChocolateCake {
    public sealed partial class Scene {
        sealed class Routine {
            internal readonly MonoBehaviour Owner;
            internal readonly IEnumerator Root;
            internal readonly Stack<IEnumerator> Stack=new Stack<IEnumerator>();
            internal readonly Coroutine Handle;
            internal int Frame;
            internal float Wake;
            internal CustomYieldInstruction Yield;
            internal Routine(MonoBehaviour owner,IEnumerator root) {
                Owner=owner;Root=root;Stack.Push(root);
                Handle=(Coroutine)FormatterServices.GetUninitializedObject(typeof(Coroutine));
            }
        }

        readonly List<Routine> routines=new List<Routine>();
        static readonly FieldInfo seconds=typeof(WaitForSeconds).GetField("m_Seconds",BindingFlags.Instance|BindingFlags.NonPublic);

        internal Coroutine StartRoutine(MonoBehaviour owner,IEnumerator enumerator) {
            if(enumerator==null)throw new ArgumentNullException("enumerator");
            var routine=new Routine(owner,enumerator);
            routines.Add(routine);
            if(!Advance(routine)) {
                routines.Remove(routine);
                return null;
            }
            return routine.Handle;
        }

        internal void StopRoutines(MonoBehaviour owner,IEnumerator enumerator) {
            for(int i=routines.Count-1;i>=0;i--) {
                var routine=routines[i];
                if(!ReferenceEquals(routine.Owner,owner) || enumerator!=null && !ReferenceEquals(routine.Root,enumerator))continue;
                routines.RemoveAt(i);
                while(routine.Stack.Count!=0) (routine.Stack.Pop() as IDisposable)?.Dispose();
            }
        }

        bool Advance(Routine task) {
            while(task.Stack.Count!=0) {
                var current=task.Stack.Peek();
                if(!current.MoveNext()) {
                    task.Stack.Pop();
                    (current as IDisposable)?.Dispose();
                    continue;
                }
                object result=current.Current;
                task.Frame=Time.frameCount+1;
                task.Wake=0;
                task.Yield=result as CustomYieldInstruction;
                if(result==null || result is WaitForEndOfFrame || result is WaitForFixedUpdate || task.Yield!=null)return true;
                var wait=result as WaitForSeconds;
                if(wait!=null) {
                    task.Wake=Time.time+(float)seconds.GetValue(wait);
                    return true;
                }
                var child=result as IEnumerator;
                if(child!=null) {
                    task.Stack.Push(child);
                    continue;
                }
                throw new NotSupportedException("Coroutine yield: "+result.GetType().FullName);
            }
            return false;
        }

        internal void TickRoutines() {
            for(int i=routines.Count-1;i>=0;i--) {
                var next=routines[i];
                if(Time.frameCount<next.Frame || Time.time<next.Wake || next.Yield!=null && next.Yield.keepWaiting)continue;
                if(!Advance(next))routines.Remove(next);
            }
        }
    }

    public static class CoroutineBindings {
        [Bind(typeof(MonoBehaviour),"StartCoroutine")]
        public static Coroutine Start(MonoBehaviour owner,IEnumerator routine){return Scene.Current.StartRoutine(owner,routine);}
        [Bind(typeof(MonoBehaviour),"StopCoroutine")]
        public static void Stop(MonoBehaviour owner,IEnumerator routine){Scene.Current.StopRoutines(owner,routine);}
        [Bind(typeof(MonoBehaviour),"StopAllCoroutines")]
        public static void StopAll(MonoBehaviour owner){Scene.Current.StopRoutines(owner,null);}
        [Bind(typeof(Coroutine),"ReleaseCoroutine")]
        public static void Release(IntPtr pointer) {}
    }
}
