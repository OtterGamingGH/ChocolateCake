using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;

namespace ChocolateCake {
    public sealed class TravelRoutes {
        struct Point {
            public Vector3 World;
            public Vector2 Map;
            public static Point Read(BinaryReader r){
                return new Point{World=new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle()),
                    Map=new Vector2(r.ReadSingle(),r.ReadSingle())};
            }
        }
        sealed class Lane {
            public readonly Point[] Points;
            public readonly float[] Distance;
            public float Length {get{return Distance[Distance.Length-1];}}
            public Lane(Point[] points){
                Points=points;
                Distance=new float[points.Length];
                for(int i=1;i<points.Length;i++)
                    Distance[i]=Distance[i-1]+Vector3.Distance(points[i-1].World,points[i].World);
            }
        }
        readonly Lane[,] lanes;
        readonly Point?[] airports,seaports;
        public Vector2? Hub(int country,bool sea){
            var hub=(sea?seaports:airports)[country];
            return hub.HasValue?(Vector2?)hub.Value.Map:null;
        }
        readonly Dictionary<string,int> ids=new Dictionary<string,int>();

        public TravelRoutes(string path,string[] countries){
            for(int i=0;i<countries.Length;i++)ids.Add(countries[i],i+1);
            lanes=new Lane[countries.Length+1,countries.Length+1];
            seaports=new Point?[countries.Length+1];airports=new Point?[countries.Length+1];
            using(var r=new BinaryReader(File.OpenRead(path))){
                if(r.ReadUInt32()!=0x31524343)throw new InvalidDataException("Invalid route file");
                int routes=r.ReadInt32(),ports=r.ReadInt32();
                if(routes<0 || routes>1024 || ports<0 || ports>countries.Length)throw new InvalidDataException("Invalid route counts");
                for(int i=0;i<routes;i++){
                    int a=r.ReadByte(),b=r.ReadByte(),n=r.ReadByte();
                    if(n<2 || a==0 || b==0 || a>countries.Length || b>countries.Length)throw new InvalidDataException("Invalid sea lane");
                    var points=new Point[n];
                    for(int j=0;j<n;j++)points[j]=Point.Read(r);
                    lanes[a,b]=new Lane(points);
                }
                for(int i=0;i<ports;i++)airports[r.ReadByte()]=Point.Read(r);
                // Old CCR1 archives end here.
                while(r.BaseStream.Position<r.BaseStream.Length)seaports[r.ReadByte()]=Point.Read(r);
            }
        }
        public Vector2? ProjectPoint(Vector3 world,float scale){
        // The baker stores each original position and the same affine
        // map projection. One known point supplies the map translation.
        for(int i=1;i<airports.Length;i++){
            Point? p=airports[i]??seaports[i];
            if(p.HasValue){
                var origin=p.Value;
                var delta=world-origin.World;
                return origin.Map+new Vector2(delta.x*scale,-delta.y*scale);
            }
        }
        return null;
    }
    public bool Sample(Vehicle vehicle,out float distance,out Vector2 pos,out Vector2 heading){
            distance=0;pos=heading=Vector2.zero;
            int a,b;
            if(!ids.TryGetValue(vehicle.source.id,out a) || !ids.TryGetValue(vehicle.destination.id,out b))return false;
            float t=Mathf.Clamp01(vehicle.travelProgress);
            if(vehicle.type==Vehicle.EVehicleType.Boat){
                var lane=lanes[a,b];
                bool reverse=lane==null;
                if(reverse)lane=lanes[b,a];
                if(lane==null || lane.Length<=0)return false;
                distance=lane.Length;
                float along=(reverse?1-t:t)*distance;
                int j=1;
                while(j<lane.Points.Length-1 && lane.Distance[j]<along)j++;
                var start=lane.Points[j-1].Map;
                heading=lane.Points[j].Map-start;
                float section=lane.Distance[j]-lane.Distance[j-1];
                pos=start+heading*(section>0?(along-lane.Distance[j-1])/section:0);
                if(reverse)heading=-heading;
                return true;
            }
            if(!airports[a].HasValue || !airports[b].HasValue)return false;
            Point origin=airports[a].Value,destination=airports[b].Value;
            heading=destination.Map-origin.Map;
            pos=origin.Map+heading*t;
            distance=Vector3.Distance(origin.World,destination.World)+5;
            return true;
        }
    }
}
