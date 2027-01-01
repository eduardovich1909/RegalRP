using GTANetworkAPI;
using NeptuneEvo.Handles;
using System;
using NeptuneEvo.Core;
using Redage.SDK;
using Localization;
using NeptuneEvo.Players.Models;
using NeptuneEvo.Players;
using NeptuneEvo.Character;
using NeptuneEvo.Accounts;
using NeptuneEvo.Database;
using NeptuneEvo.MoneySystem;
using NeptuneEvo.Players.Phone.Auction.Models;
using NeptuneEvo.Functions;
using NeptuneEvo.Jobs.Models;
using NeptuneEvo.Quests;
using NeptuneEvo.VehicleData.LocalData;
using NeptuneEvo.VehicleData.LocalData.Models;

namespace NeptuneEvo.Jobs
{
    class AutoMechanic : Script
    {
        private static readonly nLog Log = new nLog("Jobs.AutoMechanic");

        public static void mechanicRepair(ExtPlayer player,ExtPlayer target,int price)
            =>MechanicService.Offer(player,target,MechanicServiceKind.Repair,price);

        public static void buyFuel(ExtPlayer player, int fuel)
        {
            try
            {
                var session=player.GetSessionData();var character=player.GetCharacterData();var account=player.GetAccountData();
                if(session==null||character==null||account==null||!player.IsInVehicle)return;
                var rent=session.RentData;var vehicle=player.Vehicle as ExtVehicle;
                var vehicleLocalData=vehicle?.GetVehicleLocalData();
                int BizID=CustomColShape.GetDataToEnum(player,ColShapeEnums.BusinessAction);
                if(rent==null||vehicle==null||vehicleLocalData==null||BizID==(int)ColShapeData.Error||!BusinessManager.BizList.TryGetValue(BizID,out var biz))return;
                bool Current()=>ReferenceEquals(player.GetSessionData(),session)&&ReferenceEquals(player.GetCharacterData(),character)&&ReferenceEquals(player.GetAccountData(),account)&&
                    ReferenceEquals(Main.GetPlayerByUUID(character.UUID),player)&&Main.PlayerUUIDs.TryGetValue(player.Name,out int uuid)&&uuid==character.UUID&&player.Name==session.Name&&
                    session.IsConnect&&session.BalanceWritesOpen&&account.Chars.Contains(character.UUID)&&!account.PurchaseStateUncertain&&!character.PurchaseProgressUncertain&&
                    character.IsSpawned&&character.IsAlive&&!session.DeathData.InDeath&&!session.DeathData.IsDying&&!session.CuffedData.Cuffed&&character.DemorganTime<=0&&
                    !Players.Disconnect.Repository.SavingAccounts.IsActive(account.Login.ToLowerInvariant())&&!Admin.IsServerStoping&&
                    character.WorkID==(int)JobsId.CarMechanic&&session.WorkData.OnWork&&ReferenceEquals(session.RentData,rent)&&rent.IsJob&&rent.Date>DateTime.Now&&
                    ReferenceEquals(rent.Vehicle,vehicle)&&player.IsInVehicle&&ReferenceEquals(player.Vehicle,vehicle)&&player.VehicleSeat==(int)VehicleSeat.Driver&&
                    vehicle.Exists&&!VehicleStreaming.VehiclesDelele.Contains(vehicle)&&ReferenceEquals(vehicle.GetVehicleLocalData(),vehicleLocalData)&&
                    vehicleLocalData.WorkId==JobsId.CarMechanic&&vehicleLocalData.WorkDriver==character.UUID&&!vehicleLocalData.IsDeath&&!vehicleLocalData.FuelDepotBlocked&&!vehicleLocalData.MechanicServiceBlocked&&
                    (vehicleLocalData.Access==VehicleAccess.Rent||vehicleLocalData.Access==VehicleAccess.Work)&&player.Dimension==0&&vehicle.Dimension==0&&
                    CustomColShape.GetDataToEnum(player,ColShapeEnums.BusinessAction)==BizID&&BusinessManager.BizList.TryGetValue(BizID,out var exactBiz)&&ReferenceEquals(exactBiz,biz)&&
                    biz.Type==1&&!biz.IsAuction&&!biz.IsDeleted&&!Players.Phone.Auction.Repository.IsAssetBlocked(AuctionType.Biz,BizID)&&
                    !Players.Phone.Auction.Repository.IsElement(AuctionType.Biz,BizID)&&
                    character.JobSkills.ContainsKey(5)&&Main.GetPlayerJobLevelBonus(5,character.JobSkills[5]).Item1>=3&&
                    session.ItemsTrade==null&&session.TradePropertyData==null;
                if(!Current()){Notify.Send(player,NotifyType.Error,NotifyPosition.BottomCenter,LangFunc.GetText(LangType.Ru,DataName.MustBeMechanikAndWorkCar),3000);return;}
                lock(Character.Change.Repository.Gate)
                lock(Players.Phone.Auction.Repository.AuctionGate)
                lock(biz)
                {
                    if(!Character.Load.Events.CharacterRequests.TryEnter(character.UUID))return;
                    try
                    {
                        lock(account)
                        lock(character)
                        lock(Bank.BalanceLock)
                        {
                            if(!Current()||biz.Products.Count==0)return;
                            var product=biz.Products[0];int loaded=vehicleLocalData.VehLoadedFuel,stock=product.Lefts,unit=product.Price;
                            string owner=biz.Owner;
                            if(product.Name!="Бензин"||stock<fuel||!FuelDepotStore.TryQuote(loaded,fuel,unit,out int total)||character.Money<total)
                            {Notify.Send(player,NotifyType.Error,NotifyPosition.BottomCenter,"Недоступный объём топлива или недостаточно средств/товара.",3000);return;}
                            int profitBankId=0;
                            if(biz.IsOwner()&&(!Main.PlayerBankAccs.TryGetValue(owner,out profitBankId)||profitBankId<=0))return;
                            bool SameQuote()=>Current()&&biz.Owner==owner&&biz.Products.Count>0&&ReferenceEquals(biz.Products[0],product)&&
                                product.Name=="Бензин"&&product.Lefts==stock&&product.Price==unit&&vehicleLocalData.VehLoadedFuel==loaded;
                            void Freeze()
                            {
                                vehicleLocalData.FuelDepotBlocked=true;
                                if(ReferenceEquals(player.GetSessionData(),session))session.BalanceWritesOpen=false;
                                if(profitBankId>0)Bank.FreezeRenameBanks(new[]{profitBankId});
                                try{Players.Phone.Auction.Repository.BlockAsset(AuctionType.Biz,BizID,biz);}catch(Exception e){Log.Write($"Fuel depot freeze notification: {e.GetType().Name}");}
                                Log.Write($"Fuel depot {BizID} needs reconciliation.",nLog.Type.Error);
                            }
                            var result=NeptuneEvo.Database.Models.Money.CommitShopSale<FuelDepotResult>(player,(db,cash)=>
                            {
                                if(!SameQuote()||!biz.PrepareShopSnapshot(db,owner,total,profitBankId,out string expected,out int profitBalance))return null;
                                return FuelDepotStore.Buy(db,account.Login,character.UUID,cash,BizID,owner,biz.BankID,expected,unit,stock,profitBankId,profitBalance,loaded,fuel,DateTime.Now,NeptuneEvo.Database.FinanceLedgerStore.AppendShop);
                            },out bool uncertain);
                            if(result==null){if(uncertain)Freeze();return;}
                            try
                            {
                                if(!SameQuote()||result.LoadedFuel!=loaded+fuel||result.Quantity!=fuel)throw new InvalidOperationException("Committed job fuel scope changed.");
                                biz.PublishFuelDepotSettlement(product,stock,unit,owner,profitBankId,result);
                                vehicleLocalData.VehLoadedFuel=result.LoadedFuel;
                            }
                            catch(Exception e){Freeze();Debugs.Repository.Exception(e);return;}
                            try
                            {
                                Trigger.ClientEvent(player,"client.charStore.Money",result.Cash);
                                GameLog.Money($"player({character.UUID})",$"biz({BizID})",total,"mechanicBuyFuel");
                                if(profitBankId>0)GameLog.Money($"biz({BizID})",$"bank({profitBankId})",total,"bizProfit");
                                Notify.Send(player,NotifyType.Success,NotifyPosition.BottomCenter,LangFunc.GetText(LangType.Ru,DataName.YouFillBack,vehicleLocalData.VehLoadedFuel),5000);
                            }
                            catch(Exception e){Log.Write($"Fuel depot notification failed: {e.GetType().Name}");}
                        }
                    }
                    finally{Character.Load.Events.CharacterRequests.Exit(character.UUID);}
                }
            }
            catch(Exception e){Log.Write($"buyFuel Exception: {e}");}
        }

        public static void mechanicFuel(ExtPlayer player,ExtPlayer target,int fuel,int pricePerLitr)
            =>MechanicService.Offer(player,target,MechanicServiceKind.Fuel,0,fuel,pricePerLitr);
    }
}
