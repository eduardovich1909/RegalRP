using System;
using System.Linq;
using GTANetworkAPI;
using NeptuneEvo.Accounts;
using NeptuneEvo.Character;
using NeptuneEvo.Database;
using NeptuneEvo.Handles;
using NeptuneEvo.Jobs.Models;
using NeptuneEvo.Organizations.Models;
using NeptuneEvo.Players;
using NeptuneEvo.Players.Phone.Auction.Models;
using NeptuneEvo.VehicleData.LocalData.Models;
using NeptuneEvo.VehicleData.LocalData;
using Redage.SDK;
using Localization;

namespace NeptuneEvo.Core
{
    internal static class MechanicService
    {
        private static readonly MechanicServiceIntentStore Intents=new MechanicServiceIntentStore();
        private static readonly nLog Log=new nLog("MechanicService");
        private static void Error(ExtPlayer p)=>Notify.Send(p,NotifyType.Error,NotifyPosition.BottomCenter,
            "Услуга не выполнена: проверьте рабочий транспорт, расстояние, цену и доступность средств.",4000);
        private sealed class Scope
        {
            public MechanicServiceSnapshot Quote;
            public ExtVehicle Work,Target;
            public VehicleLocalData WorkLocal,TargetLocal;
            public Players.Models.RentData Rent;
            public VehicleData.Models.VehicleData Personal;
            public OrganizationData Org;
            public OrganizationVehicleData OrgAsset;
            public object Asset=> (object)Personal??(object)OrgAsset??TargetLocal;
            public long Epoch=>Personal?.OwnershipEpoch??0;
        }
        private static bool Actor(ExtPlayer player)
        {
            var a=player.GetAccountData();var c=player.GetCharacterData();var s=player.GetSessionData();
            return a!=null&&c!=null&&s!=null&&s.IsConnect&&s.BalanceWritesOpen&&a.Chars.Contains(c.UUID)&&c.IsSpawned&&c.IsAlive&&!s.DeathData.InDeath&&!s.DeathData.IsDying&&!s.CuffedData.Cuffed&&
                !s.CreatorData.Inside&&c.DemorganTime<=0&&ReferenceEquals(Main.GetPlayerByUUID(c.UUID),player)&&Main.PlayerUUIDs.TryGetValue(player.Name,out int uuid)&&uuid==c.UUID&&player.Name==s.Name&&
                !a.PurchaseStateUncertain&&!c.PurchaseProgressUncertain&&!Players.Disconnect.Repository.SavingAccounts.IsActive(a.Login.ToLowerInvariant())&&
                s.ItemsTrade==null&&s.TradePropertyData==null&&s.SellItemData?.Seller==null&&s.SellItemData?.Buyer==null&&!VehicleSale.HasPending(c.UUID)&&!BusinessSale.Intents.HasPending(c.UUID,DateTime.UtcNow);
        }
        private static bool Registered(ExtVehicle vehicle,VehicleLocalData local)
        {
            if(vehicle==null||local==null||!vehicle.Exists||VehicleStreaming.VehiclesDelele.Contains(vehicle)||local.IsDeath||local.MechanicServiceBlocked||string.IsNullOrWhiteSpace(local.NumberPlate))return false;
            return ReferenceEquals(VehicleData.LocalData.Repository.GetVehicleToNumber(local.Access,local.NumberPlate),vehicle)&&
                ReferenceEquals(vehicle.GetVehicleLocalData(),local);
        }
        private static Scope Capture(ExtPlayer seller,ExtPlayer buyer,MechanicServiceKind kind,int price,int liters,int unit)
        {
            if(seller==null||buyer==null||ReferenceEquals(seller,buyer)||Admin.IsServerStoping||!Actor(seller)||!Actor(buyer)||
                !seller.IsInVehicle||!buyer.IsInVehicle||seller.VehicleSeat!=(int)VehicleSeat.Driver||buyer.VehicleSeat!=(int)VehicleSeat.Driver||seller.Dimension!=buyer.Dimension)return null;
            var sc=seller.GetCharacterData();var bc=buyer.GetCharacterData();var ss=seller.GetSessionData();
            var sa=seller.GetAccountData();var ba=buyer.GetAccountData();
            if(sc.UUID==bc.UUID||string.Equals(sa.Login,ba.Login,StringComparison.OrdinalIgnoreCase)||sc.WorkID!=(int)JobsId.CarMechanic||!ss.WorkData.OnWork)return null;
            var work=seller.Vehicle as ExtVehicle;var target=buyer.Vehicle as ExtVehicle;var rent=ss.RentData;
            if(work==null||target==null||ReferenceEquals(work,target)||rent==null||!rent.IsJob||rent.Date<=DateTime.Now||!ReferenceEquals(rent.Vehicle,work)||work.Dimension!=seller.Dimension||target.Dimension!=buyer.Dimension||
                !(work.Position.DistanceTo(target.Position)<=5))return null;
            var workLocal=work.GetVehicleLocalData();var targetLocal=target.GetVehicleLocalData();
            if(!Registered(work,workLocal)||!Registered(target,targetLocal)||workLocal.WorkId!=JobsId.CarMechanic||workLocal.WorkDriver!=sc.UUID||workLocal.FuelDepotBlocked||
                (workLocal.Access!=VehicleAccess.Work&&workLocal.Access!=VehicleAccess.Rent))return null;
            if(targetLocal.Access==VehicleAccess.AutoRoom||targetLocal.Access==VehicleAccess.Admin||targetLocal.Access==VehicleAccess.Event)return null;
            int cargo=kind==MechanicServiceKind.Fuel?workLocal.VehLoadedFuel:0,fuel=kind==MechanicServiceKind.Fuel?targetLocal.Petrol:0,max=kind==MechanicServiceKind.Fuel?targetLocal.MaxPetrol:0;
            if(!MechanicServiceStore.TryPrice(kind,price,liters,unit,cargo,fuel,max,out int amount))return null;
            var q=new MechanicServiceSnapshot{Kind=kind,Buyer=bc.UUID,Seller=sc.UUID,BuyerLogin=ba.Login,SellerLogin=sa.Login,BuyerName=buyer.Name,SellerName=seller.Name,
                Price=amount,Liters=liters,UnitPrice=unit,Cargo=cargo,TargetFuel=fuel,MaxFuel=max,Plate=targetLocal.NumberPlate,Model=target.Model.ToString(System.Globalization.CultureInfo.InvariantCulture)};
            var scope=new Scope{Quote=q,Work=work,Target=target,WorkLocal=workLocal,TargetLocal=targetLocal,Rent=rent};
            if(targetLocal.Access==VehicleAccess.Personal||targetLocal.Access==VehicleAccess.Garage)
            {
                var personal=VehicleManager.GetVehicleToNumber(q.Plate);
                if(personal==null||!ReferenceEquals(VehicleManager.GetVehicleToAutoId(personal.SqlId),personal)||personal.Number!=q.Plate||
                    personal.Health<=0||target.Model!=NAPI.Util.GetHashKey(personal.Model)||!VehicleManager.CanPublishPlates((personal,personal.Number,personal.Number))||
                    Players.Phone.Auction.Repository.IsAssetBlocked(AuctionType.Vehicle,personal.SqlId)||Players.Phone.Auction.Repository.IsElement(AuctionType.Vehicle,personal.SqlId))return null;
                scope.Personal=personal;q.Target=MechanicTargetKind.Personal;q.VehicleId=personal.SqlId;q.Owner=personal.Holder;q.Model=personal.Model;q.KeyNum=personal.KeyNum;
            }
            else if(targetLocal.Access==VehicleAccess.Organization||targetLocal.Access==VehicleAccess.OrganizationGarage)
            {
                var org=Organizations.Manager.GetOrganizationData(targetLocal.Fraction);
                if(org==null||!org.Status||!org.Vehicles.TryGetValue(q.Plate,out var asset)||!Organizations.Manager.IsExactGovernmentVehicle(org,q.Plate,asset)||
                    OrgVehicleGovSale.IsBlocked(org.Id,q.Plate)||OrgVehicleGovSale.IsRetiredNumber(q.Plate)||target.Model!=NAPI.Util.GetHashKey(asset.model)||targetLocal.MinRank!=asset.rank||asset.garageId>=org.Used.Length||!org.Used[asset.garageId])return null;
                scope.Org=org;scope.OrgAsset=asset;q.Target=MechanicTargetKind.Organization;q.OrgId=org.Id;q.OrgSlot=asset.garageId;q.OrgRank=asset.rank;q.Model=asset.model;
            }
            else q.Target=MechanicTargetKind.Native;
            return MechanicServiceStore.Valid(q)?scope:null;
        }
        internal static void Offer(ExtPlayer seller,ExtPlayer buyer,MechanicServiceKind kind,int price,int liters=0,int unit=0)
        {
            try
            {
                lock(Character.Change.Repository.Gate)
                lock(Players.Phone.Auction.Repository.AuctionGate)
                {
                    var scope=Capture(seller,buyer,kind,price,liters,unit);if(scope==null||buyer.GetCharacterData().Money<scope.Quote.Price){Error(seller);return;}
                    var q=scope.Quote;
                    var intent=Intents.Issue(q,buyer.GetAccountData(),buyer.GetCharacterData(),buyer.GetSessionData(),seller.GetAccountData(),seller.GetCharacterData(),seller.GetSessionData(),scope.Work,scope.Target,scope.Asset,scope.Epoch,DateTime.UtcNow);
                    if(intent==null){Error(seller);return;}
                    string text=kind==MechanicServiceKind.Repair?LangFunc.GetText(LangType.Ru,DataName.MechanikRepairTo,seller.Value,MoneySystem.Wallet.Format(q.Price)):
                        LangFunc.GetText(LangType.Ru,DataName.PlayerOfferFill,seller.Value,q.Liters,q.Price);
                    Trigger.ClientEvent(buyer,"openDialog","MechanicService:"+intent.Token.ToString("N"),text);
                    Notify.Send(seller,NotifyType.Info,NotifyPosition.BottomCenter,"Предложение об услуге отправлено.",3000);
                }
            }
            catch(Exception e){Debugs.Repository.Exception(e);Error(seller);}
        }
        internal static void Confirm(ExtPlayer buyer,Guid token,bool yes)
        {
            try
            {
                var ba=buyer.GetAccountData();var bc=buyer.GetCharacterData();var bs=buyer.GetSessionData();
                if(ba==null||bc==null||bs==null)return;
                var intent=Intents.Take(bc.UUID,token,ba,bc,bs,DateTime.UtcNow);if(intent==null||!yes)return;
                ExtPlayer completedSeller=null;object completedSellerSession=null,completedSellerCharacter=null;
                MechanicServiceReceipt completedReceipt=null;
                lock(Character.Change.Repository.Gate)
                lock(Players.Phone.Auction.Repository.AuctionGate)
                {
                    var seller=Main.GetPlayerByUUID(intent.Seller);if(seller==null){Error(buyer);return;}
                    var sa=seller.GetAccountData();var sc=seller.GetCharacterData();var ss=seller.GetSessionData();
                    int repair=intent.Kind==MechanicServiceKind.Repair?intent.Price:0;
                    var scope=Capture(seller,buyer,intent.Kind,repair,intent.Liters,intent.UnitPrice);
                    bool Matches(Scope s)=>s!=null&&intent.Matches(s.Quote,ba,bc,bs,sa,sc,ss,s.Work,s.Target,s.Asset,s.Epoch,DateTime.UtcNow)&&
                        ReferenceEquals(scope.Rent,s.Rent)&&ReferenceEquals(scope.WorkLocal,s.WorkLocal)&&ReferenceEquals(scope.TargetLocal,s.TargetLocal);
                    if(scope==null||!Matches(scope)){Error(buyer);return;}
                    int first=Math.Min(bc.UUID,sc.UUID),second=Math.Max(bc.UUID,sc.UUID);
                    if(!Character.Load.Events.CharacterRequests.TryEnter(first)){Error(buyer);return;}
                    try
                    {
                        if(!Character.Load.Events.CharacterRequests.TryEnter(second)){Error(buyer);return;}
                        try
                        {
                            lock((object)scope.Org??scope.Asset)
                            lock(scope.Asset)
                            lock(string.CompareOrdinal(ba.Login,sa.Login)<0?ba:sa)
                            lock(string.CompareOrdinal(ba.Login,sa.Login)<0?sa:ba)
                            lock(bc.UUID<sc.UUID?bc:sc)
                            lock(bc.UUID<sc.UUID?sc:bc)
                            {
                                bool Current()=>Matches(Capture(seller,buyer,intent.Kind,repair,intent.Liters,intent.UnitPrice));
                                if(!Current()){Error(buyer);return;}
                                void Freeze()
                                {
                                    scope.WorkLocal.MechanicServiceBlocked=true;scope.WorkLocal.FuelDepotBlocked=true;scope.TargetLocal.MechanicServiceBlocked=true;
                                    if(ReferenceEquals(buyer.GetSessionData(),bs))bs.BalanceWritesOpen=false;
                                    if(ReferenceEquals(seller.GetSessionData(),ss))ss.BalanceWritesOpen=false;
                                    if(scope.Org!=null)OrgVehicleGovSale.FreezeExact(scope.Org.Id,scope.Quote.Plate);
                                    if(scope.Personal!=null)try{Players.Phone.Auction.Repository.BlockAsset(AuctionType.Vehicle,scope.Personal.SqlId,scope.Personal);}catch(Exception e){Log.Write($"Mechanic freeze notification: {e.GetType().Name}");}
                                    Log.Write($"Mechanic service needs reconciliation: {scope.Quote.Plate}",nLog.Type.Error);
                                }
                                var receipt=NeptuneEvo.Database.Models.Money.CommitMechanicService(buyer,seller,scope.Quote,token,Current,out bool uncertain);
                                if(receipt==null){if(uncertain)Freeze();Error(buyer);return;}
                                try
                                {
                                    if(!Current())throw new InvalidOperationException("Committed mechanic native scope changed.");
                                    PublishNative(scope,receipt);
                                    using var db=new global::Database.ServerBD("MainDB");
                                    if(!MechanicServiceStore.MarkPublished(db,receipt))throw new InvalidOperationException("Mechanic publication acknowledgement failed.");
                                }
                                catch(Exception e){Freeze();Debugs.Repository.Exception(e);Error(buyer);return;}
                                completedSeller=seller;completedSellerSession=ss;completedSellerCharacter=sc;completedReceipt=receipt;
                            }
                        }
                        finally{Character.Load.Events.CharacterRequests.Exit(second);}
                    }
                    finally{Character.Load.Events.CharacterRequests.Exit(first);}
                }
                // Optional rewards and notifications cannot hold the committed asset/account gates.
                if(completedReceipt!=null&&ReferenceEquals(buyer.GetSessionData(),bs)&&ReferenceEquals(buyer.GetCharacterData(),bc)&&
                    ReferenceEquals(completedSeller.GetSessionData(),completedSellerSession)&&ReferenceEquals(completedSeller.GetCharacterData(),completedSellerCharacter))
                    try{PostCommit(completedSeller,buyer,intent.Kind,completedReceipt);}catch(Exception e){Log.Write($"Mechanic post-commit effect: {e.GetType().Name}");}
            }
            catch(Exception e){Debugs.Repository.Exception(e);Error(buyer);}
        }
        private static void PublishNative(Scope scope,MechanicServiceReceipt receipt)
        {
            var target=scope.Target;var targetLocal=scope.TargetLocal;var personal=scope.Personal;
            if(receipt.Kind==(int)MechanicServiceKind.Repair)
            {
                if(personal!=null)personal.Health=1000;
                target.Repair();
                if(!target.Exists||target.Health<999)throw new InvalidOperationException("Native repair not confirmed.");
                // Preserve old repair displacement/orientation on the exact target.
                NAPI.Entity.SetEntityPosition(target,target.Position+new Vector3(0,0,0.5f));
                NAPI.Entity.SetEntityRotation(target,new Vector3(0,0,target.Rotation.Z));
            }
            else
            {
                if(personal!=null)personal.Fuel=receipt.FuelAfter;
                if(scope.OrgAsset!=null)scope.OrgAsset.petrol=receipt.FuelAfter;
                targetLocal.Petrol=receipt.FuelAfter;
                target.SetSharedData("PETROL",receipt.FuelAfter);
                scope.WorkLocal.VehLoadedFuel=receipt.CargoAfter;
            }
        }
        private static void PostCommit(ExtPlayer seller,ExtPlayer buyer,MechanicServiceKind kind,MechanicServiceReceipt receipt)
        {
            var sc=seller.GetCharacterData();var ss=seller.GetSessionData();var bs=buyer.GetSessionData();
            if(sc==null||ss==null||bs==null||sc.UUID!=receipt.Seller||buyer.GetCharacterData()?.UUID!=receipt.Buyer)return;
            bs.WorkData.Player=null;
            Trigger.ClientEvent(buyer,"client.charStore.Money",receipt.BuyerAfter);Trigger.ClientEvent(seller,"client.charStore.Money",receipt.SellerAfter);
            GameLog.Money($"player({receipt.Buyer})",$"player({receipt.Seller})",receipt.Price,kind==MechanicServiceKind.Repair?"mechanicRepair":"mechanicFuel");
            if(kind==MechanicServiceKind.Fuel)
            {
                Notify.Send(buyer,NotifyType.Success,NotifyPosition.BottomCenter,LangFunc.GetText(LangType.Ru,DataName.YouPayFillRepairVeh),3000);
                Notify.Send(seller,NotifyType.Info,NotifyPosition.BottomCenter,LangFunc.GetText(LangType.Ru,DataName.PlayerPayedFillVeh,buyer.Value),3000);
                Commands.RPChat("sme",seller,LangFunc.GetText(LangType.Ru,DataName.FilledVeh));return;
            }
            Notify.Send(buyer,NotifyType.Success,NotifyPosition.BottomCenter,LangFunc.GetText(LangType.Ru,DataName.RepairPayed),3000);
            Notify.Send(seller,NotifyType.Info,NotifyPosition.BottomCenter,LangFunc.GetText(LangType.Ru,DataName.PlayerPayedRepair,buyer.Value),3000);
            Commands.RPChat("sme",seller,LangFunc.GetText(LangType.Ru,DataName.RepairVehi));
            BattlePass.Repository.UpdateReward(seller,91);BattlePass.Repository.UpdateReward(seller,58);
            if(Quests.qMain.GetQuestsLine(seller,Quests.Zdobich.QuestName)==(int)Quests.zdobich_quests.Stage11)
            {
                int saved=Quests.qMain.GetQuestsData(seller,Quests.Zdobich.QuestName,(int)Quests.zdobich_quests.Stage11);
                ss.WorkData.PointsCount=(int)Math.Min(int.MaxValue,(long)Math.Max(saved,ss.WorkData.PointsCount)+receipt.Price);
                // Preserve the existing $500 goal for the mechanic—not the customer.
                if(ss.WorkData.PointsCount>=500)
                {
                    Quests.qMain.UpdateQuestsStage(seller,Quests.Zdobich.QuestName,(int)Quests.zdobich_quests.Stage11,1,isUpdateHud:true);
                    Quests.qMain.UpdateQuestsComplete(seller,Quests.Zdobich.QuestName,(int)Quests.zdobich_quests.Stage11,true);
                    Trigger.SendChatMessage(seller,"!{#fc0}"+LangFunc.GetText(LangType.Ru,DataName.QuestPartComplete));
                }
                else Quests.qMain.UpdateQuestsData(seller,Quests.Zdobich.QuestName,(int)Quests.zdobich_quests.Stage11,ss.WorkData.PointsCount.ToString());
            }
            if(ss.WorkData.LastClientTime<DateTime.Now)
            {
                if(sc.JobSkills.ContainsKey(5)){if(sc.JobSkills[5]<250)sc.JobSkills[5]+=1;}
                else sc.JobSkills.Add(5,1);
                ss.WorkData.LastClientTime=DateTime.Now.AddMinutes(5);
            }
        }
    }
}
