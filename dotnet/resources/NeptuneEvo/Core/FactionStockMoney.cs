using System;
using System.Linq;
using System.Collections.Generic;
using GTANetworkAPI;
using NeptuneEvo.Accounts;
using NeptuneEvo.Character;
using NeptuneEvo.Database;
using NeptuneEvo.Fractions.Models;
using NeptuneEvo.Fractions.Player;
using NeptuneEvo.Functions;
using NeptuneEvo.Handles;
using NeptuneEvo.Players;
using NeptuneEvo.MoneySystem;
using Redage.SDK;
using Localization;

namespace NeptuneEvo.Core
{
    public sealed class FactionStockMoney:Script
    {
        private const string Prefix="FactionStockMoneyDraft:";
        private static readonly nLog Log=new nLog("FactionStockMoney");
        private static readonly object Gate=new object();
        private static readonly Dictionary<int,ExtColShape> Shapes=new Dictionary<int,ExtColShape>();
        private static readonly HashSet<int> PendingActors=new HashSet<int>();
        private static readonly StockMenuIntentStore Menus=new StockMenuIntentStore();
        private static readonly StockMoneyIntentStore Drafts=new StockMoneyIntentStore();
        internal static void RegisterShape(int id,ExtColShape shape)
        {
            if(shape==null)throw new InvalidOperationException("Fraction stock shape missing.");
            lock(Gate)Shapes.Add(id,shape);
        }
        internal static void RestorePending(IEnumerable<FactionStockMoneyReceipt> receipts)
        {
            var pending=receipts.Where(r=>!r.Published).ToArray();
            foreach(var group in pending.GroupBy(r=>r.FractionId))
            {
                var state=Fractions.Manager.GetFractionData(group.Key)?.Treasury;
                if(state?.Frozen==true)continue;
                using var treasury=state?.TryAcquire();
                if(treasury==null)throw new InvalidOperationException("Pending faction cash stock requires reconciliation.");
                treasury.Freeze();
            }
            lock(Gate)foreach(var r in pending)PendingActors.Add(r.Actor);
            if(pending.Length>0)Log.Write($"Pending faction cash stock receipts: {pending.Length}.",nLog.Type.Error);
        }
        internal static bool IsActorPending(int uuid){lock(Gate)return PendingActors.Contains(uuid);}
        internal static void FreezeActor(int uuid){lock(Gate)PendingActors.Add(uuid);}
        private static void Error(ExtPlayer p)=>Notify.Send(p,NotifyType.Error,NotifyPosition.BottomCenter,"Операция со складом не выполнена. Проверьте доступ и баланс, откройте меню заново.",4000);
        // Generic open-stock context deliberately does not depend on cash
        // treasury or resource-counter health; each operation checks its own scope.
        internal static StockMenuSnapshot CaptureContext(ExtPlayer p,out FractionMemberData member,out FractionData faction,out ExtColShape shape)
        {
            shape=null;
            var auth=GovernmentFuel.CaptureFactionAuthority(p,out member,out faction);
            if(auth==null||p.Dimension!=0||p.Health<=0)return null;
            var s=p.GetSessionData();int fractionId=faction.Id;
            if(s.IsOrgStockActive||s.OnFracStock!=fractionId||!faction.IsOpenStock||
                s.ItemsTrade!=null||s.TradePropertyData!=null||s.SellItemData?.Seller!=null||s.SellItemData?.Buyer!=null)return null;
            lock(Gate)Shapes.TryGetValue(fractionId,out shape);
            if(shape==null||!shape.Exists||!CustomColShape.IsPointWithinColshape(shape,p.Position)||
               p.GetColShapesData()?.Any(x=>x.ColShapeId==ColShapeEnums.FractionStock&&x.Index==fractionId&&x.ListId==2)!=true)return null;
            return new StockMenuSnapshot{Authority=auth,StockEpoch=faction.StockEpoch,Open=true};
        }
        private static StockMoneySnapshot Capture(ExtPlayer p,StockMoneyDirection direction,out FractionMemberData member,out FractionData faction,out ExtColShape shape)
        {
            var context=CaptureContext(p,out member,out faction,out shape);
            if(context==null)return null;
            var c=p.GetCharacterData();
            if(faction.Treasury.Frozen||IsActorPending(c.UUID)||c.Money<0||c.Money>int.MaxValue)return null;
            if(direction==StockMoneyDirection.Take&&!p.IsFractionAccess(NeptuneEvo.Table.Models.RankToAccess.TakeMoney))return null;
            var q=new StockMoneySnapshot{Authority=context.Authority,Direction=direction,Cash=(int)c.Money,Treasury=faction.Money,Earned=c.EarnedMoney,StockEpoch=context.StockEpoch,Open=true};
            return FactionStockMoneyStore.Valid(q)?q:null;
        }
        internal static bool TakeMenu(ExtPlayer p,Guid token)
        {
            var a=p.GetAccountData();var c=p.GetCharacterData();var s=p.GetSessionData();
            if(a==null||c==null||s==null||!System.Threading.Monitor.IsEntered(Fractions.Manager.MembershipGate))return false;
            var menu=Menus.Take(c.UUID,token,p,a,c,s,DateTime.UtcNow);if(menu==null)return false;
            var current=CaptureContext(p,out var m,out var f,out var shape);
            return current!=null&&menu.Matches(current,p,a,c,s,m,f,shape,DateTime.UtcNow);
        }
        internal static void Invalidate(ExtPlayer p)
        {
            var a=p?.GetAccountData();var c=p?.GetCharacterData();var s=p?.GetSessionData();
            if(a==null||c==null||s==null)return;
            Menus.Cancel(c.UUID,p,a,c,s);Drafts.Cancel(c.UUID,p,a,c,s);FactionStockResources.Cancel(p);FactionCargo.Invalidate(p);
        }
        internal static string OpenMenu(ExtPlayer p)
        {
            try
            {
                Invalidate(p);
                lock(Fractions.Manager.MembershipGate)
                {
                    var q=CaptureContext(p,out var m,out var f,out var shape);
                    if(q==null)return "";
                    var menu=Menus.Issue(q,p,p.GetAccountData(),p.GetCharacterData(),p.GetSessionData(),m,f,shape,DateTime.UtcNow);
                    return menu?.Token.ToString("N")??"";
                }
            }
            catch(Exception e){Log.Write($"Faction cash stock menu: {e.GetType().Name}");return "";}
        }
        [RemoteEvent("server.fracstock.money.cancel")]
        public static void CancelMenu(ExtPlayer p,string raw)
        {
            var a=p.GetAccountData();var c=p.GetCharacterData();var s=p.GetSessionData();
            if(a!=null&&c!=null&&s!=null&&Guid.TryParseExact(raw,"N",out var token))Menus.Cancel(c.UUID,p,a,c,s,token);
        }
        [RemoteEvent("server.fracstock.money.draft")]
        public static void StartDraft(ExtPlayer p,string raw,int choice)
        {
            try
            {
                var a=p.GetAccountData();var c=p.GetCharacterData();var s=p.GetSessionData();
                if(a==null||c==null||s==null||!Guid.TryParseExact(raw,"N",out var token)||(choice!=1&&choice!=2))return;
                lock(Fractions.Manager.MembershipGate)
                {
                    if(!TakeMenu(p,token)){Error(p);return;}
                    var q=Capture(p,(StockMoneyDirection)choice,out var m,out var f,out var shape);
                    if(q==null){Error(p);return;}
                    var draft=Drafts.Issue(q,p,a,c,s,m,f,shape,DateTime.UtcNow);
                    if(draft==null){Error(p);return;}
                    Trigger.ClientEvent(p,"openInput",choice==1?"Взять деньги":"Положить деньги","Введите кол-во денег",10,Prefix+draft.Token.ToString("N"));
                }
            }
            catch(Exception e){Log.Write($"Faction cash stock draft: {e.GetType().Name}");Error(p);}
        }
        internal static void DraftInput(ExtPlayer p,string callback,string text)
        {
            try
            {
                var a=p.GetAccountData();var c=p.GetCharacterData();var s=p.GetSessionData();
                if(a==null||c==null||s==null||callback.Length!=Prefix.Length+32||!Guid.TryParseExact(callback.Substring(Prefix.Length),"N",out var token))return;
                var draft=Drafts.Take(c.UUID,token,p,a,c,s,DateTime.UtcNow);
                if(draft==null)return;
                if(!int.TryParse((text??"").Replace(".",""),out int amount)||amount<=0){Error(p);return;}
                var quoted=draft.Quote;
                FactionStockMoneyReceipt completed=null;FractionData affected=null;
                lock(Fractions.Manager.MembershipGate)
                {
                    if(!Character.Load.Events.CharacterRequests.TryEnter(c.UUID)){Error(p);return;}
                    try
                    {
                        lock(a)lock(c)
                        {
                            var q=Capture(p,quoted.Direction,out var member,out var faction,out var shape);
                            if(q==null||!draft.Matches(q,p,a,c,s,member,faction,shape,DateTime.UtcNow)){Error(p);return;}
                            using var treasury=faction.Treasury.TryAcquire();
                            if(treasury==null){Error(p);return;}
                            bool Current()
                            {
                                var now=Capture(p,quoted.Direction,out var m,out var f,out var x);
                                return now!=null&&ReferenceEquals(p.GetAccountData(),a)&&ReferenceEquals(p.GetCharacterData(),c)&&ReferenceEquals(p.GetSessionData(),s)&&draft.Matches(now,p,a,c,s,m,f,x,DateTime.UtcNow);
                            }
                            var status=NeptuneEvo.Database.Models.Money.CommitFactionStockMoney(p,q,token,amount,treasury,Current,out completed);
                            if(status!=StockMoneyStatus.Applied){Error(p);return;}
                            affected=faction;
                        }
                    }
                    finally{Character.Load.Events.CharacterRequests.Exit(c.UUID);}
                }
                if(completed==null)return;
                try
                {
                    bool take=completed.Direction==(int)StockMoneyDirection.Take;
                    Trigger.ClientEvent(p,"client.charStore.Money",completed.CashAfter);
                    GameLog.Money(take?$"frac({completed.FractionId})":$"player({completed.Actor})",take?$"player({completed.Actor})":$"frac({completed.FractionId})",amount,take?"takeStock":"putStock");
                    Fractions.Table.Logs.Repository.AddLogs(p,FractionLogsType.TakeMoney,LangFunc.GetText(LangType.Ru,take?DataName.TakeMoney:DataName.TakenMoney,Wallet.Format(amount)));
                    Fractions.Manager.sendFractionMessage(completed.FractionId,LangFunc.GetText(LangType.Ru,take?DataName.FTakenMoney:DataName.FGetMoney,p.Name,p.Value,Wallet.Format(amount)),true);
                    GameLog.Stock(completed.FractionId,completed.Actor,p.Name,"money",amount,take?"out":"in");
                    Notify.Send(p,NotifyType.Info,NotifyPosition.BottomCenter,LangFunc.GetText(LangType.Ru,DataName.WarehouseLeft,completed.TreasuryAfter,completed.CashAfter),3000);
                    affected.UpdateLabel();
                }
                catch(Exception e){Log.Write($"Faction cash stock post-commit effect: {e.GetType().Name}");}
            }
            catch(Exception e){Log.Write($"Faction cash stock input: {e.GetType().Name}");Error(p);}
        }
    }
}
