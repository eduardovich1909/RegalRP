using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using global::Database;
using LinqToDB;
using GTANetworkAPI;
using NeptuneEvo.Accounts;
using NeptuneEvo.Character;
using NeptuneEvo.Database;
using NeptuneEvo.Functions;
using NeptuneEvo.Handles;
using NeptuneEvo.MoneySystem;
using NeptuneEvo.Players;
using NeptuneEvo.Players.Phone.Auction.Models;
using Newtonsoft.Json;
using Redage.SDK;
using Localization;

namespace NeptuneEvo.Core
{
 public static class StateBusinessPurchase
 {
    private static readonly nLog Log=new nLog("StateBusinessPurchase");
    private static readonly object Gate=new object();
    private static readonly HashSet<int> Actors=new HashSet<int>(),Assets=new HashSet<int>();
    internal static bool IsActorPending(int actor){lock(Gate)return Actors.Contains(actor);}
    internal static bool IsBizPending(int biz){lock(Gate)return Assets.Contains(biz);}
    private static void Error(ExtPlayer p)=>Notify.Send(p,NotifyType.Error,NotifyPosition.BottomCenter,"Покупка бизнеса не выполнена. Проверьте доступность, баланс и лимит бизнеса.",4500);
    private static bool Available(ExtPlayer p)
    {
        if(p==null||!p.Exists||p.Health<=0||p.IsInVehicle||p.Dimension!=0||Admin.IsServerStoping)return false;
        var a=p.GetAccountData();var c=p.GetCharacterData();var s=p.GetSessionData();
        return a!=null&&c!=null&&s!=null&&s.IsConnect&&s.BalanceWritesOpen&&s.Dimension==0&&c.IsSpawned&&c.IsAlive&&!s.DeathData.InDeath&&!s.DeathData.IsDying&&!s.CuffedData.Cuffed&&!s.CreatorData.Inside&&c.DemorganTime<=0&&
            a.Chars.Contains(c.UUID)&&!a.PurchaseStateUncertain&&!c.PurchaseProgressUncertain&&!a.ReferralVipUncertain&&ReferenceEquals(Main.GetPlayerByUUID(c.UUID),p)&&Main.PlayerUUIDs.TryGetValue(p.Name,out int id)&&id==c.UUID&&s.Name==p.Name&&
            !Players.Disconnect.Repository.SavingAccounts.IsActive(a.Login.ToLowerInvariant())&&s.ItemsTrade==null&&s.TradePropertyData==null&&s.SellItemData?.Seller==null&&s.SellItemData?.Buyer==null&&
            !IsActorPending(c.UUID)&&!BusinessManager.IsReleaseOwnershipBlocked(c.UUID)&&!PersonalShowroom.IsActorPending(c.UUID)&&!OrganizationFleetPurchase.IsActorPending(c.UUID)&&
            !StateHousePurchase.IsActorPending(c.UUID)&&!VehicleSale.HasPending(c.UUID)&&!BusinessSale.Intents.HasPending(c.UUID,DateTime.UtcNow)&&c.Money>=0&&c.Money<=int.MaxValue&&
            a.VipLvl>=0&&a.VipLvl<Group.GroupMaxBusinesses.Length&&Group.GroupMaxBusinesses[a.VipLvl]==BusinessSaleStore.Capacity(a.VipLvl)&&c.BizIDs!=null&&c.BizIDs.Count<Group.GroupMaxBusinesses[a.VipLvl]&&
            (Main.ServerNumber==0||c.AdminLVL<1||c.AdminLVL>6)&&!Players.Phone.Auction.Repository.IsBet(c.UUID,AuctionType.Biz);
    }
    private static Business CurrentBusiness(ExtPlayer p)
    {
        if(!Available(p))return null;
        int id=CustomColShape.GetDataToEnum(p,ColShapeEnums.BusinessAction);
        if(id==(int)ColShapeData.Error||!BusinessManager.BizList.TryGetValue(id,out var biz)||biz==null||biz.IsDeleted||biz.IsOwner()||biz.IsAuction||IsBizPending(id)||
            Players.Phone.Auction.Repository.IsAssetBlocked(AuctionType.Biz,id)||Players.Phone.Auction.Repository.IsElement(AuctionType.Biz,id)||!biz.ContainsPurchasePoint(p))return null;
        return biz;
    }
    private static bool ExactOrders(Business biz,Order[] before,int[] uids,bool[] taken)
    {
        if(biz.Orders==null||biz.Orders.Count!=before.Length||uids.Length!=before.Length||taken.Length!=before.Length||uids.Distinct().Count()!=uids.Length)return false;
        return Enumerable.Range(0,before.Length).All(i=>before[i]!=null&&ReferenceEquals(biz.Orders[i],before[i])&&before[i].UID==uids[i]&&before[i].Taked==taken[i]&&
            BusinessManager.Orders.TryGetValue(uids[i],out int owner)&&owner==biz.ID);
    }
    private static void Freeze(int actor,int bizId,int bankId)
    {
        lock(Gate){Actors.Add(actor);Assets.Add(bizId);}
        BusinessManager.BlockReleaseOwnership(actor);Bank.FreezeRenameBanks(new[]{bankId});
        if(BusinessManager.BizList.TryGetValue(bizId,out var biz))Players.Phone.Auction.Repository.BlockAsset(AuctionType.Biz,bizId,biz);
        var p=Main.GetPlayerByUUID(actor);var c=p?.GetCharacterData();var s=p?.GetSessionData();
        if(c!=null&&c.UUID==actor){c.PurchaseProgressUncertain=true;if(s!=null)s.BalanceWritesOpen=false;}
        Log.Write($"Government business purchase {bizId} requires reconciliation.",nLog.Type.Error);
    }
    internal static void Request(ExtPlayer p)=>Trigger.SetMainTask(()=>Confirm(p));
    private static void Confirm(ExtPlayer p)
    {
        bool ok=false;
        try
        {
            var a=p.GetAccountData();var c=p.GetCharacterData();var s=p.GetSessionData();if(a==null||c==null||s==null||!Character.Load.Events.CharacterRequests.TryEnter(c.UUID))return;
            try
            {
                var biz=CurrentBusiness(p);if(biz==null)return;
                var held=new List<object>();
                try
                {
                    // Match the existing release/auction ownership order; never wait on the main thread while holding another domain gate.
                    foreach(var gate in new[]{Character.Change.Repository.Gate,Players.Phone.Auction.Repository.AuctionGate,(object)biz,a,c,Bank.BalanceLock})
                    {if(!Monitor.TryEnter(gate))return;held.Add(gate);}
                    if(!ReferenceEquals(CurrentBusiness(p),biz))return;
                    ok=Complete(p,biz,a,c,s);
                }
                finally{for(int i=held.Count-1;i>=0;i--)Monitor.Exit(held[i]);}
            }finally{Character.Load.Events.CharacterRequests.Exit(c.UUID);}
        }catch(Exception e){Log.Write($"Government business purchase: {e.GetType().Name}");}
        finally{if(!ok)Error(p);}
    }
    private static bool Complete(ExtPlayer p,Business biz,Accounts.Models.AccountData a,Character.Models.CharacterData c,Players.Models.SessionData s)
    {
        if(Chars.UpdateData.CanIChange(p,biz.SellPrice,true)!=255||!Bank.CanResetAuctionBank(biz.BankID,3)||!Bank.Accounts.TryGetValue(biz.BankID,out var reserve)||reserve.IsSaveHolder||reserve.Balance<0||reserve.Balance>int.MaxValue||
            biz.Products==null||biz.Orders==null||biz.Products.Any(x=>x==null)||biz.Orders.Any(x=>x==null))return false;
        using var inspect=new ServerBD("MainDB");var row=inspect.Businesses.SingleOrDefault(x=>x.Id==biz.ID);var actor=inspect.Characters.SingleOrDefault(x=>x.Uuid==c.UUID&&!x.IsDelete);
        if(row==null||actor==null||row.Owner!=BusinessReleaseStore.Government||row.Type!=biz.Type||row.Sellprice!=biz.SellPrice||row.Money!=biz.BankID||row.Mafia!=biz.Mafia||row.Tax!=biz.Tax||
            row.Products!=biz.LastSavedProducts||!OrgVehicleGovSaleStore.JsonEqual(row.Products,JsonConvert.SerializeObject(biz.Products))||
            !OrgVehicleGovSaleStore.JsonEqual(row.Orders,JsonConvert.SerializeObject(biz.Orders))||!OrgVehicleGovSaleStore.JsonEqual(actor.Biz,JsonConvert.SerializeObject(c.BizIDs)))return false;
        // Do not overwrite pending legitimate product/order changes. Normal Save
        // obtains the same business lock; the player can retry after it finishes.
        if(reserve.IsSave){Bank.Save(inspect,biz.BankID).GetAwaiter().GetResult();if(reserve.IsSave)return false;}
        var before=biz.Orders.ToArray();var ids=before.Select(x=>x.UID).ToArray();var taken=before.Select(x=>x.Taked).ToArray();var products=biz.Products.ToArray();
        if(!ExactOrders(biz,before,ids,taken))return false;
        var q=new StateBusinessPurchaseQuote{Actor=c.UUID,Login=a.Login,Name=p.Name,Vip=a.VipLvl,Admin=c.AdminLVL,Server=Main.ServerNumber,BizId=biz.ID,Type=biz.Type,Price=biz.SellPrice,Cash=(int)c.Money,
            BankId=biz.BankID,BankHolder=reserve.Holder,ReserveBefore=(int)reserve.Balance,Tax=biz.Tax,Mafia=biz.Mafia,Products=row.Products,Orders=row.Orders,Owned=actor.Biz,TakenIndices=Enumerable.Range(0,taken.Length).Where(i=>taken[i]).ToArray()};
        if(!StateBusinessPurchaseStore.Valid(q))return false;
        long epoch=biz.OwnershipEpoch;
        bool Exact()=>ReferenceEquals(p.GetAccountData(),a)&&ReferenceEquals(p.GetCharacterData(),c)&&ReferenceEquals(p.GetSessionData(),s)&&s.IsConnect&&s.BalanceWritesOpen&&!a.PurchaseStateUncertain&&!c.PurchaseProgressUncertain;
        bool Current()=>Exact()&&ReferenceEquals(CurrentBusiness(p),biz)&&biz.OwnershipEpoch==epoch&&biz.Type==q.Type&&biz.SellPrice==q.Price&&biz.BankID==q.BankId&&biz.Mafia==q.Mafia&&biz.Tax==q.Tax&&a.VipLvl==q.Vip&&c.AdminLVL==q.Admin&&Main.ServerNumber==q.Server&&
            Bank.CanResetAuctionBank(q.BankId,3)&&Bank.Accounts.TryGetValue(q.BankId,out var currentReserve)&&ReferenceEquals(currentReserve,reserve)&&reserve.Holder==q.BankHolder&&reserve.Balance==q.ReserveBefore&&!reserve.IsSave&&!reserve.IsSaveHolder&&
            biz.Products.SequenceEqual(products)&&biz.LastSavedProducts==q.Products&&OrgVehicleGovSaleStore.JsonEqual(q.Products,JsonConvert.SerializeObject(biz.Products))&&OrgVehicleGovSaleStore.JsonEqual(q.Orders,JsonConvert.SerializeObject(biz.Orders))&&
            OrgVehicleGovSaleStore.JsonEqual(q.Owned,JsonConvert.SerializeObject(c.BizIDs))&&ExactOrders(biz,before,ids,taken);
        var op=Guid.NewGuid();StateBusinessPurchaseResult result=null;
        try
        {
            result=NeptuneEvo.Database.Models.Money.CommitShopSale(p,(db,cash)=>
            {
                if(cash!=q.Cash||!Current())return null;
                var r=StateBusinessPurchaseStore.Buy(db,q,op,DateTime.UtcNow,FinanceLedgerStore.AppendStateBusiness);
                return r==null?null:new StateBusinessPurchaseResult{Cash=r.CashAfter,Bank=r.ReserveAfter,Price=r.Price,Receipt=r};
            },out bool uncertain);
            if(result==null){if(uncertain)Freeze(c.UUID,biz.ID,biz.BankID);return false;}
            var receipt=result.Receipt;
            if(receipt==null||receipt.Operation!=op.ToString("N")||receipt.Actor!=c.UUID||receipt.Name!=p.Name||!string.Equals(receipt.Login,a.Login,StringComparison.OrdinalIgnoreCase)||
                receipt.BizId!=biz.ID||receipt.Type!=q.Type||receipt.Price!=q.Price||receipt.CashBefore!=q.Cash||receipt.CashAfter!=q.Cash-q.Price||c.Money!=receipt.CashAfter||
                receipt.Vip!=q.Vip||receipt.Admin!=q.Admin||receipt.Server!=q.Server||receipt.Tax!=q.Tax||receipt.Mafia!=q.Mafia||receipt.OwnedBefore!=q.Owned||receipt.ProductsBefore!=q.Products||receipt.OrdersBefore!=q.Orders||
                !OrgVehicleGovSaleStore.JsonEqual(receipt.TakenIndices,JsonConvert.SerializeObject(q.TakenIndices))||!StateBusinessPurchaseStore.TryReset(q.Products,q.Orders,q.TakenIndices,out string nextProducts,out string nextOrders)||receipt.ProductsAfter!=nextProducts||receipt.OrdersAfter!=nextOrders||
                receipt.BankId!=q.BankId||receipt.BankHolder!=q.BankHolder||receipt.ReserveBefore!=q.ReserveBefore||!StateBusinessPurchaseStore.TryReserve(q.Price,q.Tax,out int after)||receipt.ReserveAfter!=after||
                !Current())throw new InvalidOperationException("Government acquisition receipt identity changed.");
            var retained=new List<Order>();
            for(int i=0;i<before.Length;i++)
            {
                if(taken[i])retained.Add(before[i]);
                else if(!((ICollection<KeyValuePair<int,int>>)BusinessManager.Orders).Remove(new KeyValuePair<int,int>(ids[i],biz.ID)))
                    throw new InvalidOperationException("Government acquisition order mapping changed.");
            }
            foreach(var product in products)product.Lefts=0;
            biz.Orders=retained;biz.Owner=receipt.Name;biz.LastSavedProducts=receipt.ProductsAfter;biz.IsSave=false;
            c.BizIDs=StateBusinessPurchaseStore.ReadOwned(receipt.OwnedAfter);Bank.PublishAuctionBank(q.BankId,receipt.ReserveAfter);biz.UpdateLabel();
            if(!Exact()||c.Money!=receipt.CashAfter||c.BizIDs==null||!OrgVehicleGovSaleStore.JsonEqual(JsonConvert.SerializeObject(c.BizIDs),receipt.OwnedAfter)||
                !BusinessProof(biz,receipt)||!Enumerable.Range(0,before.Length).All(i=>taken[i]?BusinessManager.Orders.TryGetValue(ids[i],out int owner)&&owner==biz.ID:!BusinessManager.Orders.TryGetValue(ids[i],out int replacement)||replacement!=biz.ID)||
                !biz.Orders.SequenceEqual(retained)||!StateBusinessPurchaseStore.MarkPublished(inspect,receipt))
                    throw new InvalidOperationException("Government acquisition native/cache acknowledgement failed.");
            try
            {
                Trigger.ClientEvent(p,"client.charStore.Money",receipt.CashAfter);
                Trigger.ClientEvent(p,"client.rieltagency.delBlip",464,biz.ID);
                Players.Phone.Messages.Repository.AddSystemMessage(p,(int)Players.Phone.Messages.Models.DefaultNumber.Bank,LangFunc.GetText(LangType.Ru,DataName.BizBuy,BusinessManager.BusinessTypeNames[biz.Type],receipt.Price),DateTime.Now);
                GameLog.Money($"player({c.UUID})","server",receipt.Price,$"buyBiz({biz.ID})");
            }catch(Exception e){Log.Write($"Government acquisition notice: {e.GetType().Name}");}
            return true;
        }
        catch(Exception e){if(result!=null)Freeze(c.UUID,biz.ID,biz.BankID);Log.Write($"Government acquisition settlement: {e.GetType().Name}");return false;}
    }
    private static bool BusinessProof(Business biz,StateBusinessPurchaseReceipt r)
    {
        return biz!=null&&!biz.IsDeleted&&!biz.IsAuction&&biz.Owner==r.Name&&biz.ID==r.BizId&&biz.Type==r.Type&&biz.BankID==r.BankId&&biz.SellPrice==r.Price&&biz.Tax==r.Tax&&biz.Mafia==r.Mafia&&
            biz.LastSavedProducts==r.ProductsAfter&&!biz.IsSave&&OrgVehicleGovSaleStore.JsonEqual(JsonConvert.SerializeObject(biz.Products),r.ProductsAfter)&&OrgVehicleGovSaleStore.JsonEqual(JsonConvert.SerializeObject(biz.Orders),r.OrdersAfter)&&
            Bank.Accounts.TryGetValue(r.BankId,out var bank)&&bank.Type==3&&bank.Holder==r.BankHolder&&bank.Balance==r.ReserveAfter&&!bank.IsSave&&!bank.IsSaveHolder&&biz.PurchaseLabelProof();
    }
    internal static void RestorePending(ServerBD db)
    {
        foreach(var r in db.GetTable<StateBusinessPurchaseReceipt>().Where(x=>!x.Published).ToArray())
        {
            if(BusinessManager.BizList.TryGetValue(r.BizId,out var biz))
            {
                // Constructor regenerates UIDs/taken flags on normal restart, as before.
                // No reissue of wallet, stock or orders; only exact ownership label readback.
                if(biz.Owner==r.Name)biz.UpdateLabel();
                if(BusinessProof(biz,r)&&biz.Orders.All(o=>o!=null&&BusinessManager.Orders.TryGetValue(o.UID,out int owner)&&owner==biz.ID)&&StateBusinessPurchaseStore.Reconcile(db,r))continue;
            }
            Freeze(r.Actor,r.BizId,r.BankId);
        }
    }
 }
}
