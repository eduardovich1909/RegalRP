using Database;
using LinqToDB;
using LinqToDB.Data;
using NeptuneEvo.Database;
using NeptuneEvo.BattlePass.Models;
using System.Text.Json;

internal static class BattlePassClaimTests
{
    internal static async Task Run(Func<string,string,Accounts> newAccount,Action<bool,string> check,string tag,DateTime now)
    {
        using var db=new ServerBD("MainDB");
        var login=tag+"_bp"; int actor=0;
        var fault=tag+"_bp_fail";
        var itemFault=tag+"_bp_item_fail";
        try
        {
            db.Execute("INSERT INTO characters (firstname,lastname,gender,money,earnedmoney,lvl,adminlvl,SelectedQuest,biz) VALUES (@name,'Owner',1,100,10,3,0,'','[]')",new DataParameter("name",tag+"bp"));
            actor=db.Execute<int>("SELECT LAST_INSERT_ID()");
            var account=newAccount(login,login+"@example.invalid");account.Character1=actor;account.Redbucks=40;db.Insert(account);
            int row=db.InsertWithInt32Identity(new Battlepasses{UserId=actor,SeasonId=4,Lvl=10,Exp=0,IsPremium=false,TasksDay="[]",TasksWeek="[]",TookReward="[]",TookRewardPremium="[]"});
            BattlePassReward Cash(int id,int amount=50)=>new(id,type:BattlePassRewardType.Money,count:amount);
            BattlePassClaim Claim(BattlePassReward award,bool premium=false,bool owned=false,int level=10,int cash=100,int rb=40,ulong earned=10,
                 string accountLogin=null,bool male=true,Func<int,string> data=null,int rank=0,DateTime? vip=null)=>
                BattlePassClaimStore.Claim(db,accountLogin??login,actor,SeasonId.Four,male,level,0,owned,award,premium,cash,rb,earned,rank,vip??now,Array.Empty<int>(),data??(_=>""),now);
            Battlepasses Row()=>db.Battlepass.Single(x=>x.AutoId==row);
            int Wallet()=>db.Characters.Single(x=>x.Uuid==actor).Money.Value;
            int Rb()=>db.Accounts.Single(x=>x.Login==login).Redbucks;
            string warehouse=WarehouseStore.LocationName(actor);
            int CountItems()=>db.ItemsData.Count(x=>x.DataId==warehouse);
            bool Claimed(int id,bool premium=false)=>JsonSerializer.Deserialize<List<int>>(premium?Row().TookRewardPremium:Row().TookReward).Contains(id);
            check(!Claim(Cash(10)).Applied&&Wallet()==100,"BP locked level never grants");
            check(!Claim(Cash(0),premium:true).Applied&&Wallet()==100,"BP locked premium never grants");
            check(!Claim(Cash(0),accountLogin:login+"X").Applied&&Wallet()==100,"BP foreign account rejected");
            check(!Claim(Cash(0),male:false).Applied&&Wallet()==100,"BP wrong character gender rejected");
            var wrongVariant=new BattlePassReward(0,type:BattlePassRewardType.Money,count:50,gender:BattlePassRewardGender.Woman);
            check(!Claim(wrongVariant).Applied&&Wallet()==100,"BP wrong gender reward rejected");
            int duplicate=db.InsertWithInt32Identity(new Battlepasses{UserId=actor,SeasonId=4,Lvl=10,TasksDay="[]",TasksWeek="[]",TookReward="[]",TookRewardPremium="[]"});
            check(!Claim(Cash(0)).Applied&&Wallet()==100,"BP ambiguous season rows rejected");
            db.Battlepass.Where(x=>x.AutoId==duplicate).Delete();
            db.Battlepass.Where(x=>x.AutoId==row).Set(x=>x.TookReward,"{bad").Update();
            check(!Claim(Cash(0)).Applied&&Wallet()==100,"BP malformed receipt rejected");
            db.Battlepass.Where(x=>x.AutoId==row).Set(x=>x.TookReward,"[]").Update();
            db.Execute($"CREATE TRIGGER {fault} BEFORE UPDATE ON battlepass FOR EACH ROW BEGIN IF OLD.autoId={row} AND NEW.tookReward<>OLD.tookReward THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='forced receipt failure'; END IF; END");
            try{bool failed=false;try{Claim(Cash(0));}catch(Exception){failed=true;}check(failed&&Wallet()==100&&!Claimed(0),"BP receipt failure rolls back cash grant");}
            finally{db.Execute($"DROP TRIGGER IF EXISTS {fault}");}
            var applied=Claim(Cash(0));
            check(applied.Applied&&applied.Cash==150&&applied.Earned==60&&Wallet()==150&&Claimed(0),"BP cash and exact receipt commit together");
            check(Claim(Cash(0),cash:150,earned:60).Already&&Wallet()==150,"BP replay after reload does not grant again");
            var donate=new BattlePassReward(0,type:BattlePassRewardType.Donate,count:25);
            var paid=Claim(donate,premium:true,owned:true,cash:150,earned:60);
            check(paid.Applied&&Rb()==65&&Claimed(0,true)&&Claimed(0)&&Row().IsPremium,"BP separate premium track commits RB once");
            check(Claim(donate,premium:true,owned:true,cash:150,rb:65,earned:60).Already&&Rb()==65,"BP premium replay does not grant twice");
            var item=new BattlePassReward(1,type:BattlePassRewardType.Item,itemId:10,count:2);
            db.Execute($"CREATE TRIGGER {itemFault} BEFORE INSERT ON items_data FOR EACH ROW BEGIN IF NEW.data_id='{warehouse}' AND NEW.item_data='TEST_FAIL' THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='forced item failure'; END IF; END");
            try{bool failed=false;try{Claim(item,owned:true,cash:150,rb:65,earned:60,data:i=>i==1?"TEST_FAIL":"ok");}catch(Exception){failed=true;}check(failed&&CountItems()==0&&!Claimed(1),"BP second item failure rolls back first item and receipt");}
            finally{db.Execute($"DROP TRIGGER IF EXISTS {itemFault}");}
            var items=Claim(item,owned:true,cash:150,rb:65,earned:60,data:i=>"item"+i);
            check(items.Applied&&items.Items.Count==2&&items.Items.All(x=>x.AutoId>0&&x.ItemCount==1)&&CountItems()==2&&Claimed(1),"BP entire warehouse reward and receipt committed");
            var vipAward=new BattlePassReward(2,type:BattlePassRewardType.Vip,itemId:2,count:3);
            var vipGrant=Claim(vipAward,owned:true,cash:150,rb:65,earned:60);
            check(vipGrant.Applied&&vipGrant.Rank==2&&db.Accounts.Single(x=>x.Login==login).Viplvl==2&&Claimed(2),"BP VIP entitlement and receipt committed");
            var concurrent=await Task.WhenAll(Enumerable.Range(0,2).Select(_=>Task.Run(()=>{using var conn=new ServerBD("MainDB");return BattlePassClaimStore.Claim(conn,login,actor,SeasonId.Four,true,10,0,true,Cash(3),false,150,65,60,2,vipGrant.VipDate,Array.Empty<int>(),i=>"",now);})));
            check(concurrent.Count(x=>x.Applied)==1&&Wallet()==200&&Claimed(3),"BP concurrent same reward pays once");
            check(!Claim(Cash(9,int.MaxValue),owned:true,cash:200,rb:65,earned:110,rank:2,vip:vipGrant.VipDate).Applied&&Wallet()==200&&!Claimed(9),"BP cash overflow never marks reward");
            var overflowRb=new BattlePassReward(8,type:BattlePassRewardType.Donate,count:int.MaxValue);
            check(!Claim(overflowRb,owned:true,cash:200,rb:65,earned:110,rank:2,vip:vipGrant.VipDate).Applied&&Rb()==65&&!Claimed(8),"BP RB overflow never marks reward");

        }
        finally
        {
            db.Execute($"DROP TRIGGER IF EXISTS {fault}");db.Execute($"DROP TRIGGER IF EXISTS {itemFault}");
            if(actor>0){db.ItemsData.Where(x=>x.DataId==WarehouseStore.LocationName(actor)).Delete();db.Battlepass.Where(x=>x.UserId==actor).Delete();db.Characters.Where(x=>x.Uuid==actor).Delete();}
            db.Accounts.Where(x=>x.Login==login).Delete();
        }
    }
}
