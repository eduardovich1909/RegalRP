using Database;
using LinqToDB;
using LinqToDB.Data;
using NeptuneEvo.Database;
using NeptuneEvo.Houses.Rieltagency;

internal static class RealtorInfoTests
{
    internal static async Task Run(string tag,DateTime now,Func<string,string,Accounts> newAccount,Action<bool,string> check)
    {
        var a=new object();var c=new object();var s=new object();
        var scope=new RealtorMenuScope(a,c,s);
        var newer=new RealtorMenuScope(a,c,s);
        check(newer.RememberListing(0,100,2,10000)&&newer.MatchesListing(0,100,2,10000)&&
              !newer.RememberListing(0,100,3,20000)&&!newer.MatchesListing(0,100,3,20000)&&
              !newer.MatchesListing(1,100,2,10000)&&!newer.MatchesListing(0,101,2,10000),
              "realtor exact displayed listing cannot be silently replaced or forged");
        check(newer.RememberListing(1,101,0,50000)&&newer.TryConsume(newer.Token,a,c,s)&&
              !newer.RememberListing(1,102,0,50000),"realtor adds new catalog entries only while menu open");
        check(!scope.TryConsume(newer.Token,a,c,s)&&!scope.TryConsume(scope.Token,a,new object(),s)&&
              !scope.TryConsume(scope.Token,a,c,new object()),"realtor stale token and wrong actor/session cannot consume scope");
        var attempts=await Task.WhenAll(Enumerable.Range(0,8).Select(_=>Task.Run(()=>scope.TryConsume(scope.Token,a,c,s))));
        check(attempts.Count(x=>x)==1&&!scope.TryConsume(scope.Token,a,c,s),"realtor menu scope is single-use under concurrent replay");
        check(RealtorInfoStore.Fee(0,0)==500&&RealtorInfoStore.Fee(0,9)==5000&&RealtorInfoStore.Fee(1,3)==500&&
              RealtorInfoStore.Fee(0,7)==0&&RealtorInfoStore.Fee(0,10)==0&&RealtorInfoStore.Fee(3,0)==0,"realtor exact existing fee and class/kind bounds");
        using var db=new ServerBD("MainDB");
        db.Execute("INSERT INTO characters(firstname,lastname,money,SelectedQuest,biz,adminlvl) VALUES ('Realtor','Buyer',5000,'','[]',0)");
        int actor=db.Execute<int>("SELECT LAST_INSERT_ID()");
        string login=tag+"_realtor",houseKey=(980000+actor).ToString(),fault=tag+"_realtor_fail";
        int house=980000+actor,business=981000+actor,lot=0;
        var acc=newAccount(login,login+"@example.invalid");acc.Character1=actor;db.Insert(acc);
        try
        {
            db.Insert(new Houses{Id=houseKey,Owner="",Type=2,Position="{}",Price=10000,Roommates="{}"});
            db.Insert(new Businesses{Id=business,Owner="Государство",Sellprice=25000,Type=0,Products="[]",Enterpoint="{}",Unloadpoint="{}",Orders="[]"});
            int Cash()=>db.Characters.Single(x=>x.Uuid==actor).Money??-1;
            ShopSaleResult Pay(int cash=5000,int kind=0,int propertyClass=2,int price=10000,int? id=null,string owner=null)=>RealtorInfoStore.Pay(db,owner??login,actor,cash,id??house,kind,propertyClass,price);
            check(Pay(owner:login+"_wrong")==null&&Cash()==5000,"realtor denies foreign account");
            check(Pay(cash:4999)==null&&Pay(price:10001)==null&&Pay(propertyClass:7)==null&&Pay(kind:2)==null&&Cash()==5000,"realtor rejects stale wallet/price or invalid asset");
            db.Houses.Where(h=>h.Id==houseKey).Set(h=>h.Owner,"Owned_House").Update();
            check(Pay()==null&&Cash()==5000,"realtor rejects purchased house");
            db.Houses.Where(h=>h.Id==houseKey).Set(h=>h.Owner,"").Update();
            lot=db.InsertWithInt32Identity(new Auctions{Type=0,ElementId=house,CreateUUID=actor,Title="realtor conflict",Text="",Image="",Time=now.AddHours(1),CreatePrice=100,LastPrice=100,BetsData="[]",EscrowHolder="",IsEnd=false});
            check(Pay()==null&&Cash()==5000,"realtor rejects active auction");
            db.Auctions.Where(x=>x.AutoId==lot).Delete();lot=0;
            db.Execute($"CREATE TRIGGER {fault} BEFORE UPDATE ON characters FOR EACH ROW BEGIN IF OLD.uuid={actor} AND NEW.money<OLD.money THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='forced fee failure'; END IF; END");
            try{bool failed=false;try{Pay();}catch(Exception){failed=true;}check(failed&&Cash()==5000,"realtor database failure rolls back cash");}
            finally{db.Execute($"DROP TRIGGER IF EXISTS {fault}");}
            var result=Pay();
            check(result?.Price==1500&&result.Cash==3500&&Cash()==3500,"realtor house info durably debits existing class fee");
            check(Pay()==null&&Cash()==3500,"realtor replay with stale expected cash cannot debit twice");
            var race=await Task.WhenAll(Enumerable.Range(0,2).Select(_=>Task.Run(()=>{using var conn=new ServerBD("MainDB");return RealtorInfoStore.Pay(conn,login,actor,3500,business,1,0,25000);})));
            check(race.Count(x=>x!=null)==1&&Cash()==3000,"realtor concurrent exact cash snapshot debits business fee only once");
            check(Pay(cash:3000,propertyClass:9)==null&&Cash()==3000,"realtor insufficient funds cannot buy fee");
            db.Businesses.Where(x=>x.Id==business).Set(x=>x.Owner,"Owned_Business").Update();
            check(Pay(cash:3000,kind:1,propertyClass:0,price:25000,id:business)==null&&Cash()==3000,"realtor denies owned business even with sufficient funds");
        }
        finally
        {
            db.Execute($"DROP TRIGGER IF EXISTS {fault}");
            if(lot>0)db.Auctions.Where(x=>x.AutoId==lot).Delete();
            db.Houses.Where(x=>x.Id==houseKey).Delete();
            db.Businesses.Where(x=>x.Id==business).Delete();
            db.Accounts.Where(x=>x.Login==login).Delete();
            db.Characters.Where(x=>x.Uuid==actor).Delete();
        }
    }
}
