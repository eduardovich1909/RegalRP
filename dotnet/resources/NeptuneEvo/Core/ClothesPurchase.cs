using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using global::Database;
using GTANetworkAPI;
using LinqToDB;
using NeptuneEvo.Accounts;
using NeptuneEvo.Character;
using NeptuneEvo.Chars;
using NeptuneEvo.Chars.Models;
using NeptuneEvo.Database;
using NeptuneEvo.Fractions;
using NeptuneEvo.Fractions.Models;
using NeptuneEvo.Fractions.Player;
using NeptuneEvo.Functions;
using NeptuneEvo.Handles;
using NeptuneEvo.MoneySystem;
using NeptuneEvo.Players;
using NeptuneEvo.Players.Phone.Auction.Models;
using NeptuneEvo.Players.Phone.Messages.Models;
using NeptuneEvo.Quests;
using NeptuneEvo.Quests.Models;
using Newtonsoft.Json;
using Redage.SDK;
using Localization;
using Auction=NeptuneEvo.Players.Phone.Auction.Repository;

namespace NeptuneEvo.Core
{
    public sealed class ClothesPurchase:Script
    {
        private static readonly nLog Log=new nLog("ClothesPurchase");
        private static readonly object Gate=new object();
        private static readonly Dictionary<int,Menu> Menus=new Dictionary<int,Menu>();
        private static readonly HashSet<int> Actors=new HashSet<int>(),Businesses=new HashSet<int>();
        private static readonly HashSet<string> Logins=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static readonly Vector3 PremiumPosition=new Vector3(-1126.9141,-1440.1637,4.108331+1.12);
        private sealed class Menu
        {
            internal Guid Token=Guid.NewGuid();
            internal DateTime Expires=DateTime.UtcNow.AddMinutes(10);
            internal ExtPlayer Player;
            internal object Account,Character,Session;
            internal int Actor;
            internal Business Biz;
            internal long Epoch;
            internal bool Donate,Gender;
            internal Vector3 Origin;
            internal Dictionary<string,Dictionary<int,int>> Allowed;
        }
        internal static bool IsActorPending(int id){lock(Gate)return Actors.Contains(id);}
        internal static bool IsLoginPending(string login){lock(Gate)return login!=null&&Logins.Contains(login);}
        private static bool IsBizPending(int id){lock(Gate)return Businesses.Contains(id);}
        private static bool Actor(ExtPlayer p)
        {
            if(p==null||!p.Exists||p.Health<=0||Admin.IsServerStoping||!FunctionsAccess.IsWorking("ClothesShop"))return false;
            var a=p.GetAccountData();var c=p.GetCharacterData();var s=p.GetSessionData();
            return a!=null&&c!=null&&s!=null&&s.IsConnect&&s.BalanceWritesOpen&&c.IsAlive&&c.IsSpawned&&!s.DeathData.InDeath&&!s.DeathData.IsDying&&!s.CuffedData.Cuffed&&!s.CreatorData.Inside&&c.DemorganTime<=0&&
                !s.WorkData.OnWork&&(!s.WorkData.OnDuty||Fractions.Manager.FractionTypes.TryGetValue(p.GetFractionId(),out var type)&&type!=FractionsType.Gov)&&
                !a.PurchaseStateUncertain&&!c.PurchaseProgressUncertain&&!IsActorPending(c.UUID)&&!IsLoginPending(a.Login)&&ReferenceEquals(Main.GetPlayerByUUID(c.UUID),p)&&Main.PlayerUUIDs.TryGetValue(p.Name,out int uuid)&&uuid==c.UUID&&s.Name==p.Name&&a.Chars.Contains(c.UUID)&&
                !Players.Disconnect.Repository.SavingAccounts.IsActive(a.Login.ToLowerInvariant())&&s.ItemsTrade==null&&s.TradePropertyData==null&&s.SellItemData?.Seller==null&&s.SellItemData?.Buyer==null&&!Chars.InventoryAccess.IsBlocked("char_"+c.UUID);
        }
        private static bool AvailableBiz(Business biz)=>biz!=null&&(biz.Type==7||biz.Type==11)&&!biz.IsDeleted&&!biz.IsAuction&&!IsBizPending(biz.ID)&&BusinessManager.BizList.TryGetValue(biz.ID,out var actual)&&ReferenceEquals(biz,actual)&&!Auction.IsAssetBlocked(AuctionType.Biz,biz.ID)&&!Auction.IsElement(AuctionType.Biz,biz.ID)&&biz.Products!=null&&biz.Products.Count>0&&biz.Products[0]!=null;
        private static ClothesData Catalog(bool gender,string category,int id)
        {
            if(!Enum.TryParse<ClothesComponent>(category,false,out var kind)||kind.ToString()!=category)return null;
            if(kind==ClothesComponent.Undershort)kind=ClothesComponent.Tops;
            if(kind==ClothesComponent.Bugs)return ClothesComponents.ClothesBugsData.TryGetValue(id,out var bag)?bag:null;
            return ClothesComponents.ClothesComponentData.TryGetValue(gender,out var groups)&&groups.TryGetValue(kind,out var items)&&items.TryGetValue(id,out var data)?data:null;
        }
        internal static int? ExpectedDrawable(ClothesPurchaseQuote q)=>Catalog(q.Gender,q.Category,q.CatalogId)?.Variation;
        internal static string IssueMenu(ExtPlayer p,Business biz,bool donate,List<string> categories,Dictionary<string,List<List<object>>> menu)
        {
            var c=p.GetCharacterData();if(c==null)return "";
            lock(Gate)Menus.Remove(c.UUID);
            if(!Actor(p)||p.Dimension!=0||p.GetSessionData().Dimension!=0||p.IsInVehicle)return "";
            var a=p.GetAccountData();var s=p.GetSessionData();var origin=p.Position;
            if(donate)
            {
                if(biz!=null||origin.DistanceTo(PremiumPosition)>5||p.GetColShapesData()?.Any(x=>x.ColShapeId==ColShapeEnums.PremiumShop)!=true)return "";
            }
            else if(!AvailableBiz(biz)||s.TempBizID!=biz.ID||!biz.ContainsClothesPoint(origin)||CustomColShape.GetDataToEnum(p,ColShapeEnums.BusinessAction)!=biz.ID)return "";
            var allowed=new Dictionary<string,Dictionary<int,int>>(StringComparer.Ordinal);
            // Prices visible in the actual menu must equal the existing
            // authoritative catalog charge, including mixed cash/RB entries.
            foreach(var category in categories.ToArray())
            {
                if(!ClothesPurchaseRules.Resolve(category,out _,out _)||!menu.TryGetValue(category,out var entries)||(!donate&&(biz.Type==11)!=(category=="Masks"))){categories.Remove(category);menu.Remove(category);continue;}
                var valid=new Dictionary<int,int>();
                foreach(var entry in entries.ToArray())
                {
                    if(entry==null||entry.Count<2){entries.Remove(entry);continue;}
                    int id=Convert.ToInt32(entry[0]);var data=Catalog(c.Gender,category,id);
                    int basePrice=data==null?0:donate?data.Donate:data.Price;
                    if(!ClothesPurchaseRules.TryPrice(donate,category,basePrice,donate?0:biz.Products[0].Price,out int price,out _ )||!valid.TryAdd(id,price)){entries.Remove(entry);continue;}
                    entry[1]=price;
                }
                if(valid.Count==0){categories.Remove(category);menu.Remove(category);continue;}
                allowed[category]=valid;
            }
            if(allowed.Count==0)return "";
            var m=new Menu{Player=p,Account=a,Character=c,Session=s,Actor=c.UUID,Biz=biz,Epoch=biz?.OwnershipEpoch??0,Donate=donate,Gender=c.Gender,Origin=origin,Allowed=allowed};
            lock(Gate)Menus[c.UUID]=m;return m.Token.ToString("N");
        }
        internal static void Invalidate(ExtPlayer p)
        {
            var c=p?.GetCharacterData();if(c==null)return;lock(Gate)if(Menus.TryGetValue(c.UUID,out var m)&&ReferenceEquals(m.Player,p)&&ReferenceEquals(m.Session,p.GetSessionData()))Menus.Remove(c.UUID);
        }
        private static bool Current(Menu m,ExtPlayer p)
        {
            if(m==null||m.Expires<=DateTime.UtcNow||!Actor(p)||p.IsInVehicle||!ReferenceEquals(m.Player,p)||!ReferenceEquals(m.Account,p.GetAccountData())||!ReferenceEquals(m.Character,p.GetCharacterData())||!ReferenceEquals(m.Session,p.GetSessionData())||p.GetCharacterData().Gender!=m.Gender||
                p.Dimension!=Dimensions.RequestPrivateDimension(p.Value)||p.GetSessionData().Dimension!=p.Dimension||p.Position.DistanceTo(m.Origin)>4)return false;
            if(m.Donate)return m.Biz==null&&m.Origin.DistanceTo(PremiumPosition)<=5;
            return AvailableBiz(m.Biz)&&m.Biz.OwnershipEpoch==m.Epoch&&p.GetSessionData().TempBizID==m.Biz.ID&&m.Biz.ContainsClothesPoint(m.Origin);
        }
        private static ClothesPurchaseQuote Quote(Menu m,string category,int id,int texture)
        {
            if(!m.Allowed.TryGetValue(category,out var items)||!items.TryGetValue(id,out int displayed)||!ClothesPurchaseRules.Resolve(category,out int slot,out int item)||id<0||texture<0||!Chars.Repository.AccessoriesInfo.TryGetValue(slot,out var expected)||item!=(int)expected||
                !Chars.Repository.ItemsInfo.TryGetValue(expected,out var info)||info.Stack!=1)return null;
            var data=Catalog(m.Gender,category,id);if(data==null||!(data.Textures?.Count>0?data.Textures.Contains(texture):texture==0))return null;
            int basePrice=m.Donate?data.Donate:data.Price,markup=m.Donate?0:m.Biz.Products[0].Price;
            if(!ClothesPurchaseRules.TryPrice(m.Donate,category,basePrice,markup,out int price,out int amount)||price!=displayed)return null;
            var q=new ClothesPurchaseQuote{Actor=m.Actor,Name=m.Player.Name,Login=m.Player.GetAccountData().Login,Gender=m.Gender,Donate=m.Donate,Category=category,CatalogId=id,Texture=texture,AccessorySlot=slot,ItemId=item,CatalogPrice=basePrice,Markup=markup,Price=price,Quantity=amount};
            if(!m.Donate){var product=m.Biz.Products[0];q.BizId=m.Biz.ID;q.BizType=m.Biz.Type;q.BizBankId=m.Biz.BankID;q.Owner=m.Biz.Owner;q.Stock=product.Lefts;q.Product=product.Name;}
            return ClothesPurchaseRules.Valid(q)?q:null;
        }
        [RemoteEvent("server.clothes.purchase")]
        public static void Buy(ExtPlayer p,string token,string category,int id,int texture)=>Trigger.SetMainTask(()=>BuyMain(p,token,category,id,texture));
        private static void BuyMain(ExtPlayer p,string raw,string category,int id,int texture)
        {
            var a=p.GetAccountData();var c=p.GetCharacterData();var s=p.GetSessionData();if(a==null||c==null||s==null||!Guid.TryParseExact(raw,"N",out var token))return;
            Menu menu;lock(Gate)
            {
                if(!Menus.TryGetValue(c.UUID,out menu)||menu.Token!=token||!ReferenceEquals(menu.Player,p)||!ReferenceEquals(menu.Account,a)||!ReferenceEquals(menu.Character,c)||!ReferenceEquals(menu.Session,s))return;
                menu.Token=Guid.Empty;
            }
            bool ok=false;
            try
            {
                if(!Current(menu,p)||!Character.Load.Events.CharacterRequests.TryEnter(c.UUID))return;
                try
                {
                    lock(Character.Change.Repository.Gate)lock(Auction.AuctionGate)lock((object)menu.Biz??menu)lock(a)lock(c)lock(Bank.BalanceLock)
                    {
                        if(!Monitor.TryEnter(Chars.Repository.InventoryDragGate))return;
                        try
                        {
                            var ownerGate=Chars.WarehouseCache.Gate("char_"+c.UUID);
                            if(!Monitor.TryEnter(ownerGate))return;
                            try{ok=Complete(menu,token,p,category,id,texture,a,c,s);}
                            finally{Monitor.Exit(ownerGate);}
                        }finally{Monitor.Exit(Chars.Repository.InventoryDragGate);}
                    }
                }finally{Character.Load.Events.CharacterRequests.Exit(c.UUID);}
            }catch(Exception e){Log.Write($"Clothing purchase: {e.GetType().Name}",nLog.Type.Error);}
            finally
            {
                if(!ok)Notify.Send(p,NotifyType.Error,NotifyPosition.BottomCenter,"Покупка не выполнена. Проверьте цену, доступность товара, средства и инвентарь.",4000);
                if(Current(menu,p))
                {
                    lock(Gate)if(Menus.TryGetValue(c.UUID,out var current)&&ReferenceEquals(current,menu)){menu.Token=Guid.NewGuid();menu.Expires=DateTime.UtcNow.AddMinutes(10);}
                    if(menu.Token!=Guid.Empty)Trigger.ClientEvent(p,"client.shop.clothes.offer",menu.Token.ToString("N"));
                }
            }
        }
        private static void Freeze(int actor,string login,int biz,int bank,bool donate,ExtPlayer exact=null,object account=null,object character=null,object session=null,IEnumerable<int> ids=null)
        {
            lock(Gate){Actors.Add(actor);if(donate)Logins.Add(login);if(biz>=0)Businesses.Add(biz);}
            Chars.InventoryAccess.Block("char_"+actor);
            if(ids!=null)Inventory.Drop.Repository.FreezeActor(actor,ids);
            var player=exact??Main.GetPlayerByUUID(actor);var a=player?.GetAccountData();var c=player?.GetCharacterData();var s=player?.GetSessionData();
            if(donate&&a!=null&&(exact==null||ReferenceEquals(a,account)))a.PurchaseStateUncertain=true;
            if(c?.UUID==actor&&(exact==null||ReferenceEquals(c,character))){c.PurchaseProgressUncertain=true;if(s!=null&&(exact==null||ReferenceEquals(s,session)))s.BalanceWritesOpen=false;}
            if(bank>0)Bank.FreezeRenameBanks(new[]{bank});
            if(biz>=0&&BusinessManager.BizList.TryGetValue(biz,out var shop))Auction.BlockAsset(AuctionType.Biz,biz,shop);
            Log.Write($"Clothing purchase requires reconciliation: {actor}/{biz}",nLog.Type.Error);
        }
        private static bool Complete(Menu menu,Guid token,ExtPlayer p,string category,int id,int texture,Accounts.Models.AccountData a,Character.Models.CharacterData c,Players.Models.SessionData s)
        {
            if(!Current(menu,p))return false;
            var q=Quote(menu,category,id,texture);if(q==null||c.Money<0||c.Money>int.MaxValue||a.RedBucks<0||!Chars.Repository.ItemsInfo.ContainsKey((ItemId)q.ItemId)||Chars.Repository.isFreeSlots(p,(ItemId)q.ItemId)!=0)return false;
            int cash=(int)c.Money,rb=a.RedBucks,profit=0;var rows=Chars.Repository.CaptureClothingPurchaseScope(p);
            if(ClothesPurchaseStore.Plan(q,rows)==null||(q.Donate?rb<q.Price:cash<q.Price))return false;
            if(!q.Donate&&menu.Biz.IsOwner()&&(!Main.PlayerBankAccs.TryGetValue(q.Owner,out profit)||profit<=0))return false;
            bool CurrentExact()=>Current(menu,p)&&ClothesPurchaseRules.Same(q,Quote(menu,category,id,texture))&&c.Money==cash&&a.RedBucks==rb&&FactionResourceTransferStore.EqualScope(rows,Chars.Repository.CaptureClothingPurchaseScope(p));
            if(!CurrentExact())return false;
            using(var flush=new ServerBD("MainDB"))if(!NeptuneEvo.Database.Models.Money.FlushWallet(flush,c.UUID).GetAwaiter().GetResult()||!NeptuneEvo.Database.Models.Money.FlushDonate(flush,a.Login).GetAwaiter().GetResult())return false;
            ClothesPurchaseReceipt committed=null;
            var result=NeptuneEvo.Database.Models.Money.CommitOfflineClear(c.UUID,a.Login,()=>
            {
                if(!CurrentExact())return null;using var db=new ServerBD("MainDB");
                string products=null;int balance=0;
                if(!q.Donate&&(!menu.Biz.PrepareShopSnapshot(db,q.Owner,q.Price,profit,out products,out balance)||!CurrentExact()))return null;
                bool applied=NeptuneEvo.Database.Models.Items.CommitScopedBatch(db,rows,"char_"+q.Actor,()=>
                {
                    if(!CurrentExact())return false;
                    var sale=ClothesPurchaseStore.Buy(db,q,token,cash,rb,products,profit,balance,rows,DateTime.UtcNow);if(sale==null)return false;
                    committed=sale.Receipt;if(committed==null||!CurrentExact()||committed.Operation!=token.ToString("N")||committed.ItemId!=q.ItemId||committed.ItemData!=q.Data||committed.Price!=q.Price)throw new InvalidOperationException("Clothing committed scope changed.");
                    c.Money=sale.Cash;a.RedBucks=sale.Rb;
                    if(!q.Donate)menu.Biz.PublishClothesSettlement(menu.Biz.Products[0],q.Stock,q.Markup,q.Quantity,q.Price,q.Owner,profit,sale);
                    if(!Chars.Repository.PublishClothingPurchase(p,q,sale,rows)||!ReferenceEquals(p.GetCharacterData(),c)||!ReferenceEquals(p.GetAccountData(),a)||!ReferenceEquals(p.GetSessionData(),s)||c.Money!=committed.CashAfter||a.RedBucks!=committed.RbAfter||!ClothesPurchaseStore.Reconcile(db,committed))throw new InvalidOperationException("Clothing native inventory ACK failed.");
                    return true;
                });
                return applied?committed:null;
            },out bool uncertain);
            if(result==null){if(uncertain||committed!=null)Freeze(c.UUID,a.Login,q.BizId,profit,q.Donate,p,a,c,s,rows.Select(x=>x.AutoId).Append(committed?.ItemSql??0).Where(x=>x>0));return false;}
            try
            {
                if(q.Donate)
                {
                    Trigger.ClientEvent(p,"client.accountStore.Redbucks",result.RbAfter);
                    Players.Phone.Messages.Repository.AddSystemMessage(p,(int)DefaultNumber.RegalRP,LangFunc.GetText(LangType.Ru,DataName.PremClothB,q.Price),DateTime.Now);
                    GameLog.AccountLog(a.Login,a.HWID,a.IP,a.SocialClub,$"Premium clothes ({-q.Price} RedBucks)");
                }
                else{Trigger.ClientEvent(p,"client.charStore.Money",result.CashAfter);GameLog.Money($"player({c.UUID})",$"biz({q.BizId})",q.Price,"buyClothes");}
                GameLog.Items($"newItem({result.ItemSql})","char_"+c.UUID,result.ItemId,1,result.ItemData);
                EventSys.SendCoolMsg(p,"Покупка","Покупка одежды",$"{LangFunc.GetText(LangType.Ru,DataName.BuyNewClothes)}","",6000);
                Notify.Send(p,NotifyType.Success,NotifyPosition.BottomCenter,LangFunc.GetText(LangType.Ru,DataName.BuyNewClothesView,q.Price),2000);
                BattlePass.Repository.UpdateReward(p,q.Category=="Masks"?34:8);
                if(result.Location=="accessories"){qMain.UpdateQuestsStage(p,Zdobich.QuestName,(int)zdobich_quests.Stage2,1,isUpdateHud:true);qMain.UpdateQuestsComplete(p,Zdobich.QuestName,(int)zdobich_quests.Stage2,true);}
                if(qMain.UpdateQuestsStage(p,Zdobich.QuestName,(int)zdobich_quests.Stage20,2,3,isUpdateHud:true))qMain.UpdateQuestsComplete(p,Zdobich.QuestName,(int)zdobich_quests.Stage20,true);
            }catch(Exception e){Log.Write($"Clothing notice: {e.GetType().Name}");}
            return true;
        }
        internal static void RestorePending(ServerBD db)
        {
            foreach(var r in db.GetTable<ClothesPurchaseReceipt>().Where(x=>!x.Published).ToArray())
            {
                try
                {
                    bool shop=r.Donate||BusinessManager.BizList.TryGetValue(r.BizId,out var biz)&&biz.Owner==r.Owner&&OrgVehicleGovSaleStore.JsonEqual(JsonConvert.SerializeObject(biz.Products),r.ProductsAfter)&&
                        (r.ProfitBankId==0||Bank.Accounts.TryGetValue(r.ProfitBankId,out var bank)&&bank.Holder==r.Owner&&bank.Balance==r.BankAfter);
                    if(shop&&Chars.Repository.ClothingPurchaseCacheProof(r)&&ClothesPurchaseStore.Reconcile(db,r))continue;
                }catch(Exception e){Log.Write($"Clothing startup: {e.GetType().Name}",nLog.Type.Error);}
                Freeze(r.Actor,r.Login,r.BizId,r.ProfitBankId,r.Donate,ids:db.ItemsData.Where(x=>x.DataId=="char_"+r.Actor).Select(x=>x.AutoId).ToArray());
            }
        }
    }
}
