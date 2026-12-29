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
using NeptuneEvo.Events;
using NeptuneEvo.Functions;
using NeptuneEvo.Handles;
using NeptuneEvo.MoneySystem;
using NeptuneEvo.Players;
using NeptuneEvo.Players.Phone.Auction.Models;
using NeptuneEvo.Quests;
using Newtonsoft.Json;
using Redage.SDK;
using Auction=NeptuneEvo.Players.Phone.Auction.Repository;

namespace NeptuneEvo.Core
{
    public sealed class VirtualCatalogPurchase:Script
    {
        private static readonly nLog Log=new nLog("VirtualCatalogPurchase");
        private static readonly object Gate=new object();
        private static readonly Dictionary<int,Menu> Menus=new Dictionary<int,Menu>();
        private static readonly HashSet<int> Actors=new HashSet<int>(),Businesses=new HashSet<int>();
        private sealed class Menu
        {
            internal Guid Token=Guid.NewGuid();
            internal DateTime Expires=DateTime.UtcNow.AddMinutes(10);
            internal ExtPlayer Player;
            internal object Account,Character,Session;
            internal Business Biz;
            internal long Epoch;
            internal int Actor,StackMarkup,CompMarkup;
            internal int[] CatalogPrices;
            internal string[][] Entries;
            internal int[][] EntryPrices;
        }
        internal static bool IsActorPending(int actor){lock(Gate)return Actors.Contains(actor);}
        private static bool IsBizPending(int id){lock(Gate)return Businesses.Contains(id);}
        private static bool Actor(ExtPlayer p,bool requireLicense=true)
        {
            if(p==null||!p.Exists||p.Health<=0||Admin.IsServerStoping||p.IsInVehicle)return false;
            var a=p.GetAccountData();var c=p.GetCharacterData();var s=p.GetSessionData();
            return a!=null&&c!=null&&s!=null&&s.IsConnect&&s.BalanceWritesOpen&&c.IsAlive&&c.IsSpawned&&!c.CreatorStateUncertain&&!s.DeathData.InDeath&&!s.DeathData.IsDying&&!s.CuffedData.Cuffed&&!s.CreatorData.Inside&&c.DemorganTime<=0&&
                (!requireLicense||c.Licenses?.Count>6&&c.Licenses[6])&&!a.PurchaseStateUncertain&&!c.PurchaseProgressUncertain&&!IsActorPending(c.UUID)&&!ClothesPurchase.IsActorPending(c.UUID)&&!AppearancePurchase.IsActorPending(c.UUID)&&!PetPurchase.IsActorPending(c.UUID)&&!ClothesPurchase.IsLoginPending(a.Login)&&ReferenceEquals(Main.GetPlayerByUUID(c.UUID),p)&&Main.PlayerUUIDs.TryGetValue(p.Name,out int uuid)&&uuid==c.UUID&&s.Name==p.Name&&a.Chars.Contains(c.UUID)&&
                !Players.Disconnect.Repository.SavingAccounts.IsActive(a.Login.ToLowerInvariant())&&s.ItemsTrade==null&&s.TradePropertyData==null&&s.SellItemData?.Seller==null&&s.SellItemData?.Buyer==null&&!InventoryAccess.IsBlocked("char_"+c.UUID);
        }
        private static Product ExactProduct(Business biz,string name)
        {
            if(biz?.Products==null)return null;var rows=biz.Products.Where(x=>x?.Name==name).ToArray();return rows.Length==1&&rows[0].Price>0?rows[0]:null;
        }
        private static bool Available(Business biz)=>biz!=null&&biz.Type==6&&!biz.IsDeleted&&!biz.IsAuction&&!IsBizPending(biz.ID)&&BusinessManager.BizList.TryGetValue(biz.ID,out var actual)&&ReferenceEquals(actual,biz)&&!Auction.IsAssetBlocked(AuctionType.Biz,biz.ID)&&!Auction.IsElement(AuctionType.Biz,biz.ID)&&ExactProduct(biz,"Патроны")!=null&&ExactProduct(biz,"Модификации")!=null;
        internal static string IssueMenu(ExtPlayer p,Business biz,List<List<string>> entries)
        {
            var c=p.GetCharacterData();if(c==null)return "";lock(Gate)Menus.Remove(c.UUID);
            if(!Actor(p,false)||p.Dimension!=0||p.GetSessionData().Dimension!=0||!Available(biz)||p.GetSessionData().TempBizID!=biz.ID||!biz.ContainsVirtualCatalogPoint(p.Position)||CustomColShape.GetDataToEnum(p,ColShapeEnums.BusinessAction)!=biz.ID||entries==null||BusinessManager.AmmoPrices.Count!=BusinessManager.AmmoTypes.Count)return "";
            var m=new Menu{Player=p,Account=p.GetAccountData(),Character=c,Session=p.GetSessionData(),Actor=c.UUID,Biz=biz,Epoch=biz.OwnershipEpoch,Entries=entries.Select(x=>x.ToArray()).ToArray(),EntryPrices=entries.Select(x=>x.Select(name=>ExactProduct(biz,name)?.Price??0).ToArray()).ToArray(),StackMarkup=ExactProduct(biz,"Патроны").Price,CompMarkup=ExactProduct(biz,"Модификации").Price,CatalogPrices=BusinessManager.AmmoPrices.ToArray()};
            lock(Gate)Menus[c.UUID]=m;return m.Token.ToString("N");
        }
        private static bool Current(Menu m,ExtPlayer p)=>m!=null&&m.Expires>DateTime.UtcNow&&Actor(p)&&ReferenceEquals(m.Player,p)&&ReferenceEquals(m.Account,p.GetAccountData())&&ReferenceEquals(m.Character,p.GetCharacterData())&&ReferenceEquals(m.Session,p.GetSessionData())&&
            p.Dimension==0&&p.GetSessionData().Dimension==0&&Available(m.Biz)&&m.Biz.OwnershipEpoch==m.Epoch&&p.GetSessionData().TempBizID==m.Biz.ID&&m.Biz.ContainsVirtualCatalogPoint(p.Position)&&CustomColShape.GetDataToEnum(p,ColShapeEnums.BusinessAction)==m.Biz.ID;
        private static VirtualCatalogQuote Quote(Menu m,int kind,int category,int index,string component,int count,VirtualSerialPlan serial=null)
        {
            var q=new VirtualCatalogQuote{Actor=m.Actor,Login=m.Player.GetAccountData().Login,Name=m.Player.Name,BizId=m.Biz.ID,BizBankId=m.Biz.BankID,Owner=m.Biz.Owner,Kind=kind,Count=count};
            if(kind==1)
            {
                if(category<0||category>=m.CatalogPrices.Length||category>=BusinessManager.AmmoPrices.Count||category>=BusinessManager.AmmoTypes.Count||m.CatalogPrices[category]!=BusinessManager.AmmoPrices[category])return null;
                q.Product="Патроны";q.ItemId=(int)BusinessManager.AmmoTypes[category];q.CatalogPrice=m.CatalogPrices[category];q.Markup=m.StackMarkup;q.Data="";
            }
            else if(kind==2)
            {
                if(category<0||category>=m.Entries.Length||index<0||index>=m.Entries[category].Length||!uint.TryParse(component,out uint id)||id==0||id.ToString()!=component)return null;
                var name=m.Entries[category][index];if(ExactProduct(m.Biz,name)==null)return null;
                uint hash=(uint)(Hash)WeaponRepository.GetHash(name);
                if(!WeaponComponents.WeaponsComponents.TryGetValue(hash,out var group)||!group.Components.TryGetValue(id,out var entry)||!Enum.TryParse("c"+entry.Type.ToString("F"),out ItemId item)||item==ItemId.Debug)return null;
                q.Product="Модификации";q.ItemId=(int)item;q.CatalogPrice=entry.Price;q.Markup=m.CompMarkup;q.Data=$"{hash}_{id}";q.Count=1;
            }
            else if(kind==3)
            {
                if(serial==null||category<0||category>=m.Entries.Length||index<0||index>=m.Entries[category].Length)return null;
                string name=m.Entries[category][index];var selected=ExactProduct(m.Biz,name);
                if(selected==null||selected.Price!=m.EntryPrices[category][index]||!Enum.TryParse(name,false,out ItemId item)||item==ItemId.Debug||!Chars.Repository.ItemsInfo.TryGetValue(item,out var def)||def.Stack!=1)return null;
                q.Product=name;q.ItemId=(int)item;q.CatalogPrice=q.Markup=selected.Price;q.Count=1;q.SerialPlan=serial;
                int hp=CustomDamage.WeaponsHP.TryGetValue(item,out int value)?value:100;q.Data=$"{serial.Serial}_{hp}";
                q.GroupLimit=Chars.Repository.maxItemCount;q.GroupIds=Array.Empty<int>();
                if(def.functionType==newItemType.Weapons&&item!=ItemId.StunGun&&item!=ItemId.RayPistol&&WeaponRepository.WeaponsAmmoTypes.TryGetValue(item,out var ammo))
                    q.GroupIds=WeaponRepository.WeaponsAmmoTypes.Where(x=>x.Value==ammo).Select(x=>(int)x.Key).OrderBy(x=>x).ToArray();
            }
            else return null;
            var product=ExactProduct(m.Biz,q.Product);if(product==null||product.Price!=q.Markup||!Chars.Repository.ItemsInfo.TryGetValue((ItemId)q.ItemId,out var definition)||definition.Stack<=0)return null;
            q.Stock=product.Lefts;q.Stack=definition.Stack;
            long cap=kind==1?(long)q.Stack*Chars.Repository.maxItemCount:kind==3&&q.GroupIds.Length>0?q.GroupLimit:q.Stack>1?q.Stack:int.MaxValue;if(cap>int.MaxValue||cap<q.Stack)return null;q.CarryLimit=(int)cap;
            if(!VirtualCatalogStore.TryPrice(q.Kind,q.CatalogPrice,q.Markup,q.Count,out q.Price,out q.Quantity))return null;
            return VirtualCatalogStore.Valid(q)?q:null;
        }
        [RemoteEvent("server.virtualcatalog.stack")]
        public static void Stack(ExtPlayer p,string token,int category,int count)=>Trigger.SetMainTask(()=>Confirm(p,token,1,category,0,null,count));
        [RemoteEvent("server.virtualcatalog.component")]
        public static void Component(ExtPlayer p,string token,int category,int index,string component)=>Trigger.SetMainTask(()=>Confirm(p,token,2,category,index,component,1));
        [RemoteEvent("server.virtualcatalog.serialized")]
        public static void Serialized(ExtPlayer p,string token,int category,int index)=>Trigger.SetMainTask(()=>Confirm(p,token,3,category,index,null,1));
        [RemoteEvent("server.virtualcatalog.close")]
        public static void Close(ExtPlayer p,string raw)
        {
            var c=p?.GetCharacterData();if(c==null||!Guid.TryParseExact(raw,"N",out var token))return;
            lock(Gate)if(Menus.TryGetValue(c.UUID,out var m)&&m.Token==token&&ReferenceEquals(m.Player,p)&&ReferenceEquals(m.Session,p.GetSessionData()))Menus.Remove(c.UUID);
        }
        private static void Confirm(ExtPlayer p,string raw,int kind,int category,int index,string component,int count)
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
                    lock(Character.Change.Repository.Gate)lock(Auction.AuctionGate)lock(menu.Biz)lock(a)lock(c)lock(Bank.BalanceLock)
                    {
                        if(!Monitor.TryEnter(Chars.Repository.InventoryDragGate))return;
                        try
                        {
                            var gate=WarehouseCache.Gate("char_"+c.UUID);if(!Monitor.TryEnter(gate))return;
                            try
                            {
                                if(kind!=3)ok=Complete(menu,token,p,kind,category,index,component,count,a,c,s);
                                else
                                {
                                    if(!Monitor.TryEnter(WeaponRepository.BusinessCatalogGate))return;
                                    try{ok=Complete(menu,token,p,kind,category,index,component,count,a,c,s);}
                                    finally{Monitor.Exit(WeaponRepository.BusinessCatalogGate);}
                                }
                            }
                            finally{Monitor.Exit(gate);}
                        }finally{Monitor.Exit(Chars.Repository.InventoryDragGate);}
                    }
                }finally{Character.Load.Events.CharacterRequests.Exit(c.UUID);}
            }catch(Exception e){Log.Write($"Virtual catalog purchase: {e.GetType().Name}",nLog.Type.Error);}
            finally
            {
                if(!ok)Notify.Send(p,NotifyType.Error,NotifyPosition.BottomCenter,"Покупка недоступна. Проверьте лицензию, цену, наличие товара и инвентарь.",4000);
                if(Current(menu,p))
                {
                    lock(Gate)if(Menus.TryGetValue(c.UUID,out var current)&&ReferenceEquals(current,menu)){menu.Token=Guid.NewGuid();menu.Expires=DateTime.UtcNow.AddMinutes(10);}
                    if(menu.Token!=Guid.Empty)Trigger.ClientEvent(p,"client.virtualcatalog.offer",menu.Token.ToString("N"));
                }
            }
        }
        private static void Freeze(int actor,int biz,int bank,Menu m=null,IEnumerable<int> ids=null)
        {
            lock(Gate){Actors.Add(actor);Businesses.Add(biz);}
            InventoryAccess.Block("char_"+actor);if(ids!=null)Inventory.Drop.Repository.FreezeActor(actor,ids);
            var p=m?.Player??Main.GetPlayerByUUID(actor);var c=p?.GetCharacterData();var s=p?.GetSessionData();
            if(c?.UUID==actor&&(m==null||ReferenceEquals(c,m.Character))){c.PurchaseProgressUncertain=true;if(s!=null&&(m==null||ReferenceEquals(s,m.Session)))s.BalanceWritesOpen=false;}
            if(bank>0)Bank.FreezeRenameBanks(new[]{bank});if(BusinessManager.BizList.TryGetValue(biz,out var shop))Auction.BlockAsset(AuctionType.Biz,biz,shop);
            Log.Write($"Virtual catalog requires reconciliation: {actor}/{biz}",nLog.Type.Error);
        }
        private static bool Complete(Menu m,Guid token,ExtPlayer p,int kind,int category,int index,string component,int count,Accounts.Models.AccountData a,Character.Models.CharacterData c,Players.Models.SessionData s)
        {
            if(!Current(m,p))return false;
            VirtualSerialPlan serial=null;
            if(kind==3)
            {
                if(!Monitor.IsEntered(WeaponRepository.BusinessCatalogGate))return false;
                using var serialDb=new ServerBD("MainDB");serial=VirtualCatalogStore.ReadSerialPlan(serialDb,m.Biz.ID);
                if(serial==null)return false;
                if(WeaponRepository.BusinessesLastSerial.TryGetValue(m.Biz.ID,out int cached)&&cached!=serial.Before)return false;
                // New admin-created shops may have a persisted row before this
                // non-authoritative mirror has been populated.
                WeaponRepository.BusinessesLastSerial[m.Biz.ID]=serial.Before;
            }
            var q=Quote(m,kind,category,index,component,count,serial);if(q==null||c.Money<q.Price||c.Money>int.MaxValue||Chars.Repository.isFreeSlots(p,(ItemId)q.ItemId,q.Count)!=0)return false;
            int cash=(int)c.Money,profit=0;var rows=Chars.Repository.CaptureClothingPurchaseScope(p);var product=ExactProduct(m.Biz,q.Product);
            if(VirtualCatalogStore.Plan(q,rows)==null||m.Biz.IsOwner()&&(!Main.PlayerBankAccs.TryGetValue(q.Owner,out profit)||profit<=0))return false;
            bool CurrentExact()=>Current(m,p)&&VirtualCatalogStore.Same(q,Quote(m,kind,category,index,component,count,serial))&&c.Money==cash&&ReferenceEquals(product,ExactProduct(m.Biz,q.Product))&&FactionResourceTransferStore.EqualScope(rows,Chars.Repository.CaptureClothingPurchaseScope(p))&&(kind!=3||WeaponRepository.BusinessesLastSerial.TryGetValue(q.BizId,out int cached)&&cached==serial.Before);
            if(!CurrentExact())return false;
            using(var flush=new ServerBD("MainDB"))if(!NeptuneEvo.Database.Models.Money.FlushWallet(flush,c.UUID).GetAwaiter().GetResult()||!NeptuneEvo.Database.Models.Money.FlushDonate(flush,a.Login).GetAwaiter().GetResult())return false;
            VirtualCatalogReceipt committed=null;
            var result=NeptuneEvo.Database.Models.Money.CommitOfflineClear(c.UUID,a.Login,()=>
            {
                if(!CurrentExact())return null;using var db=new ServerBD("MainDB");
                if(!m.Biz.PrepareShopSnapshot(db,q.Owner,q.Price,profit,out string products,out int balance)||!CurrentExact())return null;
                bool applied=NeptuneEvo.Database.Models.Items.CommitScopedBatch(db,rows,"char_"+q.Actor,()=>
                {
                    if(!CurrentExact())return false;
                    var sale=VirtualCatalogStore.Buy(db,q,token,cash,products,profit,balance,rows,DateTime.UtcNow);if(sale==null)return false;committed=sale.Receipt;
                    if(!CurrentExact()||committed.Operation!=token.ToString("N")||committed.ItemId!=q.ItemId||committed.Data!=q.Data||committed.Count!=q.Count||committed.Price!=q.Price||sale.Stock!=q.Stock-q.Quantity||sale.Cash!=cash-q.Price)throw new InvalidOperationException("Virtual catalog committed scope changed.");
                    if(kind==3)
                    {
                        if(committed.Serial!=serial.Serial||committed.SerialBefore!=serial.Before||committed.SerialAfter!=serial.After||committed.SerialExists!=serial.Exists)throw new InvalidOperationException("Virtual serial receipt changed.");
                        WeaponRepository.BusinessesLastSerial[q.BizId]=serial.After;
                    }
                    c.Money=sale.Cash;m.Biz.PublishVirtualCatalogSettlement(product,q,profit,sale);
                    if(!Chars.Repository.PublishVirtualCatalog(p,rows,sale)||!ReferenceEquals(p.GetCharacterData(),c)||!ReferenceEquals(p.GetAccountData(),a)||!ReferenceEquals(p.GetSessionData(),s)||c.Money!=committed.CashAfter||!VirtualCatalogStore.Reconcile(db,committed))throw new InvalidOperationException("Virtual catalog inventory ACK failed.");
                    return true;
                });
                return applied?committed:null;
            },out bool uncertain);
            if(result==null){if(uncertain||committed!=null)Freeze(c.UUID,q.BizId,profit,m,rows.Select(x=>x.AutoId));return false;}
            try
            {
                Trigger.ClientEvent(p,"client.charStore.Money",result.CashAfter);GameLog.Money($"player({c.UUID})",$"biz({q.BizId})",q.Price,"virtualCatalogPurchase");
                foreach(var change in JsonConvert.DeserializeObject<InventorySlotChange[]>(result.Changes)??Array.Empty<InventorySlotChange>())
                    if(change.Before==null&&change.After!=null)GameLog.Items($"newItem({change.After.AutoId})","char_"+q.Actor,q.ItemId,change.After.ItemCount.Value,q.Data);
                Notify.Send(p,NotifyType.Success,NotifyPosition.BottomCenter,$"Вы купили {Chars.Repository.ItemsInfo[(ItemId)q.ItemId].Name} x{q.Count} за {q.Price}$",3000);
                if(kind==2)BattlePass.Repository.UpdateReward(p,1);else if(kind==3)BattlePass.Repository.UpdateReward(p,130);
            }catch(Exception e){Log.Write($"Virtual catalog notice: {e.GetType().Name}");}
            return true;
        }
        internal static void RestorePending(ServerBD db)
        {
            foreach(var r in db.GetTable<VirtualCatalogReceipt>().Where(x=>!x.Published).ToArray())
            {
                try
                {
                    bool shop=BusinessManager.BizList.TryGetValue(r.BizId,out var biz)&&biz.Owner==r.Owner&&biz.Type==6&&OrgVehicleGovSaleStore.JsonEqual(JsonConvert.SerializeObject(biz.Products),r.ProductsAfter)&&(r.ProfitBankId==0||Bank.Accounts.TryGetValue(r.ProfitBankId,out var bank)&&bank.Holder==r.Owner&&bank.Balance==r.BankAfter);
                    if(shop&&Chars.Repository.VirtualCatalogCacheProof(r)&&VirtualCatalogStore.Reconcile(db,r))
                    {
                        if(r.Kind==3)lock(WeaponRepository.BusinessCatalogGate)WeaponRepository.BusinessesLastSerial[r.BizId]=r.SerialAfter;
                        continue;
                    }
                }catch(Exception e){Log.Write($"Virtual catalog startup: {e.GetType().Name}",nLog.Type.Error);}
                Freeze(r.Actor,r.BizId,r.ProfitBankId,ids:db.ItemsData.Where(x=>x.DataId=="char_"+r.Actor).Select(x=>x.AutoId).ToArray());
            }
        }
    }
}
