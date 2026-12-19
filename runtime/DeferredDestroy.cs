using System;
using System.Collections.Generic;
using UnityEngine;
using UObj=UnityEngine.Object;

namespace ChocolateCake {
    public sealed partial class Scene {
        struct Removal {
            internal int Id;
            internal float At;
        }
        readonly List<Removal> pendingRemoval=new List<Removal>();
        // FlowController's one-shot path references Object.Destroy. Support
        // scene objects and components. Never release a transform separately.
        [Bind(typeof(UObj),"Destroy")]
        public static void DestroyLater(UObj target,float delay){
            if(target==null || target is Transform)return;
            int id=target.GetInstanceID();
            if(!Current.nodes.ContainsKey(id))return;
            Current.pendingRemoval.Add(new Removal{Id=id,At=Time.time+Math.Max(0,delay)});
        }
        void DropComponent(Node node,Component c){
            int id=c.GetInstanceID();
            BehaviourState entry;
            if(managedBehaviours.TryGetValue(id,out entry)){
                entry.Destroy();
                StopRoutines(entry.Component,null);
                UnscheduleBehaviour(entry);
                node.Behaviours.Remove(entry);
                managedBehaviours.Remove(id);
            }
            node.Components.Remove(c);
            nodes.Remove(id);ptr.SetValue(c,IntPtr.Zero);
        }
        void DropNode(Node node){
            SetActive(node,false);
            var children=node.Children;
            node.Children=Array.Empty<int>();
            foreach(int id in children){
                var child=nodes[id];
                child.Parent=0;
                InvalidateHierarchyActivity();
                DropNode(child);
            }
            if(node.Components!=null)
                while(node.Components.Count!=0)DropComponent(node,node.Components[node.Components.Count-1]);
            if(node.Parent!=0){
                var parent=nodes[node.Parent];
                parent.Children=Array.FindAll(parent.Children,id=>id!=node.TransformId);
            }
            ordered.Remove(node);
            nodes.Remove(node.GameId);nodes.Remove(node.TransformId);
            if(!ReferenceEquals(node.Transform,null))ptr.SetValue(node.Transform,IntPtr.Zero);
            if(!ReferenceEquals(node.Game,null))ptr.SetValue(node.Game,IntPtr.Zero);
        }
        public void FlushRemovals(){
            for(int i=pendingRemoval.Count-1;i>=0;i--){
                var item=pendingRemoval[i];
                if(item.At>Time.time)continue;
                pendingRemoval.RemoveAt(i);
                Node node;
                if(!nodes.TryGetValue(item.Id,out node))continue;
                if(item.Id==node.GameId)DropNode(node);
                else if(node.Components!=null){
                    for(int j=0;j<node.Components.Count;j++)
                        if(node.Components[j].GetInstanceID()==item.Id){DropComponent(node,node.Components[j]);break;}
                }
            }
        }
    }
}
