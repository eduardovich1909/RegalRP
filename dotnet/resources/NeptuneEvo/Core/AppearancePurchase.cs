using System;
using System.Collections.Generic;
using System.Linq;
using global::Database;
using GTANetworkAPI;
using LinqToDB;
using NeptuneEvo.Accounts;
using NeptuneEvo.Character;
using NeptuneEvo.Chars;
using NeptuneEvo.Database;
using NeptuneEvo.Fractions;
using NeptuneEvo.Fractions.Models;
using NeptuneEvo.Fractions.Player;
using NeptuneEvo.Functions;
using NeptuneEvo.Handles;
using NeptuneEvo.MoneySystem;
using NeptuneEvo.Players;
using NeptuneEvo.Players.Phone.Auction.Models;
using NeptuneEvo.Quests;
using NeptuneEvo.Quests.Models;
using Newtonsoft.Json;
using Redage.SDK;
using Localization;
using Auction=NeptuneEvo.Players.Phone.Auction.Repository;

namespace NeptuneEvo.Core
{
    public sealed class AppearancePurchase:Script
    {
        private static readonly nLog Log=new nLog("AppearancePurchase");
        private static readonly object Gate=new object();
        private static readonly Dictionary<int,Menu> Menus=new Dictionary<int,Menu>();
        private static readonly HashSet<int> Actors=new HashSet<int>(),Businesses=new HashSet<int>();
        private sealed class Menu
        {
            internal Guid Token=Guid.NewGuid();
            internal DateTime Expires=DateTime.UtcNow.AddMinutes(10);
            internal ExtPlayer Player;
            internal object Account,Character,Session;
            internal PlayerCustomization Custom;
            internal int Actor,Type;
            internal bool Gender;
            internal Business Biz;
            internal long Epoch;
            internal Vector3 Origin;
            internal Dictionary<string,Dictionary<int,int>> Allowed;
        }
        internal static bool IsActorPending(int actor){lock(Gate)return Actors.Contains(actor);}
        private static bool IsBizPending(int id){lock(Gate)return Businesses.Contains(id);}
        private static bool Actor(ExtPlayer p)
        {
            if(p==null||!p.Exists||p.Health<=0||Admin.IsServerStoping||p.IsInVehicle)return false;
            var a=p.GetAccountData();var c=p.GetCharacterData();var s=p.GetSessionData();
            return a!=null&&c!=null&&s!=null&&s.IsConnect&&s.BalanceWritesOpen&&c.IsAlive&&c.IsSpawned&&!c.CreatorStateUncertain&&!s.DeathData.InDeath&&!s.DeathData.IsDying&&!s.CuffedData.Cuffed&&!s.CreatorData.Inside&&c.DemorganTime<=0&&
                !s.WorkData.OnWork&&(!s.WorkData.OnDuty||Fractions.Manager.FractionTypes.TryGetValue(p.GetFractionId(),out var type)&&type!=FractionsType.Gov)&&
                !a.PurchaseStateUncertain&&!c.PurchaseProgressUncertain&&!IsActorPending(c.UUID)&&!ClothesPurchase.IsActorPending(c.UUID)&&!ClothesPurchase.IsLoginPending(a.Login)&&ReferenceEquals(Main.GetPlayerByUUID(c.UUID),p)&&Main.PlayerUUIDs.TryGetValue(p.Name,out int uuid)&&uuid==c.UUID&&s.Name==p.Name&&a.Chars.Contains(c.UUID)&&
                !Players.Disconnect.Repository.SavingAccounts.IsActive(a.Login.ToLowerInvariant())&&s.ItemsTrade==null&&s.TradePropertyData==null&&s.SellItemData?.Seller==null&&s.SellItemData?.Buyer==null;
        }
        private static bool AvailableBiz(Business biz)=>biz!=null&&(biz.Type==9||biz.Type==10)&&!biz.IsDeleted&&!biz.IsAuction&&!IsBizPending(biz.ID)&&BusinessManager.BizList.TryGetValue(biz.ID,out var actual)&&ReferenceEquals(actual,biz)&&!Auction.IsAssetBlocked(AuctionType.Biz,biz.ID)&&!Auction.IsElement(AuctionType.Biz,biz.ID)&&biz.Products?.Count>=2&&biz.Products[0]?.Name==AppearancePurchaseStore.Product&&biz.Products[1]?.Name==(biz.Type==9?"Татуировки":"Парики");
        private static BarberData Barber(bool gender,string name,int id,out ClothesComponents.BarberComponent kind)
        {
            if(!Enum.TryParse(name,false,out kind)||kind.ToString()!=name)return null;
            return ClothesComponents.BarberComponentData.TryGetValue(gender,out var groups)&&groups.TryGetValue(kind,out var rows)&&rows.TryGetValue(id,out var row)?row:null;
        }
        private static TattooData TattooCatalog(string name,int id,out ClothesComponents.TattooComponent kind)
        {
            if(!Enum.TryParse(name,false,out kind)||kind.ToString()!=name)return null;
            return ClothesComponents.TattooComponentData.TryGetValue(kind,out var rows)&&rows.TryGetValue(id,out var row)?row:null;
        }
        internal static string IssueMenu(ExtPlayer p,Business biz,int type,List<string> categories,Dictionary<string,List<List<object>>> menu)
        {
            var c=p.GetCharacterData();if(c==null)return "";
            lock(Gate)Menus.Remove(c.UUID);
            if(!Actor(p)||p.Dimension!=0||p.GetSessionData().Dimension!=0||!AvailableBiz(biz)||biz.Type!=type||p.GetSessionData().TempBizID!=biz.ID||!biz.ContainsAppearancePoint(p.Position)||CustomColShape.GetDataToEnum(p,ColShapeEnums.BusinessAction)!=biz.ID)return "";
            var custom=p.GetCustomization();if(custom==null)return "";
            var allowed=new Dictionary<string,Dictionary<int,int>>(StringComparer.Ordinal);
            foreach(var category in categories.ToArray())
            {
                if(!menu.TryGetValue(category,out var entries)){categories.Remove(category);continue;}
                var valid=new Dictionary<int,int>();foreach(var entry in entries.ToArray())
                {
                    if(entry==null||entry.Count<2){entries.Remove(entry);continue;}
                    int id=Convert.ToInt32(entry[0]);
                    int basePrice=type==9?(TattooCatalog(category,id,out _)?.Price??0):(Barber(c.Gender,category,id,out _)?.Price??0);
                    if(!AppearancePurchaseStore.TryPrice(basePrice,biz.Products[1].Price,out int price,out _)||!valid.TryAdd(id,price)){entries.Remove(entry);continue;}
                    entry[1]=price;
                }
                if(valid.Count==0){categories.Remove(category);menu.Remove(category);continue;}allowed[category]=valid;
            }
            if(allowed.Count==0)return "";
            Vector3 pos=p.Position;
            var m=new Menu{Player=p,Account=p.GetAccountData(),Character=c,Session=p.GetSessionData(),Custom=custom,Actor=c.UUID,Type=type,Biz=biz,Epoch=biz.OwnershipEpoch,Gender=c.Gender,Origin=new Vector3(pos.X,pos.Y,pos.Z),Allowed=allowed};
            lock(Gate)Menus[c.UUID]=m;return m.Token.ToString("N");
        }
        internal static void Invalidate(ExtPlayer p)
        {
            var c=p?.GetCharacterData();if(c==null)return;lock(Gate)if(Menus.TryGetValue(c.UUID,out var m)&&ReferenceEquals(m.Player,p)&&ReferenceEquals(m.Session,p.GetSessionData()))Menus.Remove(c.UUID);
        }
        private static bool Current(Menu m,ExtPlayer p)=>m!=null&&m.Expires>DateTime.UtcNow&&Actor(p)&&ReferenceEquals(m.Player,p)&&ReferenceEquals(m.Account,p.GetAccountData())&&ReferenceEquals(m.Character,p.GetCharacterData())&&ReferenceEquals(m.Session,p.GetSessionData())&&ReferenceEquals(m.Custom,p.GetCustomization())&&p.GetCharacterData().Gender==m.Gender&&
            p.Dimension==Dimensions.RequestPrivateDimension(p.Value)&&p.GetSessionData().Dimension==p.Dimension&&p.Position.DistanceTo(m.Origin)<=4&&AvailableBiz(m.Biz)&&m.Biz.OwnershipEpoch==m.Epoch&&p.GetSessionData().TempBizID==m.Biz.ID&&m.Biz.ContainsAppearancePoint(m.Origin);
        private static int OverlaySlot(ClothesComponents.BarberComponent kind)=>kind switch
        {
            ClothesComponents.BarberComponent.Beard=>1,ClothesComponents.BarberComponent.Body=>10,ClothesComponents.BarberComponent.Eyebrows=>2,ClothesComponents.BarberComponent.Lips=>8,ClothesComponents.BarberComponent.Makeup=>4,ClothesComponents.BarberComponent.Palette=>5,_=>-1
        };
        private static int TattooSlot(ClothesComponents.TattooComponent kind)=>kind==ClothesComponents.TattooComponent.Torso?0:kind==ClothesComponents.TattooComponent.Head?1:(int)kind;
        private static AppearancePurchaseQuote Quote(Menu m,string category,int id,int color,int highlight,float opacity)
        {
            if(category==null||!m.Allowed.TryGetValue(category,out var ids)||!ids.TryGetValue(id,out int shown))return null;
            var q=new AppearancePurchaseQuote{Actor=m.Actor,Login=m.Player.GetAccountData().Login,Name=m.Player.Name,Gender=m.Gender,BizId=m.Biz.ID,BizType=m.Biz.Type,BizBankId=m.Biz.BankID,Owner=m.Biz.Owner,Markup=m.Biz.Products[1].Price,Stock=m.Biz.Products[0].Lefts,CatalogId=id,Before=Customization.CreatorAppearanceRow(m.Actor,m.Custom)};
            if(m.Type==9)
            {
                var row=TattooCatalog(category,id,out var kind);if(row==null)return null;
                q.Kind=4;q.CatalogPrice=row.Price;q.Slot=TattooSlot(kind);q.TattooDictionary=row.Dictionary;q.TattooHash=m.Gender?row.MaleHash:row.FemaleHash;q.TattooSlots=row.Slots?.ToArray()??Array.Empty<int>();
            }
            else
            {
                var row=Barber(m.Gender,category,id,out var kind);if(row==null)return null;
                q.CatalogPrice=row.Price;
                if(kind==ClothesComponents.BarberComponent.Hair){q.Kind=1;q.Color=color;q.Highlight=highlight;}
                else if(kind==ClothesComponents.BarberComponent.Eyes)q.Kind=2;
                else {q.Kind=3;q.Slot=OverlaySlot(kind);q.Color=color;q.Opacity=opacity;}
            }
            if(!AppearancePurchaseStore.TryPrice(q.CatalogPrice,q.Markup,out q.Price,out q.Quantity)||q.Price!=shown)return null;
            return AppearancePurchaseStore.Valid(q)?q:null;
        }
        private static bool Same(AppearancePurchaseQuote a,AppearancePurchaseQuote b)=>a!=null&&b!=null&&a.Actor==b.Actor&&a.Login==b.Login&&a.Name==b.Name&&a.Gender==b.Gender&&a.BizId==b.BizId&&a.BizType==b.BizType&&a.BizBankId==b.BizBankId&&a.Owner==b.Owner&&a.Markup==b.Markup&&a.CatalogPrice==b.CatalogPrice&&a.Price==b.Price&&a.Stock==b.Stock&&a.Quantity==b.Quantity&&a.Kind==b.Kind&&a.CatalogId==b.CatalogId&&a.Color==b.Color&&a.Highlight==b.Highlight&&a.Slot==b.Slot&&a.Opacity==b.Opacity&&a.TattooDictionary==b.TattooDictionary&&a.TattooHash==b.TattooHash&&(a.TattooSlots??Array.Empty<int>()).SequenceEqual(b.TattooSlots??Array.Empty<int>())&&AppearancePurchaseStore.SameAppearance(a.Before,b.Before);
        [RemoteEvent("server.appearance.barber")]
        public static void BarberBuy(ExtPlayer p,string token,string category,int id,int color,int highlight,float opacity)=>Trigger.SetMainTask(()=>Confirm(p,token,10,category,id,color,highlight,opacity));
        [RemoteEvent("server.appearance.tattoo")]
        public static void TattooBuy(ExtPlayer p,string token,string category,int id)=>Trigger.SetMainTask(()=>Confirm(p,token,9,category,id,0,0,0));
        private static void Confirm(ExtPlayer p,string raw,int type,string category,int id,int color,int highlight,float opacity)
        {
            var a=p.GetAccountData();var c=p.GetCharacterData();var s=p.GetSessionData();if(a==null||c==null||s==null||!Guid.TryParseExact(raw,"N",out var token))return;
            Menu menu;lock(Gate)
            {
                if(!Menus.TryGetValue(c.UUID,out menu)||menu.Token!=token||menu.Type!=type||!ReferenceEquals(menu.Player,p)||!ReferenceEquals(menu.Account,a)||!ReferenceEquals(menu.Character,c)||!ReferenceEquals(menu.Session,s))return;
                menu.Token=Guid.Empty;
            }
            bool ok=false;
            try
            {
                if(!Current(menu,p)||!Character.Load.Events.CharacterRequests.TryEnter(c.UUID))return;
                try
                {
                    lock(Character.Change.Repository.Gate)lock(Auction.AuctionGate)lock(menu.Biz)lock(a)lock(c)lock(Bank.BalanceLock)
                        ok=Complete(menu,token,p,category,id,color,highlight,opacity,a,c,s);
                }finally{Character.Load.Events.CharacterRequests.Exit(c.UUID);}
            }catch(Exception e){Log.Write($"Appearance purchase: {e.GetType().Name}",nLog.Type.Error);}
            finally
            {
                if(!ok)Notify.Send(p,NotifyType.Error,NotifyPosition.BottomCenter,"Услуга недоступна. Проверьте цену, расходники, средства и текущее состояние персонажа.",4000);
                if(Current(menu,p))
                {
                    lock(Gate)if(Menus.TryGetValue(c.UUID,out var current)&&ReferenceEquals(current,menu)){menu.Token=Guid.NewGuid();menu.Expires=DateTime.UtcNow.AddMinutes(10);}
                    if(menu.Token!=Guid.Empty)Trigger.ClientEvent(p,"client.shop.appearance.offer",menu.Token.ToString("N"));
                }
            }
        }
        private static void Freeze(int actor,int biz,int bank,Menu m=null)
        {
            lock(Gate){Actors.Add(actor);Businesses.Add(biz);}
            var p=m?.Player??Main.GetPlayerByUUID(actor);var c=p?.GetCharacterData();var s=p?.GetSessionData();
            if(c?.UUID==actor&&(m==null||ReferenceEquals(c,m.Character))){c.CreatorStateUncertain=true;c.PurchaseProgressUncertain=true;if(s!=null&&(m==null||ReferenceEquals(s,m.Session)))s.BalanceWritesOpen=false;}
            if(bank>0)Bank.FreezeRenameBanks(new[]{bank});if(BusinessManager.BizList.TryGetValue(biz,out var shop))Auction.BlockAsset(AuctionType.Biz,biz,shop);
            Log.Write($"Appearance purchase requires reconciliation: {actor}/{biz}",nLog.Type.Error);
        }
        private static bool PublishAppearance(ExtPlayer p,Menu menu,AppearancePurchaseQuote q,Customizations after)
        {
            var custom=menu.Custom;
            if(!ReferenceEquals(p.GetCustomization(),custom)||after==null)return false;
            var c=p.GetCharacterData();if(c==null)return false;
            if(q.Kind==1)
            {
                var next=JsonConvert.DeserializeObject<HairData>(after.Hair);if(next==null)return false;custom.Hair=next;
                // Existing hat/mask concealment controls the actual drawable.
                // Explicitly apply color even when only the color was purchased.
                // SetHat calculates the actual (possibly concealed) drawable. Use
                // a fresh staged value: UpdateClothes consumes and clears Clothes.
                c.Clothes.Remove(2);
                ClothesComponents.SetHat(p,c.Gender);
                if(!c.Clothes.TryGetValue(2,out var desired))return false;
                int expectedDrawable=desired.Drawable,expectedTexture=desired.Texture;
                ClothesComponents.UpdateClothes(p,false);
                NAPI.Player.SetPlayerHairColor(p,(byte)next.Color,(byte)next.HighlightColor);
                if(!c.UsedClothes.TryGetValue(2,out var used)||used.Drawable!=expectedDrawable||used.Texture!=expectedTexture||NAPI.Player.GetPlayerClothesDrawable(p,2)!=expectedDrawable||NAPI.Player.GetPlayerClothesTexture(p,2)!=expectedTexture||NAPI.Player.GetPlayerHairColor(p)!=(byte)next.Color)return false;
            }
            else if(q.Kind==2)
            {
                if(!after.Eyec.HasValue)return false;custom.EyeColor=after.Eyec.Value;
                NAPI.Player.SetPlayerEyeColor(p,(byte)custom.EyeColor);
                if(NAPI.Player.GetPlayerEyeColor(p)!=(byte)custom.EyeColor)return false;
            }
            else if(q.Kind==3)
            {
                var next=JsonConvert.DeserializeObject<AppearanceItem[]>(after.Appearance);if(next==null||q.Slot<0||q.Slot>=next.Length)return false;
                custom.Appearance=next;var item=next[q.Slot];
                NAPI.Player.SetPlayerHeadOverlay(p,q.Slot,new HeadOverlay{Index=(byte)item.Value,Opacity=item.Opacity,Color=(byte)item.Color,SecondaryColor=100});
                var actual=NAPI.Player.GetPlayerHeadOverlay(p,q.Slot);
                if(actual.Index!=(byte)item.Value||actual.Color!=(byte)item.Color||Math.Abs(actual.Opacity-item.Opacity)>.01f)return false;
            }
            else
            {
                var next=JsonConvert.DeserializeObject<Dictionary<int,List<Tattoo>>>(after.Tattoos);if(next==null)return false;
                custom.Tattoos=next;
                // Existing SDK has a full decoration setter but no independent
                // decoration getter; keep exact complete durable tattoo list,
                // submit it once and verify the authoritative customization cache.
                var decorations=next.Values.SelectMany(x=>x.Select(t=>new Decoration{Collection=NAPI.Util.GetHashKey(t.Dictionary),Overlay=NAPI.Util.GetHashKey(t.Hash)})).ToArray();
                p.SetDecoration(decorations);
            }
            return AppearancePurchaseStore.SameAppearance(Customization.CreatorAppearanceRow(c.UUID,custom),after);
        }
        private static bool Complete(Menu menu,Guid token,ExtPlayer p,string category,int id,int color,int highlight,float opacity,Accounts.Models.AccountData a,Character.Models.CharacterData c,Players.Models.SessionData s)
        {
            if(!Current(menu,p))return false;var q=Quote(menu,category,id,color,highlight,opacity);
            if(q==null||c.Money<q.Price||c.Money>int.MaxValue)return false;int cash=(int)c.Money,profit=0;
            if(menu.Biz.IsOwner()&&(!Main.PlayerBankAccs.TryGetValue(q.Owner,out profit)||profit<=0))return false;
            bool CurrentExact()=>Current(menu,p)&&Same(q,Quote(menu,category,id,color,highlight,opacity))&&c.Money==cash;
            if(!CurrentExact())return false;
            using(var flush=new ServerBD("MainDB"))if(!NeptuneEvo.Database.Models.Money.FlushWallet(flush,c.UUID).GetAwaiter().GetResult()||!NeptuneEvo.Database.Models.Money.FlushDonate(flush,a.Login).GetAwaiter().GetResult())return false;
            AppearancePurchaseReceipt committed=null;
            var result=NeptuneEvo.Database.Models.Money.CommitOfflineClear(c.UUID,a.Login,()=>
            {
                if(!CurrentExact())return null;using var db=new ServerBD("MainDB");
                if(!menu.Biz.PrepareShopSnapshot(db,q.Owner,q.Price,profit,out string products,out int balance)||!CurrentExact())return null;
                var sale=AppearancePurchaseStore.Buy(db,q,token,cash,products,profit,balance,DateTime.UtcNow);if(sale==null)return null;committed=sale.Receipt;
                if(!CurrentExact()||committed.Operation!=token.ToString("N")||committed.Kind!=q.Kind||committed.Price!=q.Price||sale.Stock!=q.Stock-q.Quantity||sale.Cash!=cash-q.Price||!AppearancePurchaseStore.SameAppearance(sale.After,AppearancePurchaseStore.Plan(q)))throw new InvalidOperationException("Appearance committed scope changed.");
                c.Money=sale.Cash;menu.Biz.PublishAppearanceSettlement(menu.Biz.Products[0],menu.Biz.Products[1],q.Stock,q.Markup,q.Quantity,q.Price,q.Owner,profit,sale);
                if(!PublishAppearance(p,menu,q,sale.After)||!ReferenceEquals(p.GetCharacterData(),c)||!ReferenceEquals(p.GetAccountData(),a)||!ReferenceEquals(p.GetSessionData(),s)||c.Money!=committed.CashAfter||!AppearancePurchaseStore.Reconcile(db,committed))throw new InvalidOperationException("Appearance native ACK failed.");
                return committed;
            },out bool uncertain);
            if(result==null){if(uncertain||committed!=null)Freeze(c.UUID,q.BizId,profit,menu);return false;}
            try
            {
                Trigger.ClientEvent(p,"client.charStore.Money",result.CashAfter);GameLog.Money($"player({c.UUID})",$"biz({q.BizId})",q.Price,q.Kind==4?"buyTattoo":"buyBarber");
                if(q.Kind==4)
                {
                    Trigger.ClientEvent(p,"client.shop.tattoos",JsonConvert.SerializeObject(menu.Custom.Tattoos));
                    p.Eval("mp.game.audio.playSoundFrontend(-1, \"Tattooing_Oneshot\", \"TATTOOIST_SOUNDS\", true);");
                    Notify.Send(p,NotifyType.Info,NotifyPosition.BottomCenter,LangFunc.GetText(LangType.Ru,DataName.TattooBuy,TattooCatalog(category,id,out _)?.Name??"",q.Price),8000);
                    BattlePass.Repository.UpdateReward(p,18);qMain.UpdateQuestsStage(p,Zdobich.QuestName,(int)zdobich_quests.Stage20,1,2,isUpdateHud:true);
                }
                else
                {
                    Notify.Send(p,NotifyType.Success,NotifyPosition.BottomCenter,LangFunc.GetText(LangType.Ru,DataName.BarberBuy,q.Price),5000);
                    BattlePass.Repository.UpdateReward(p,53);qMain.UpdateQuestsStage(p,Zdobich.QuestName,(int)zdobich_quests.Stage20,0,1,isUpdateHud:true);
                }
            }catch(Exception e){Log.Write($"Appearance notice: {e.GetType().Name}");}
            return true;
        }
        internal static void RestorePending(ServerBD db)
        {
            foreach(var r in db.GetTable<AppearancePurchaseReceipt>().Where(x=>!x.Published).ToArray())
            {
                try
                {
                    bool shop=BusinessManager.BizList.TryGetValue(r.BizId,out var biz)&&biz.Owner==r.Owner&&biz.Type==r.BizType&&OrgVehicleGovSaleStore.JsonEqual(JsonConvert.SerializeObject(biz.Products),r.ProductsAfter)&&
                        (r.ProfitBankId==0||Bank.Accounts.TryGetValue(r.ProfitBankId,out var bank)&&bank.Holder==r.Owner&&bank.Balance==r.BankAfter);
                    var p=Main.GetPlayerByUUID(r.Actor);bool appearance=p==null||p.GetCustomization()!=null&&AppearancePurchaseStore.SameAppearance(Customization.CreatorAppearanceRow(r.Actor,p.GetCustomization()),AppearancePurchaseStore.ReadAfter(r));
                    if(shop&&appearance&&AppearancePurchaseStore.Reconcile(db,r))continue;
                }catch(Exception e){Log.Write($"Appearance startup: {e.GetType().Name}",nLog.Type.Error);}
                Freeze(r.Actor,r.BizId,r.ProfitBankId);
            }
        }
    }
}
