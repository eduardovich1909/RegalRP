using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using global::Database;
using GTANetworkAPI;
using LinqToDB;
using NeptuneEvo.Accounts;
using NeptuneEvo.Character;
using NeptuneEvo.Chars.Models;
using NeptuneEvo.Database;
using NeptuneEvo.Handles;
using NeptuneEvo.MoneySystem;
using NeptuneEvo.Organizations.Models;
using NeptuneEvo.Organizations.Player;
using NeptuneEvo.Players;
using NeptuneEvo.Players.Phone.Auction.Models;
using NeptuneEvo.Table.Models;
using NeptuneEvo.VehicleData.Models;
using NeptuneEvo.VehicleData.LocalData.Models;
using NeptuneEvo.VehicleData.LocalData;
using Newtonsoft.Json;
using Redage.SDK;
using Auction=NeptuneEvo.Players.Phone.Auction.Repository;

namespace NeptuneEvo.Core
{
 public sealed class VehicleTuning:Script
 {
    private static readonly nLog Log=new nLog("VehicleTuning");
    private static readonly object Gate=new object();
    private sealed class Scope
    {
        internal object A,C,S;
        internal ExtPlayer P;
        internal ExtVehicle Vehicle;
        internal VehicleLocalData Local;
        internal VehicleData.Models.VehicleData Personal;
        internal OrganizationData Org;
        internal OrganizationVehicleData OrgAsset;
        internal OrganizationMemberData Member;
        internal Business Biz;
        internal Product Part;
        internal int Mode,Markup,ModelPrice,KeyNum,Slot,Rank;
        internal uint Dimension;
        internal long BizEpoch;
        internal string Plate,Model,Before,Owner;
        internal VehicleCustomization Components=>Personal!=null?Personal.Components:OrgAsset?.customization;
        internal object Asset=>Personal!=null?(object)Personal:OrgAsset;
    }
    private sealed class Offer
    {
        internal Scope Scope;
        internal Guid Token=Guid.NewGuid();
        internal DateTime Expires=DateTime.UtcNow.AddMinutes(15);
    }
    private static readonly Dictionary<int,Offer> Offers=new Dictionary<int,Offer>();
    private static readonly HashSet<int> Actors=new HashSet<int>();
    private static readonly HashSet<string> Plates=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    internal static bool IsActorPending(int actor){lock(Gate)return Actors.Contains(actor);}
    private static bool IsPending(int actor,string plate){lock(Gate)return Actors.Contains(actor)||plate!=null&&Plates.Contains(plate);}
    private static void Error(ExtPlayer p)=>Notify.Send(p,NotifyType.Error,NotifyPosition.BottomCenter,"Тюнинг не выполнен. Проверьте доступ, запчасти и наличные.",4000);
    private static bool Actor(ExtPlayer p)
    {
        if(p==null||!p.Exists||p.Health<=0||Admin.IsServerStoping)return false;
        var a=p.GetAccountData();var c=p.GetCharacterData();var s=p.GetSessionData();
        return a!=null&&c!=null&&s!=null&&s.IsConnect&&s.BalanceWritesOpen&&c.IsAlive&&c.IsSpawned&&!s.DeathData.InDeath&&!s.DeathData.IsDying&&!s.CuffedData.Cuffed&&!s.CreatorData.Inside&&c.DemorganTime<=0&&a.Chars.Contains(c.UUID)&&
            !a.PurchaseStateUncertain&&!c.PurchaseProgressUncertain&&ReferenceEquals(Main.GetPlayerByUUID(c.UUID),p)&&Main.PlayerUUIDs.TryGetValue(p.Name,out int uuid)&&uuid==c.UUID&&s.Name==p.Name&&
            !Players.Disconnect.Repository.SavingAccounts.IsActive(a.Login.ToLowerInvariant())&&s.ItemsTrade==null&&s.TradePropertyData==null&&s.SellItemData?.Seller==null&&s.SellItemData?.Buyer==null&&!VehicleSale.HasPending(c.UUID)&&!BusinessSale.Intents.HasPending(c.UUID,DateTime.UtcNow);
    }
    private static Scope Capture(ExtPlayer p,ExtVehicle vehicle,int mode,int bizId,bool placed)
    {
        if(!Actor(p)||vehicle==null||!vehicle.Exists||!p.IsInVehicle||!ReferenceEquals(p.Vehicle,vehicle)||p.VehicleSeat!=(int)VehicleSeat.Driver||p.Dimension!=vehicle.Dimension||VehicleStreaming.VehiclesDelele.Contains(vehicle))return null;
        var a=p.GetAccountData();var c=p.GetCharacterData();var s=p.GetSessionData();var l=vehicle.GetVehicleLocalData();
        if(l==null||l.IsDeath||l.MechanicServiceBlocked||l.FuelDepotBlocked||string.IsNullOrWhiteSpace(l.NumberPlate)||l.NumberPlate!=vehicle.NumberPlate||IsPending(c.UUID,l.NumberPlate)||
            !ReferenceEquals(VehicleData.LocalData.Repository.GetVehicleToNumber(l.Access,l.NumberPlate),vehicle)||placed&&vehicle.Dimension!=Dimensions.RequestPrivateDimension(p.Value))return null;
        string plate=l.NumberPlate;var scope=new Scope{P=p,A=a,C=c,S=s,Vehicle=vehicle,Local=l,Mode=mode,Plate=plate,Dimension=vehicle.Dimension};
        if(mode==1)
        {
            if(l.Access!=VehicleAccess.Organization||!p.IsOrganizationAccess(RankToAccess.OrgTuning,false))return null;
            var org=p.GetOrganizationData();var member=p.GetOrganizationMemberData();
            if(org==null||member==null||org.Id!=l.Fraction||member.Id!=org.Id||member.UUID!=c.UUID||!ReferenceEquals(Organizations.Manager.GetOrganizationMemberData(c.UUID,org.Id),member)||!org.Vehicles.TryGetValue(plate,out var asset)||
                !Organizations.Manager.IsExactGovernmentVehicle(org,plate,asset)||OrgVehicleGovSale.IsBlocked(org.Id,plate)||OrgVehicleGovSale.IsRetiredNumber(plate)||l.MinRank!=asset.rank||vehicle.Model!=NAPI.Util.GetHashKey(asset.model))return null;
            scope.Org=org;scope.Member=member;scope.OrgAsset=asset;scope.Slot=asset.garageId;scope.Rank=asset.rank;scope.Model=asset.model;scope.Markup=100;
        }
        else
        {
            if(l.Access!=VehicleAccess.Personal||!VehicleManager.canAccessByNumber(p,plate)||vehicle.Class==13||VehicleModel.AirAutoRoom.isAirCar(vehicle.Model)!=(mode==2)||mode!=0&&mode!=2)return null;
            var asset=VehicleManager.GetVehicleToNumber(plate);
            if(asset==null||!ReferenceEquals(VehicleManager.GetVehicleToAutoId(asset.SqlId),asset)||asset.Number!=plate||vehicle.Model!=NAPI.Util.GetHashKey(asset.Model)||Auction.IsAssetBlocked(AuctionType.Vehicle,asset.SqlId)||Auction.IsElement(AuctionType.Vehicle,asset.SqlId)||VehicleRecovery.IsPending(c.UUID,asset.SqlId))return null;
            scope.Personal=asset;scope.KeyNum=asset.KeyNum;scope.Model=asset.Model;scope.Owner=asset.Holder;scope.Markup=100;
        }
        if(mode!=2)
        {
            if(!BusinessManager.BizList.TryGetValue(bizId,out var biz)||biz.Type!=12||biz.IsAuction||Auction.IsAssetBlocked(AuctionType.Biz,bizId)||biz.Products==null||biz.Products.Count<1||biz.Products[0].Name!="Запчасти"||biz.Products[0].Price<=0)return null;
            if(!placed&&!biz.ContainsTuningPoint(p.Position))return null;
            scope.Biz=biz;scope.Part=biz.Products[0];scope.BizEpoch=biz.OwnershipEpoch;if(mode==0)scope.Markup=scope.Part.Price;
        }
        if(!BusinessManager.BusProductsData.TryGetValue(scope.Model,out var product))return null;
        long model=(long)product.Price*(BusinessManager.CarsNames[2].Contains(scope.Model)?10:1);
        if(model<=0||model>int.MaxValue||scope.Components==null)return null;
        scope.ModelPrice=(int)model;scope.Before=JsonConvert.SerializeObject(scope.Components);return scope;
    }
    private static bool Same(Scope x,Scope y)=>x!=null&&y!=null&&ReferenceEquals(x.P,y.P)&&ReferenceEquals(x.A,y.A)&&ReferenceEquals(x.C,y.C)&&ReferenceEquals(x.S,y.S)&&ReferenceEquals(x.Vehicle,y.Vehicle)&&ReferenceEquals(x.Local,y.Local)&&
        ReferenceEquals(x.Asset,y.Asset)&&ReferenceEquals(x.Org,y.Org)&&ReferenceEquals(x.Member,y.Member)&&ReferenceEquals(x.Biz,y.Biz)&&ReferenceEquals(x.Part,y.Part)&&x.BizEpoch==y.BizEpoch&&x.Mode==y.Mode&&x.Dimension==y.Dimension&&x.Plate==y.Plate&&x.Model==y.Model&&x.Owner==y.Owner&&x.Markup==y.Markup&&x.ModelPrice==y.ModelPrice&&x.KeyNum==y.KeyNum&&x.Slot==y.Slot&&x.Rank==y.Rank&&OrgVehicleGovSaleStore.JsonEqual(x.Before,y.Before);
    private static Offer Issue(Scope scope)
    {
        var o=new Offer{Scope=scope};lock(Gate)Offers[scope.P.GetUUID()]=o;return o;
    }
    internal static bool Open(ExtPlayer p,ExtVehicle v,int mode,int bizId)
    {
        if(p==null||v==null||!p.Exists||!v.Exists||!ReferenceEquals(p.Vehicle,v)||p.VehicleSeat!=(int)VehicleSeat.Driver||v.Dimension!=Dimensions.RequestPrivateDimension(p.Value))return false;
        MoveOccupants(v,p,v.Dimension);
        var scope=Capture(p,v,mode,bizId,true);
        if(scope==null)
        {
            if(mode==2){var pos=VehicleModel.AirAutoRoom.GetSpawnPosition();v.Position=pos.Item1;v.Rotation=pos.Item2;}
            else if(BusinessManager.BizList.TryGetValue(bizId,out var biz)){v.Position=new Vector3(biz.EnterPoint.X,biz.EnterPoint.Y,biz.EnterPoint.Z+1);}
            Trigger.Dimension(v,0);MoveOccupants(v,p,0);Error(p);return false;
        }
        var offer=Issue(scope);Trigger.ClientEvent(p,"client.custom.open",scope.Markup,scope.ModelPrice,scope.Before,mode,offer.Token.ToString("N"),scope.Model);return true;
    }
    private static void MoveOccupants(ExtVehicle v,ExtPlayer driver,uint dim)
    {
        foreach(var occupant in (v.GetVehicleLocalData()?.Occupants??new List<ExtPlayer>()).Concat(new[]{driver}).Distinct())
            if(occupant!=null&&occupant.Exists&&ReferenceEquals(occupant.Vehicle,v))Trigger.Dimension(occupant,dim);
    }
    internal static bool CanBoardAircraft(ExtPlayer p,ExtVehicle v,string plate)=>Actor(p)&&p.Dimension==0&&v!=null&&v.Exists&&v.Dimension==0&&v.NumberPlate==plate&&v.GetVehicleLocalData()?.Access==VehicleAccess.Personal&&VehicleModel.AirAutoRoom.isAirCar(v.Model)&&VehicleManager.canAccessByNumber(p,plate)&&!IsPending(p.GetUUID(),plate);
    internal static bool Eligible(ExtPlayer p,ExtVehicle v,int mode,int bizId)=>Capture(p,v,mode,bizId,false)!=null;
    private static ItemsData Row(ItemStruct item,string owner,string location)=>item?.Item==null?null:new ItemsData{AutoId=item.Item.SqlId,ItemId=(short)item.Item.ItemId,ItemCount=item.Item.Count,ItemData=item.Item.Data,DataId=owner,Location=location,SlotId=(short)item.Index};
    private static TuningQuote Quote(Scope scope,string category,int index,int other,int r,int g,int b)
    {
        var p=scope.P;var a=p.GetAccountData();var c=p.GetCharacterData();var q=new TuningQuote{Actor=c.UUID,Login=a.Login,Name=p.Name,Mode=scope.Mode,Plate=scope.Plate,Model=scope.Model,Owner=scope.Owner,VehicleId=scope.Personal?.SqlId??0,KeyNum=scope.Personal?.KeyNum??0,OrgId=scope.Org?.Id??0,OrgSlot=scope.OrgAsset?.garageId??0,OrgRank=scope.OrgAsset?.rank??0,
            BizId=scope.Mode==0?scope.Biz.ID:-1,BizBankId=scope.Mode==0?scope.Biz.BankID:0,BizOwner=scope.Mode==0?scope.Biz.Owner:null,Markup=scope.Markup,Stock=scope.Mode==0?scope.Part.Lefts:0,ModelPrice=scope.ModelPrice,Category=category,Index=index,OtherIndex=other,R=r,G=g,B=b,Before=scope.Before};
        if(scope.Mode==1)
        {
            var m=scope.Member;var o=scope.Org;
            q.Auth=new OrgVehicleGovSaleSnapshot{Uuid=c.UUID,OrgId=o.Id,OwnerUuid=o.OwnerUUID,Login=a.Login,ActorName=p.Name,MemberRank=m.Rank,DepartmentId=m.DepartmentId,DepartmentRank=m.DepartmentRank,Joined=m.Date,Access=JsonConvert.SerializeObject(m.Access),Lock=JsonConvert.SerializeObject(m.Lock),Ranks=JsonConvert.SerializeObject(o.Ranks),Departments=JsonConvert.SerializeObject(o.Departments),OrgStatus=o.Status};
        }
        else
        {
            string owner=$"char_{c.UUID}",need=$"{q.VehicleId}_{q.KeyNum}";if(Chars.InventoryAccess.IsBlocked(owner))return null;
            var direct=Chars.Repository.isItem(p,"inventory",ItemId.CarKey,need);if(direct!=null)q.Key=Row(direct,owner,"inventory");
            else
            {
                var ring=Chars.Repository.isItem(p,"inventory",ItemId.KeyRing);if(ring==null)return null;
                q.Ring=Row(ring,owner,"inventory");string ringOwner=$"CarKey_{q.Ring.AutoId}";
                if(Chars.InventoryAccess.IsBlocked(ringOwner))return null;
                q.Key=Row(Chars.Repository.isItemOther(ringOwner,ItemId.CarKey,need),ringOwner,"CarKey");
            }
        }
        var copy=JsonConvert.DeserializeObject<VehicleCustomization>(scope.Before);q.After=JsonConvert.SerializeObject(BusinessManager.GetCustomization(copy,category,index,other,r,g,b));
        return TuningRules.Valid(q)?q:null;
    }
    private static bool SameItem(ItemsData a,ItemsData b)=>a==null?b==null:b!=null&&a.AutoId==b.AutoId&&a.DataId==b.DataId&&a.Location==b.Location&&a.SlotId==b.SlotId&&a.ItemId==b.ItemId&&a.ItemCount==b.ItemCount&&a.ItemData==b.ItemData;
    [RemoteEvent("server.custom.confirm")]
    public static void Confirm(ExtPlayer p,string token,string category,int index,int other,int r,int g,int b)=>Trigger.SetMainTask(()=>ConfirmMain(p,token,category,index,other,r,g,b));
    private static void ConfirmMain(ExtPlayer p,string token,string category,int index,int other,int r,int g,int b)
    {
        var a=p.GetAccountData();var c=p.GetCharacterData();var s=p.GetSessionData();if(a==null||c==null||s==null||!Guid.TryParseExact(token,"N",out Guid id))return;
        Offer offer;lock(Gate){if(!Offers.TryGetValue(c.UUID,out offer)||offer.Token!=id||!ReferenceEquals(offer.Scope.A,a)||!ReferenceEquals(offer.Scope.C,c)||!ReferenceEquals(offer.Scope.S,s))return;Offers.Remove(c.UUID);}
        var old=offer.Scope;bool success=false;
        try
        {
            if(offer.Expires<=DateTime.UtcNow||!TuningRules.Selection(old.Mode,category,index,other,r,g,b)||!Character.Load.Events.CharacterRequests.TryEnter(c.UUID))return;
            try
            {
                lock(Character.Change.Repository.Gate)lock(Auction.AuctionGate)
                {
                    if(!Monitor.TryEnter(Chars.Repository.InventoryDragGate))return;
                    try
                    {
                        if(!Monitor.TryEnter(Organizations.Manager.MembershipGate))return;
                        try
                        {
                            lock((object)old.Biz??old.Asset)lock((object)old.Org??old.Asset)lock(old.Asset)lock(a)lock(c)lock(Bank.BalanceLock)
                            {
                                var now=Capture(p,old.Vehicle,old.Mode,old.Biz?.ID??-1,true);if(!Same(old,now))return;
                                var q=Quote(now,category,index,other,r,g,b);if(q==null||!TuningRules.TryPrice(category,index,q.Markup,q.ModelPrice,out int price)||Chars.UpdateData.CanIChange(p,price,true)!=255)return;
                                int profit=0;if(q.Mode==0&&now.Biz.IsOwner()&&(!Main.PlayerBankAccs.TryGetValue(q.BizOwner,out profit)||profit<=0))return;
                                bool Current()
                                {
                                    if(!Same(now,Capture(p,old.Vehicle,old.Mode,old.Biz?.ID??-1,true)))return false;
                                    var check=Quote(now,category,index,other,r,g,b);
                                    return check!=null&&check.Stock==q.Stock&&check.BizOwner==q.BizOwner&&SameItem(q.Key,check.Key)&&SameItem(q.Ring,check.Ring)&&(q.Mode!=1||OrganizationLeaderStore.SameMember(q.Auth,check.Auth))&&OrgVehicleGovSaleStore.JsonEqual(check.After,q.After);
                                }
                                if(!Current())return;
                                var result=Database.Models.Money.CommitStationFuel(p,(db,cash)=>
                                {
                                    if(!Current())return null;
                                    string persisted=q.Mode==1?db.Orgvehicles.Where(x=>x.Organization==q.OrgId&&x.Number==q.Plate).Select(x=>x.Components).SingleOrDefault():db.Vehicles.Where(x=>x.AutoId==q.VehicleId).Select(x=>x.Components).SingleOrDefault();
                                    if(string.IsNullOrWhiteSpace(persisted)||!OrgVehicleGovSaleStore.JsonEqual(JsonConvert.SerializeObject(JsonConvert.DeserializeObject<VehicleCustomization>(persisted)),q.Before))return null;
                                    q.PersistedBefore=persisted;string products=null;int balance=0;
                                    if(q.Mode==0&&!now.Biz.PrepareShopSnapshot(db,q.BizOwner,price,profit,out products,out balance))return null;
                                    VehicleTuningResult paid=null;
                                    bool Buy(){paid=VehicleTuningStore.Buy(db,q,id,cash,products,profit,balance,DateTime.Now);return paid!=null;}
                                    if(q.Mode!=1){if(!Database.Models.Items.CommitBatch(db,new[]{q.Key,q.Ring},Buy))return null;}else Buy();
                                    return paid;
                                },out bool uncertain);
                                if(result==null){if(uncertain)Freeze(q.Actor,q.VehicleId,q.OrgId,q.Plate,q.BizId,profit,now);return;}
                                try
                                {
                                    if(!Same(now,Capture(p,old.Vehicle,old.Mode,old.Biz?.ID??-1,true))||result.Price!=price||result.Receipt?.Operation!=id.ToString("N")||!OrgVehicleGovSaleStore.JsonEqual(result.Receipt.After,q.After)||c.Money!=result.Cash)throw new InvalidOperationException("Tuning publish scope changed.");
                                    if(q.Mode==0)now.Biz.PublishTuningSettlement(now.Part,q.Stock,q.Markup,q.BizOwner,profit,result);
                                    var committed=JsonConvert.DeserializeObject<VehicleCustomization>(result.Receipt.After);
                                    if(now.Personal!=null)now.Personal.Components=committed;else now.OrgAsset.customization=committed;
                                    if(!ReferenceEquals(p.Vehicle,now.Vehicle)||!ReferenceEquals(now.Vehicle.GetVehicleLocalData(),now.Local)||!OrgVehicleGovSaleStore.JsonEqual(JsonConvert.SerializeObject(now.Components),q.After))throw new InvalidOperationException("Tuning cache proof failed.");
                                    using var db=new ServerBD("MainDB");if(!VehicleTuningStore.MarkPublished(db,result.Receipt))throw new InvalidOperationException("Tuning receipt ACK failed.");
                                    success=true;
                                }catch(Exception e){Freeze(q.Actor,q.VehicleId,q.OrgId,q.Plate,q.BizId,profit,now);Log.Write($"Tuning publication: {e.GetType().Name}",nLog.Type.Error);return;}
                                try{Trigger.ClientEvent(p,"client.charStore.Money",result.Cash);GameLog.Money($"player({c.UUID})",q.Mode==0?$"biz({q.BizId})":"server",price,$"buyTuning({q.Plate},{category})");Notify.Send(p,NotifyType.Success,NotifyPosition.BottomCenter,$"Тюнинг установлен за {price}$",3000);if(q.Mode!=1)BusinessManager.TuningRewards(p);}catch(Exception e){Log.Write($"Tuning notice: {e.GetType().Name}");}
                            }
                        }finally{Monitor.Exit(Organizations.Manager.MembershipGate);}
                    }finally{Monitor.Exit(Chars.Repository.InventoryDragGate);}
                }
            }finally{Character.Load.Events.CharacterRequests.Exit(c.UUID);}
        }catch(Exception e){Log.Write($"Tuning: {e.GetType().Name}",nLog.Type.Error);}
        finally
        {
            if(!success)Error(p);
            var next=Capture(p,old.Vehicle,old.Mode,old.Biz?.ID??-1,true);
            if(next!=null&&next.Markup==old.Markup&&next.ModelPrice==old.ModelPrice){var fresh=Issue(next);Trigger.ClientEvent(p,"client.custom.updatecomponents",next.Before,fresh.Token.ToString("N"));}
            else if(ReferenceEquals(p.GetSessionData(),s)&&ReferenceEquals(p.GetCharacterData(),c)){var exitOnly=Issue(old);exitOnly.Expires=DateTime.MinValue;Trigger.ClientEvent(p,"client.custom.updatecomponents",old.Before,exitOnly.Token.ToString("N"));}
        }
    }
    private static void Freeze(int actor,int vehicle,int org,string plate,int biz,int profit,Scope scope=null)
    {
        lock(Gate){Actors.Add(actor);Plates.Add(plate);}
        if(scope!=null){scope.Local.MechanicServiceBlocked=true;scope.Local.FuelDepotBlocked=true;var p=scope.P;var s=p.GetSessionData();if(ReferenceEquals(s,scope.S))s.BalanceWritesOpen=false;var c=p.GetCharacterData();if(ReferenceEquals(c,scope.C))c.PurchaseProgressUncertain=true;}
        if(profit>0)Bank.FreezeRenameBanks(new[]{profit});
        if(org>0)OrgVehicleGovSale.FreezeExact(org,plate);
        if(vehicle>0){var asset=VehicleManager.GetVehicleToAutoId(vehicle);if(asset!=null)Auction.BlockAsset(AuctionType.Vehicle,vehicle,asset);}
        if(biz>=0&&BusinessManager.BizList.TryGetValue(biz,out var shop))Auction.BlockAsset(AuctionType.Biz,biz,shop);
        Log.Write($"Tuning requires reconciliation: {plate}",nLog.Type.Error);
    }
    [RemoteEvent("server.custom.leave")]
    public static void Exit(ExtPlayer p,string token)
    {
        Trigger.SetMainTask(()=>
        {
            var c=p.GetCharacterData();if(c==null||!Guid.TryParseExact(token,"N",out Guid id))return;Offer offer;
            lock(Gate){if(!Offers.TryGetValue(c.UUID,out offer)||offer.Token!=id||!ReferenceEquals(offer.Scope.C,c)||!ReferenceEquals(p.GetSessionData(),offer.Scope.S)||!ReferenceEquals(p.GetAccountData(),offer.Scope.A))return;Offers.Remove(c.UUID);}
            var x=offer.Scope;if(!p.Exists||!x.Vehicle.Exists||!ReferenceEquals(p.Vehicle,x.Vehicle)||p.VehicleSeat!=(int)VehicleSeat.Driver||!ReferenceEquals(x.Vehicle.GetVehicleLocalData(),x.Local)||x.Vehicle.Dimension!=x.Dimension)return;
            if(x.Mode==2){var pos=VehicleModel.AirAutoRoom.GetSpawnPosition();x.Vehicle.Position=pos.Item1;x.Vehicle.Rotation=pos.Item2;}
            else if(x.Biz!=null){x.Vehicle.Position=new Vector3(x.Biz.EnterPoint.X,x.Biz.EnterPoint.Y,x.Biz.EnterPoint.Z+1);x.Vehicle.Rotation=new Vector3(0,0,x.Vehicle.Rotation.Z);}
            Trigger.Dimension(x.Vehicle,0);MoveOccupants(x.Vehicle,p,0);c.TuningShop=-1;
            if(!IsPending(c.UUID,x.Plate)){if(x.OrgAsset!=null)VehicleManager.OrgApplyCustomization(x.Vehicle,x.OrgAsset.customization);else VehicleManager.ApplyCustomization(x.Vehicle);}
        });
    }
    internal static void RestorePending(ServerBD db)
    {
        foreach(var r in db.GetTable<VehicleTuningReceipt>().Where(x=>!x.Published).ToArray())
        {
            bool assetOk;
            if(r.Mode==1)
            {
                var o=Organizations.Manager.GetOrganizationDataForRecovery(r.OrgId);
                assetOk=o!=null&&o.Vehicles.TryGetValue(r.Plate,out var v)&&v.model==r.Model&&v.garageId==r.OrgSlot&&v.rank==r.OrgRank&&OrgVehicleGovSaleStore.JsonEqual(JsonConvert.SerializeObject(v.customization),r.After);
            }
            else
            {
                var v=VehicleManager.GetVehicleToAutoId(r.VehicleId);
                assetOk=v!=null&&v.Number==r.Plate&&v.Model==r.Model&&v.Holder==r.Owner&&v.KeyNum==r.KeyNum&&OrgVehicleGovSaleStore.JsonEqual(JsonConvert.SerializeObject(v.Components),r.After);
            }
            bool shopOk=r.Mode!=0||BusinessManager.BizList.TryGetValue(r.BizId,out var biz)&&biz.Owner==r.BizOwner&&biz.BankID==r.BizBank&&OrgVehicleGovSaleStore.JsonEqual(JsonConvert.SerializeObject(biz.Products),r.ProductsAfter)&&
                (r.ProfitBank==0||Bank.Accounts.TryGetValue(r.ProfitBank,out var bank)&&bank.Holder==r.BizOwner&&bank.Type==1&&bank.Balance==r.ProfitAfter);
            if(assetOk&&shopOk&&VehicleTuningStore.Reconcile(db,r))continue;
            Freeze(r.Actor,r.VehicleId,r.OrgId,r.Plate,r.BizId,r.ProfitBank);
        }
    }
 }
}
