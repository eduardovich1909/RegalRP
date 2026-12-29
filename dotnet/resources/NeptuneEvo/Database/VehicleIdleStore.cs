using System;
using System.Linq;
using global::Database;
using LinqToDB;
using LinqToDB.Data;

namespace NeptuneEvo.Database
{
    // No sale, repair, insurance, or inventory operation. Only persist the
    // road vehicle's last measured condition and clear its world location.
    public static class VehicleIdleStore
    {
        public static bool Store(ServerBD db,int id,string plate,string holder,string model,int key,int health,int fuel,int capacity,float dirt)
        {
            if(db==null||id<=0||PurchaseStore.CanonicalPlate(plate)==null||string.IsNullOrWhiteSpace(holder)||string.IsNullOrWhiteSpace(model)||
                key<0||health<1||health>1000||capacity<=0||fuel<0||fuel>capacity||(float.IsNaN(dirt)||float.IsInfinity(dirt)||dirt<0||dirt>15))return false;
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
            var row=db.Query<Vehicles>("SELECT * FROM vehicles WHERE auto_id=@id FOR UPDATE",new DataParameter("id",id)).SingleOrDefault();
            if(row==null||row.Number!=plate||row.Holder!=holder||row.Model!=model||row.Keynum!=key||row.Health<=0||row.Health<health||
                db.Auctions.Any(a=>a.Type==2&&a.ElementId==id&&!a.IsEnd)||
                db.Vehicleticket.Any(t=>t.Type==0&&t.VehAutoId==id&&t.IsEvac&&!t.Toggled))return false;
            if(db.Vehicles.Where(v=>v.AutoId==id&&v.Number==plate&&v.Holder==holder&&v.Model==model&&v.Keynum==key)
                .Set(v=>v.Health,health).Set(v=>v.Fuel,fuel).Set(v=>v.Dirt,dirt)
                .Set(v=>v.Position,"").Set(v=>v.Rotation,"").Update()!=1)return false;
            tx.Commit();return true;
        }
    }
}
