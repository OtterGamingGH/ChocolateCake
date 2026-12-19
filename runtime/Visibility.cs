namespace ChocolateCake {
    public sealed partial class Scene {
        const uint HierarchyActiveBit=1;
        uint hierarchyActivityEpoch=2;

        // The scene owns every active and parent mutation. Invalidate before
        // synchronizing behaviours so even a reentrant callback sees current state.
        void InvalidateHierarchyActivity() {
            unchecked {hierarchyActivityEpoch+=2;}
            if(hierarchyActivityEpoch!=0)return;
            foreach(var node in ordered)node.ActiveStamp=0;
            hierarchyActivityEpoch=2;
        }

        internal bool Active(Node node) {
            if(node==null)return true;
            uint cached=node.ActiveStamp;
            if((cached&~HierarchyActiveBit)==hierarchyActivityEpoch)
                return (cached&HierarchyActiveBit)!=0;
            bool active=node.Active;
            for(var current=active?Parent(node):null;current!=null;current=Parent(current)) {
                uint stamp=current.ActiveStamp;
                if((stamp&~HierarchyActiveBit)==hierarchyActivityEpoch) {
                    active=(stamp&HierarchyActiveBit)!=0;
                    break;
                }
                if(!current.Active){active=false;break;}
            }
            node.ActiveStamp=hierarchyActivityEpoch|(active?HierarchyActiveBit:0u);
            return active;
        }
    }
}
