using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using global::Database;
using NeptuneEvo.Accounts;
using NeptuneEvo.Character;
using NeptuneEvo.Database;
using NeptuneEvo.Fractions;
using NeptuneEvo.Fractions.Models;
using NeptuneEvo.Handles;
using NeptuneEvo.MoneySystem;
using NeptuneEvo.Players;
using Redage.SDK;
using Localization;

namespace NeptuneEvo.Core
{
    internal static class MayorTreasury
    {
        private const string Prefix="MayorTreasuryDraft:";
        private static readonly nLog Log=new nLog("MayorTreasury");
        private static readonly MayorTreasuryIntentStore Drafts=new MayorTreasuryIntentStore();
        internal static void RestorePending(IEnumerable<MayorTreasuryReceipt> receipts)
        {
            var pending=receipts.Where(x=>!x.Published).ToArray();
            if(pending.Length==0)return;
            Bank.FreezeRenameBanks(pending.Select(r=>r.BankId));
            var city=Fractions.Manager.GetFractionData(MayorTreasuryStore.City);
            using var treasury=city?.Treasury.TryAcquire();
            if(treasury==null)throw new InvalidOperationException("Pending mayor treasury receipt requires startup reconciliation.");
            treasury.Freeze();
            Log.Write($"Pending mayor treasury receipts: {pending.Length}. Bank/CITY frozen for reconciliation.",nLog.Type.Error);
        }
        internal static bool CanOpen(ExtPlayer player)
        {
            lock(Fractions.Manager.MembershipGate)
                return GovernmentFuel.CaptureAuthority(player,true,out _,out _)!=null;
        }
        private static void Error(ExtPlayer p)=>Notify.Send(p,NotifyType.Error,NotifyPosition.BottomCenter,
            "Операция с казной не выполнена. Откройте меню заново и проверьте полномочия, лимит и баланс.",4000);
        // No location or duty restriction was present in the leader's radial
        // menu; do not add a new NPC or force a different workflow.
        private static MayorTreasurySnapshot Capture(ExtPlayer p,MayorTreasuryDirection direction,int treasuryValue,out FractionMemberData member,out FractionData city,out Bank.Data bank)
        {
            bank=null;
            var auth=GovernmentFuel.CaptureAuthority(p,true,out member,out city);
            if(auth==null||p.Health<=0||!Monitor.IsEntered(Bank.BalanceLock))return null;
            var c=p.GetCharacterData();var session=p.GetSessionData();
            if(session.ItemsTrade!=null||session.TradePropertyData!=null||session.SellItemData?.Seller!=null||session.SellItemData?.Buyer!=null||
                !Bank.RenameBanksAvailable(new[]{c.Bank})||!Bank.Accounts.TryGetValue(c.Bank,out bank)||bank==null||bank.Type!=1||bank.Holder!=auth.Name||
                bank.Balance<0||bank.Balance>int.MaxValue)return null;
            var q=new MayorTreasurySnapshot{Authority=auth,Direction=direction,BankId=c.Bank,BankBefore=(int)bank.Balance,CityCurrent=treasuryValue,TakeLimit=Cityhall.canGetMoney};
            return MayorTreasuryStore.Valid(q)?q:null;
        }
        internal static void StartDraft(ExtPlayer player,MayorTreasuryDirection direction)
        {
            try
            {
                lock(Fractions.Manager.MembershipGate)
                {
                    var city=Fractions.Manager.GetFractionData(MayorTreasuryStore.City);
                    if(city==null||!Monitor.TryEnter(Bank.BalanceLock)){Error(player);return;}
                    try
                    {
                        using var treasury=city.Treasury.TryAcquire();
                        if(treasury==null){Error(player);return;}
                        var q=Capture(player,direction,treasury.Current,out var member,out var actualCity,out var bank);
                        if(q==null||!ReferenceEquals(city,actualCity)){Error(player);return;}
                        var draft=Drafts.Issue(q,player,player.GetAccountData(),player.GetCharacterData(),player.GetSessionData(),member,actualCity,bank,DateTime.UtcNow);
                        if(draft==null){Error(player);return;}
                        Trigger.ClientEvent(player,"openInput",direction==MayorTreasuryDirection.Take?"Получить деньги из казны":"Положить деньги в казну",
                            "Количество",6,Prefix+draft.Token.ToString("N"));
                    }
                    finally{Monitor.Exit(Bank.BalanceLock);}
                }
            }
            catch(Exception e){Log.Write($"Mayor treasury draft: {e.GetType().Name}");Error(player);}
        }
        internal static void DraftInput(ExtPlayer player,string callback,string text)
        {
            try
            {
                var a=player.GetAccountData();var c=player.GetCharacterData();var session=player.GetSessionData();
                if(a==null||c==null||session==null||callback.Length!=Prefix.Length+32||!Guid.TryParseExact(callback.Substring(Prefix.Length),"N",out var token))return;
                var draft=Drafts.Take(c.UUID,token,player,a,c,session,DateTime.UtcNow);
                if(draft==null)return;
                if(!int.TryParse((text??"").Replace(".",""),out int amount)||amount<=0){Error(player);return;}
                var quoted=draft.Quote;
                if(!MayorTreasuryStore.TryTransfer(quoted.Direction,amount,quoted.TakeLimit,quoted.BankBefore,quoted.CityCurrent,out int bankAfter,out int cityAfter))
                {Error(player);return;}
                MayorTreasuryReceipt completed=null;Bank.Data completedBank=null;
                lock(Fractions.Manager.MembershipGate)
                {
                    var city=Fractions.Manager.GetFractionData(MayorTreasuryStore.City);
                    if(city==null||!Character.Load.Events.CharacterRequests.TryEnter(c.UUID)){Error(player);return;}
                    try
                    {
                        lock(a)lock(c)
                        {
                            // Existing legacy writers may hold treasury and
                            // then enter bank. Neither nested gate waits here.
                            if(!Monitor.TryEnter(Bank.BalanceLock)){Error(player);return;}
                            try
                            {
                                using var treasury=city.Treasury.TryAcquire();
                                if(treasury==null){Error(player);return;}
                                var q=Capture(player,quoted.Direction,treasury.Current,out var member,out var actualCity,out var bank);
                                bool Current()
                                {
                                    var now=Capture(player,quoted.Direction,treasury.Current,out var m,out var f,out var b);
                                    return ReferenceEquals(player.GetAccountData(),a)&&ReferenceEquals(player.GetCharacterData(),c)&&ReferenceEquals(player.GetSessionData(),session)&&
                                        ReferenceEquals(city,actualCity)&&ReferenceEquals(city,f)&&ReferenceEquals(bank,b)&&ReferenceEquals(member,m)&&
                                        draft.Matches(now,player,a,c,session,m,f,b,DateTime.UtcNow);
                                }
                                if(q==null||!Current()){Error(player);return;}
                                int baseline=treasury.Persisted,live=treasury.Current;
                                long delta=quoted.Direction==MayorTreasuryDirection.Take?(long)amount:-(long)amount;
                                if(!treasury.CanAdjust(-delta)){Error(player);return;}
                                void Freeze()
                                {
                                    treasury.Freeze();Bank.FreezeRenameBanks(new[]{q.BankId});
                                    if(ReferenceEquals(player.GetSessionData(),session))session.BalanceWritesOpen=false;
                                    Log.Write($"Mayor treasury requires reconciliation (bank {q.BankId}).",nLog.Type.Error);
                                }
                                bool started=false;
                                try
                                {
                                    using var db=new ServerBD("MainDB");
                                    // Prior bank credits/debits were already
                                    // authorized. Flush their exact row first.
                                    started=true;
                                    if(MayorTreasuryStore.HasPending(db)){Freeze();Error(player);return;}
                                    if(!Bank.PrepareMayorBalance(db,bank,c.UUID,q.Authority.Name,q.BankBefore,delta,out bool reloadBank))
                                    {
                                        if(reloadBank)Bank.FreezeRenameBanks(new[]{q.BankId});
                                        Error(player);return;
                                    }
                                    if(!Current()){Error(player);return;}
                                    var status=MayorTreasuryStore.Settle(db,q,token,amount,baseline,DateTime.UtcNow,out var receipt);
                                    if(status!=MayorTreasuryStatus.Applied)
                                    {if(status==MayorTreasuryStatus.ReloadRequired)Freeze();Error(player);return;}
                                    if(receipt==null||receipt.Operation!=token.ToString("N")||receipt.Actor!=q.Authority.Uuid||receipt.Holder!=q.Authority.Name||
                                        receipt.BankId!=q.BankId||receipt.Direction!=(int)q.Direction||receipt.Amount!=amount||receipt.TakeLimit!=q.TakeLimit||
                                        receipt.BankBefore!=q.BankBefore||receipt.CityPersistedBefore!=baseline||receipt.CityBefore!=live||receipt.BankAfter!=bankAfter||receipt.CityAfter!=cityAfter||!Current()||
                                        !Bank.PublishMayorBalance(bank,q.Authority.Name,q.BankBefore,bankAfter)||!treasury.PublishCommitted(baseline,live,cityAfter)||
                                        bank.Balance!=bankAfter||treasury.Current!=cityAfter||treasury.Persisted!=cityAfter||!MayorTreasuryStore.MarkPublished(db,receipt))
                                        throw new InvalidOperationException("Mayor treasury cache acknowledgement failed.");
                                    completed=receipt;completedBank=bank;
                                }
                                catch(Exception e){if(started)Freeze();Log.Write($"Mayor treasury transfer: {e.GetType().Name}",nLog.Type.Error);Error(player);return;}
                            }
                            finally{Monitor.Exit(Bank.BalanceLock);}
                        }
                    }
                    finally{Character.Load.Events.CharacterRequests.Exit(c.UUID);}
                }
                if(completed!=null)
                {
                    // Optional effects cannot turn a confirmed transfer into
                    // an uncertain one.
                    try
                    {
                        long delta=completed.Direction==(int)MayorTreasuryDirection.Take?(long)completed.Amount:-(long)completed.Amount;
                        Bank.NotifyMayorBalance(completedBank,completed.Holder,delta);
                        if(delta>0)GameLog.Money("frac(6)",$"bank({completed.BankId})",completed.Amount,"treasureTake");
                        else GameLog.Money($"bank({completed.BankId})","frac(6)",completed.Amount,"treasurePut");
                    }
                    catch(Exception e){Log.Write($"Mayor treasury post-commit effect: {e.GetType().Name}");}
                }
            }
            catch(Exception e){Log.Write($"Mayor treasury input: {e.GetType().Name}",nLog.Type.Error);Error(player);}
        }
    }
}
