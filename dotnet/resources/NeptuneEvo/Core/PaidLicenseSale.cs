using System;
using System.Collections.Generic;
using System.Linq;
using NeptuneEvo.Accounts;
using NeptuneEvo.Character;
using NeptuneEvo.Chars;
using NeptuneEvo.Database;
using NeptuneEvo.Fractions.Models;
using NeptuneEvo.Fractions.Player;
using NeptuneEvo.Handles;
using NeptuneEvo.Players;
using NeptuneEvo.Table.Tasks.Models;
using NeptuneEvo.Table.Tasks.Player;
using NeptuneEvo.Table.Models;
using Newtonsoft.Json;
using Redage.SDK;
using Localization;

namespace NeptuneEvo.Core
{
    internal static class PaidLicenseSale
    {
        private static readonly PaidLicenseIntentStore Intents=new PaidLicenseIntentStore();
        private static readonly nLog Log=new nLog("PaidLicenseSale");
        private static void Error(ExtPlayer player)=>Notify.Send(player,NotifyType.Error,NotifyPosition.BottomCenter,
            "Лицензия не оформлена: проверьте полномочия, рабочую смену, расстояние и доступность средств.",4000);

        private static bool Actor(ExtPlayer p)
        {
            var a=p.GetAccountData();var c=p.GetCharacterData();var s=p.GetSessionData();
            return a!=null&&c!=null&&s!=null&&c.IsSpawned&&c.IsAlive&&!s.DeathData.IsDying&&!s.DeathData.InDeath&&!s.CuffedData.Cuffed&&
                !s.CreatorData.Inside&&s.IsConnect&&s.BalanceWritesOpen&&a.Chars.Contains(c.UUID)&&
                ReferenceEquals(Main.GetPlayerByUUID(c.UUID),p)&&Main.PlayerUUIDs.TryGetValue(p.Name,out int uuid)&&uuid==c.UUID&&
                p.Name==s.Name&&c.DemorganTime<=0&&!a.PurchaseStateUncertain&&!c.PurchaseProgressUncertain&&
                !Players.Disconnect.Repository.SavingAccounts.IsActive(a.Login.ToLowerInvariant())&&
                s.ItemsTrade==null&&s.TradePropertyData==null&&s.SellItemData?.Seller==null&&s.SellItemData?.Buyer==null&&
                !VehicleSale.HasPending(c.UUID)&&!BusinessSale.Intents.HasPending(c.UUID,DateTime.UtcNow);
        }
        private static (int min,int max) Bounds(PaidLicenseKind kind)=>kind==PaidLicenseKind.Gun?
            (Main.MinGunLic,Main.MaxGunLic):(Main.MinPMLic,Main.MaxPMLic);
        private static bool Available(ExtPlayer seller,ExtPlayer buyer,FractionMemberData member,FractionData faction,PaidLicenseKind kind,int price)
        {
            if(seller==null||buyer==null||ReferenceEquals(seller,buyer)||Admin.IsServerStoping||
                (kind!=PaidLicenseKind.Gun&&kind!=PaidLicenseKind.Paramedic)||!Actor(seller)||!Actor(buyer))return false;
            var sc=seller.GetCharacterData();var bc=buyer.GetCharacterData();
            var sa=seller.GetAccountData();var ba=buyer.GetAccountData();var ss=seller.GetSessionData();
            if(sc.UUID==bc.UUID||string.Equals(sa.Login,ba.Login,StringComparison.OrdinalIgnoreCase)||seller.Dimension!=buyer.Dimension||
                !(seller.Position.DistanceTo(buyer.Position)<=2)||member==null||faction==null||
                !ReferenceEquals(seller.GetFractionMemberData(),member)||!ReferenceEquals(seller.GetFractionData(),faction)||
                member.Id!=faction.Id||member.UUID!=sc.UUID||member.Name!=seller.Name||
                Fractions.Manager.IsMembershipBlocked(sc.UUID)||!ReferenceEquals(Fractions.Manager.GetFractionMemberData(sc.UUID,member.Id),member)||
                Fractions.Manager.MembershipsFor(sc.UUID,seller.Name).Length!=1||
                PaidLicenseStore.IsGov(member.Id)&&!ss.WorkData.OnDuty||
                faction.DefaultAccess.Contains(PaidLicenseStore.Command(kind))!=PaidLicenseStore.DefaultLeaderGrant(kind,member.Id)||
                !seller.IsFractionAccess(PaidLicenseStore.Command(kind),false)||bc.LicenseStateUncertain||
                kind==PaidLicenseKind.Paramedic&&bc.LVL<10)return false;
            var bounds=Bounds(kind);
            var licenses=LicenseSnapshotRules.Normalize(bc.Licenses);
            return bounds.min>0&&bounds.max>=bounds.min&&price>=bounds.min&&price<=bounds.max&&licenses!=null&&
                !licenses[(int)kind]&&bc.Money>=price&&bc.Money<=int.MaxValue&&sc.Money>=0&&sc.Money<=int.MaxValue-price/20&&
                sc.EarnedMoney<=ulong.MaxValue-(ulong)(price/20);
        }
        private static PaidLicenseSnapshot Quote(ExtPlayer seller,ExtPlayer buyer,FractionMemberData member,FractionData faction,PaidLicenseKind kind,int price)
        {
            var bounds=Bounds(kind);
            return new PaidLicenseSnapshot{Kind=kind,Buyer=buyer.GetCharacterData().UUID,Seller=seller.GetCharacterData().UUID,
                BuyerName=buyer.Name,SellerName=seller.Name,BuyerLogin=buyer.GetAccountData().Login,SellerLogin=seller.GetAccountData().Login,
                FractionId=member.Id,SellerRank=member.Rank,DepartmentId=member.DepartmentId,DepartmentRank=member.DepartmentRank,
                Access=JsonConvert.SerializeObject(member.Access),Lock=JsonConvert.SerializeObject(member.Lock),
                RankAccess=JsonConvert.SerializeObject(faction.Ranks.ToDictionary(p=>p.Key,p=>p.Value.Access)),
                Departments=JsonConvert.SerializeObject(faction.Departments),Joined=member.Date,OnDuty=seller.GetSessionData().WorkData.OnDuty,
                Price=price,MinPrice=bounds.min,MaxPrice=bounds.max};
        }

        internal static void Offer(ExtPlayer seller,ExtPlayer buyer,PaidLicenseKind kind,int price)
        {
            try
            {
                lock(Fractions.Manager.MembershipGate)
                {
                    var member=seller.GetFractionMemberData();var faction=seller.GetFractionData();
                    if(!Available(seller,buyer,member,faction,kind,price)){Error(seller);return;}
                    var city=Fractions.Manager.GetFractionData(PaidLicenseStore.City);
                    using var treasury=city?.Treasury.TryAcquire();
                    if(treasury==null||!PaidLicenseStore.Split(price,out _,out int credit)||!treasury.CanAdjust(credit)){Error(seller);return;}
                    var quote=Quote(seller,buyer,member,faction,kind,price);
                    var intent=Intents.Issue(quote,seller.GetAccountData(),seller.GetCharacterData(),seller.GetSessionData(),
                        buyer.GetAccountData(),buyer.GetCharacterData(),buyer.GetSessionData(),member,faction,DateTime.UtcNow);
                    if(intent==null){Error(seller);return;}
                    string text=kind==PaidLicenseKind.Gun?
                        $"Игрок ({seller.Value}) предложил Вам купить игровую лицензию на оружие за ${MoneySystem.Wallet.Format(price)}":
                        LangFunc.GetText(LangType.Ru,DataName.PlayerOfferedPMLic,seller.Value,MoneySystem.Wallet.Format(price));
                    Trigger.ClientEvent(buyer,"openDialog","PaidLicense:"+intent.Token.ToString("N"),text);
                    Notify.Send(seller,NotifyType.Info,NotifyPosition.BottomCenter,"Предложение о платной лицензии отправлено.",3000);
                }
            }
            catch(Exception e){Debugs.Repository.Exception(e);Error(seller);}
        }

        internal static void Confirm(ExtPlayer buyer,Guid token,bool yes)
        {
            try
            {
                var ba=buyer.GetAccountData();var bc=buyer.GetCharacterData();var bs=buyer.GetSessionData();
                if(ba==null||bc==null||bs==null)return;
                var intent=Intents.Take(bc.UUID,token,ba,bc,bs,DateTime.UtcNow);
                if(intent==null)return;
                if(!yes)return; // Only the exact intent, never shared SellItemData.
                ExtPlayer completedSeller=null;
                object completedSellerSession=null,completedSellerCharacter=null;
                PaidLicenseSnapshot completedQuote=null;
                PaidLicenseReceipt completedReceipt=null;
                lock(Fractions.Manager.MembershipGate)
                {
                    var seller=Main.GetPlayerByUUID(intent.Seller);
                    if(seller==null){Error(buyer);return;}
                    var sa=seller.GetAccountData();var sc=seller.GetCharacterData();var ss=seller.GetSessionData();
                    var member=seller.GetFractionMemberData();var faction=seller.GetFractionData();
                    // Extract the immutable quoted amount, not any mutable dialog field.
                    int price=intent.Price;
                    if(!Available(seller,buyer,member,faction,intent.Kind,price)||
                        !intent.Matches(Quote(seller,buyer,member,faction,intent.Kind,price),sa,sc,ss,ba,bc,bs,member,faction,DateTime.UtcNow))
                    {Error(buyer);return;}
                    int first=Math.Min(sc.UUID,bc.UUID),second=Math.Max(sc.UUID,bc.UUID);
                    if(!Character.Load.Events.CharacterRequests.TryEnter(first)){Error(buyer);return;}
                    try
                    {
                        if(!Character.Load.Events.CharacterRequests.TryEnter(second)){Error(buyer);return;}
                        try
                        {
                            lock(string.CompareOrdinal(sa.Login,ba.Login)<0?sa:ba)
                            lock(string.CompareOrdinal(sa.Login,ba.Login)<0?ba:sa)
                            lock(sc.UUID<bc.UUID?sc:bc)
                            lock(sc.UUID<bc.UUID?bc:sc)
                            {
                                var city=Fractions.Manager.GetFractionData(PaidLicenseStore.City);
                                // Never wait on treasury while holding account/character locks:
                                // legacy guarded main-thread writers may acquire treasury first.
                                using var treasury=city?.Treasury.TryAcquire();
                                bool Current()=>ReferenceEquals(city,Fractions.Manager.GetFractionData(PaidLicenseStore.City))&&
                                    Available(seller,buyer,member,faction,intent.Kind,price)&&
                                    intent.Matches(Quote(seller,buyer,member,faction,intent.Kind,price),sa,sc,ss,ba,bc,bs,member,faction,DateTime.UtcNow);
                                if(treasury==null||!Current()){Error(buyer);return;}
                                var quote=Quote(seller,buyer,member,faction,intent.Kind,price);
                                var status=NeptuneEvo.Database.Models.Money.CommitPaidLicense(seller,buyer,quote,intent.Token,treasury,Current,out var result);
                                if(status!=PaidLicenseStatus.Applied){Error(buyer);return;}
                                completedSeller=seller;completedSellerSession=ss;completedSellerCharacter=sc;
                                completedQuote=quote;completedReceipt=result.Receipt;
                            }
                        }
                        finally{Character.Load.Events.CharacterRequests.Exit(second);}
                    }
                    finally{Character.Load.Events.CharacterRequests.Exit(first);}
                }
                // Effects cannot hold or race the committed treasury/wallet gates.
                if(completedReceipt!=null&&ReferenceEquals(buyer.GetSessionData(),bs)&&ReferenceEquals(buyer.GetCharacterData(),bc)&&
                    ReferenceEquals(completedSeller.GetSessionData(),completedSellerSession)&&ReferenceEquals(completedSeller.GetCharacterData(),completedSellerCharacter))
                    Publish(completedSeller,buyer,completedQuote,completedReceipt);
            }
            catch(Exception e){Debugs.Repository.Exception(e);Error(buyer);}
        }

        private static void Publish(ExtPlayer seller,ExtPlayer buyer,PaidLicenseSnapshot s,PaidLicenseReceipt receipt)
        {
            try
            {
                Trigger.ClientEvent(buyer,"client.charStore.Money",receipt.BuyerAfter);
                Trigger.ClientEvent(seller,"client.charStore.Money",receipt.SellerAfter);
            }
            catch(Exception e){Log.Write($"Paid license wallet notification: {e.GetType().Name}");}
            try
            {
                bool gun=s.Kind==PaidLicenseKind.Gun;
                GameLog.Money($"player({s.Buyer})","frac(6)",receipt.Price,$"{(gun?"buyGunlic":"buyPmlic")}({s.Seller})");
                GameLog.Money("frac(6)",$"player({s.Seller})",receipt.SellerFee,$"{(gun?"sellGunlic":"sellPmlic")}({s.Buyer})");
                GameLog.FracLog(s.FractionId,s.Seller,s.Buyer,s.SellerName,s.BuyerName,gun?"giveGunLic":"givePmLic");
                Fractions.Table.Logs.Repository.AddLogs(seller,gun?FractionLogsType.GiveGunLic:FractionLogsType.GivePmLic,
                    gun?$"Выдал игровую лицензию на оружие {buyer.Value} ({s.Buyer})":LangFunc.GetText(LangType.Ru,DataName.GivenPmLicTo,buyer.Value,s.Buyer));
                if(gun)
                {
                    Notify.Send(buyer,NotifyType.Success,NotifyPosition.BottomCenter,$"Вы купили игровую лицензию на оружие за ${MoneySystem.Wallet.Format(receipt.Price)}",3000);
                    Notify.Send(seller,NotifyType.Info,NotifyPosition.BottomCenter,$"Игрок ({buyer.Value}) купил у Вас игровую лицензию на оружие",3000);
                    // The original quest-stage and table score rewards are still
                    // awarded only after a confirmed purchase, never on a replay.
                    Quests.qMain.UpdateQuestsStage(buyer,Quests.Zdobich.QuestName,(int)Quests.zdobich_quests.Stage33,2,isUpdateHud:true);
                    Quests.qMain.UpdateQuestsComplete(buyer,Quests.Zdobich.QuestName,(int)Quests.zdobich_quests.Stage33,true);
                    buyer.AddTableScore(TableTaskId.Item14);
                }
                else
                {
                    Notify.Send(seller,NotifyType.Success,NotifyPosition.BottomCenter,LangFunc.GetText(LangType.Ru,DataName.YouGivePmLic,buyer.Name),3000);
                    Notify.Send(buyer,NotifyType.Success,NotifyPosition.BottomCenter,LangFunc.GetText(LangType.Ru,DataName.YouBoughtPmLic,seller.Name),3000);
                }
            }
            catch(Exception e){Log.Write($"Paid license post-commit effect: {e.GetType().Name}",nLog.Type.Error);}
        }
    }
}
