using UnityEngine;
namespace ChocolateCake {
    public static class Transforms {
        static Scene S { get { return Scene.Current; } }
        static Quaternion Inverse(Quaternion r) {
            float norm=r.x*r.x+r.y*r.y+r.z*r.z+r.w*r.w;
            return norm==0 ? Quaternion.identity : new Quaternion(-r.x/norm,-r.y/norm,-r.z/norm,r.w/norm);
        }
        static Vector3 WorldPoint(Scene.Node node,Vector3 v) {
            for(;node!=null;node=S.Parent(node))
                v=node.Rotation * Vector3.Scale(node.Scale,v)+node.Position;
            return v;
        }
        static float Divide(float v,float s) {return s==0 ? 0 : v/s;}
        static Vector3 LocalPoint(Scene.Node node,Vector3 v) {
            if(node==null)return v;
            var parent=S.Parent(node);
            if(parent!=null)v=LocalPoint(parent,v);
            v=Inverse(node.Rotation)*(v-node.Position);
            return new Vector3(Divide(v.x,node.Scale.x),Divide(v.y,node.Scale.y),Divide(v.z,node.Scale.z));
        }
        static Quaternion WorldRotation(Scene.Node n) {
            var result=Quaternion.identity;
            for(;n!=null;n=S.Parent(n))result=n.Rotation*result;
            return result;
        }
        [Bind(typeof(Transform),"TransformPoint")]
        public static Vector3 TransformPoint(Transform self,Vector3 v){return WorldPoint(S.Of(self),v);}
        [Bind(typeof(Transform),"InverseTransformPoint")]
        public static Vector3 InverseTransformPoint(Transform self,Vector3 v){return LocalPoint(S.Of(self),v);}
        [Bind(typeof(Transform),"get_position")]
        public static Vector3 Position(Transform self){return WorldPoint(S.Of(self),Vector3.zero);}
        [Bind(typeof(Transform),"set_position")]
        public static void SetPosition(Transform self,Vector3 v){var n=S.Of(self);n.Position=LocalPoint(S.Parent(n),v);S.TransformChanged(n);}
        [Bind(typeof(Transform),"get_rotation")]
        public static Quaternion Rotation(Transform self){return WorldRotation(S.Of(self));}
        [Bind(typeof(Transform),"set_rotation")]
        public static void SetRotation(Transform self,Quaternion v){
            var n=S.Of(self); n.Rotation=Inverse(WorldRotation(S.Parent(n)))*v;S.TransformChanged(n);
        }
        [Bind(typeof(Transform),"TransformDirection")]
        public static Vector3 Direction(Transform self,Vector3 v){return Rotation(self)*v;}
        [Bind(typeof(Transform),"InverseTransformDirection")]
        public static Vector3 InverseDirection(Transform self,Vector3 v){return Inverse(Rotation(self))*v;}
        // A public hasChanged reset must never acknowledge a stale matrix.
        // Allocate caches only on transforms actually read by the UI or game.
        internal sealed class Cache {
            internal Matrix4x4 Forward,Backward;
            internal int Valid;
        }
        static Vector3 Unscale(Vector3 v,Vector3 scale) {
            return new Vector3(Divide(v.x,scale.x),Divide(v.y,scale.y),Divide(v.z,scale.z));
        }
        static Matrix4x4 Matrix(Scene.Node n,bool inverse){
            var cache=n.Matrices ?? (n.Matrices=new Cache());
            int bit=inverse?2:1;
            if((cache.Valid&bit)!=0)return inverse?cache.Backward:cache.Forward;
            var parent=S.Parent(n);
            var q=n.Rotation;
            var scale=n.Scale;
            var p=n.Position;
            Matrix4x4 m;
            // Keep the basis independent of translation. Point differences lose
            // precision on UI roots with a small scale or large world offset.
            if(inverse){
                q=Inverse(q);
                p=Unscale(q*(-p),scale);
                m=new Matrix4x4(Unscale(q*Vector3.right,scale),Unscale(q*Vector3.up,scale),
                    Unscale(q*Vector3.forward,scale),new Vector4(p.x,p.y,p.z,1));
                if(parent!=null)m=m*Matrix(parent,true);
                cache.Backward=m;
            }else{
                m=new Matrix4x4(q*Vector3.right*scale.x,q*Vector3.up*scale.y,
                    q*Vector3.forward*scale.z,new Vector4(p.x,p.y,p.z,1));
                if(parent!=null)m=Matrix(parent,false)*m;
                cache.Forward=m;
            }
            cache.Valid|=bit;
            return m;
        }
        [Bind(typeof(Transform),"get_localToWorldMatrix")]
        public static Matrix4x4 ToWorld(Transform self){return Matrix(S.Of(self),false);}
        [Bind(typeof(Transform),"get_worldToLocalMatrix")]
        public static Matrix4x4 ToLocal(Transform self){return Matrix(S.Of(self),true);}
    }
}
