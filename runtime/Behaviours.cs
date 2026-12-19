using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UObj=UnityEngine.Object;

namespace ChocolateCake {
    public sealed partial class Scene {
        internal sealed class BehaviourState {
            static readonly Dictionary<Type,MethodInfo[]> Messages=new Dictionary<Type,MethodInfo[]>();
            static readonly string[] Names={"Awake","OnEnable","Start","Update","OnDisable","OnDestroy"};
            internal readonly MonoBehaviour Component;
            internal readonly Node Owner;
            internal bool Enabled=true, Active;
            bool awake, awakening, started, destroyed;
            int lastTick=-1;
            readonly Action[] callbacks=new Action[Names.Length];

            internal BehaviourState(MonoBehaviour component,Node owner) {
                Component=component;
                Owner=owner;
                var type=component.GetType();
                MethodInfo[] methods;
                if(!Messages.TryGetValue(type,out methods)) {
                    methods=new MethodInfo[Names.Length];
                    for(int i=0;i<Names.Length;i++) {
                        for(var parent=type;parent!=typeof(MonoBehaviour);parent=parent.BaseType) {
                            const BindingFlags flags=BindingFlags.DeclaredOnly|BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
                            var method=parent.GetMethod(Names[i],flags,null,Type.EmptyTypes,null);
                            if(method==null) continue;
                            methods[i]=method;
                            break;
                        }
                    }
                    Messages.Add(type,methods);
                }
                for(int i=0;i<methods.Length;i++) {
                    if(methods[i]!=null)
                        callbacks[i]=(Action)Delegate.CreateDelegate(typeof(Action),component,methods[i]);
                }
            }

            internal void Synchronize(Scene scene) {
                if(destroyed || awakening)return;
                if(!awake && scene.Active(Owner)) {
                    awake=true;
                    awakening=true;
                    try {callbacks[0]?.Invoke();}
                    finally {awakening=false;}
                }
                bool next=awake && Enabled && scene.Active(Owner);
                if(next==Active)return;
                Active=next;
                callbacks[next?1:4]?.Invoke();
            }

            internal bool HasTickCallbacks {get{return callbacks[2]!=null || callbacks[3]!=null;}}

            internal void Tick(int frame) {
                if(!Active||lastTick==frame)return;
                lastTick=frame;
                if(!started) {
                    started=true;
                    callbacks[2]?.Invoke();
                }
                if(Active)callbacks[3]?.Invoke();
            }

            internal void Destroy() {
                destroyed=true;
                if(Active) {
                    Active=false;
                    callbacks[4]?.Invoke();
                }
                if(awake)callbacks[5]?.Invoke();
            }
        }

        readonly Dictionary<int,BehaviourState> managedBehaviours=new Dictionary<int,BehaviourState>();
        readonly List<BehaviourState> lifecycle=new List<BehaviourState>();
        // Keep full registration order for visibility/destruction. A component
        // with neither Start nor Update has no per-frame work to schedule.
        readonly List<BehaviourState> tickLifecycle=new List<BehaviourState>();
        int nextObjectId=-1000000;

        internal GameObject CreateUiObject(string name,GameObject parent,Vector3 position) {
            var owner=parent==null?null:Of(parent);
            var node=new Node {
                GameId=nextObjectId--, TransformId=nextObjectId--,
                Parent=owner==null?0:owner.TransformId, Children=new int[0],
                Name=name, Active=true, TransformChanged=true,
                Position=position, Scale=Vector3.one, Rotation=Quaternion.identity
            };
            nodes.Add(node.GameId,node);
            nodes.Add(node.TransformId,node);
            ordered.Add(node);
            if(owner!=null) {
                Array.Resize(ref owner.Children,owner.Children.Length+1);
                owner.Children[owner.Children.Length-1]=node.TransformId;
            }
            return Game(node);
        }

        internal void AddBehaviour(GameObject owner,MonoBehaviour component) {
            int id=nextObjectId--;
            var node=Of(owner);
            AttachComponent(component,id,node.GameId);
            var entry=new BehaviourState(component,node);
            managedBehaviours.Add(id,entry);
            lifecycle.Add(entry);
            if(entry.HasTickCallbacks)tickLifecycle.Add(entry);
            if(node.Behaviours==null) node.Behaviours=new List<BehaviourState>();
            node.Behaviours.Add(entry);
            entry.Synchronize(this);
        }

        internal void SetActive(Node node,bool value) {
            if(node.Active==value) return;
            node.Active=value;
            // Publish the change before any callbacks inspect descendant visibility.
            InvalidateHierarchyActivity();
            RefreshVisibility(node);
        }

        void RefreshVisibility(Node node) {
            if(node.Behaviours!=null) {
                foreach(var entry in node.Behaviours) entry.Synchronize(this);
            }
            foreach(int child in node.Children) RefreshVisibility(nodes[child]);
        }

        internal bool GetEnabled(Behaviour component) {
            BehaviourState state;
            return !managedBehaviours.TryGetValue(component.GetInstanceID(),out state) || state.Enabled;
        }

        internal void SetEnabled(Behaviour component,bool value) {
            var state=managedBehaviours[component.GetInstanceID()];
            state.Enabled=value;
            state.Synchronize(this);
        }

        internal Component FindComponent(Node owner,Type type) {
            if(type.IsAssignableFrom(typeof(Transform))) return Tr(owner);
            if(owner.Components!=null) {
                foreach(var component in owner.Components) {
                    if(type.IsInstanceOfType(component)) return component;
                }
            }
            return null;
        }

        internal Component FindInChildren(Node owner,Type type) {
            var own=FindComponent(owner,type);
            if(own!=null)return own;
            foreach(int child in owner.Children) {
                if(!nodes[child].Active)continue;
                var match=FindInChildren(nodes[child],type);
                if(match!=null)return match;
            }
            return null;
        }

        internal UObj[] FindObjects(Type type,bool includeInactive) {
            var results=new List<UObj>();
            foreach(var node in ordered) {
                if(!includeInactive && !Active(node)) continue;
                if(type.IsAssignableFrom(typeof(GameObject))) results.Add(Game(node));
                if(type.IsAssignableFrom(typeof(Transform))) results.Add(Tr(node));
                if(node.Components==null) continue;
                foreach(var component in node.Components)
                    if(type.IsInstanceOfType(component)) results.Add(component);
            }
            var result=(UObj[])Array.CreateInstance(type,results.Count);
            results.CopyTo(result);
            return result;
        }

        internal void TransformChanged(Node node,bool invalidate=true) {
            if(invalidate && node.Matrices!=null)node.Matrices.Valid=0;
            node.TransformChanged=true;
            foreach(int child in node.Children) TransformChanged(nodes[child],invalidate);
        }

        // Some live widgets advance between rendered frames. A later full
        // UI tick in the same frame must not advance that widget again.
        internal void TickUiBehaviour(MonoBehaviour component) {
            managedBehaviours[component.GetInstanceID()].Tick(Time.frameCount);
        }
        int uiFrame=-1;
        public void TickUi() {
            int frame=Time.frameCount;
            if(frame==uiFrame)return;
            uiFrame=frame;
            TickRoutines();
            int count=tickLifecycle.Count;
            for(int i=0;i<count;i++)tickLifecycle[i].Tick(frame);
        }

        void UnscheduleBehaviour(BehaviourState entry) {
            lifecycle.Remove(entry);
            if(entry.HasTickCallbacks)tickLifecycle.Remove(entry);
        }

        void DisposeBehaviours() {
            for(int i=lifecycle.Count-1;i>=0;i--) lifecycle[i].Destroy();
        }
    }

    public static class BehaviourBindings {
        static Scene Current {get{return Scene.Current;}}
        [Bind(typeof(Application),"get_isPlaying")] public static bool IsPlaying(){return true;}
        [Bind(typeof(Behaviour),"get_enabled")] public static bool Enabled(Behaviour self){return Current.GetEnabled(self);}
        [Bind(typeof(Behaviour),"set_enabled")] public static void SetEnabled(Behaviour self,bool value){Current.SetEnabled(self,value);}
        [Bind(typeof(Behaviour),"get_isActiveAndEnabled")] public static bool IsActiveAndEnabled(Behaviour self){
            return Current.GetEnabled(self) && Current.Active(Current.Of(self));
        }
        [Bind(typeof(GameObject),"get_layer")] public static int Layer(GameObject self){return Current.Of(self).Layer;}
        [Bind(typeof(GameObject),"set_layer")] public static void SetLayer(GameObject self,int layer){Current.Of(self).Layer=layer;}
        [Bind(typeof(GameObject),"GetComponent")] public static Component Get(GameObject self,Type type){
            return Current.FindComponent(Current.Of(self),type);
        }
        [Bind(typeof(GameObject),"GetComponent")] public static T Get<T>(GameObject self){return (T)(object)Get(self,typeof(T));}
        [Bind(typeof(Component),"GetComponent")] public static T Get<T>(Component self){
            return (T)(object)Current.FindComponent(Current.Of(self),typeof(T));
        }
        [Bind(typeof(Component),"GetComponentInChildren")]
        public static T GetFromChildren<T>(Component self){
            return (T)(object)Current.FindInChildren(Current.Of(self),typeof(T));
        }
        [Bind(typeof(UObj),"FindObjectsOfType")] public static UObj[] FindObjects(Type type,bool includeInactive){
            return Current.FindObjects(type,includeInactive);
        }
        [Bind(typeof(Transform),"get_hasChanged")] public static bool HasChanged(Transform self){return Current.Of(self).TransformChanged;}
        [Bind(typeof(Transform),"set_hasChanged")] public static void SetHasChanged(Transform self,bool value){Current.Of(self).TransformChanged=value;}
    }
}
