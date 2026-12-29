using System;
using System.Collections.Generic;
using System.Linq;
using global::Database;
using GTANetworkAPI;
using LinqToDB;
using NeptuneEvo.Accounts;
using NeptuneEvo.Character;
using NeptuneEvo.Database;
using NeptuneEvo.Handles;
using NeptuneEvo.Houses;
using NeptuneEvo.Players;
using NeptuneEvo.Players.Phone.Auction.Models;
using Newtonsoft.Json;
using Redage.SDK;
using Auction=NeptuneEvo.Players.Phone.Auction.Repository;

namespace NeptuneEvo.Core
{
 public sealed class HouseUpgrade:Script
 {
    private static readonly nLog Log=new nLog("HouseUpgrade");
    private static readonly object Gate=new object();
    private static readonly HashSet<int> Houses=new HashSet<int>(),Actors=new HashSet<int>();
    private static readonly HouseUpgradeIntentStore Intents=new HouseUpgradeIntentStore();
    internal static bool IsActorPending(int actor){lock(Gate)return Actors.Contains(actor);}
    internal static bool IsHousePending(int house){lock(Gate)return Houses.Contains(house);}
    private static void Freeze(int actor,int id,House house)
    {
        lock(Gate){Actors.Add(actor);Houses.Add(id);}
        var p=Main.GetPlayerByUUID(actor);var c=p?.GetCharacterData();var s=p?.GetSessionData();
        if(c?.UUID==actor){c.PurchaseProgressUncertain=true;if(s!=null)s.BalanceWritesOpen=false;}
        if(house!=null)Auction.BlockAsset(AuctionType.House,id,house);
        Log.Write($"Home upgrade {id} requires reconciliation.",nLog.Type.Error);
    }
    private static HouseUpgradeQuote Capture(ExtPlayer p,int action,out House house)
    {
        house=null;
        if(p==null||!p.Exists||p.Health<=0||Admin.IsServerStoping)return null;
        var a=p.GetAccountData();var c=p.GetCharacterData();var s=p.GetSessionData();
        if(a==null||c==null||s==null||!s.IsConnect||!s.BalanceWritesOpen||!c.IsAlive||!c.IsSpawned||s.DeathData.InDeath||s.DeathData.IsDying||s.CuffedData.Cuffed||s.CreatorData.Inside||c.DemorganTime>0||!a.Chars.Contains(c.UUID)||
            a.PurchaseStateUncertain||c.PurchaseProgressUncertain||!ReferenceEquals(Main.GetPlayerByUUID(c.UUID),p)||!Main.PlayerUUIDs.TryGetValue(p.Name,out int uuid)||uuid!=c.UUID||s.Name!=p.Name||
            Players.Disconnect.Repository.SavingAccounts.IsActive(a.Login.ToLowerInvariant())||s.ItemsTrade!=null||s.TradePropertyData!=null||s.SellItemData?.Seller!=null||s.SellItemData?.Buyer!=null||
            IsActorPending(c.UUID)||StateHousePurchase.IsActorPending(c.UUID)||PersonalShowroom.IsActorPending(c.UUID)||VehicleSale.HasPending(c.UUID)||BusinessSale.Intents.HasPending(c.UUID,DateTime.UtcNow))return null;
        house=HouseManager.GetHouse(p,true);int houseId=house?.ID??-1;
        if(house==null||house.Owner!=p.Name||!house.HasExactInterior(p)||house.IsAuction||!house.StatePurchaseAvailable||IsHousePending(house.ID)||StateHousePurchase.IsHousePending(house.ID)||
            Auction.IsAssetBlocked(AuctionType.House,house.ID)||Auction.IsElement(AuctionType.House,house.ID)||HouseManager.Houses.Count(x=>x.ID==houseId)!=1||HouseManager.Houses.Count(x=>x.Owner==p.Name)!=1)return null;
        var q=new HouseUpgradeQuote{Actor=c.UUID,Login=a.Login,Owner=p.Name,House=house.ID,Type=house.Type,MarketPrice=house.Price,Bank=house.BankID,Garage=house.GarageID,Epoch=house.OwnershipEpoch,Action=action,Healkit=house.Healkit,Alarm=house.Alarm};
        return HouseUpgradeStore.Valid(q)?q:null;
    }
    internal static string Offers(ExtPlayer p)
    {
        var result=new Dictionary<int,string>();
        try
        {
            var a=p.GetAccountData();var c=p.GetCharacterData();var s=p.GetSessionData();if(a==null||c==null||s==null)return "{}";
            Intents.Invalidate(c.UUID,p,a,c,s);
            foreach(int action in new[]{1,2}){var q=Capture(p,action,out var h);if(q==null)continue;var i=Intents.Issue(q,p,a,c,s,h,DateTime.UtcNow);if(i!=null)result[action]=i.Token.ToString("N");}
        }catch(Exception e){Log.Write($"Home upgrade offer: {e.GetType().Name}");}
        return JsonConvert.SerializeObject(result);
    }
    [RemoteEvent("server.house.upgrade.confirm")]
    public static void Confirm(ExtPlayer p,int action,string token)=>Trigger.SetMainTask(()=>ConfirmMain(p,action,token));
    private static void ConfirmMain(ExtPlayer p,int action,string token)
    {
        var a=p.GetAccountData();var c=p.GetCharacterData();var s=p.GetSessionData();if(a==null||c==null||s==null||!Guid.TryParseExact(token,"N",out Guid operation))return;
        var offer=Intents.Take(c.UUID,action,operation,p,a,c,s,DateTime.UtcNow);if(offer==null)return;bool ok=false;
        try
        {
            if(!Character.Load.Events.CharacterRequests.TryEnter(c.UUID))return;
            try
            {
                lock(Character.Change.Repository.Gate)lock(Auction.AuctionGate)
                {
                    var q=Capture(p,action,out var house);if(q==null||!offer.Matches(q,p,a,c,s,house,DateTime.UtcNow))return;
                    lock(house)lock(a)lock(c)
                    {
                        bool Current()
                        {
                            var now=Capture(p,action,out var h);
                            return now!=null&&ReferenceEquals(h,house)&&offer.Matches(now,p,a,c,s,h,DateTime.UtcNow)&&HouseUpgradeStore.Same(q,now);
                        }
                        int price=HouseUpgradeStore.Price(action);if(!Current()||Chars.UpdateData.CanIChange(p,price,true)!=255||c.Money<price||c.Money>int.MaxValue)return;
                        int cash=(int)c.Money;
                        using(var flush=new ServerBD("MainDB"))
                            if(!NeptuneEvo.Database.Models.Money.FlushWallet(flush,c.UUID).GetAwaiter().GetResult()||!NeptuneEvo.Database.Models.Money.FlushDonate(flush,a.Login).GetAwaiter().GetResult())return;
                        HouseUpgradeReceipt committed=null;
                        var result=NeptuneEvo.Database.Models.Money.CommitOfflineClear(c.UUID,a.Login,()=>
                        {
                            if(!Current()||c.Money!=cash)return null;
                            using var db=new ServerBD("MainDB");
                            committed=HouseUpgradeStore.Buy(db,q,operation,cash,DateTime.UtcNow);if(committed==null)return null;var r=committed;
                            if(!Current()||r.Operation!=operation.ToString("N")||r.Actor!=c.UUID||r.House!=house.ID||r.Action!=action||r.CashBefore!=cash||r.CashAfter!=cash-price||r.Price!=price||r.HealkitAfter!=(q.Healkit||action==1)||r.AlarmAfter!=(q.Alarm||action==2))throw new InvalidOperationException("Home upgrade publication scope changed.");
                            c.Money=r.CashAfter;house.Healkit=r.HealkitAfter;house.Alarm=r.AlarmAfter;
                            if(action==1)house.UpdateColShapeHealkit();
                            if(!Proof(house,r)||!ReferenceEquals(p.GetSessionData(),s)||!ReferenceEquals(p.GetCharacterData(),c)||c.Money!=r.CashAfter||!HouseUpgradeStore.MarkPublished(db,r))throw new InvalidOperationException("Home upgrade acknowledgement failed.");
                            return r;
                        },out bool uncertain);
                        if(result==null){if(uncertain||committed!=null)Freeze(c.UUID,house.ID,house);return;}
                        ok=true;
                        try
                        {
                            Trigger.ClientEvent(p,"client.charStore.Money",result.CashAfter);GameLog.Money($"player({c.UUID})","server",result.Price,$"buyFurn({house.ID} | {(action==1?"Домашняя аптечка":"Сигнализация")})");
                            Notify.Send(p,NotifyType.Success,NotifyPosition.BottomCenter,action==1?"Поздравляем с успешной покупкой домашней аптечки!":"Поздравляем с успешной покупкой сигнализации!",3000);
                        }catch(Exception e){Log.Write($"Home upgrade notice: {e.GetType().Name}");}
                    }
                }
            }finally{Character.Load.Events.CharacterRequests.Exit(c.UUID);}
        }catch(Exception e){Log.Write($"Home upgrade: {e.GetType().Name}",nLog.Type.Error);}
        finally{if(!ok)Notify.Send(p,NotifyType.Error,NotifyPosition.BottomCenter,"Улучшение не куплено. Проверьте баланс и откройте свои улучшения дома заново.",4000);}
    }
    private static bool Proof(House house,HouseUpgradeReceipt r)=>house!=null&&house.ID==r.House&&house.Owner==r.Owner&&house.Type==r.Type&&house.Price==r.MarketPrice&&house.BankID==r.Bank&&house.GarageID==r.Garage&&house.Healkit==r.HealkitAfter&&house.Alarm==r.AlarmAfter&&(r.Action!=1||house.HasExactHealkit());
    internal static void RestorePending(ServerBD db)
    {
        foreach(var r in db.GetTable<HouseUpgradeReceipt>().Where(x=>!x.Published).ToArray())
        {
            var h=HouseManager.Houses.SingleOrDefault(x=>x.ID==r.House);
            if(Proof(h,r)&&HouseUpgradeStore.Reconcile(db,r))continue;
            Freeze(r.Actor,r.House,h);
        }
    }
 }
}
