// Standalone fixture for the production Scene behaviour scheduler. The Unity
// types are only identity and field stubs; no vendor assemblies are required.
using System;
using System.Collections.Generic;

namespace UnityEngine {
    public class Object {
        internal int Id;
        public int GetInstanceID(){return Id;}
    }
    public class GameObject:Object {}
    public class Component:Object {}
    public class Behaviour:Component {}
    public class MonoBehaviour:Behaviour {}
    public class Transform:Component {}
    public class Application:Object {}
    public static class Time {public static int frameCount;}
    public struct Vector3 {public static Vector3 zero,one;}
    public struct Quaternion {public static Quaternion identity;}
}

namespace ChocolateCake {
    using UnityEngine;

    [AttributeUsage(AttributeTargets.Method)]
    public sealed class BindAttribute:Attribute {
        public BindAttribute(Type type,string method){}
    }
    public sealed partial class Scene {
        internal sealed class Node {
            internal int GameId,TransformId,Parent,Layer;
            internal bool Active,TransformChanged;
            internal uint ActiveStamp;
            internal string Name;
            internal int[] Children;
            internal Vector3 Position,Scale;
            internal Quaternion Rotation;
            internal MatrixCache Matrices=null;
            internal GameObject Game;
            internal List<Component> Components;
            internal List<BehaviourState> Behaviours;
        }
        internal sealed class MatrixCache {internal int Valid;}
        readonly Dictionary<int,Node> nodes=new Dictionary<int,Node>();
        readonly List<Node> ordered=new List<Node>();
        internal static Scene Current;
        internal Action TickRoutine;
        internal int TickEntries {get{return tickLifecycle.Count;}}
        internal int AllEntries {get{return lifecycle.Count;}}
        internal Scene(){Current=this;}
        internal Node Of(GameObject self){return nodes[self.Id];}
        internal Node Of(Component self){return nodes[self.Id];}
        internal int ParentLookups;
        internal Node Parent(Node n){
            ++ParentLookups;
            return n.Parent==0?null:nodes[n.Parent];
        }
        internal void RemoveForFixture(Behaviour component){
            var entry=managedBehaviours[component.Id];
            entry.Destroy();
            UnscheduleBehaviour(entry);
        }
        internal bool UncachedActiveForFixture(Node node){
            for(var n=node;n!=null;n=n.Parent==0?null:nodes[n.Parent])
                if(!n.Active)return false;
            return true;
        }
        internal void DetachForFixture(Node node){
            node.Parent=0;
            InvalidateHierarchyActivity();
        }
        internal void ForceEpochRolloverForFixture(){
            hierarchyActivityEpoch=uint.MaxValue-1;
            InvalidateHierarchyActivity();
        }

        internal GameObject Game(Node n){return n.Game ?? (n.Game=new GameObject{Id=n.GameId});}
        internal Transform Tr(Node n){return new Transform{Id=n.TransformId};}
        internal void AttachComponent(Component c,int id,int game){
            c.Id=id;var n=nodes[id]=nodes[game];
            if(n.Components==null)n.Components=new List<Component>();
            n.Components.Add(c);
        }
        void TickRoutines(){TickRoutine?.Invoke();}
        internal void Shutdown(){DisposeBehaviours();}
    }

    sealed class Passive:MonoBehaviour {
        readonly Action<string> log;
        internal Passive(Action<string> log){this.log=log;}
        void Awake(){log("awake");}
        void OnEnable(){log("enable");}
        internal Action DisableAction;
        void OnDisable(){log("disable");DisableAction?.Invoke();}
        void OnDestroy(){log("destroy");}
    }
    sealed class Active:MonoBehaviour {
        readonly string name;
        readonly Action<string> log;
        internal Action UpdateAction;
        internal Active(string name,Action<string> log){this.name=name;this.log=log;}
        void Start(){log(name+".start");}
        void Update(){log(name+".update");UpdateAction?.Invoke();}
    }

    static class LifecycleFixture {
        static void Expect(List<string> log,params string[] expected){
            if(String.Join(" ",log)!=String.Join(" ",expected))
                throw new Exception("Lifecycle order: "+String.Join(" ",log));
            log.Clear();
        }
        public static void Main(){
            var scene=new Scene();
            var root=scene.CreateUiObject("root",null,Vector3.zero);
            var events=new List<string>();
            var passive=new Passive(events.Add);
            scene.AddBehaviour(root,passive);
            for(int i=1;i<2000;i++)scene.AddBehaviour(root,new Passive(_=>{}));
            var first=new Active("first",events.Add);
            var second=new Active("second",events.Add);
            var late=new Active("late",events.Add);
            scene.AddBehaviour(root,first);
            scene.AddBehaviour(root,second);
            if(scene.AllEntries!=2002 || scene.TickEntries!=2)throw new Exception("Tick registration");
            Expect(events,"awake","enable");
            first.UpdateAction=()=>{
                first.UpdateAction=null;
                scene.AddBehaviour(root,late);
            };
            scene.TickUi();
            Expect(events,"first.start","first.update","second.start","second.update");
            scene.TickUi();Expect(events); // No duplicate tick for the same frame.
            ++Time.frameCount;
            scene.TickUi();
            Expect(events,"first.update","second.update","late.start","late.update");
            scene.SetEnabled(second,false);
            ++Time.frameCount;scene.TickUi();Expect(events,"first.update","late.update");
            scene.SetActive(scene.Of(root),false);Expect(events,"disable");
            ++Time.frameCount;scene.TickUi();Expect(events);
            scene.SetActive(scene.Of(root),true);Expect(events,"enable");
            scene.SetEnabled(second,true);
            ++Time.frameCount;scene.TickUi();Expect(events,"first.update","second.update","late.update");
            scene.RemoveForFixture(second);
            if(scene.TickEntries!=2 || scene.AllEntries!=2002)throw new Exception("Retained removed entry");
            ++Time.frameCount;scene.TickUi();Expect(events,"first.update","late.update");
            var child=scene.CreateUiObject("child",root,Vector3.zero);
            var grandchild=scene.CreateUiObject("grandchild",child,Vector3.zero);
            var node=scene.Of(grandchild);
            if(!scene.Active(node))throw new Exception("Initial visibility");
            scene.ParentLookups=0;
            for(int i=0;i<1000;i++)
                if(!scene.Active(node))throw new Exception("Warm active");
            if(scene.ParentLookups!=0)throw new Exception("Warm ancestor walk");
            scene.SetActive(scene.Of(child),false);
            if(scene.Active(node))throw new Exception("Hidden ancestor");
            scene.SetActive(scene.Of(child),true);
            if(!scene.Active(node))throw new Exception("Restored ancestor");
            // The very first ancestor callback must see invalidated descendants.
            passive.DisableAction=()=>{
                if(scene.Active(node))throw new Exception("Reentrant stale visibility");
            };
            scene.SetActive(scene.Of(root),false);Expect(events,"disable");
            passive.DisableAction=null;
            scene.SetActive(scene.Of(root),true);Expect(events,"enable");
            scene.ForceEpochRolloverForFixture();
            if(node.ActiveStamp!=0 || !scene.Active(node))throw new Exception("Epoch rollover");
            scene.Shutdown();Expect(events,"disable","destroy");

            var random=new Random(731);
            var tree=new Scene();
            var objs=new GameObject[128];
            for(int i=0;i<objs.Length;i++)
                objs[i]=tree.CreateUiObject(i.ToString(),i==0?null:objs[random.Next(i)],Vector3.zero);
            for(int round=0;round<500;round++){
                var changed=tree.Of(objs[random.Next(objs.Length)]);
                if(round%7==0)tree.DetachForFixture(changed);
                else tree.SetActive(changed,random.Next(2)==0);
                foreach(var obj in objs){
                    var item=tree.Of(obj);
                    bool expected=tree.UncachedActiveForFixture(item);
                    if(tree.Active(item)!=expected || tree.Active(item)!=expected)
                        throw new Exception("Cached/uncached mismatch while mutating hierarchy");
                }
            }
            Console.WriteLine("UI lifecycle: 2,000 callback-free tick entries skipped; activation, start/update ordering and in-frame additions verified; 1,000 warm hierarchy reads used zero parent lookups; 64,000 changed-tree states match the uncached walk.");
        }
    }
}
