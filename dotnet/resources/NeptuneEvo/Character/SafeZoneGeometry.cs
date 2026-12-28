using System;
using System.Collections.Generic;
using System.Linq;

namespace NeptuneEvo.Character
{
    // Geometry is generated from the existing game's active polygon declarations.
    // These are normal-world zones (dimension zero); no declared inactive enum ID is invented.
    internal static partial class SafeZoneGeometry
    {
        private const double Offset=1.12;
        private sealed class Polygon
        {
            public readonly int Id;
            public readonly double Height,MinX,MaxX,MinY,MaxY;
            public readonly (double X,double Y,double Z)[] Vertices;
            public Polygon(int id,double height,(double X,double Y,double Z)[] vertices)
            {
                Id=id;Height=height;Vertices=vertices;
                MinX=vertices.Min(x=>x.X);MaxX=vertices.Max(x=>x.X);MinY=vertices.Min(x=>x.Y);MaxY=vertices.Max(x=>x.Y);
            }
            public bool Contains(double x,double y,double z)
            {
                if(x<MinX||x>MaxX||y<MinY||y>MaxY)return false;
                bool inside=false,withinHeight=true;
                for(int i=0,j=Vertices.Length-1;i<Vertices.Length;j=i++)
                {
                    var a=Vertices[i];var b=Vertices[j];
                    if((a.Y>y)!=(b.Y>y)&&x<(b.X-a.X)*(y-a.Y)/(b.Y-a.Y)+a.X)inside=!inside;
                    if(z<a.Z-Offset||z>a.Z-Offset+Height)withinHeight=false;
                }
                if(!inside)return false;
                if(withinHeight)return true;
                double sum=0;
                for(int i=0;i<Vertices.Length;i++)
                {
                    var a=Vertices[i];var b=Vertices[(i+1)%Vertices.Length];
                    double ax=a.X-x,ay=a.Y-y,az=a.Z-Offset-z,bx=b.X-x,by=b.Y-y,bz=b.Z-Offset-z;
                    double product=Math.Sqrt(ax*ax+ay*ay+az*az)*Math.Sqrt(bx*bx+by*by+bz*bz);
                    if(product<=0.0000001)return true;
                    sum+=Math.Acos((ax*bx+ay*by+az*bz)/product);
                }
                return sum>=5.8;
            }
        }
        private static bool Valid(double x,double y,double z,uint dimension)=>dimension==0&&
            !double.IsNaN(x)&&!double.IsNaN(y)&&!double.IsNaN(z)&&!double.IsInfinity(x)&&!double.IsInfinity(y)&&!double.IsInfinity(z);
        public static bool Contains(int id,double x,double y,double z,uint dimension)=>Valid(x,y,z,dimension)&&Zones.Any(p=>p.Id==id&&p.Contains(x,y,z));
        public static int[] Containing(double x,double y,double z,uint dimension)=>Valid(x,y,z,dimension)?
            Zones.Where(p=>p.Contains(x,y,z)).Select(p=>p.Id).OrderBy(i=>i).ToArray():Array.Empty<int>();
        public static bool Any(double x,double y,double z,uint dimension)=>Valid(x,y,z,dimension)&&Zones.Any(p=>p.Contains(x,y,z));
        public static int[] Ids()=>Zones.Select(p=>p.Id).ToArray();
    }
}
