using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Database;
using LinqToDB;
using LinqToDB.Data;
using NeptuneEvo.Database;

internal static class HouseSaleTests
{
    internal static async Task Run(string tag,DateTime now,Func<string,string,Accounts> newAccount,Action<bool,string> check)
    {
        using var db=new ServerBD("MainDB");
        const string seller="Home_Seller",buyer="Home_Buyer",resident="Home_Resident",foreign="Home_Other";
        string sl=tag+"_home_seller",bl=tag+"_home_buyer",fault=tag+"_house_sale_fail";
        db.Execute("INSERT INTO characters(firstname,lastname,money,SelectedQuest,biz,adminlvl) VALUES ('Home','Seller',100,'','[]',0)");
        int su=db.Execute<int>("SELECT LAST_INSERT_ID()");
        db.Execute("INSERT INTO characters(firstname,lastname,money,SelectedQuest,biz,adminlvl) VALUES ('Home','Buyer',30000,'','[]',0)");
        int bu=db.Execute<int>("SELECT LAST_INSERT_ID()");
        var sa=newAccount(sl,sl+"@example.invalid");sa.Character1=su;db.Insert(sa);
        var ba=newAccount(bl,bl+"@example.invalid");ba.Character1=bu;db.Insert(ba);
        int bank=db.InsertWithInt32Identity(new Moneys{Type=2,Holder="",Balance=200});
        int bank2=db.InsertWithInt32Identity(new Moneys{Type=2,Holder="",Balance=100});
        int id=992000+su,garage=id+1,other=id+2,otherHome=id+3,lot=0;
        string sid=id.ToString(),oid=otherHome.ToString();
        int old=db.InsertWithInt32Identity(new Vehicles{Number="HOME50S",Holder=seller,Model="adder",Health=100,Fuel=50,Components="{}",Tag=""});
        int residentCar=db.InsertWithInt32Identity(new Vehicles{Number="HOME50R",Holder=resident,Model="adder",Health=100,Fuel=50,Components="{}",Tag=""});
        int newCar=db.InsertWithInt32Identity(new Vehicles{Number="HOME50B",Holder=buyer,Model="neon",Health=100,Fuel=50,Components="{}",Tag="",Position="",Rotation=""});
        int foreignCar=db.InsertWithInt32Identity(new Vehicles{Number="HOME50F",Holder=foreign,Model="neon",Health=100,Fuel=50,Components="{}",Tag=""});
        string roommates="{\""+resident+"\":{\"isPark\":true}}",slots="{\"0\":"+old+",\"1\":"+residentCar+"}",otherSlots="{\"0\":"+newCar+",\"1\":"+foreignCar+"}";
        var s=new HouseSaleSnapshot{Operation=Guid.NewGuid(),Seller=su,Buyer=bu,SellerName=seller,BuyerName=buyer,SellerLogin=sl,BuyerLogin=bl,BuyerVip=0,Id=id,Type=2,MarketPrice=10000,Price=15000,BankId=bank,BankHolder="",Balance=200,Roommates=roommates,Locked=1,Healkit=1,Alarm=1,Garage=new AdminClearGarageSnapshot{Id=garage,BaseType=1,Upgrade=2,Slots=slots},FurniturePresent=true,Furniture="{}",FurnitureData=null,FurnitureAccess="{}"};
        Guid original=s.Operation;
        try
        {
            db.Insert(new Garages{Id=garage,Type=1,Position="{}",Rotation="{}",Upgraded=2,CarSlots=slots});
            db.Insert(new Garages{Id=other,Type=1,Position="{}",Rotation="{}",Upgraded=-1,CarSlots=otherSlots});
            db.Insert(new Houses{Id=sid,Owner=seller,Type=2,Position="{}",Price=10000,Garage=garage,Bank=bank,Roommates=roommates,Locked=1,Healkit=1,Alarm=1});
            db.Insert(new Houses{Id=oid,Owner=foreign,Type=2,Position="{}",Price=10000,Garage=other,Bank=bank2,Roommates="{}"});
            db.Insert(new Furnitures{Uuid=id,Furniture="{}",Data=null,Access="{}"});
            s.BuyerCars=HouseSaleStore.ReadBuyerCars(db,buyer);s.OldSlotCars=HouseSaleStore.ReadSlotCars(db,slots);
            s.ExternalGarages=HouseSaleStore.ReadBuyerGarages(db,s.BuyerCars,garage);
            HouseSaleResult Buy(int bc=30000,int sc=100)=>HouseSaleStore.Buy(db,s,bc,sc,_=>false,FinanceLedgerStore.AppendPrivateHouseSale);
            int Events()=>db.Execute<int>("SELECT COUNT(*) FROM regal_finance_events WHERE source=@source AND actor IN (@a,@b)",new DataParameter("source",FinanceLedgerStore.PrivateHouseSale),new DataParameter("a",su),new DataParameter("b",bu));
            int Delta(int actor,Guid op)=>db.Execute<int>("SELECT COALESCE(SUM(delta),0) FROM regal_finance_events WHERE source=@source AND actor=@actor AND operation_id=@operation",new DataParameter("source",FinanceLedgerStore.PrivateHouseSale),new DataParameter("actor",actor),new DataParameter("operation",op.ToString("N")));
            bool Unchanged()=>Events()==0&&db.Houses.Single(h=>h.Id==sid).Owner==seller&&db.Houses.Single(h=>h.Id==sid).Roommates==roommates&&db.Garages.Single(g=>g.Id==garage).CarSlots==slots&&db.Garages.Single(g=>g.Id==other).CarSlots==otherSlots&&db.Characters.Single(c=>c.Uuid==su).Money==100&&db.Characters.Single(c=>c.Uuid==bu).Money==30000&&!db.GetTable<PropertySaleReceipt>().Any(r=>r.Token==s.Operation.ToString("N"));
            check(!HouseSaleStore.ValidPrice(10,10000,15000)&&!HouseSaleStore.ValidPrice(-1,10000,15000),"house sale rejects unknown house types");
            s.Price=4999;check(Buy()==null&&Unchanged(),"house sale rejects below half market");s.Price=30001;check(Buy()==null&&Unchanged(),"house sale rejects above triple house market");s.Price=15000;
            s.BuyerLogin=sl;check(Buy()==null&&Unchanged(),"house sale rejects same account");s.BuyerLogin=bl;
            string denied="{\""+resident+"\":{\"isPark\":false}}";
            db.Houses.Where(h=>h.Id==sid).Set(h=>h.Roommates,denied).Update();s.Roommates=denied;
            bool refused=Buy()==null;
            db.Houses.Where(h=>h.Id==sid).Set(h=>h.Roommates,roommates).Update();s.Roommates=roommates;
            check(refused&&Unchanged(),"house sale rejects old slot when resident parking permission was revoked");
            foreach(string malformed in new[]{
                "{\""+resident+"\":{\"isPark\":true},\""+resident.ToLowerInvariant()+"\":{\"isPark\":true}}",
                "{\""+resident+"\":{\"isPark\":true,\"isPark\":false}}",
                "{\""+resident+"\":{\"IsPark\":true}}",
                "{\""+resident+"\":{\"isPark\":1}}"})
            {
                db.Houses.Where(h=>h.Id==sid).Set(h=>h.Roommates,malformed).Update();s.Roommates=malformed;
                bool rejected=Buy()==null;
                db.Houses.Where(h=>h.Id==sid).Set(h=>h.Roommates,roommates).Update();s.Roommates=roommates;
                check(rejected&&Unchanged(),"house sale rejects ambiguous resident permission: "+malformed);
            }
            s.Garage.Slots="{\"0\":"+old+",\"0\":"+residentCar+"}";
            check(Buy()==null&&Unchanged(),"house sale rejects duplicate slot keys");s.Garage.Slots=slots;
            string foreignSlots="{\"0\":"+old+",\"1\":"+foreignCar+"}";
            db.Garages.Where(g=>g.Id==garage).Set(g=>g.CarSlots,foreignSlots).Update();
            s.Garage.Slots=foreignSlots;s.OldSlotCars=HouseSaleStore.ReadSlotCars(db,foreignSlots);
            refused=Buy()==null;
            db.Garages.Where(g=>g.Id==garage).Set(g=>g.CarSlots,slots).Update();s.Garage.Slots=slots;s.OldSlotCars=HouseSaleStore.ReadSlotCars(db,slots);
            check(refused&&Unchanged(),"house sale rejects unrelated vehicle in target garage");
            db.Garages.Where(g=>g.Id==garage).Set(g=>g.CarSlots,"{}").Update();
            refused=Buy()==null;db.Garages.Where(g=>g.Id==garage).Set(g=>g.CarSlots,slots).Update();
            check(refused&&Unchanged(),"house sale rejects stale target slots");
            db.Houses.Where(h=>h.Id==sid).Set(h=>h.Owner,foreign).Update();
            refused=Buy()==null;db.Houses.Where(h=>h.Id==sid).Set(h=>h.Owner,seller).Update();
            check(refused&&Unchanged(),"house sale rejects stale owner");
            db.Houses.Where(h=>h.Id==oid).Set(h=>h.Bank,bank).Update();
            refused=Buy()==null;db.Houses.Where(h=>h.Id==oid).Set(h=>h.Bank,bank2).Update();
            check(refused&&Unchanged(),"house sale refuses shared house reserve");
            db.Houses.Where(h=>h.Id==oid).Set(h=>h.Garage,garage).Update();
            refused=Buy()==null;db.Houses.Where(h=>h.Id==oid).Set(h=>h.Garage,other).Update();
            check(refused&&Unchanged(),"house sale refuses shared target garage");
            db.Vehicles.Where(v=>v.AutoId==newCar).Set(v=>v.Holder,buyer+"_Auction").Update();
            refused=Buy()==null;db.Vehicles.Where(v=>v.AutoId==newCar).Set(v=>v.Holder,buyer).Update();
            check(refused&&Unchanged(),"house sale refuses buyer vehicle held in auction");
            int carLot=db.InsertWithInt32Identity(new Auctions{Type=2,ElementId=newCar,CreateUUID=bu,LastBetUUID=su,Title="car",Text="",Image="",Time=now.AddHours(1),CreatePrice=100,LastPrice=100,BetsData="[]",EscrowHolder="Государство",IsEnd=false});
            try{check(Buy()==null&&Unchanged(),"house sale refuses active buyer vehicle auction");}finally{db.Auctions.Where(r=>r.AutoId==carLot).Delete();}
            db.Characters.Where(c=>c.Uuid==su).Set(c=>c.Money,int.MaxValue).Update();
            refused=Buy(30000,int.MaxValue)==null;db.Characters.Where(c=>c.Uuid==su).Set(c=>c.Money,100).Update();
            check(refused&&Unchanged(),"house sale rejects seller cash overflow");
            int extra=db.InsertWithInt32Identity(new Vehicles{Number="HOME50X",Holder=buyer,Model="neon",Health=100,Fuel=50,Components="{}",Tag=""});
            try
            {
                db.Garages.Where(g=>g.Id==garage).Set(g=>g.Type,-1).Update();s.Garage.BaseType=-1;
                s.BuyerCars=HouseSaleStore.ReadBuyerCars(db,buyer);s.ExternalGarages=HouseSaleStore.ReadBuyerGarages(db,s.BuyerCars,garage);
                refused=Buy()==null;
            }
            finally
            {
                db.Garages.Where(g=>g.Id==garage).Set(g=>g.Type,1).Update();s.Garage.BaseType=1;db.Vehicles.Where(v=>v.AutoId==extra).Delete();
                s.BuyerCars=HouseSaleStore.ReadBuyerCars(db,buyer);s.ExternalGarages=HouseSaleStore.ReadBuyerGarages(db,s.BuyerCars,garage);
            }
            check(refused&&Unchanged(),"house sale buyer capacity uses base garage, not upgrade");
            s.Balance=199;check(Buy()==null&&Unchanged(),"house sale rejects a stale tax reserve");s.Balance=200;
            int minimum=HouseSaleStore.MinimumReserve(s.MarketPrice);db.Money.Where(m=>m.Id==bank).Set(m=>m.Balance,minimum-1).Update();s.Balance=minimum-1;
            check(minimum==6&&Buy()==null&&Unchanged()&&db.Money.Single(m=>m.Id==bank).Balance==minimum-1,"house sale requires two hours of actual tax reserve");
            db.Money.Where(m=>m.Id==bank).Set(m=>m.Balance,200).Update();s.Balance=200;
            s.Healkit=0;check(Buy()==null&&Unchanged(),"house sale rejects stale upgrade");s.Healkit=1;
            s.Furniture="{\"stale\":1}";check(Buy()==null&&Unchanged(),"house sale rejects stale furniture");s.Furniture="{}";
            var external=s.ExternalGarages;s.ExternalGarages=Array.Empty<AdminClearGarageSnapshot>();check(Buy()==null&&Unchanged(),"house sale refuses missing foreign garage reference");s.ExternalGarages=external;
            check(Buy(29999)==null&&Unchanged(),"house sale rejects stale wallet");
            db.Houses.Where(h=>h.Id==oid).Set(h=>h.Owner,buyer).Update();check(Buy()==null&&Unchanged(),"house sale refuses buyer already owning home");db.Houses.Where(h=>h.Id==oid).Set(h=>h.Owner,foreign).Update();
            lot=db.InsertWithInt32Identity(new Auctions{Type=0,ElementId=otherHome,CreateUUID=su,LastBetUUID=bu,Title="bid",Text="",Image="",Time=now.AddHours(1),CreatePrice=100,LastPrice=100,BetsData="[]",EscrowHolder="Государство",IsEnd=false});
            check(Buy()==null&&Unchanged(),"house sale refuses buyer with active house auction bid");db.Auctions.Where(r=>r.AutoId==lot).Delete();
            db.Execute($"CREATE TRIGGER {fault} BEFORE UPDATE ON characters FOR EACH ROW BEGIN IF OLD.uuid={su} AND OLD.money<>NEW.money THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='forced seller credit failure'; END IF; END");
            try{bool failed=false;try{Buy();}catch(Exception){failed=true;}check(failed&&Unchanged(),"house sale rolls back receipt, owner, garages and wallets");}finally{db.Execute($"DROP TRIGGER IF EXISTS {fault}");}
            // The buyer event is appended before the seller event. Reject the second
            // write to prove the first entry and all ownership/wallet changes roll back.
            db.Execute($"CREATE TRIGGER {fault} BEFORE INSERT ON regal_finance_events FOR EACH ROW BEGIN IF NEW.actor={su} AND NEW.source='house-private-sale' THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='forced seller ledger failure'; END IF; END");
            try{bool failed=false;try{Buy();}catch(Exception){failed=true;}check(failed&&Unchanged(),"house sale second ledger entry failure rolls back buyer entry, receipt, wallets, property and garages");}finally{db.Execute($"DROP TRIGGER IF EXISTS {fault}");}
            var race=await Task.WhenAll(Enumerable.Range(0,2).Select(_=>Task.Run(()=>{using var conn=new ServerBD("MainDB");try{return HouseSaleStore.Buy(conn,s,30000,100,_=>false,FinanceLedgerStore.AppendPrivateHouseSale);}catch(MySqlConnector.MySqlException){return null;}catch(MySql.Data.MySqlClient.MySqlException){return null;}})));
            var done=race.Single(x=>x!=null);var h=db.Houses.Single(x=>x.Id==sid);
            check(h.Owner==buyer&&h.Roommates=="{}"&&h.Healkit==1&&h.Alarm==1&&h.Locked==1&&db.Money.Single(m=>m.Id==bank).Balance==200&&db.Furniture.Single(f=>f.Uuid==id).Furniture=="{}"&&db.Garages.Single(g=>g.Id==garage).Upgraded==2&&done.Garages[garage][0]==newCar&&done.Garages[other].Count==1&&done.Garages[other][1]==foreignCar&&db.Vehicles.Single(v=>v.AutoId==old).Holder==seller&&db.Vehicles.Single(v=>v.AutoId==residentCar).Holder==resident&&db.Characters.Single(c=>c.Uuid==su).Money==15100&&db.Characters.Single(c=>c.Uuid==bu).Money==15000&&db.GetTable<PropertySaleReceipt>().Count(r=>r.Token==original.ToString("N"))==1,"house sale settles once, preserves improvements, reserve, furniture and vehicles; moves only buyer garage reference");
            check(Events()==2&&Delta(bu,original)==-15000&&Delta(su,original)==15000,"private house sale records exactly two opposing gross asset movements, no tax reserve event");
            db.Houses.Where(x=>x.Id==sid).Set(x=>x.Owner,seller).Set(x=>x.Roommates,roommates).Update();db.Garages.Where(g=>g.Id==garage).Set(g=>g.CarSlots,slots).Update();foreach(var previous in s.ExternalGarages)db.Garages.Where(g=>g.Id==previous.Id).Set(g=>g.CarSlots,previous.Slots).Update();db.Characters.Where(c=>c.Uuid==su).Set(c=>c.Money,100).Update();db.Characters.Where(c=>c.Uuid==bu).Set(c=>c.Money,30000).Update();
            check(Buy()==null&&db.Houses.Single(x=>x.Id==sid).Owner==seller&&Events()==2,"house sale old receipt refuses replay after reacquisition without double capture");s.Operation=Guid.NewGuid();check(Buy()!=null&&Events()==4&&Delta(bu,s.Operation)==-15000&&Delta(su,s.Operation)==15000,"house sale accepts distinct later authorization and captures exact new receipt");
            db.Houses.Where(x=>x.Id==sid).Set(x=>x.Owner,seller).Set(x=>x.Roommates,roommates).Set(x=>x.Type,7).Set(x=>x.Healkit,(sbyte?)0).Set(x=>x.Alarm,(sbyte)0).Update();
            db.Garages.Where(g=>g.Id==garage).Set(g=>g.CarSlots,slots).Set(g=>g.Type,7).Set(g=>g.Upgraded,-1).Update();
            foreach(var previous in s.ExternalGarages)db.Garages.Where(g=>g.Id==previous.Id).Set(g=>g.CarSlots,previous.Slots).Update();
            db.Characters.Where(c=>c.Uuid==su).Set(c=>c.Money,100).Update();db.Characters.Where(c=>c.Uuid==bu).Set(c=>c.Money,40000).Update();
            db.Furniture.Where(f=>f.Uuid==id).Delete();s.FurniturePresent=false;s.Furniture=null;s.FurnitureData=null;s.FurnitureAccess=null;
            s.Type=7;s.Healkit=0;s.Alarm=0;s.Garage.BaseType=7;s.Garage.Upgrade=-1;s.Price=35000;s.Operation=Guid.NewGuid();
            var parking=Buy(40000);
            check(parking!=null&&db.Houses.Single(x=>x.Id==sid).Owner==buyer&&db.Characters.Single(c=>c.Uuid==bu).Money==5000&&
                db.Characters.Single(c=>c.Uuid==su).Money==35100&&!db.Furniture.Any(f=>f.Uuid==id)&&parking.Garages[garage][0]==newCar,
                "parking sale above triple market preserves absence of furniture and exact ownership");
            check(Events()==6&&Delta(bu,s.Operation)==-35000&&Delta(su,s.Operation)==35000,"parking property sale records exact gross asset price separately from wages");

        }
        finally
        {
            db.Execute($"DROP TRIGGER IF EXISTS {fault}");db.Execute("DELETE FROM regal_finance_events WHERE source=@source AND actor IN (@a,@b)",new DataParameter("source",FinanceLedgerStore.PrivateHouseSale),new DataParameter("a",su),new DataParameter("b",bu));db.Auctions.Where(r=>r.AutoId==lot).Delete();db.GetTable<PropertySaleReceipt>().Where(r=>r.Kind==0&&r.AssetId==id&&r.Seller==su&&r.Buyer==bu).Delete();db.Furniture.Where(f=>f.Uuid==id).Delete();db.Houses.Where(h=>h.Id==sid||h.Id==oid).Delete();db.Garages.Where(g=>g.Id==garage||g.Id==other).Delete();db.Vehicles.Where(v=>v.AutoId==old||v.AutoId==residentCar||v.AutoId==newCar||v.AutoId==foreignCar).Delete();db.Money.Where(m=>m.Id==bank||m.Id==bank2).Delete();db.Characters.Where(c=>c.Uuid==su||c.Uuid==bu).Delete();db.Accounts.Where(a=>a.Login==sl||a.Login==bl).Delete();
        }
    }
}
