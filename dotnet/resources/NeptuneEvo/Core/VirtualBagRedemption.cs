using System;
using System.Linq;
using System.Collections.Generic;
using GTANetworkAPI;
using LinqToDB;
using NeptuneEvo.Accounts;
using NeptuneEvo.Character;
using NeptuneEvo.Chars;
using NeptuneEvo.Database;
using NeptuneEvo.Handles;
using NeptuneEvo.Players;
using NeptuneEvo.Functions;
using Redage.SDK;

namespace NeptuneEvo.Core
{
    // Virtual game currency only, bound to the already existing market menu.
    public sealed class VirtualBagRedemption:Script
    {
        private static readonly nLog Log=new nLog("VirtualBagRedemption");
        private static readonly BagRedemptionIntentStore Menus=new BagRedemptionIntentStore();
        private static readonly System.Collections.Concurrent.ConcurrentDictionary<int,byte> PendingActors=new System.Collections.Concurrent.ConcurrentDictionary<int,byte>();
        private static ExtColShape Shape;
        internal static void RegisterShape(ExtColShape shape)
        {
            if(shape==null)throw new InvalidOperationException("Virtual bag market shape missing.");
            Shape=shape;
        }
        internal static bool IsActorPending(int actor)=>PendingActors.ContainsKey(actor);
        internal static void FreezeActor(int actor,IEnumerable<int> ids)
        {
            if(actor<=0)return;
            PendingActors.TryAdd(actor,0);
            Inventory.Drop.Repository.FreezeActor(actor,ids);
        }
        internal static void RecoverStartup()
        {
            using var db=new global::Database.ServerBD("MainDB");
            foreach(var receipt in db.GetTable<BagRedemptionReceipt>().Where(x=>!x.Published).ToArray())
            {
                try
                {
                    if(!VirtualBagStore.Reconcile(db,receipt)||!VirtualBagStore.MarkPublished(db,receipt))
                        throw new InvalidOperationException("Virtual bag receipt mismatch.");
                }
                catch(Exception e)
                {
                    FreezeActor(receipt.Actor,db.ItemsData.Where(x=>x.DataId=="char_"+receipt.Actor).Select(x=>x.AutoId).ToArray().Concat(new[]{receipt.ItemSqlId}));
                    Log.Write($"Virtual bag receipt needs reconciliation: {e.GetType().Name}",nLog.Type.Error);
                }
            }
        }
        private static bool Available(ExtPlayer p)
        {
            var a=p?.GetAccountData();var c=p?.GetCharacterData();var s=p?.GetSessionData();var shape=Shape;
            return a!=null&&c!=null&&s!=null&&p.Exists&&s.IsConnect&&s.BalanceWritesOpen&&c.IsSpawned&&c.IsAlive&&c.DemorganTime<=0&&
                p.Health>0&&!s.DeathData.InDeath&&!s.DeathData.IsDying&&!s.CuffedData.Cuffed&&!s.CreatorData.Inside&&!Admin.IsServerStoping&&
                !a.PurchaseStateUncertain&&!c.PurchaseProgressUncertain&&a.Chars.Contains(c.UUID)&&ReferenceEquals(Main.GetPlayerByUUID(c.UUID),p)&&
                !Players.Disconnect.Repository.SavingAccounts.IsActive(a.Login.ToLowerInvariant())&&s.ItemsTrade==null&&!IsActorPending(c.UUID)&&
                !InventoryAccess.IsBlocked("char_"+c.UUID)&&p.Dimension==0&&UpdateData.GetPlayerDimension(p)==0&&
                shape!=null&&shape.Exists&&CustomColShape.IsPointWithinColshape(shape,p.Position)&&
                p.GetColShapesData()?.Any(v=>v.ColShapeId==ColShapeEnums.BlackMarket)==true;
        }
        private static BagRedemptionSnapshot Capture(ExtPlayer p)
        {
            if(!Available(p)||!InventoryAccess.CanRead(p,"accessories",VirtualBagStore.AccessorySlot))return null;
            var c=p.GetCharacterData();
            if(c.Money<0||c.Money>int.MaxValue)return null;
            var item=Chars.Repository.CaptureVirtualBag(p);
            var q=new BagRedemptionSnapshot{Actor=c.UUID,Login=p.GetAccountData().Login,Name=p.Name,Source=item,Cash=(int)c.Money,Earned=c.EarnedMoney};
            return VirtualBagStore.Valid(q)?q:null;
        }
        internal static void Invalidate(ExtPlayer p,Guid? token=null)
        {
            var a=p?.GetAccountData();var c=p?.GetCharacterData();var s=p?.GetSessionData();
            if(a!=null&&c!=null&&s!=null)Menus.Cancel(c.UUID,p,a,c,s,token);
        }
        internal static string OpenMenu(ExtPlayer p)
        {
            Invalidate(p);
            try
            {
                lock(Chars.Repository.InventoryDragGate)
                {
                    var q=Capture(p);if(q==null)return "";
                    return Menus.Issue(q,p,p.GetAccountData(),p.GetCharacterData(),p.GetSessionData(),Shape,DateTime.UtcNow)?.Token.ToString("N")??"";
                }
            }
            catch(Exception e){Log.Write($"Virtual bag menu: {e.GetType().Name}");return "";}
        }
        [Interaction(ColShapeEnums.BlackMarket,Out:true)]
        public static void ExitMarket(ExtPlayer p)=>Invalidate(p);
        [RemoteEvent("server.sm.black.redeem.cancel")]
        public static void Cancel(ExtPlayer p,string raw)
        {if(Guid.TryParseExact(raw,"N",out var token))Invalidate(p,token);}
        private static void Error(ExtPlayer p)=>Notify.Send(p,NotifyType.Error,NotifyPosition.BottomCenter,"Операция с игровой сумкой не выполнена. Проверьте сумку и откройте меню заново.",3000);
        [RemoteEvent("server.sm.black.redeem")]
        public static void Complete(ExtPlayer p,string raw)
        {
            try
            {
                var a=p?.GetAccountData();var c=p?.GetCharacterData();var s=p?.GetSessionData();
                if(a==null||c==null||s==null||!Guid.TryParseExact(raw,"N",out var token))return;
                var menu=Menus.Take(c.UUID,token,p,a,c,s,DateTime.UtcNow);if(menu==null){Error(p);return;}
                BagRedemptionReceipt receipt=null;
                lock(Chars.Repository.InventoryDragGate)
                {
                    if(!Character.Load.Events.CharacterRequests.TryEnter(c.UUID)){Error(p);return;}
                    try
                    {
                        lock(a)lock(c)lock(Chars.WarehouseCache.Gate("char_"+c.UUID))
                        {
                            var shape=Shape;
                            bool NativeCurrent()=>ReferenceEquals(p.GetAccountData(),a)&&ReferenceEquals(p.GetCharacterData(),c)&&ReferenceEquals(p.GetSessionData(),s)&&
                                ReferenceEquals(Shape,shape)&&Available(p);
                            bool Current()=>NativeCurrent()&&menu.Matches(Capture(p),p,a,c,s,shape,DateTime.UtcNow);
                            var q=menu.Quote;
                            var scope=Chars.Repository.CaptureVirtualBagScope(p);
                            if(!Current()||!VirtualBagStore.ValidScope(q,scope)||
                                Database.Models.Money.CommitVirtualBagRedemption(p,q,token,scope,Current,NativeCurrent,out receipt)!=BagRedemptionStatus.Applied)
                            {Error(p);return;}
                        }
                    }
                    finally{Character.Load.Events.CharacterRequests.Exit(c.UUID);}
                }
                // Side effects/logs only after durable wallet, item and native acknowledgement.
                if(receipt==null)return;
                GameLog.Money("server",$"player({receipt.Actor})",receipt.Payout,"moneyFlow");
                GameLog.Items($"redeemedItem({receipt.ItemSqlId})","virtualBag",VirtualBagStore.MoneyBagItem,1,receipt.ItemData);
                if(!ReferenceEquals(p.GetAccountData(),a)||!ReferenceEquals(p.GetCharacterData(),c)||!ReferenceEquals(p.GetSessionData(),s))return;
                Trigger.ClientEvent(p,"client.charStore.Money",receipt.CashAfter);
                Chars.Repository.FinishVirtualBagRedemption(p);
                BattlePass.Repository.UpdateReward(p,153);
                Notify.Send(p,NotifyType.Success,NotifyPosition.BottomCenter,$"Вы отмыли {receipt.Payout}$. Человек забрал {receipt.Value-receipt.Payout}$ за свои услуги",3000);
            }
            catch(Exception e){Log.Write($"Virtual bag redemption: {e.GetType().Name}",nLog.Type.Error);Error(p);}
        }
    }
}
