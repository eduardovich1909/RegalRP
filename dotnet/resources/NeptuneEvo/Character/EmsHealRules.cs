using System;

namespace NeptuneEvo.Character
{
    internal enum EmsHealMode { Invalid=0, Hospital=1, Vehicle=2 }
    // Server counterpart of the existing EMS green-zone polygon, ID 5.
    // The geometry comes from this repository's current client, not client-reported state.
    internal static class EmsHealRules
    {
        private const double Height=35,Offset=1.12;
        private static readonly (double X,double Y,double Z)[] Vertices=new[]
        {
            (215.15042, -555.1575, 43.93133),
            (251.76517, -555.3649, 43.157352),
            (298.15588, -538.2809, 43.07766),
            (418.72684, -538.65216, 28.550991),
            (402.4073, -560.5675, 28.536741),
            (392.37943, -574.3316, 28.53297),
            (379.49808, -593.12695, 28.60266),
            (371.03284, -607.4476, 28.751114),
            (362.04294, -624.22864, 28.924175),
            (351.90103, -640.3858, 29.094528),
            (346.51776, -649.63153, 29.135641),
            (227.34982, -610.5093, 41.584003),
            (235.2462, -592.64984, 45.075703),
            (232.54317, -591.08093, 43.87286),
            (233.6621, -586.95496, 43.872997),
            (232.72906, -582.90967, 43.87293),
            (229.84154, -579.2467, 43.871494),
            (220.06989, -572.68195, 43.867916),
            (215.06438, -569.72974, 43.867916),
        };
        private static bool Finite(double value)=>!double.IsNaN(value)&&!double.IsInfinity(value);
        public static bool InHospital(double x,double y,double z,uint dimension)
        {
            if(dimension!=0||!Finite(x)||!Finite(y)||!Finite(z))return false;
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
        // If both actors occupy vehicles, a bad vehicle must not fall through
        // to the hospital case; preserve the original game mode choice.
        public static EmsHealMode Mode(bool bothInVehicles,bool sameAuthorizedVehicle,bool bothInHospital)=>
            bothInVehicles?(sameAuthorizedVehicle?EmsHealMode.Vehicle:EmsHealMode.Invalid):
            bothInHospital?EmsHealMode.Hospital:EmsHealMode.Invalid;
        // Original EMS model names in the previous runtime, represented by
        // the game's unsigned JOAAT model identifiers (including custom models).
        public static bool ValidVehicleModel(uint model)=>model==1500677296u||model==3770651682u||model==3246793097u||
            model==1171614426u||model==744705981u||model==710198397u||model==2634305738u||model==469291905u;
        public static bool Price(int amount,int min,int max)=>min>0&&max>=min&&amount>=min&&amount<=max;
        public static bool CanHeal(int health)=>health>0&&health<100;
    }
}
