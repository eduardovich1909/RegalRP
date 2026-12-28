using System;

namespace NeptuneEvo.Character
{
    internal enum EmsHealMode { Invalid=0, Hospital=1, Vehicle=2 }
    // Server counterpart of the existing EMS green-zone polygon, ID 5.
    // The geometry comes from this repository's current client, not client-reported state.
    internal static class EmsHealRules
    {
        public static bool InHospital(double x,double y,double z,uint dimension)=>SafeZoneGeometry.Contains(5,x,y,z,dimension);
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
