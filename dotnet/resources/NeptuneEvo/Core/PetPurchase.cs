using System;
using System.Collections.Generic;
using System.Linq;
using global::Database;
using GTANetworkAPI;
using LinqToDB;
using NeptuneEvo.Accounts;
using NeptuneEvo.Character;
using NeptuneEvo.Database;
using NeptuneEvo.Fractions;
using NeptuneEvo.Fractions.Models;
using NeptuneEvo.Fractions.Player;
using NeptuneEvo.Functions;
using NeptuneEvo.Handles;
using NeptuneEvo.Houses;
using NeptuneEvo.MoneySystem;
using NeptuneEvo.Players;
using NeptuneEvo.Players.Phone.Auction.Models;
using NeptuneEvo.Quests;
using Newtonsoft.Json;
using Redage.SDK;
using Localization;
using Auction=NeptuneEvo.Players.Phone.Auction.Repository;

namespace NeptuneEvo.Core
{
    public sealed class PetPurchase:Script
    {
        private static readonly nLog Log=new nLog("PetPurchase");
        private static readonly object Gate=new object();
        private static readonly Dictionary<int,Menu> Menus=new Dictionary<int,Menu>();
        private static readonly HashSet<int> Actors=new HashSet<int>(),Businesses=new HashSet<int>();
        private static readonly Vector3 Preview=new Vector3(-758.3929,319.5044,175.302);
        private sealed class Menu
        {
            internal Guid Token=Guid.NewGuid();
            internal DateTime Expires=DateTime.UtcNow.AddMinutes(10);
            internal ExtPlayer Player;
            internal object Account,Character,Session;
            internal Business Biz;
            internal long Epoch;
            internal uint Dimension;
            internal Vector3 Origin;
            internal int Price,Actor;
            internal string[] Pets;
        }
        internal static bool IsActorPending(int actor){lock(Gate)return Actors.Contains(actor);}
        private static bool IsBizPending(int id){lock(Gate)return Businesses.Contains(id);}
        private static bool Actor(ExtPlayer p)
        {
            if(p==null||!p.Exists||p.Health<=0||Admin.IsServerStoping||p.IsInVehicle)return false;
            var a=p.GetAccountData();var c=p.GetCharacterData();var s=p.GetSessionData();
            return a!=null&&c!=null&&s!=null&&s.IsConnect&&s.BalanceWritesOpen&&c.IsAlive&&c.IsSpawned&&!c.CreatorStateUncertain&&!s.DeathData.InDeath&&!s.DeathData.IsDying&&!s.CuffedData.Cuffed&&!s.CreatorData.Inside&&c.DemorganTime<=0&&s.Follower==null&&
                !s.WorkData.OnWork&&(!s.WorkData.OnDuty||Fractions.Manager.FractionTypes.TryGetValue(p.GetFractionId(),out var type)&&type!=FractionsType.Gov)&&
                !a.PurchaseStateUncertain&&!c.PurchaseProgressUncertain&&!IsActorPending(c.UUID)&&!ClothesPurchase.IsActorPending(c.UUID)&&!AppearancePurchase.IsActorPending(c.UUID)&&!ClothesPurchase.IsLoginPending(a.Login)&&ReferenceEquals(Main.GetPlayerByUUID(c.UUID),p)&&Main.PlayerUUIDs.TryGetValue(p.Name,out int uuid)&&uuid==c.UUID&&s.Name==p.Name&&a.Chars.Contains(c.UUID)&&
                !Players.Disconnect.Repository.SavingAccounts.IsActive(a.Login.ToLowerInvariant())&&s.ItemsTrade==null&&s.TradePropertyData==null&&s.SellItemData?.Seller==null&&s.SellItemData?.Buyer==null;
        }
        private static bool AvailableBiz(Business biz)=>biz!=null&&biz.Type==14&&!biz.IsDeleted&&!biz.IsAuction&&!IsBizPending(biz.ID)&&BusinessManager.BizList.TryGetValue(biz.ID,out var actual)&&ReferenceEquals(actual,biz)&&!Auction.IsAssetBlocked(AuctionType.Biz,biz.ID)&&!Auction.IsElement(AuctionType.Biz,biz.ID)&&biz.Products?.Count>=1&&biz.Products[0]?.Name==PetPurchaseStore.Product&&biz.Products[0].Price>0;
        internal static void Open(ExtPlayer p,Business biz)
        {
            if(!Actor(p)||p.Dimension!=0||p.GetSessionData().Dimension!=0||!AvailableBiz(biz)||p.GetSessionData().TempBizID!=biz.ID||!biz.ContainsPetPoint(p.Position)||CustomColShape.GetDataToEnum(p,ColShapeEnums.BusinessAction)!=biz.ID)return;
            var c=p.GetCharacterData();var s=p.GetSessionData();var pos=p.Position;
            var m=new Menu{Player=p,Account=p.GetAccountData(),Character=c,Session=s,Biz=biz,Actor=c.UUID,Epoch=biz.OwnershipEpoch,Origin=new Vector3(pos.X,pos.Y,pos.Z),Price=biz.Products[0].Price,Dimension=(uint)(p.Value+500),Pets=BusinessManager.PetNames.ToArray()};
            lock(Gate)Menus[c.UUID]=m;
            c.ExteriorPos=m.Origin;Trigger.Dimension(p,m.Dimension);NAPI.Entity.SetEntityPosition(p,Preview);Trigger.PlayAnimation(p,"amb@world_human_sunbathe@male@back@base","base",39);
            Trigger.ClientEvent(p,"openPetshop",JsonConvert.SerializeObject(m.Pets),JsonConvert.SerializeObject(BusinessManager.PetHashes),JsonConvert.SerializeObject(m.Pets.Select(_=>m.Price).ToArray()),m.Dimension,m.Token.ToString("N"));
            BattlePass.Repository.UpdateReward(p,152);
        }
        private static bool Session(Menu m,ExtPlayer p)=>m!=null&&p!=null&&p.Exists&&ReferenceEquals(m.Player,p)&&ReferenceEquals(m.Account,p.GetAccountData())&&ReferenceEquals(m.Character,p.GetCharacterData())&&ReferenceEquals(m.Session,p.GetSessionData())&&p.Dimension==m.Dimension&&p.GetSessionData().Dimension==m.Dimension&&p.Position.DistanceTo(Preview)<=4&&p.GetSessionData().TempBizID==m.Biz.ID;
        private static bool Current(Menu m,ExtPlayer p)=>Session(m,p)&&m.Expires>DateTime.UtcNow&&Actor(p)&&AvailableBiz(m.Biz)&&m.Biz.OwnershipEpoch==m.Epoch&&m.Biz.Products[0].Price==m.Price&&m.Biz.ContainsPetPoint(m.Origin);
        private static void Exit(Menu m,ExtPlayer p)
        {
            // Only the original private preview session can return to the bound
            // entrance. A stale callback never teleports an unrelated player.
            if(!Session(m,p))return;
            Trigger.StopAnimation(p);Trigger.Dimension(p,0);
            var enter=m.Biz.EnterPoint;NAPI.Entity.SetEntityPosition(p,new Vector3(enter.X,enter.Y,enter.Z+1.5));
            p.GetCharacterData().ExteriorPos=new Vector3();p.GetSessionData().TempBizID=-1;
        }
        private static Menu Take(ExtPlayer p,string raw)
        {
            var c=p?.GetCharacterData();if(c==null||!Guid.TryParseExact(raw,"N",out var token))return null;
            lock(Gate)
            {
                if(!Menus.TryGetValue(c.UUID,out var m)||m.Token!=token||!Session(m,p))return null;
                Menus.Remove(c.UUID);return m;
            }
        }
        [RemoteEvent("server.petshop.cancel")]
        public static void Cancel(ExtPlayer p,string raw)=>Trigger.SetMainTask(()=>{var m=Take(p,raw);if(m!=null)Exit(m,p);});
        [RemoteEvent("server.petshop.purchase")]
        public static void Buy(ExtPlayer p,string raw,string pet)=>Trigger.SetMainTask(()=>Confirm(p,raw,pet));
        private static House HouseFor(ExtPlayer p)
        {
            var h=HouseManager.GetHouse(p,true);
            return h!=null&&h.Owner==p.Name&&h.Type>=0&&h.Type<HouseManager.HouseTypeList.Count&&h.Type!=7&&HouseManager.HouseTypeList[h.Type].PetPosition!=null&&HouseManager.Houses.Count(x=>x.ID==h.ID)==1&&HouseManager.Houses.Count(x=>x.Owner==p.Name)==1&&!Auction.IsAssetBlocked(AuctionType.House,h.ID)&&!Auction.IsElement(AuctionType.House,h.ID)?h:null;
        }
        private static void Confirm(ExtPlayer p,string raw,string pet)
        {
            var m=Take(p,raw);if(m==null)return;
            try
            {
                if(!Current(m,p)||!m.Pets.Contains(pet,StringComparer.Ordinal)||!BusinessManager.PetNames.Contains(pet,StringComparer.Ordinal))return;
                if(!Character.Load.Events.CharacterRequests.TryEnter(m.Actor))return;
                bool ok=false;
                try
                {
                    lock(Character.Change.Repository.Gate)lock(Auction.AuctionGate)
                    {
                        var h=HouseFor(p);if(h==null){Notify.Send(p,NotifyType.Error,NotifyPosition.BottomCenter,LangFunc.GetText(LangType.Ru,DataName.NoHome),3000);return;}
                        var a=p.GetAccountData();var c=p.GetCharacterData();var s=p.GetSessionData();
                        lock(h)lock(m.Biz)lock(a)lock(c)lock(Bank.BalanceLock)ok=Complete(m,h,p,pet,a,c,s);
                    }
                }finally{Character.Load.Events.CharacterRequests.Exit(m.Actor);}
                if(!ok)Notify.Send(p,NotifyType.Error,NotifyPosition.BottomCenter,"Покупка недоступна. Проверьте стоимость, средства и наличие питомцев.",4000);
            }catch(Exception e){Log.Write($"Pet purchase: {e.GetType().Name}",nLog.Type.Error);}
            finally{Exit(m,p);}
        }
        private static void Freeze(int actor,int biz,int house,int bank,Menu m=null)
        {
            lock(Gate){Actors.Add(actor);Businesses.Add(biz);}
            var p=m?.Player??Main.GetPlayerByUUID(actor);var c=p?.GetCharacterData();var s=p?.GetSessionData();
            if(c?.UUID==actor&&(m==null||ReferenceEquals(c,m.Character))){c.PurchaseProgressUncertain=true;if(s!=null&&(m==null||ReferenceEquals(s,m.Session)))s.BalanceWritesOpen=false;}
            if(bank>0)Bank.FreezeRenameBanks(new[]{bank});if(BusinessManager.BizList.TryGetValue(biz,out var shop))Auction.BlockAsset(AuctionType.Biz,biz,shop);
            var h=HouseManager.Houses.FirstOrDefault(x=>x.ID==house);if(h!=null)Auction.BlockAsset(AuctionType.House,house,h);
            Log.Write($"Pet purchase requires reconciliation: {actor}/{biz}/{house}",nLog.Type.Error);
        }
        private static bool Complete(Menu m,House h,ExtPlayer p,string pet,Accounts.Models.AccountData a,Character.Models.CharacterData c,Players.Models.SessionData s)
        {
            if(!Current(m,p)||!ReferenceEquals(HouseFor(p),h)||c.Money<m.Price||c.Money>int.MaxValue)return false;
            int cash=(int)c.Money,profit=0;long epoch=h.OwnershipEpoch;var product=m.Biz.Products[0];
            var q=new PetPurchaseQuote{Actor=m.Actor,Login=a.Login,Name=p.Name,BizId=m.Biz.ID,BizBankId=m.Biz.BankID,Owner=m.Biz.Owner,Price=m.Price,Stock=product.Lefts,HouseId=h.ID,HouseType=h.Type,Before=c.PetName,Pet=pet};
            if(!PetPurchaseStore.Valid(q)||m.Biz.IsOwner()&&(!Main.PlayerBankAccs.TryGetValue(q.Owner,out profit)||profit<=0))return false;
            bool CurrentExact()=>Current(m,p)&&ReferenceEquals(HouseFor(p),h)&&h.OwnershipEpoch==epoch&&h.Type==q.HouseType&&c.PetName==q.Before&&c.Money==cash&&m.Biz.Owner==q.Owner&&m.Biz.BankID==q.BizBankId&&ReferenceEquals(m.Biz.Products[0],product)&&product.Lefts==q.Stock;
            if(!CurrentExact())return false;
            using(var flush=new ServerBD("MainDB"))if(!NeptuneEvo.Database.Models.Money.FlushWallet(flush,c.UUID).GetAwaiter().GetResult()||!NeptuneEvo.Database.Models.Money.FlushDonate(flush,a.Login).GetAwaiter().GetResult())return false;
            PetPurchaseReceipt committed=null;
            var result=NeptuneEvo.Database.Models.Money.CommitOfflineClear(c.UUID,a.Login,()=>
            {
                if(!CurrentExact())return null;using var db=new ServerBD("MainDB");
                if(!m.Biz.PrepareShopSnapshot(db,q.Owner,q.Price,profit,out string products,out int balance)||!CurrentExact())return null;
                var sale=PetPurchaseStore.Buy(db,q,m.Token,cash,products,profit,balance,DateTime.UtcNow);if(sale==null)return null;committed=sale.Receipt;
                if(!CurrentExact()||committed.Operation!=m.Token.ToString("N")||committed.HouseId!=h.ID||committed.HouseType!=h.Type||committed.Before!=q.Before||committed.After!=pet||sale.Stock!=q.Stock-1||sale.Cash!=cash-q.Price)throw new InvalidOperationException("Pet committed scope changed.");
                c.Money=sale.Cash;h.PetName=pet;c.PetName=pet;m.Biz.PublishShopSettlement(product,q.Stock,q.Price,q.Owner,profit,sale);
                Exit(m,p);
                if(!ReferenceEquals(p.GetCharacterData(),c)||!ReferenceEquals(p.GetAccountData(),a)||!ReferenceEquals(p.GetSessionData(),s)||c.Money!=committed.CashAfter||c.PetName!=pet||h.PetName!=pet||!ReferenceEquals(HouseFor(p),h)||p.Dimension!=0||s.Dimension!=0||p.Position.DistanceTo(m.Biz.EnterPoint)>3||!PetPurchaseStore.Reconcile(db,committed))throw new InvalidOperationException("Pet native ACK failed.");
                return committed;
            },out bool uncertain);
            if(result==null){if(uncertain||committed!=null)Freeze(c.UUID,q.BizId,h.ID,profit,m);return false;}
            try{Trigger.ClientEvent(p,"client.charStore.Money",result.CashAfter);GameLog.Money($"player({c.UUID})",$"biz({q.BizId})",q.Price,$"buyPet({pet})");Notify.Send(p,NotifyType.Info,NotifyPosition.BottomCenter,LangFunc.GetText(LangType.Ru,DataName.NewPet,pet),3000);}
            catch(Exception e){Log.Write($"Pet notice: {e.GetType().Name}");}
            return true;
        }
        internal static void RestorePending(ServerBD db)
        {
            foreach(var r in db.GetTable<PetPurchaseReceipt>().Where(x=>!x.Published).ToArray())
            {
                try
                {
                    bool shop=BusinessManager.BizList.TryGetValue(r.BizId,out var biz)&&biz.Owner==r.Owner&&biz.Type==14&&OrgVehicleGovSaleStore.JsonEqual(JsonConvert.SerializeObject(biz.Products),r.ProductsAfter)&&(r.ProfitBankId==0||Bank.Accounts.TryGetValue(r.ProfitBankId,out var bank)&&bank.Holder==r.Owner&&bank.Balance==r.BankAfter);
                    var h=HouseManager.Houses.SingleOrDefault(x=>x.ID==r.HouseId&&x.Owner==r.Name&&x.Type==r.HouseType);
                    var p=Main.GetPlayerByUUID(r.Actor);
                    if(shop&&h!=null&&(p==null||p.GetCharacterData()?.PetName==r.After)&&PetPurchaseStore.Reconcile(db,r)){h.PetName=r.After;continue;}
                }catch(Exception e){Log.Write($"Pet startup: {e.GetType().Name}",nLog.Type.Error);}
                Freeze(r.Actor,r.BizId,r.HouseId,r.ProfitBankId);
            }
        }
    }
}
