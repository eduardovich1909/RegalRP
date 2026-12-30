using System;
using System.Linq;
using global::Database;
using LinqToDB;
using NeptuneEvo.Core;
using NeptuneEvo.Database;

internal static class VehicleIdleTests
{
    internal static void Run(string tag,Action<bool,string> check)
    {
        check(!VehicleIdleRules.Due(-1,500_000)&&!VehicleIdleRules.Due(10,9)&&!VehicleIdleRules.Due(10,300_009)&&
            VehicleIdleRules.Due(10,300_010)&&VehicleIdleRules.Due(10,301_000),"idle storage only after five uninterrupted monotonic minutes");
        check(VehicleIdleRules.ValidDistance(0)&&VehicleIdleRules.ValidDistance(5)&&!VehicleIdleRules.NeedsWaypoint(0)&&
            !VehicleIdleRules.NeedsWaypoint(5)&&VehicleIdleRules.NeedsWaypoint(5.01)&&VehicleIdleRules.NeedsWaypoint(100),
            "live car within five metres preserves existing GPS; distant car receives a route");
        check(!VehicleIdleRules.ValidDistance(double.NaN)&&!VehicleIdleRules.ValidDistance(double.PositiveInfinity)&&
            !VehicleIdleRules.ValidDistance(-1)&&!VehicleIdleRules.NeedsWaypoint(double.NaN),"invalid distance never creates a waypoint");
        string observed=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"regal-observed-"+Guid.NewGuid().ToString("N"),"models.json");
        try
        {
            var cache=new VehicleObservedClassCache(observed);
            check(!cache.TryRecord(123,10)&&!cache.TryRecord(0,6)&&cache.TryRecord(123,6)&&!cache.TryRecord(123,1),
                "observed native DLC class cache refuses unapproved/conflicting classes");
            var reloaded=new VehicleObservedClassCache(observed);
            check(reloaded.TryGet(123,out int cls)&&cls==6,"observed trusted DLC class survives restart");
        }
        finally { if(System.IO.Directory.Exists(System.IO.Path.GetDirectoryName(observed)))System.IO.Directory.Delete(System.IO.Path.GetDirectoryName(observed),true); }
        using var db=new ServerBD("MainDB");
        string plate="I"+Guid.NewGuid().ToString("N")[..7].ToUpperInvariant(),holder=tag+"_idle",model="adder",itemLocation="";
        int id=db.InsertWithInt32Identity(new Vehicles{Number=plate,Holder=holder,Model=model,Health=900,Fuel=50,Keynum=4,
            Components="{\"primColor\":5}",Position="{\"X\":100,\"Y\":200,\"Z\":30}",Rotation="{\"X\":0,\"Y\":0,\"Z\":15}",Dirt=1,Tag="tag"});
        itemLocation="vehicle_"+id;
        int itemId=0;
        try
        {
            itemId=db.InsertWithInt32Identity(new ItemsData{DataId=itemLocation,ItemId=1,ItemCount=2,Location="vehicle",SlotId=0});
            bool Save(string name= null,int key=4,int hp=700,int fuel=40,float dirt=2)=>VehicleIdleStore.Store(db,id,plate,name??holder,model,key,hp,fuel,100,dirt);
            bool Unstored()=>!string.IsNullOrEmpty(db.Vehicles.Single(v=>v.AutoId==id).Position);
            check(!Save(holder+"other")&&!Save(key:3)&&Unstored(),"idle storage refuses stale owner and key");
            check(!Save(hp:0)&&!Save(hp:950)&&!Save(fuel:101)&&!Save(dirt:float.NaN)&&Unstored(),"idle storage refuses incorrect vehicle condition/overflow");
            check(Save(),"idle storage commits existing personal vehicle state and clears position");
            var row=db.Vehicles.Single(v=>v.AutoId==id);
            check(row.Holder==holder&&row.Number==plate&&row.Model==model&&row.Keynum==4&&row.Tag=="tag"&&row.Components=="{\"primColor\":5}"&&
                row.Health==700&&row.Fuel==40&&row.Dirt==2&&string.IsNullOrEmpty(row.Position)&&string.IsNullOrEmpty(row.Rotation),
                "idle storage retains ownership/key/components and exact measured condition");
            check(db.ItemsData.Any(i=>i.AutoId==itemId&&i.DataId==itemLocation&&i.ItemCount==2),"idle storage leaves trunk inventory untouched");
        }
        finally
        {
            if(itemId>0)db.ItemsData.Where(x=>x.AutoId==itemId).Delete();
            db.Vehicles.Where(x=>x.AutoId==id).Delete();
        }
    }
}
