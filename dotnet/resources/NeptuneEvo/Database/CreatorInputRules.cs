using System;
using System.Collections.Generic;
using System.Linq;

namespace NeptuneEvo.Database
{
    public static class CreatorInputRules
    {
        // Authoritative starter outfits mirror the existing creator UI.
        private static readonly Dictionary<(bool gender,int index),HashSet<(int drawable,int texture)>> Outfits=new Dictionary<(bool,int),HashSet<(int,int)>>()
        {
            {(true,0),new HashSet<(int,int)>{(-1,0),(3,1),(3,2),(5,0),(5,1),(9,5),(10,5),(10,7),(97,0),(97,3),(97,2)}},
            {(true,1),new HashSet<(int,int)>{(0,0),(0,1),(0,2),(0,3),(8,0),(194,0),(144,0)}},
            {(true,2),new HashSet<(int,int)>{(1,1),(1,2),(1,5),(4,0),(4,1),(4,2),(15,0),(15,1),(15,2),(15,3)}},
            {(true,3),new HashSet<(int,int)>{(1,0),(1,1),(1,10),(12,0),(12,2),(12,6)}},
            {(false,0),new HashSet<(int,int)>{(-1,0),(5,0),(5,1),(5,2),(3,7),(10,7),(97,0),(39,0)}},
            {(false,1),new HashSet<(int,int)>{(0,0),(0,1),(0,2),(0,6),(14,0),(14,1),(14,2),(14,3),(19,0)}},
            {(false,2),new HashSet<(int,int)>{(0,0),(0,1),(10,0),(10,1),(2,0),(2,1),(2,2)}},
            {(false,3),new HashSet<(int,int)>{(1,0),(1,1),(1,2),(13,0)}},
        };
        public static bool Outfit(bool gender,int index,int drawable,int texture)=>Outfits.TryGetValue((gender,index),out var allowed)&&allowed.Contains((drawable,texture));
        public static bool Finite(float value,float min,float max)=>!float.IsNaN(value)&&!float.IsInfinity(value)&&value>=min&&value<=max;
        public static bool Face(int father,int mother,float similarity,float skin,float[] features)=>father>=0&&father<=45&&mother>=0&&mother<=45&&Finite(similarity,0,1)&&Finite(skin,0,1)&&features!=null&&features.Length==20&&features.All(v=>Finite(v,-1,1));
        public static bool Overlay(int value,float opacity,int color)=>value>=0&&value<=255&&color>=0&&color<=255&&(Finite(opacity,0,1)||opacity==100);
        public static bool Hair(int[] data)=>data!=null&&data.Length==9&&data.All(v=>v>=0&&v<=255)&&data[5]<=31;
    }
}
