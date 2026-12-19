using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using System.Text;
using UnityEngine;
using UObj = UnityEngine.Object;

namespace ChocolateCake {
    // Native object records have their 32-bit instance ID at offset zero.
    // Wrap only requested nodes. The hierarchy is fully loaded before callbacks.
    public sealed partial class Scene : IDisposable {
        internal sealed class Node {
            internal int GameId, TransformId, Parent;
            internal int[] Children;
            internal string Name;
            internal bool Active;
            internal bool TransformChanged;
            internal Transforms.Cache Matrices;
            internal int Layer;
            internal List<Component> Components;
            internal List<BehaviourState> Behaviours;
            internal Vector3 Position, Scale;
            internal Quaternion Rotation;
            internal GameObject Game;
            internal Transform Transform;
        }
        internal static Scene Current;
        readonly Dictionary<int,Node> nodes = new Dictionary<int,Node>();
        readonly List<Node> ordered = new List<Node>();
        readonly List<UObj> wrappers = new List<UObj>();
        readonly List<IntPtr> blocks=new List<IntPtr>();
        int used;
        internal int ControllerGameId, ControllerId;
        static readonly FieldInfo ptr = typeof(UObj).GetField("m_CachedPtr",BindingFlags.NonPublic|BindingFlags.Instance);
        public int Count { get { return ordered.Count; } }
        static Vector3 Vector(BinaryReader r) { return new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle()); }
        public Scene(string path) {
            using (var r = new BinaryReader(File.OpenRead(path))) {
                if (Encoding.ASCII.GetString(r.ReadBytes(4))!="CCS1") throw new InvalidDataException();
                int n = r.ReadInt32();
                if (n<=0 || n>1000000) throw new InvalidDataException("node count");
                ControllerGameId=r.ReadInt32(); ControllerId=r.ReadInt32();
                for (int i=0;i<n;i++) {
                    var node=new Node();
                    node.GameId=r.ReadInt32(); node.TransformId=r.ReadInt32(); node.Parent=r.ReadInt32();
                    int length=r.ReadInt32(); node.Active=r.ReadBoolean();
                    node.Name=Encoding.UTF8.GetString(r.ReadBytes(length)); node.Position=Vector(r);
                    node.Rotation=new Quaternion(r.ReadSingle(),r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
                    node.Scale=Vector(r); node.Children=new int[r.ReadInt32()];
                    for(int j=0;j<node.Children.Length;j++) node.Children[j]=r.ReadInt32();
                    nodes.Add(node.GameId,node); nodes.Add(node.TransformId,node); ordered.Add(node);
                }
            }
            nodes.Add(ControllerId,nodes[ControllerGameId]);
            Current=this;
        }
        internal void Attach(UObj obj,int id) {
            if ((used%256)==0) blocks.Add(Marshal.AllocHGlobal(256*4));
            IntPtr address=IntPtr.Add(blocks[used/256],4*(used%256));
            used++;
            Marshal.WriteInt32(address,id); ptr.SetValue(obj,address); wrappers.Add(obj);
        }
        internal void AttachComponent(Component component,int id,int owner) {
            var node=nodes[owner];
            nodes.Add(id,node);
            if(node.Components==null) node.Components=new List<Component>();
            node.Components.Add(component);
            Attach(component,id);
        }
        internal Node Of(UObj obj) { return nodes[obj.GetInstanceID()]; }
        T Wrap<T>(int id) where T:UObj {
            var obj=(T)FormatterServices.GetUninitializedObject(typeof(T)); Attach(obj,id); return obj;
        }
        internal GameObject Game(Node n) {
            if (ReferenceEquals(n.Game,null)) n.Game=Wrap<GameObject>(n.GameId);
            return n.Game;
        }
        internal Transform Tr(Node n) {
            if (ReferenceEquals(n.Transform,null)) n.Transform=Wrap<Transform>(n.TransformId);
            return n.Transform;
        }
        internal Node Parent(Node n) { return n.Parent==0 ? null : nodes[n.Parent]; }
        internal Node Child(Node n,int index) { return nodes[n.Children[index]]; }
        internal bool Active(Node n) {
            for (; n!=null; n=Parent(n)) if (!n.Active) return false;
            return true;
        }
        internal Node Descend(Node node,string[] parts,int start,bool activeOnly) {
            if(start==parts.Length) return node;
            foreach(int id in node.Children) {
                var child=nodes[id];
                if (child.Name!=parts[start] || (activeOnly && !child.Active)) continue;
                var found=Descend(child,parts,start+1,activeOnly);
                if(found!=null) return found;
            }
            return null;
        }
        internal GameObject Find(string path) {
            if(string.IsNullOrEmpty(path)) return null;
            bool rooted=path[0]=='/';
            string[] parts=(rooted ? path.Substring(1):path).Split('/');
            foreach(var n in ordered) {
                if ((rooted && n.Parent!=0) || n.Name!=parts[0] || !Active(n)) continue;
                var found=Descend(n,parts,1,true);
                if(found!=null) return Game(found);
            }
            return null;
        }
        public void Dispose() {
            if(Current!=this) return;
            try { DisposeBehaviours(); }
            finally {
                foreach(var item in wrappers) ptr.SetValue(item,IntPtr.Zero);
                foreach(var block in blocks)Marshal.FreeHGlobal(block);
                Current=null;
            }
        }
    }

    [AttributeUsage(AttributeTargets.Method)]
    public sealed class BindAttribute : Attribute {
        public BindAttribute(Type owner,string method) {}
        public BindAttribute(Type moduleAnchor,string method,string internalType) {}
    }
    public static class SceneCalls {
        static Scene S {get{return Scene.Current;}}
        [Bind(typeof(GameObject),"Find")] public static GameObject Find(string path){return S.Find(path);}
        [Bind(typeof(UObj),"get_name")] public static string Name(UObj self){return self is Shader ? S.ShaderName((Shader)self) : self is TextAsset ? TextStore.Name((TextAsset)self) : S.Of(self).Name;}
        [Bind(typeof(Component),"get_gameObject")] public static GameObject Game(Component self){return S.Game(S.Of(self));}
        [Bind(typeof(Component),"get_transform")] public static Transform ComponentTransform(Component self){return S.Tr(S.Of(self));}
        [Bind(typeof(GameObject),"get_transform")] public static Transform TransformOf(GameObject self){return S.Tr(S.Of(self));}
        [Bind(typeof(GameObject),"get_activeSelf")] public static bool ActiveSelf(GameObject self){return S.Of(self).Active;}
        [Bind(typeof(GameObject),"get_activeInHierarchy")] public static bool ActiveInHierarchy(GameObject self){return S.Active(S.Of(self));}
        [Bind(typeof(GameObject),"SetActive")] public static void SetActive(GameObject self,bool value){S.SetActive(S.Of(self),value);}
        [Bind(typeof(Transform),"get_parent")] public static Transform Parent(Transform self){
            var parent=S.Parent(S.Of(self)); return parent==null ? null : S.Tr(parent);
        }
        [Bind(typeof(Transform),"GetChild")] public static Transform GetChild(Transform self,int index){return S.Tr(S.Child(S.Of(self),index));}
        [Bind(typeof(Transform),"get_childCount")] public static int Children(Transform self){return S.Of(self).Children.Length;}
        [Bind(typeof(Transform),"Find")] public static Transform FindChild(Transform self,string path){
            if(string.IsNullOrEmpty(path))return null;
            var found=S.Descend(S.Of(self),path.Split('/'),0,false); return found==null ? null : S.Tr(found);
        }
        [Bind(typeof(Transform),"get_localPosition")] public static Vector3 Position(Transform self){return S.Of(self).Position;}
        [Bind(typeof(Transform),"set_localPosition")] public static void SetPosition(Transform self,Vector3 v){var n=S.Of(self);bool changed=!n.Position.Equals(v);n.Position=v;S.TransformChanged(n,changed);}
        [Bind(typeof(Transform),"get_localScale")] public static Vector3 Scale(Transform self){return S.Of(self).Scale;}
        [Bind(typeof(Transform),"set_localScale")] public static void SetScale(Transform self,Vector3 v){var n=S.Of(self);bool changed=!n.Scale.Equals(v);n.Scale=v;S.TransformChanged(n,changed);}
        [Bind(typeof(Transform),"get_localRotation")] public static Quaternion Rotation(Transform self){return S.Of(self).Rotation;}
        [Bind(typeof(Transform),"set_localRotation")] public static void SetRotation(Transform self,Quaternion q){var n=S.Of(self);bool changed=!n.Rotation.Equals(q);n.Rotation=q;S.TransformChanged(n,changed);}
    }
}
