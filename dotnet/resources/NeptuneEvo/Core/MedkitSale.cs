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
    internal static class MedkitSale
    {
        private static readonly MedkitSaleIntentStore Intents=new MedkitSaleIntentStore();
        private static readonly nLog Log=new nLog("MedkitSale");
        private static readonly object DraftGate=new object();
        private static readonly Dictionary<int,Draft> Drafts=new Dictionary<int,Draft>();
        private sealed class Draft
        {
            public Guid Token=Guid.NewGuid();public ExtPlayer Medic,Buyer;public DateTime Expires;
            public object OA,OC,OS,PA,PC,PS;
            public bool Current()=>ReferenceEquals(Medic.GetAccountData(),OA)&&ReferenceEquals(Medic.GetCharacterData(),OC)&&ReferenceEquals(Medic.GetSessionData(),OS)&&
                ReferenceEquals(Buyer.GetAccountData(),PA)&&ReferenceEquals(Buyer.GetCharacterData(),PC)&&ReferenceEquals(Buyer.GetSessionData(),PS);
        }
        private static void Error(ExtPlayer p)=>Notify.Send(p,NotifyType.Error,NotifyPosition.BottomCenter,"Продажа аптечки не выполнена: проверьте полномочия, расстояние, инвентарь и наличные.",4000);
        private static bool Actor(ExtPlayer p)
        {
            if(p==null)return false;
            var a=p.GetAccountData();var c=p.GetCharacterData();var s=p.GetSessionData();
            return a!=null&&c!=null&&s!=null&&c.IsSpawned&&c.IsAlive&&!s.DeathData.IsDying&&!s.DeathData.InDeath&&!s.CuffedData.Cuffed&&!s.CreatorData.Inside&&
                s.IsConnect&&s.BalanceWritesOpen&&a.Chars.Contains(c.UUID)&&ReferenceEquals(Main.GetPlayerByUUID(c.UUID),p)&&Main.PlayerUUIDs.TryGetValue(p.Name,out int uuid)&&uuid==c.UUID&&p.Name==s.Name&&c.DemorganTime<=0&&
                !a.PurchaseStateUncertain&&!c.PurchaseProgressUncertain&&!Players.Disconnect.Repository.SavingAccounts.IsActive(a.Login.ToLowerInvariant())&&!Admin.IsServerStoping&&
                s.ItemsTrade==null&&s.TradePropertyData==null&&s.SellItemData?.Seller==null&&s.SellItemData?.Buyer==null;
        }
        private static bool Available(ExtPlayer medic,ExtPlayer buyer,FractionMemberData member,FractionData faction)
        {
            if(medic==null||buyer==null||ReferenceEquals(medic,buyer)||!Actor(medic)||!Actor(buyer)||buyer.Dimension!=medic.Dimension||!(medic.Position.DistanceTo(buyer.Position)<=2))return false;
            var oc=medic.GetCharacterData();var pc=buyer.GetCharacterData();var os=medic.GetSessionData();
            if(oc.UUID==pc.UUID||string.Equals(medic.GetAccountData().Login,buyer.GetAccountData().Login,StringComparison.OrdinalIgnoreCase)||member==null||faction==null||
                !ReferenceEquals(medic.GetFractionMemberData(),member)||!ReferenceEquals(medic.GetFractionData(),faction)||member.Id!=faction.Id||member.UUID!=oc.UUID||member.Name!=medic.Name||
                Fractions.Manager.IsMembershipBlocked(oc.UUID)||!ReferenceEquals(Fractions.Manager.GetFractionMemberData(oc.UUID,member.Id),member)||Fractions.Manager.MembershipsFor(oc.UUID,medic.Name).Length!=1||
                !os.WorkData.OnDuty||
                faction.DefaultAccess.Contains(RankToAccess.Medkit)!=MedkitSaleStore.DefaultLeaderGrant(member.Id)||!medic.IsFractionAccess(RankToAccess.Medkit,false))return false;
            return true;
        }
        private static MedkitSaleSnapshot Quote(ExtPlayer medic,ExtPlayer buyer,FractionMemberData member,FractionData faction,int amount,global::Database.ItemsData source)=>
            new MedkitSaleSnapshot{Buyer=buyer.GetCharacterData().UUID,Medic=medic.GetCharacterData().UUID,BuyerName=buyer.Name,MedicName=medic.Name,
                BuyerLogin=buyer.GetAccountData().Login,MedicLogin=medic.GetAccountData().Login,FractionId=member.Id,Rank=member.Rank,DepartmentId=member.DepartmentId,DepartmentRank=member.DepartmentRank,
                Access=JsonConvert.SerializeObject(member.Access),Lock=JsonConvert.SerializeObject(member.Lock),RankAccess=JsonConvert.SerializeObject(faction.Ranks.ToDictionary(p=>p.Key,p=>p.Value.Access)),
                Departments=JsonConvert.SerializeObject(faction.Departments),Joined=member.Date,OnDuty=medic.GetSessionData().WorkData.OnDuty,
                Amount=amount,Source=source};
        internal static void StartDraft(ExtPlayer medic,ExtPlayer buyer)
        {
            try
            {
                lock(Chars.Repository.InventoryDragGate)
                lock(Fractions.Manager.MembershipGate)
                {
                    if(!Available(medic,buyer,medic.GetFractionMemberData(),medic.GetFractionData())){Error(medic);return;}
                    var d=new Draft{Medic=medic,Buyer=buyer,OA=medic.GetAccountData(),OC=medic.GetCharacterData(),OS=medic.GetSessionData(),
                        PA=buyer.GetAccountData(),PC=buyer.GetCharacterData(),PS=buyer.GetSessionData(),Expires=DateTime.UtcNow.AddMinutes(2)};
                    lock(DraftGate)
                    {
                        foreach(var k in Drafts.Where(x=>x.Value.Expires<=DateTime.UtcNow).Select(x=>x.Key).ToList())Drafts.Remove(k);
                        Drafts[medic.GetCharacterData().UUID]=d;
                    }
                    Trigger.ClientEvent(medic,"openInput","Продать аптечку","Цена (500–1500 $)",4,"MedkitDraft:"+d.Token.ToString("N"));
                }
            }
            catch(Exception e){Debugs.Repository.Exception(e);Error(medic);}
        }
        internal static void DraftInput(ExtPlayer medic,string callback,string text)
        {
            try
            {
                var parts=callback.Split(':');var c=medic.GetCharacterData();
                if(parts.Length!=2||c==null||!Guid.TryParseExact(parts[1],"N",out var token))return;
                Draft d;
                lock(Chars.Repository.InventoryDragGate)
                lock(Fractions.Manager.MembershipGate)
                lock(DraftGate)
                {
                    if(!Drafts.TryGetValue(c.UUID,out d)||d.Token!=token||!ReferenceEquals(d.Medic,medic))return;
                    Drafts.Remove(c.UUID);
                    if(DateTime.UtcNow>=d.Expires||!d.Current()||!Available(medic,d.Buyer,medic.GetFractionMemberData(),medic.GetFractionData()))
                    {Error(medic);return;}
                }
                if(!int.TryParse((text??"").Replace(".",""),out int amount)){Error(medic);return;}
                Offer(medic,d.Buyer,amount,d.Current);
            }
            catch(Exception e){Debugs.Repository.Exception(e);Error(medic);}
        }
        internal static void Offer(ExtPlayer medic,ExtPlayer buyer,int amount,Func<bool> sourceCurrent=null)
        {
            try
            {
                lock(Chars.Repository.InventoryDragGate)
                lock(Fractions.Manager.MembershipGate)
                {
                    var member=medic.GetFractionMemberData();var faction=medic.GetFractionData();
                    if((sourceCurrent!=null&&!sourceCurrent())||!Available(medic,buyer,member,faction)){Error(medic);return;}
                    var q=Quote(medic,buyer,member,faction,amount,Chars.Repository.CaptureMedkit(medic));
                    var pc=buyer.GetCharacterData();
                    if(!MedkitSaleStore.Valid(q)||pc.Money<amount){Error(medic);return;}
                    var intent=Intents.Issue(q,medic.GetAccountData(),medic.GetCharacterData(),medic.GetSessionData(),buyer.GetAccountData(),pc,buyer.GetSessionData(),member,faction,DateTime.UtcNow);
                    if(intent==null){Error(medic);return;}
                    Trigger.ClientEvent(buyer,"openDialog","MedkitSale:"+intent.Token.ToString("N"),$"Медик {medic.Name} предлагает купить аптечку за {MoneySystem.Wallet.Format(amount)}$. Купить?");
                    Notify.Send(medic,NotifyType.Info,NotifyPosition.BottomCenter,"Предложение о продаже аптечки отправлено.",3000);
                }
            }
            catch(Exception e){Debugs.Repository.Exception(e);Error(medic);}
        }
        internal static void Confirm(ExtPlayer buyer,Guid token,bool yes)
        {
            try
            {
                var pa=buyer.GetAccountData();var pc=buyer.GetCharacterData();var ps=buyer.GetSessionData();
                if(pa==null||pc==null||ps==null)return;
                var intent=Intents.Take(pc.UUID,token,pa,pc,ps,DateTime.UtcNow);if(intent==null)return;
                ExtPlayer completedMedic=null;object completedOfficeSession=null,completedOfficeCharacter=null;MedkitSaleReceipt completedReceipt=null;
                lock(Chars.Repository.InventoryDragGate)
                lock(Fractions.Manager.MembershipGate)
                {
                    var medic=Main.GetPlayerByUUID(intent.Medic);if(medic==null)return;
                    var oa=medic.GetAccountData();var oc=medic.GetCharacterData();var os=medic.GetSessionData();var member=medic.GetFractionMemberData();var faction=medic.GetFractionData();
                    bool Current()=>Available(medic,buyer,member,faction)&&intent.Matches(Quote(medic,buyer,member,faction,intent.Amount,Chars.Repository.CaptureMedkit(medic,intent.Source.SlotId.Value)),oa,oc,os,pa,pc,ps,member,faction,DateTime.UtcNow);
                    if(!Current()){Error(buyer);return;}
                    if(!yes)
                    {
                        Notify.Send(buyer,NotifyType.Info,NotifyPosition.BottomCenter,"Вы отказались от покупки аптечки.",3000);
                        Notify.Send(medic,NotifyType.Info,NotifyPosition.BottomCenter,"Игрок отказался от покупки аптечки.",3000);return;
                    }
                    int first=Math.Min(pc.UUID,oc.UUID),second=Math.Max(pc.UUID,oc.UUID);
                    if(!Character.Load.Events.CharacterRequests.TryEnter(first)){Error(buyer);return;}
                    try
                    {
                        if(!Character.Load.Events.CharacterRequests.TryEnter(second)){Error(buyer);return;}
                        try
                        {
                            lock(string.CompareOrdinal(pa.Login,oa.Login)<0?pa:oa)
                            lock(string.CompareOrdinal(pa.Login,oa.Login)<0?oa:pa)
                            lock(pc.UUID<oc.UUID?pc:oc)
                            lock(pc.UUID<oc.UUID?oc:pc)
                            lock(Chars.WarehouseCache.Gate("char_"+pc.UUID))
                            {
                                var city=Fractions.Manager.GetFractionData(MedkitSaleStore.City);
                                using var treasury=city?.Treasury.TryAcquire(); // Never wait behind a treasury-first writer.
                                if(treasury==null||!Current()){Error(buyer);return;}
                                var q=Quote(medic,buyer,member,faction,intent.Amount,intent.Source);
                                var status=Chars.Repository.CommitMedkitSale(medic,buyer,q,token,treasury,
                                    ()=>ReferenceEquals(city,Fractions.Manager.GetFractionData(MedkitSaleStore.City))&&Current(),out var receipt);
                                if(status!=MedkitSaleStatus.Applied){Error(buyer);return;}
                                completedMedic=medic;completedOfficeSession=os;completedOfficeCharacter=oc;completedReceipt=receipt;
                            }
                        }
                        finally{Character.Load.Events.CharacterRequests.Exit(second);}
                    }
                    finally{Character.Load.Events.CharacterRequests.Exit(first);}
                }
                if(completedReceipt!=null&&ReferenceEquals(buyer.GetSessionData(),ps)&&ReferenceEquals(buyer.GetCharacterData(),pc)&&
                    ReferenceEquals(completedMedic.GetSessionData(),completedOfficeSession)&&ReferenceEquals(completedMedic.GetCharacterData(),completedOfficeCharacter))
                    try{Publish(completedMedic,buyer,completedReceipt);}catch(Exception e){Log.Write($"Medkit effect: {e.GetType().Name}");}
            }
            catch(Exception e){Debugs.Repository.Exception(e);Error(buyer);}
        }
        private static void Publish(ExtPlayer medic,ExtPlayer buyer,MedkitSaleReceipt r)
        {
            Trigger.ClientEvent(buyer,"client.charStore.Money",r.BuyerAfter);
            Trigger.ClientEvent(medic,"client.charStore.Money",r.MedicAfter);
            Notify.Send(buyer,NotifyType.Success,NotifyPosition.BottomCenter,LangFunc.GetText(LangType.Ru,DataName.YouBuyApteka),3000);
            Notify.Send(medic,NotifyType.Info,NotifyPosition.BottomCenter,LangFunc.GetText(LangType.Ru,DataName.YouSellApteka,buyer.Value),3000);
        }
    }
}
