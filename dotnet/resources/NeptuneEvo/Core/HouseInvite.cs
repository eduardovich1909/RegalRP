using System;
using System.Collections.Generic;
using System.Linq;
using global::Database;
using GTANetworkAPI;
using LinqToDB;
using NeptuneEvo.Accounts;
using NeptuneEvo.Character;
using NeptuneEvo.Database;
using NeptuneEvo.Functions;
using NeptuneEvo.Handles;
using NeptuneEvo.Houses;
using NeptuneEvo.Players;
using NeptuneEvo.Players.Phone.Auction.Models;
using Newtonsoft.Json;
using Redage.SDK;
using Localization;
using Auction=NeptuneEvo.Players.Phone.Auction.Repository;

namespace NeptuneEvo.Core
{
    public sealed class HouseInvite:Script
    {
        private static readonly nLog Log=new nLog("HouseInvite");
        private static readonly object Gate=new object();
        private static readonly Dictionary<Guid,Intent> Intents=new Dictionary<Guid,Intent>();
        private static readonly HashSet<int> FrozenGuests=new HashSet<int>();
        private sealed class Intent
        {
            internal Guid Token=Guid.NewGuid();
            internal DateTime Expires=DateTime.UtcNow.AddMinutes(2);
            internal ExtPlayer Owner,Guest;
            internal object OwnerAccount,GuestAccount,OwnerCharacter,GuestCharacter,OwnerSession,GuestSession;
            internal int OwnerId,GuestId,AdminLevel;
            internal House House;
            internal Garage Garage;
            internal long Epoch;
        }
        internal static bool IsGuestPending(int actor){lock(Gate)return FrozenGuests.Contains(actor);}
        private static bool Actor(ExtPlayer p)
        {
            if(p==null||!p.Exists||p.Health<=0||Admin.IsServerStoping)return false;
            var a=p.GetAccountData();var c=p.GetCharacterData();var s=p.GetSessionData();
            return a!=null&&c!=null&&s!=null&&s.IsConnect&&s.BalanceWritesOpen&&c.IsAlive&&c.IsSpawned&&!s.DeathData.InDeath&&!s.DeathData.IsDying&&!s.CuffedData.Cuffed&&!s.CreatorData.Inside&&c.DemorganTime<=0&&
                a.Chars.Contains(c.UUID)&&!a.PurchaseStateUncertain&&!c.PurchaseProgressUncertain&&ReferenceEquals(Main.GetPlayerByUUID(c.UUID),p)&&Main.PlayerUUIDs.TryGetValue(p.Name,out int uuid)&&uuid==c.UUID&&s.Name==p.Name&&!Players.Disconnect.Repository.SavingAccounts.IsActive(a.Login.ToLowerInvariant())&&
                s.ItemsTrade==null&&s.TradePropertyData==null&&s.SellItemData?.Seller==null&&s.SellItemData?.Buyer==null;
        }
        private static bool GuestReady(ExtPlayer p)=>Actor(p)&&!IsGuestPending(p.GetUUID())&&HouseManager.GetHouse(p)==null&&!HouseManager.Houses.Any(h=>string.Equals(h.Owner,p.Name,StringComparison.OrdinalIgnoreCase)||h.Roommates.Keys.Any(k=>string.Equals(k,p.Name,StringComparison.OrdinalIgnoreCase)));
        private static bool Asset(ExtPlayer p,House h,Garage g)=>Actor(p)&&h!=null&&h.Owner==p.Name&&h.Type>=0&&h.Type<HouseManager.HouseTypeList.Count&&h.Type!=7&&ReferenceEquals(HouseManager.GetHouse(p,true),h)&&
            HouseManager.Houses.Count(x=>x.ID==h.ID)==1&&HouseManager.Houses.Count(x=>x.Owner==p.Name)==1&&h.StatePurchaseAvailable&&!h.IsAuction&&!StateHousePurchase.IsHousePending(h.ID)&&!Auction.IsAssetBlocked(AuctionType.House,h.ID)&&!Auction.IsElement(AuctionType.House,h.ID)&&
            g!=null&&ReferenceEquals(h.GetGarageData(),g)&&GarageManager.Garages.TryGetValue(g.Id,out var actual)&&ReferenceEquals(actual,g)&&HouseManager.Houses.Count(x=>x.GarageID==g.Id)==1&&!g.ReleaseBlocked&&!StateHousePurchase.IsGaragePending(g.Id);
        private static HouseInviteQuote Quote(Intent i)=>new HouseInviteQuote{Owner=i.OwnerId,Guest=i.GuestId,OwnerLogin=i.Owner.GetAccountData().Login,GuestLogin=i.Guest.GetAccountData().Login,OwnerName=i.Owner.Name,GuestName=i.Guest.Name,House=i.House.ID,Garage=i.Garage.Id,Type=i.House.Type,AdminLevel=i.AdminLevel,Epoch=i.Epoch,Rooms=JsonConvert.SerializeObject(i.House.Roommates)};
        private static bool Sessions(Intent i)=>i!=null&&ReferenceEquals(i.OwnerAccount,i.Owner.GetAccountData())&&ReferenceEquals(i.OwnerCharacter,i.Owner.GetCharacterData())&&ReferenceEquals(i.OwnerSession,i.Owner.GetSessionData())&&ReferenceEquals(i.GuestAccount,i.Guest.GetAccountData())&&ReferenceEquals(i.GuestCharacter,i.Guest.GetCharacterData())&&ReferenceEquals(i.GuestSession,i.Guest.GetSessionData());
        private static bool Current(Intent i)=>Sessions(i)&&i.Expires>DateTime.UtcNow&&i.Owner!=i.Guest&&Asset(i.Owner,i.House,i.Garage)&&GuestReady(i.Guest)&&i.House.OwnershipEpoch==i.Epoch&&i.Owner.GetCharacterData().AdminLVL==i.AdminLevel&&HouseInviteStore.Plan(Quote(i),DateTime.Now)!=null;
        internal static void Offer(ExtPlayer owner,ExtPlayer guest)=>Trigger.SetMainTask(()=>OfferMain(owner,guest));
        private static void OfferMain(ExtPlayer owner,ExtPlayer guest)
        {
            try
            {
                // Existing radial selecting interaction is within 3 metres.
                // Confirm the actual same dimension and both current entities.
                if(owner==guest||!Actor(owner)||!GuestReady(guest)||owner.Dimension!=guest.Dimension||owner.GetSessionData().Dimension!=guest.GetSessionData().Dimension||owner.Position.DistanceTo(guest.Position)>3)return;
                var h=HouseManager.GetHouse(owner,true);var g=h?.GetGarageData();if(!Asset(owner,h,g)){Notify.Send(owner,NotifyType.Error,NotifyPosition.BottomCenter,LangFunc.GetText(LangType.Ru,DataName.NoHome),3000);return;}
                var i=new Intent{Owner=owner,Guest=guest,OwnerAccount=owner.GetAccountData(),GuestAccount=guest.GetAccountData(),OwnerCharacter=owner.GetCharacterData(),GuestCharacter=guest.GetCharacterData(),OwnerSession=owner.GetSessionData(),GuestSession=guest.GetSessionData(),OwnerId=owner.GetUUID(),GuestId=guest.GetUUID(),AdminLevel=owner.GetCharacterData().AdminLVL,House=h,Garage=g,Epoch=h.OwnershipEpoch};
                if(!Current(i)){Notify.Send(owner,NotifyType.Error,NotifyPosition.BottomCenter,"Не удалось предложить подселение. Проверьте доступ и количество жильцов.",3000);return;}
                lock(Gate)
                {
                    foreach(var key in Intents.Where(x=>x.Value.Expires<=DateTime.UtcNow||x.Value.OwnerId==i.OwnerId||x.Value.GuestId==i.GuestId||x.Value.OwnerId==i.GuestId||x.Value.GuestId==i.OwnerId).Select(x=>x.Key).ToArray())Intents.Remove(key);
                    Intents[i.Token]=i;
                }
                Trigger.ClientEvent(guest,"openDialog","RoomInvite:"+i.Token.ToString("N"),$"Игрок ({owner.Value}) предложил Вам подселиться к нему");
                Notify.Send(owner,NotifyType.Info,NotifyPosition.BottomCenter,$"Вы предложили игроку ({guest.Value}) подселиться к Вам",3000);
            }catch(Exception e){Log.Write($"House invite: {e.GetType().Name}",nLog.Type.Error);}
        }
        internal static void Confirm(ExtPlayer p,Guid token,bool yes)=>Trigger.SetMainTask(()=>ConfirmMain(p,token,yes));
        private static void ConfirmMain(ExtPlayer p,Guid token,bool yes)
        {
            Intent i;
            lock(Gate)
            {
                if(!Intents.TryGetValue(token,out i)||!ReferenceEquals(i.Guest,p)||!ReferenceEquals(i.GuestAccount,p.GetAccountData())||!ReferenceEquals(i.GuestCharacter,p.GetCharacterData())||!ReferenceEquals(i.GuestSession,p.GetSessionData()))return;
                Intents.Remove(token);
            }
            if(!yes){if(Sessions(i)&&i.Expires>DateTime.UtcNow){Notify.Send(p,NotifyType.Info,NotifyPosition.BottomCenter,LangFunc.GetText(LangType.Ru,DataName.YouCancelHomeGo),3000);Notify.Send(i.Owner,NotifyType.Error,NotifyPosition.BottomCenter,LangFunc.GetText(LangType.Ru,DataName.PlayerCancelHomeGo),3000);}return;}
            bool ok=false;int first=Math.Min(i.OwnerId,i.GuestId),second=Math.Max(i.OwnerId,i.GuestId);
            try
            {
                if(!Current(i)||!Character.Load.Events.CharacterRequests.TryEnter(first))return;
                try
                {
                    if(!Character.Load.Events.CharacterRequests.TryEnter(second))return;
                    try
                    {
                        lock(Character.Change.Repository.Gate)lock(Auction.AuctionGate)lock(i.House)lock(i.Garage)
                        {
                            if(Current(i))
                            {
                                var order=new[]{i.Owner,i.Guest}.OrderBy(x=>x.GetUUID()).ToArray();
                                lock(order[0].GetAccountData())lock(order[1].GetAccountData())lock(order[0].GetCharacterData())lock(order[1].GetCharacterData())
                                    ok=Complete(i);
                            }
                        }
                    }finally{Character.Load.Events.CharacterRequests.Exit(second);}
                }finally{Character.Load.Events.CharacterRequests.Exit(first);}
            }catch(Exception e){Log.Write($"House invite confirmation: {e.GetType().Name}",nLog.Type.Error);}
            finally{if(!ok)Notify.Send(p,NotifyType.Error,NotifyPosition.BottomCenter,"Подселение не выполнено. Запросите новое приглашение.",4000);}
        }
        private static void Freeze(int guest,int house,int garage)
        {
            lock(Gate)FrozenGuests.Add(guest);
            var h=HouseManager.Houses.FirstOrDefault(x=>x.ID==house);if(h!=null)Auction.BlockAsset(AuctionType.House,house,h);
            if(GarageManager.Garages.TryGetValue(garage,out var g)){g.ReleaseBlocked=true;g.Lock(true);}
            Log.Write($"House invitation requires membership reconciliation: {guest}/{house}",nLog.Type.Error);
        }
        private static bool Complete(Intent i)
        {
            if(!Current(i))return false;var h=i.House;var g=i.Garage;var q=Quote(i);DateTime now=DateTime.Now;
            using var db=new ServerBD("MainDB");if(h.IsSave)h.Save(db).GetAwaiter().GetResult();
            if(h.IsSave||!Current(i)||!OrgVehicleGovSaleStore.JsonEqual(q.Rooms,JsonConvert.SerializeObject(h.Roommates)))return false;
            bool started=false;
            try
            {
                started=true;var r=HouseInviteStore.Join(db,q,i.Token,now);if(r==null)return false;
                if(!Current(i)||r.Operation!=i.Token.ToString("N")||r.Owner!=i.OwnerId||r.Guest!=i.GuestId||r.House!=h.ID||r.Garage!=g.Id||!OrgVehicleGovSaleStore.JsonEqual(r.BeforeRooms,JsonConvert.SerializeObject(h.Roommates)))throw new InvalidOperationException("House invitation scope changed.");
                var rooms=JsonConvert.DeserializeObject<Dictionary<string,ResidentData>>(r.AfterRooms);
                if(rooms==null||!rooms.TryGetValue(i.Guest.Name,out var added)||added==null||added.isPark||added.isFurniture||h.Roommates.ContainsKey(i.Guest.Name))throw new InvalidOperationException("House invitation committed membership invalid.");
                h.Roommates.Add(i.Guest.Name,added);h.IsSave=false;
                if(!Sessions(i)||!ReferenceEquals(HouseManager.GetHouse(i.Guest),h)||!OrgVehicleGovSaleStore.JsonEqual(r.AfterRooms,JsonConvert.SerializeObject(h.Roommates)))throw new InvalidOperationException("House invitation publication changed.");
                Trigger.ClientEvent(i.Guest,"createCheckpoint",333,1,g.Position-new Vector3(0,0,1.12),1.5f,0,220,220,0);
                Trigger.ClientEvent(i.Guest,"createGarageBlip",g.Position);
                if(!HouseInviteStore.Reconcile(db,r))throw new InvalidOperationException("House invitation ACK failed.");
            }catch(Exception e){if(started)Freeze(i.GuestId,h.ID,g.Id);Log.Write($"House invitation settlement: {e.GetType().Name}",nLog.Type.Error);return false;}
            try{Notify.Send(i.Owner,NotifyType.Info,NotifyPosition.BottomCenter,$"Игрок ({i.Guest.Value}) подселился к Вам",3000);Notify.Send(i.Guest,NotifyType.Info,NotifyPosition.BottomCenter,$"Вы подселились к игроку ({i.Owner.Value})",3000);}
            catch(Exception e){Log.Write($"House invitation notice: {e.GetType().Name}");}
            return true;
        }
        internal static void RestorePending(ServerBD db)
        {
            foreach(var r in db.GetTable<HouseInviteReceipt>().Where(x=>!x.Published).ToArray())
            {
                try
                {
                    var h=HouseManager.Houses.SingleOrDefault(x=>x.ID==r.House&&x.Owner==r.OwnerName&&x.Type==r.Type&&x.GarageID==r.Garage);
                    if(h!=null&&h.GetGarageData()!=null&&OrgVehicleGovSaleStore.JsonEqual(JsonConvert.SerializeObject(h.Roommates),r.AfterRooms)&&HouseInviteStore.Reconcile(db,r))continue;
                }catch(Exception e){Log.Write($"House invitation startup: {e.GetType().Name}",nLog.Type.Error);}
                Freeze(r.Guest,r.House,r.Garage);
            }
        }
    }
}
