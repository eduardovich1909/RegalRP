using Database;
using LinqToDB;
using LinqToDB.Data;
using NeptuneEvo.Database;
using NeptuneEvo.BattlePass.Models;

internal static class FinanceLedgerTests
{
    internal static void Run(Func<string,string,Accounts> newAccount,Action<bool,string> check,string tag,DateTime now)
    {
        using var db=new ServerBD("MainDB");
        string login=tag+"_ledger",first=tag+"ledger",toFirst=tag+"recv";
        string holder=first+"_Owner",toHolder=toFirst+"_Owner";
        int bank=0,toBank=0,actor=0,to=0,shopBank=0,shopId=0,car=0;
        var fault=tag+"_finance_fail";
        try
        {
            bank=db.InsertWithInt32Identity(new Moneys{Type=1,Holder=holder,Balance=700});
            toBank=db.InsertWithInt32Identity(new Moneys{Type=1,Holder=toHolder,Balance=0});
            int NewActor(string name,int bankId,int cash){
                db.Execute("INSERT INTO characters(firstname,lastname,gender,money,earnedmoney,bank,lvl,adminlvl,SelectedQuest,biz) VALUES (@name,'Owner',1,@cash,0,@bank,3,0,'','[]')",
                    new DataParameter("name",name),new DataParameter("cash",cash),new DataParameter("bank",bankId));
                return db.Execute<int>("SELECT LAST_INSERT_ID()");
            }
            actor=NewActor(first,bank,300);to=NewActor(toFirst,toBank,0);
            var account=newAccount(login,login+"@example.invalid");account.Character1=actor;db.Insert(account);
            int bp=db.InsertWithInt32Identity(new Battlepasses{UserId=actor,SeasonId=4,Lvl=3,Exp=0,TasksDay="[]",TasksWeek="[]",TookReward="[]",TookRewardPremium="[]"});
            var reward=new BattlePassReward(0,type:BattlePassRewardType.Money,count:200);
            BattlePassClaim Claim(int cash,ulong earned)=>BattlePassClaimStore.Claim(db,login,actor,SeasonId.Four,true,3,0,false,reward,false,cash,0,earned,0,now,Array.Empty<int>(),_=>"",now);
            (long earned,long spent) Totals(int id)=>FinanceLedgerStore.ReadCaptured(db,id,DateTime.UtcNow.AddDays(-1),DateTime.UtcNow.AddDays(1));
            int Cash()=>db.Characters.Single(c=>c.Uuid==actor).Money.Value;
            int Bank()=>db.Money.Single(m=>m.Id==bank).Balance;
            int Recipient()=>db.Money.Single(m=>m.Id==toBank).Balance;
            check(AtmCashStore.Settle(db,actor,bank,holder,true,100,300,700,false)!=null&&Cash()==200&&Bank()==800&&Totals(actor)==(0L,0L),"own cash to bank movement is not earnings or spending");
            check(Claim(200,0).Applied&&Cash()==400&&Totals(actor)==(200L,0L),"BP cash reward writes committed earnings event");
            check(Claim(400,200).Already&&Totals(actor)==(200L,0L),"BP receipt replay does not duplicate ledger");
            var failReward=new BattlePassReward(1,type:BattlePassRewardType.Money,count:20);
            db.Execute($"CREATE TRIGGER {fault} BEFORE INSERT ON regal_finance_events FOR EACH ROW BEGIN IF NEW.actor={actor} THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='forced ledger failure'; END IF; END");
            try{bool failed=false;try{BattlePassClaimStore.Claim(db,login,actor,SeasonId.Four,true,3,0,false,failReward,false,400,0,200,0,now,Array.Empty<int>(),_=>"",now);}catch(Exception){failed=true;}
                check(failed&&Cash()==400&&Totals(actor)==(200L,0L)&&!System.Text.Json.JsonSerializer.Deserialize<List<int>>(db.Battlepass.Single(b=>b.AutoId==bp).TookReward).Contains(1),"BP ledger write failure rolls back cash and receipt");}
            finally{db.Execute($"DROP TRIGGER IF EXISTS {fault}");}

            var q=AtmTransferQuote.Create(actor,login,bank,holder,toBank,toHolder,1,50,false,DateTime.UtcNow);
            check(AtmTransferStore.Settle(db,q,800,0,false,false,DateTime.UtcNow)!=null&&Cash()+Bank()==1150&&Recipient()==50&&Totals(actor)==(200L,50L)&&Totals(to)==(50L,0L),"external transfer writes outgoing and incoming events once");
            check(AtmTransferStore.Settle(db,q,750,50,false,false,DateTime.UtcNow)==null&&Bank()==750&&Recipient()==50&&Totals(actor)==(200L,50L),"same operation cannot debit twice with fresh balances");
            var failQuote=AtmTransferQuote.Create(actor,login,bank,holder,toBank,toHolder,1,10,false,DateTime.UtcNow);
            db.Execute($"CREATE TRIGGER {fault} BEFORE INSERT ON regal_finance_events FOR EACH ROW BEGIN IF NEW.actor={to} THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='forced ledger failure'; END IF; END");
            try{bool failed=false;try{AtmTransferStore.Settle(db,failQuote,750,50,false,false,DateTime.UtcNow);}catch(Exception){failed=true;}
                check(failed&&Bank()==750&&Recipient()==50&&Totals(actor)==(200L,50L)&&Totals(to)==(50L,0L),"second ledger event failure rolls back both balances and first event");}
            finally{db.Execute($"DROP TRIGGER IF EXISTS {fault}");}
            check(FinanceLedgerStore.ReadCaptured(db,actor,DateTime.UtcNow.AddDays(-3),DateTime.UtcNow.AddDays(-2))==(0L,0L),"ledger period boundaries exclude future events");
            // Simulate an existing pre-migration installation in the disposable DB.
            db.Execute("RENAME TABLE regal_finance_events TO regal_finance_events_test_hold");
            try
            {
                check(!FinanceLedgerStore.ConfigureCapture(db),"startup detects missing optional finance schema");
                check(db.Execute<int>("SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME='regal_finance_events'")==0,"startup schema probe never runs DDL");
                bool unavailable=false;try{Totals(actor);}catch(InvalidOperationException){unavailable=true;}
                check(unavailable,"disabled capture cannot report fabricated zero totals");

                var oldSchema=AtmTransferQuote.Create(actor,login,bank,holder,toBank,toHolder,1,5,false,DateTime.UtcNow);
                check(AtmTransferStore.Settle(db,oldSchema,750,50,false,false,DateTime.UtcNow)!=null&&Bank()==745&&Recipient()==55,"old database can still transfer money with capture explicitly disabled");
                db.Execute("CREATE TABLE regal_finance_events(actor INT NOT NULL, delta INT NOT NULL) ENGINE=InnoDB");
                try{check(!FinanceLedgerStore.ConfigureCapture(db),"startup refuses incomplete finance schema");}
                finally{db.Execute("DROP TABLE regal_finance_events");}
            }
            finally
            {
                db.Execute("RENAME TABLE regal_finance_events_test_hold TO regal_finance_events");
                check(FinanceLedgerStore.ConfigureCapture(db),"valid migrated schema enables capture after restart");
            }
            check(Totals(actor)==(200L,50L)&&Totals(to)==(50L,0L),"disabled interval is not fabricated as captured history");
            db.Execute("ALTER TABLE regal_finance_events DROP INDEX idx_regal_finance_actor_time");
            try{check(!FinanceLedgerStore.ConfigureCapture(db),"startup refuses missing required finance query index");}
            finally
            {
                db.Execute("ALTER TABLE regal_finance_events ADD INDEX idx_regal_finance_actor_time(actor,occurred_utc)");
                check(FinanceLedgerStore.ConfigureCapture(db),"restored finance index enables verified capture");
            }
            check(Totals(actor)==(200L,50L),"index migration/probe never changes receipt history");
            // If a verified table becomes unavailable during this boot, never silently
            // discard the financial event while changing balances.
            db.Execute("RENAME TABLE regal_finance_events TO regal_finance_events_test_hold");
            try
            {
                var vanished=AtmTransferQuote.Create(actor,login,bank,holder,toBank,toHolder,1,5,false,DateTime.UtcNow);
                bool threw=false;try{AtmTransferStore.Settle(db,vanished,745,55,false,false,DateTime.UtcNow);}catch(Exception){threw=true;}
                check(threw&&Bank()==745&&Recipient()==55,"enabled ledger storage failure rolls back the live movement");
            }
            finally{db.Execute("RENAME TABLE regal_finance_events_test_hold TO regal_finance_events");}

            string walletPayout=tag+"_ledger_wallet",bankPayout=tag+"_ledger_bank";
            string failWallet=tag+"_ledger_wallet_fail",failBank=tag+"_ledger_bank_fail";
            PayoutStore.Enqueue(db,walletPayout,actor,80,false);
            check(PayoutStore.SettleWallet(db,walletPayout,actor,400,FinanceLedgerStore.AppendPayout).Applied&&Cash()==480&&Totals(actor)==(280L,50L),"wallet payout captures committed receipt");
            check(!PayoutStore.SettleWallet(db,walletPayout,actor,480,FinanceLedgerStore.AppendPayout).Applied&&Totals(actor)==(280L,50L),"wallet payout duplicate never writes another event");
            PayoutStore.Enqueue(db,bankPayout,actor,25,true);
            check(PayoutStore.SettleBank(db,bankPayout,actor,bank,745,FinanceLedgerStore.AppendPayout).Applied&&Bank()==770&&Totals(actor)==(305L,50L),"bank payout captures committed receipt");
            check(!PayoutStore.SettleBank(db,bankPayout,actor,bank,770,FinanceLedgerStore.AppendPayout).Applied&&Totals(actor)==(305L,50L),"bank payout duplicate never writes another event");
            PayoutStore.Enqueue(db,failWallet,actor,10,false);
            PayoutStore.Enqueue(db,failBank,actor,11,true);
            db.Execute($"CREATE TRIGGER {fault} BEFORE INSERT ON regal_finance_events FOR EACH ROW BEGIN IF NEW.actor={actor} THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='forced ledger failure'; END IF; END");
            try
            {
                bool walletFailure=false,bankFailure=false;
                try{PayoutStore.SettleWallet(db,failWallet,actor,480,FinanceLedgerStore.AppendPayout);}catch(Exception){walletFailure=true;}
                try{PayoutStore.SettleBank(db,failBank,actor,bank,770,FinanceLedgerStore.AppendPayout);}catch(Exception){bankFailure=true;}
                check(walletFailure&&Cash()==480&&!db.GetTable<PayoutRow>().Single(r=>r.Source==failWallet).Settled,"wallet ledger failure rolls back payout balance and receipt");
                check(bankFailure&&Bank()==770&&!db.GetTable<PayoutRow>().Single(r=>r.Source==failBank).Settled,"bank ledger failure rolls back payout balance and receipt");
                check(Totals(actor)==(305L,50L),"failed payout creates no finance event");
            }
            finally{db.Execute($"DROP TRIGGER IF EXISTS {fault}");}
            check(PayoutStore.SettleWallet(db,failWallet,actor,480,FinanceLedgerStore.AppendPayout).Applied&&Cash()==490,"wallet payout succeeds on retry");
            check(PayoutStore.SettleBank(db,failBank,actor,bank,770,FinanceLedgerStore.AppendPayout).Applied&&Bank()==781&&Totals(actor)==(326L,50L),"bank payout succeeds on retry");

            shopBank=db.InsertWithInt32Identity(new Moneys{Type=3,Holder=toHolder,Balance=0});
            shopId=Random.Shared.Next(2000000,20000000);
            string Products(string product,int price,int stock)=>System.Text.Json.JsonSerializer.Serialize(new[]{new {Name=product,Price=price,Lefts=stock}});
            string goods=Products("Чипсы",50,3);
            db.Insert(new Businesses{Id=shopId,Owner=toHolder,Type=0,Sellprice=10000,Products=goods,Enterpoint="{}",Unloadpoint="{}",Money=shopBank,Mafia=-1,Orders="[]",Tax=0.013});
            int History()=>db.Businesshistory.Count(h=>h.Bizid==shopId);
            string Stock()=>db.Businesses.Single(b=>b.Id==shopId).Products;
            int Items()=>db.ItemsData.Count(i=>i.DataId=="char_"+actor&&i.Location=="inventory");
            ItemShopResult Buy(string owner,int cash,int profitBank,int profit,int stock,int slot,string products)=>ItemShopStore.Buy(db,login,actor,cash,shopId,0,owner,shopBank,products,0,"Чипсы",50,stock,profitBank,profit,3,5,"",slot,null,now,FinanceLedgerStore.AppendShop);
            check(Buy(toHolder,490,toBank,55,3,0,goods)!=null&&Cash()==440&&Recipient()==105&&Totals(actor)==(326L,100L)&&Totals(to)==(100L,0L)&&History()==1&&Items()==1,"private shop persists exact buyer expense and seller inflow");
            check(Buy(toHolder,490,toBank,55,3,1,goods)==null&&History()==1&&Items()==1&&Totals(actor)==(326L,100L),"stale shop sale never creates duplicate finance event");
            string next=Stock();
            db.Execute($"CREATE TRIGGER {fault} BEFORE INSERT ON regal_finance_events FOR EACH ROW BEGIN IF NEW.actor={to} THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='forced seller event failure'; END IF; END");
            try
            {
                bool failed=false;try{Buy(toHolder,440,toBank,105,2,1,next);}catch(Exception){failed=true;}
                check(failed&&Cash()==440&&Recipient()==105&&Stock()==next&&History()==1&&Items()==1&&Totals(actor)==(326L,100L)&&Totals(to)==(100L,0L),"seller event failure rolls back buyer event, inventory, stock, history and both balances");
            }
            finally{db.Execute($"DROP TRIGGER IF EXISTS {fault}");}
            db.Businesses.Where(b=>b.Id==shopId).Set(b=>b.Owner,holder).Update();
            check(Buy(holder,440,bank,781,2,1,next)!=null&&Cash()==390&&Bank()==831&&Totals(actor)==(326L,100L)&&History()==2&&Items()==2,"own business sale moves cash to own bank without external movement");
            db.Businesses.Where(b=>b.Id==shopId).Set(b=>b.Owner,"Государство").Update();
            check(Buy("Государство",390,0,0,1,2,Stock())!=null&&Cash()==340&&Totals(actor)==(326L,150L)&&History()==3&&Items()==3,"government shop only records buyer expense");
            string simGoods=Products(SimShopStore.ProductName,100,1);
            db.Businesses.Where(b=>b.Id==shopId).Set(b=>b.Products,simGoods).Update();
            int number=Random.Shared.Next(200000000,850000000);
            check(SimShopStore.Buy(db,login,actor,340,shopId,"Государство",shopBank,simGoods,0,100,1,0,0,3,number,now,FinanceLedgerStore.AppendShop)!=null&&Cash()==240&&Totals(actor)==(326L,250L)&&History()==4&&Items()==4,"SIM purchase records real expense in its delivery transaction");
            string ticketTopup=tag+"_ledger_ticket_topup";
            PayoutStore.Enqueue(db,ticketTopup,actor,600,false);
            check(PayoutStore.SettleWallet(db,ticketTopup,actor,240,FinanceLedgerStore.AppendPayout).Applied&&Cash()==840,"synthetic payout funds ticket fixture");
            string lotteryGoods=Products(LotteryShopStore.ProductName,LotteryStore.TicketPrice,1);
            db.Businesses.Where(b=>b.Id==shopId).Set(b=>b.Products,lotteryGoods).Update();
            uint round=db.Lottery.Single().Number;
            check(LotteryShopStore.Buy(db,login,actor,840,shopId,"Государство",shopBank,lotteryGoods,0,1,0,0,round,now,FinanceLedgerStore.AppendShop)!=null&&Cash()==340&&Totals(actor)==(926L,750L)&&History()==5&&db.LotteryPlayers.Count(t=>t.Player==actor)==1,"lottery shop expense and issued ticket commit together");

            string fuelGoods=Products("Бензин",5,80);
            db.Businesses.Where(b=>b.Id==shopId).Set(b=>b.Owner,toHolder).Set(b=>b.Type,1).Set(b=>b.Products,fuelGoods).Update();
            string plate="F"+Guid.NewGuid().ToString("N")[..7].ToUpperInvariant();
            car=db.InsertWithInt32Identity(new Vehicles{Holder=holder,Number=plate,Model="adder",Health=400,Fuel=45,Components="{}",Tag="",Keynum=4});
            var fuelQuote=new StationFuelSnapshot{Buyer=actor,BuyerLogin=login,BuyerName=holder,BizId=shopId,BizBankId=shopBank,Owner=toHolder,
                UnitPrice=5,Stock=80,Target=MechanicTargetKind.Personal,VehicleId=car,Plate=plate,Model="adder",VehicleOwner=holder,KeyNum=4,Fuel=20,MaxFuel=100};
            Guid fuelOp=Guid.NewGuid();
            int Fuel()=>db.Vehicles.Single(v=>v.AutoId==car).Fuel;
            StationFuelResult Fill()=>StationFuelStore.Buy(db,fuelQuote,fuelOp,340,fuelGoods,toBank,105,10,now,FinanceLedgerStore.AppendShop);
            db.Execute($"CREATE TRIGGER {fault} BEFORE INSERT ON station_fuel_receipts FOR EACH ROW BEGIN IF NEW.buyer={actor} THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='forced fuel receipt failure'; END IF; END");
            try
            {
                bool failed=false;try{Fill();}catch(Exception){failed=true;}
                check(failed&&Fuel()==45&&Cash()==340&&Recipient()==105&&Stock()==fuelGoods&&History()==5&&Totals(actor)==(926L,750L)&&Totals(to)==(100L,0L),"late fuel receipt failure rolls back both finance events and fuel, balances, stock and history");
            }
            finally{db.Execute($"DROP TRIGGER IF EXISTS {fault}");}
            var filled=Fill();
            check(filled!=null&&Fuel()==30&&Cash()==290&&Recipient()==155&&Totals(actor)==(926L,800L)&&Totals(to)==(150L,0L)&&History()==6,"personal station fuel and exact purchase movements commit together");
            check(StationFuelStore.MarkPublished(db,filled.Receipt)&&Fill()==null&&History()==6&&Totals(actor)==(926L,800L),"station replay cannot charge or log again");
            string fuelLeft=Stock();
            db.Execute($"CREATE TRIGGER {fault} BEFORE INSERT ON regal_finance_events FOR EACH ROW BEGIN IF NEW.actor={to} THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='forced depot seller failure'; END IF; END");
            try
            {
                bool failed=false;try{FuelDepotStore.Buy(db,login,actor,290,shopId,toHolder,shopBank,fuelLeft,5,70,toBank,155,0,2,now,FinanceLedgerStore.AppendShop);}catch(Exception){failed=true;}
                check(failed&&Cash()==290&&Recipient()==155&&Stock()==fuelLeft&&History()==6&&Totals(actor)==(926L,800L)&&Totals(to)==(150L,0L),"fuel depot seller event failure rolls back buyer event and all financial effects");
            }
            finally{db.Execute($"DROP TRIGGER IF EXISTS {fault}");}
            var depot=FuelDepotStore.Buy(db,login,actor,290,shopId,toHolder,shopBank,fuelLeft,5,70,toBank,155,0,2,now,FinanceLedgerStore.AppendShop);
            check(depot!=null&&depot.LoadedFuel==2&&Cash()==280&&Recipient()==165&&Totals(actor)==(926L,810L)&&Totals(to)==(160L,0L)&&History()==7,"job fuel depot records actual personal wallet purchase");
            db.GetTable<PayoutRow>().Where(r=>r.Uuid==actor).Delete();

        }
        finally
        {
            db.Execute($"DROP TRIGGER IF EXISTS {fault}");
            db.Execute("DELETE FROM regal_finance_events WHERE actor IN (@a,@b)",new DataParameter("a",actor),new DataParameter("b",to));
            db.GetTable<PayoutRow>().Where(r=>r.Uuid==actor).Delete();
            if(car>0){db.GetTable<StationFuelReceipt>().Where(r=>r.Buyer==actor).Delete();db.Vehicles.Where(v=>v.AutoId==car).Delete();}
            if(shopId>0){db.Businesshistory.Where(h=>h.Bizid==shopId).Delete();db.Businesses.Where(b=>b.Id==shopId).Delete();}
            db.ItemsData.Where(i=>i.DataId=="char_"+actor).Delete();
            db.LotteryPlayers.Where(t=>t.Player==actor).Delete();
            db.Battlepass.Where(b=>b.UserId==actor).Delete();
            db.Characters.Where(c=>c.Uuid==actor||c.Uuid==to).Delete();
            db.Accounts.Where(a=>a.Login==login).Delete();
            db.Money.Where(m=>m.Id==bank||m.Id==toBank||m.Id==shopBank).Delete();
        }
    }
}
