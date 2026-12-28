using System;
using System.Collections.Generic;
using System.Linq;
using NeptuneEvo.Accounts;
using NeptuneEvo.Character;
using NeptuneEvo.Database;
using NeptuneEvo.Fractions.Models;
using NeptuneEvo.Fractions.Player;
using NeptuneEvo.Handles;
using NeptuneEvo.MoneySystem;
using NeptuneEvo.Players;
using NeptuneEvo.Table.Models;
using NeptuneEvo.Table.Tasks.Models;
using NeptuneEvo.Table.Tasks.Player;
using Newtonsoft.Json;
using Redage.SDK;
using Localization;

namespace NeptuneEvo.Core
{
    internal static class TicketPayment
    {
        private static readonly TicketPaymentIntentStore Intents=new TicketPaymentIntentStore();
        private static readonly nLog Log=new nLog("TicketPayment");
        private static readonly object DraftGate=new object();
        private static readonly Dictionary<int,Draft> Drafts=new Dictionary<int,Draft>();
        private sealed class Draft
        {
            public Guid Token=Guid.NewGuid();public ExtPlayer Officer,Payer;public int Amount;public DateTime Expires;
            public object OA,OC,OS,PA,PC,PS;
            public bool Current()=>ReferenceEquals(Officer.GetAccountData(),OA)&&ReferenceEquals(Officer.GetCharacterData(),OC)&&ReferenceEquals(Officer.GetSessionData(),OS)&&
                ReferenceEquals(Payer.GetAccountData(),PA)&&ReferenceEquals(Payer.GetCharacterData(),PC)&&ReferenceEquals(Payer.GetSessionData(),PS);
        }
        private static void Error(ExtPlayer p)=>Notify.Send(p,NotifyType.Error,NotifyPosition.BottomCenter,"Штраф не оформлен: проверьте полномочия, расстояние, сумму и доступность средств.",4000);
        private static bool Actor(ExtPlayer p,bool officer)
        {
            if(p==null)return false;
            var a=p.GetAccountData();var c=p.GetCharacterData();var s=p.GetSessionData();
            return a!=null&&c!=null&&s!=null&&c.IsSpawned&&c.IsAlive&&!s.DeathData.IsDying&&!s.DeathData.InDeath&&(!officer||!s.CuffedData.Cuffed)&&!s.CreatorData.Inside&&
                s.IsConnect&&s.BalanceWritesOpen&&a.Chars.Contains(c.UUID)&&ReferenceEquals(Main.GetPlayerByUUID(c.UUID),p)&&Main.PlayerUUIDs.TryGetValue(p.Name,out int uuid)&&uuid==c.UUID&&p.Name==s.Name&&c.DemorganTime<=0&&
                !a.PurchaseStateUncertain&&!c.PurchaseProgressUncertain&&!Players.Disconnect.Repository.SavingAccounts.IsActive(a.Login.ToLowerInvariant())&&!Admin.IsServerStoping&&
                s.ItemsTrade==null&&s.TradePropertyData==null;
        }
        private static bool Available(ExtPlayer officer,ExtPlayer payer,FractionMemberData member,FractionData faction)
        {
            if(officer==null||payer==null||ReferenceEquals(officer,payer)||!Actor(officer,true)||!Actor(payer,false)||payer.Dimension!=officer.Dimension||!(officer.Position.DistanceTo(payer.Position)<=2))return false;
            var oc=officer.GetCharacterData();var pc=payer.GetCharacterData();var os=officer.GetSessionData();
            if(oc.UUID==pc.UUID||string.Equals(officer.GetAccountData().Login,payer.GetAccountData().Login,StringComparison.OrdinalIgnoreCase)||member==null||faction==null||
                !ReferenceEquals(officer.GetFractionMemberData(),member)||!ReferenceEquals(officer.GetFractionData(),faction)||member.Id!=faction.Id||member.UUID!=oc.UUID||member.Name!=officer.Name||
                Fractions.Manager.IsMembershipBlocked(oc.UUID)||!ReferenceEquals(Fractions.Manager.GetFractionMemberData(oc.UUID,member.Id),member)||Fractions.Manager.MembershipsFor(oc.UUID,officer.Name).Length!=1||
                PaidLicenseStore.IsGov(member.Id)&&!os.WorkData.OnDuty||member.Id==TicketPaymentStore.City&&!SafeZones.IsSafeZone(os.InsideSafeZone,SafeZones.ZoneName.Court)||
                faction.DefaultAccess.Contains(RankToAccess.Ticket)!=TicketPaymentStore.DefaultLeaderGrant(member.Id)||!officer.IsFractionAccess(RankToAccess.Ticket,false))return false;
            return true;
        }
        private static TicketPaymentSnapshot Quote(ExtPlayer officer,ExtPlayer payer,FractionMemberData member,FractionData faction,int amount,string reason)=>
            new TicketPaymentSnapshot{Payer=payer.GetCharacterData().UUID,Officer=officer.GetCharacterData().UUID,PayerName=payer.Name,OfficerName=officer.Name,
                PayerLogin=payer.GetAccountData().Login,OfficerLogin=officer.GetAccountData().Login,FractionId=member.Id,Rank=member.Rank,DepartmentId=member.DepartmentId,DepartmentRank=member.DepartmentRank,
                Access=JsonConvert.SerializeObject(member.Access),Lock=JsonConvert.SerializeObject(member.Lock),RankAccess=JsonConvert.SerializeObject(faction.Ranks.ToDictionary(p=>p.Key,p=>p.Value.Access)),
                Departments=JsonConvert.SerializeObject(faction.Departments),Joined=member.Date,OnDuty=officer.GetSessionData().WorkData.OnDuty,
                Court=member.Id==TicketPaymentStore.City&&SafeZones.IsSafeZone(officer.GetSessionData().InsideSafeZone,SafeZones.ZoneName.Court),Amount=amount,Limit=Main.TicketLimit,Reason=reason};
        internal static void StartDraft(ExtPlayer officer,ExtPlayer payer)
        {
            try
            {
                lock(Fractions.Manager.MembershipGate)
                {
                    if(!Available(officer,payer,officer.GetFractionMemberData(),officer.GetFractionData())){Error(officer);return;}
                    var d=new Draft{Officer=officer,Payer=payer,OA=officer.GetAccountData(),OC=officer.GetCharacterData(),OS=officer.GetSessionData(),
                        PA=payer.GetAccountData(),PC=payer.GetCharacterData(),PS=payer.GetSessionData(),Expires=DateTime.UtcNow.AddMinutes(2)};
                    lock(DraftGate)
                    {
                        foreach(var k in Drafts.Where(x=>x.Value.Expires<=DateTime.UtcNow).Select(x=>x.Key).ToList())Drafts.Remove(k);
                        Drafts[officer.GetCharacterData().UUID]=d;
                    }
                    Trigger.ClientEvent(officer,"openInput",LangFunc.GetText(LangType.Ru,DataName.SendTicket),LangFunc.GetText(LangType.Ru,DataName.Sum0to1000),4,"TicketDraft:"+d.Token.ToString("N")+":amount");
                }
            }
            catch(Exception e){Debugs.Repository.Exception(e);Error(officer);}
        }
        internal static void DraftInput(ExtPlayer officer,string callback,string text)
        {
            try
            {
                var parts=callback.Split(':');var c=officer.GetCharacterData();
                if(parts.Length!=3||c==null||!Guid.TryParseExact(parts[1],"N",out var token))return;
                Draft d;bool submit=false;
                lock(Fractions.Manager.MembershipGate)
                lock(DraftGate)
                {
                    if(!Drafts.TryGetValue(c.UUID,out d)||d.Token!=token||!ReferenceEquals(d.Officer,officer))return;
                    if(DateTime.UtcNow>=d.Expires||!d.Current()||!Available(officer,d.Payer,officer.GetFractionMemberData(),officer.GetFractionData()))
                    {Drafts.Remove(c.UUID);Error(officer);return;}
                    if(parts[2]=="amount")
                    {
                        if(d.Amount!=0)return;
                        if(!int.TryParse((text??"").Replace(".",""),out int amount)||amount<=0||amount>Main.TicketLimit){Drafts.Remove(c.UUID);Error(officer);return;}
                        d.Amount=amount;
                        Trigger.ClientEvent(officer,"openInput","Выписать штраф (причина)","Причина",50,"TicketDraft:"+d.Token.ToString("N")+":reason");return;
                    }
                    if(parts[2]=="reason"&&d.Amount>0){Drafts.Remove(c.UUID);submit=true;}
                }
                if(submit)Offer(officer,d.Payer,d.Amount,text,d.Current);
            }
            catch(Exception e){Debugs.Repository.Exception(e);Error(officer);}
        }
        internal static void Offer(ExtPlayer officer,ExtPlayer payer,int amount,string reason,Func<bool> sourceCurrent=null)
        {
            try
            {
                lock(Fractions.Manager.MembershipGate)
                {
                    var member=officer.GetFractionMemberData();var faction=officer.GetFractionData();
                    if((sourceCurrent!=null&&!sourceCurrent())||!Available(officer,payer,member,faction)){Error(officer);return;}
                    var q=Quote(officer,payer,member,faction,amount,reason?.Trim());
                    var pc=payer.GetCharacterData();
                    if(!TicketPaymentStore.Valid(q)||pc.Money<amount&&Bank.GetBalance(pc.Bank)<amount){Error(officer);return;}
                    var intent=Intents.Issue(q,officer.GetAccountData(),officer.GetCharacterData(),officer.GetSessionData(),payer.GetAccountData(),pc,payer.GetSessionData(),member,faction,DateTime.UtcNow);
                    if(intent==null){Error(officer);return;}
                    Trigger.ClientEvent(payer,"openDialog","TicketPayment:"+intent.Token.ToString("N"),$"{officer.Name} выписал Вам штраф в размере {MoneySystem.Wallet.Format(amount)}$ за {q.Reason}. Сначала наличные, при недостатке — банк. Оплатить?");
                    Notify.Send(officer,NotifyType.Info,NotifyPosition.BottomCenter,"Штраф предложен игроку для подтверждения.",3000);
                }
            }
            catch(Exception e){Debugs.Repository.Exception(e);Error(officer);}
        }
        internal static void Confirm(ExtPlayer payer,Guid token,bool yes)
        {
            try
            {
                var pa=payer.GetAccountData();var pc=payer.GetCharacterData();var ps=payer.GetSessionData();
                if(pa==null||pc==null||ps==null)return;
                var intent=Intents.Take(pc.UUID,token,pa,pc,ps,DateTime.UtcNow);if(intent==null)return;
                ExtPlayer completedOfficer=null;object completedOfficeSession=null,completedOfficeCharacter=null;TicketPaymentReceipt completedReceipt=null;
                lock(Fractions.Manager.MembershipGate)
                {
                    var officer=Main.GetPlayerByUUID(intent.Officer);if(officer==null)return;
                    var oa=officer.GetAccountData();var oc=officer.GetCharacterData();var os=officer.GetSessionData();var member=officer.GetFractionMemberData();var faction=officer.GetFractionData();
                    bool Current()=>Available(officer,payer,member,faction)&&intent.Matches(Quote(officer,payer,member,faction,intent.Amount,intent.Reason),oa,oc,os,pa,pc,ps,member,faction,DateTime.UtcNow);
                    if(!Current()){Error(payer);return;}
                    if(!yes)
                    {
                        EventSys.SendCoolMsg(payer,"Штраф","Отказ!",$"Вы отказались платить штраф {intent.Amount}$ за {intent.Reason}","",7000);
                        EventSys.SendCoolMsg(officer,"Штраф","Отказ!",$"{payer.Name} отказался платить штраф {intent.Amount}$ за {intent.Reason}","",7000);return;
                    }
                    int first=Math.Min(pc.UUID,oc.UUID),second=Math.Max(pc.UUID,oc.UUID);
                    if(!Character.Load.Events.CharacterRequests.TryEnter(first)){Error(payer);return;}
                    try
                    {
                        if(!Character.Load.Events.CharacterRequests.TryEnter(second)){Error(payer);return;}
                        try
                        {
                            lock(string.CompareOrdinal(pa.Login,oa.Login)<0?pa:oa)
                            lock(string.CompareOrdinal(pa.Login,oa.Login)<0?oa:pa)
                            lock(pc.UUID<oc.UUID?pc:oc)
                            lock(pc.UUID<oc.UUID?oc:pc)
                            lock(Bank.BalanceLock)
                            {
                                var city=Fractions.Manager.GetFractionData(TicketPaymentStore.City);
                                using var treasury=city?.Treasury.TryAcquire(); // Never wait behind a treasury-first writer.
                                if(treasury==null||!Current()){Error(payer);return;}
                                var q=Quote(officer,payer,member,faction,intent.Amount,intent.Reason);
                                var status=NeptuneEvo.Database.Models.Money.CommitTicketPayment(officer,payer,q,token,treasury,
                                    ()=>ReferenceEquals(city,Fractions.Manager.GetFractionData(TicketPaymentStore.City))&&Current(),out var receipt);
                                if(status!=TicketPaymentStatus.Applied){Error(payer);return;}
                                completedOfficer=officer;completedOfficeSession=os;completedOfficeCharacter=oc;completedReceipt=receipt;
                            }
                        }
                        finally{Character.Load.Events.CharacterRequests.Exit(second);}
                    }
                    finally{Character.Load.Events.CharacterRequests.Exit(first);}
                }
                if(completedReceipt!=null&&ReferenceEquals(payer.GetSessionData(),ps)&&ReferenceEquals(payer.GetCharacterData(),pc)&&
                    ReferenceEquals(completedOfficer.GetSessionData(),completedOfficeSession)&&ReferenceEquals(completedOfficer.GetCharacterData(),completedOfficeCharacter))
                    try{Publish(completedOfficer,payer,completedReceipt);}catch(Exception e){Log.Write($"Ticket effect: {e.GetType().Name}");}
            }
            catch(Exception e){Debugs.Repository.Exception(e);Error(payer);}
        }
        private static void Publish(ExtPlayer officer,ExtPlayer payer,TicketPaymentReceipt r)
        {
            if(r.FromBank)Trigger.ClientEvent(payer,"client.charStore.BankMoney",r.BankAfter);
            else Trigger.ClientEvent(payer,"client.charStore.Money",r.PayerAfter);
            Trigger.ClientEvent(officer,"client.charStore.Money",r.OfficerAfter);
            string paid=r.FromBank?"с банковского счёта":"наличными";
            EventSys.SendCoolMsg(payer,"Штраф","Успешная оплата",$"Вы оплатили штраф {r.Amount}$ за {r.Reason} {paid}","",7000);
            EventSys.SendCoolMsg(officer,"Штраф","Успешная оплата",$"{payer.Name} оплатил штраф {r.Amount}$ за {r.Reason}","",7000);
            Commands.RPChat("sme",officer," выписал штраф для {name}",payer);
            Fractions.Manager.sendFractionMessage((int)Fractions.Models.Fractions.POLICE,"!{#FF8C00}[F] "+$"{officer.Name} оштрафовал {payer.Name} на {r.Amount}$. Причина: {r.Reason}",true);
            Fractions.Manager.sendFractionMessage((int)Fractions.Models.Fractions.SHERIFF,"!{#FF8C00}[F] "+$"{officer.Name} оштрафовал {payer.Name} на {r.Amount}$. Причина: {r.Reason}",true);
            GameLog.Ticket(r.Officer,r.Payer,r.Amount,r.Reason,officer.Name,payer.Name);
            Fractions.Table.Logs.Repository.AddLogs(officer,FractionLogsType.Ticket,$"Оплачен штраф {payer.Name} ({r.Payer})");
            officer.AddTableScore(TableTaskId.Item9);
        }
    }
}
