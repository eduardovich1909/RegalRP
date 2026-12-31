using System;
using System.Linq;
using System.Runtime.CompilerServices;
using GTANetworkAPI;
using LinqToDB;
using NeptuneEvo.Accounts;
using NeptuneEvo.Character;
using NeptuneEvo.Core;
using NeptuneEvo.Database;
using NeptuneEvo.Handles;
using NeptuneEvo.MoneySystem;
using NeptuneEvo.Players.Phone.Models;
using Redage.SDK;
using Newtonsoft.Json;
using Database;

namespace NeptuneEvo.Players.Phone.Fleeca
{
    public class Repository : Script
    {
        // A distinct pending quote bound to the exact loaded phone object.
        private sealed class State
        {
            internal readonly AtmTransferPending Pending=new AtmTransferPending();
        }
        private static readonly ConditionalWeakTable<PhoneData,State> States=new ConditionalWeakTable<PhoneData,State>();
        private static readonly nLog Log=new nLog("Phone.Bank");
        private static bool ValidRequest(string request)=>request!=null&&request.Length>=1&&request.Length<=64&&
            request.All(c=>c>='0'&&c<='9'||c>='a'&&c<='z'||c>='A'&&c<='Z'||c=='-');
        internal static void Clear(PhoneData phone)
        {
            if(phone!=null&&States.TryGetValue(phone,out var state))state.Pending.Clear();
        }
        // Called under the same character gate by both quote and settlement.
        internal static bool CurrentPhone(ExtPlayer player,PhoneData phone,int sim)
        {
            if(player==null||!player.Exists||phone==null||!phone.IsOpen||Settings.Repository.IsAir(phone.Settings)||
                !ReferenceEquals(player.getPhoneData(),phone)||!PurchaseStore.ValidSimNumber(sim))return false;
            var character=player.GetCharacterData();var session=player.GetSessionData();
            return character?.IsSpawned==true&&session?.IsConnect==true&&session.LoggedIn&&
                !character.SimStateUncertain&&character.Sim==sim&&!session.DeathData.InDeath&&!session.CuffedData.Cuffed&&
                ReferenceEquals(Main.GetPlayerByUUID(character.UUID),player);
        }
        // A connected recipient may be in an uncertain SIM or identity
        // transition. The durable transaction still rechecks the exact row
        // for offline players and every online transfer.
        internal static bool CurrentRecipient(AtmTransferQuote quote)
        {
            if(quote==null||!quote.IsPhone)return false;
            var target=Main.GetPlayerByUUID(quote.DestinationActor);
            if(target==null)return true;
            var character=target.GetCharacterData();
            return target.Exists&&character!=null&&!character.SimStateUncertain&&
                character.UUID==quote.DestinationActor&&character.Sim==quote.DestinationPhone&&
                character.Bank==quote.Destination&&target.Name==quote.DestinationHolder;
        }

        private static void Reply(ExtPlayer player,string request,string code,AtmTransferQuote quote=null,long balance=0)
        {
            if(player==null||!player.Exists)return;
            var response=quote==null?new{request,code,token=(string)null,number=0,name=(string)null,amount=0,fee=0,balance=0L}:
                new{request,code,token=quote.Token.ToString("N"),number=quote.DestinationPhone,name=quote.DestinationHolder.Replace('_',' '),amount=quote.Amount,fee=0,balance};
            Trigger.ClientEvent(player,"client.phone.bank.quoteResult",JsonConvert.SerializeObject(response));
        }
        private static void Finish(ExtPlayer player,string request,string token,string code)
        {
            if(player==null||!player.Exists)return;
            Trigger.ClientEvent(player,"client.phone.bank.transferResult",JsonConvert.SerializeObject(new{request,token,code}));
        }

        [RemoteEvent("server.phone.bank.quote")]
        public void Quote(ExtPlayer player,string request,int number,int amount)
        {
            if(!ValidRequest(request)||player==null||!player.Exists)return;
            AtmTransferQuote quote=null;long balance=0;string code="unavailable";
            try
            {
                var account=player.GetAccountData();var character=player.GetCharacterData();var session=player.GetSessionData();var phone=player.getPhoneData();
                if(account==null||character==null||session==null||phone==null){Reply(player,request,code);return;}
                lock(Character.Change.Repository.Gate)
                lock(account)
                lock(character)
                lock(MoneySystem.Bank.BalanceLock)
                {
                    if(!CurrentPhone(player,phone,character.Sim)||!ReferenceEquals(player.GetAccountData(),account)||
                        !ReferenceEquals(player.GetCharacterData(),character)||!ReferenceEquals(player.GetSessionData(),session)||
                        !session.BalanceWritesOpen||Admin.IsServerStoping||!Functions.FunctionsAccess.IsWorking("atmtransfer")||
                        character.PurchaseProgressUncertain||account.PurchaseStateUncertain||account.ReferralVipUncertain||
                        character.LVL<1||character.DemorganTime>0||(character.WantedLVL!=null&&character.WantedLVL.Level>0)||
                        !account.Chars.Contains(character.UUID)||character.Bank<=0){Reply(player,request,code);return;}
                    if(DateTime.Now<session.TimingsData.NextBankTransfer){Reply(player,request,"cooldown");return;}
                    // Share ATM quote cooldown; rate-limit lookup attempts even
                    // for admins, to avoid abusing phone-number enumeration.
                    session.TimingsData.NextBankTransfer=DateTime.Now.AddSeconds(10);
                    var state=States.GetValue(phone,_=>new State());state.Pending.Clear();
                    if(amount<=0||!PurchaseStore.ValidSimNumber(number)||number==character.Sim){Reply(player,request,"invalid");return;}
                    if(!MoneySystem.Bank.Accounts.TryGetValue(character.Bank,out var source)||source.Type!=1||source.Holder!=player.Name||source.IsSaveHolder||
                        !MoneySystem.Bank.RenameBanksAvailable(new[]{character.Bank})){Reply(player,request,code);return;}
                    if(source.Balance<amount){Reply(player,request,"funds");return;}
                    using var db=new ServerBD("MainDB");
                    // Resolve installed numbers from durable storage, not a
                    // process-local lookup or a client-supplied contact name.
                    var sourceRows=db.Characters.Where(c=>c.Sim==character.Sim).Take(2).ToArray();
                    if(sourceRows.Length!=1||sourceRows[0].IsDelete||sourceRows[0].Uuid!=character.UUID||
                        sourceRows[0].Bank!=character.Bank||sourceRows[0].Firstname+"_"+sourceRows[0].Lastname!=player.Name||
                        PurchaseStore.CountSimItems(db,character.Sim)!=0||PurchaseStore.HasPendingSim(db,character.Sim))
                    {Reply(player,request,code);return;}
                    var hits=db.Characters.Where(c=>c.Sim==number).Take(2).ToArray();
                    if(hits.Length!=1||hits[0].IsDelete||hits[0].Uuid==character.UUID||!hits[0].Bank.HasValue||hits[0].Bank.Value<=0||
                        hits[0].Bank.Value==character.Bank||string.IsNullOrWhiteSpace(hits[0].Firstname)||string.IsNullOrWhiteSpace(hits[0].Lastname)||
                        PurchaseStore.CountSimItems(db,number)!=0||PurchaseStore.HasPendingSim(db,number))
                    {Reply(player,request,"recipient");return;}
                    var target=hits[0];int targetBank=target.Bank.Value;string holder=target.Firstname+"_"+target.Lastname;
                    if(!MoneySystem.Bank.RenameBanksAvailable(new[]{character.Bank,targetBank})||!MoneySystem.Bank.Accounts.TryGetValue(targetBank,out var destination)||
                        destination.Type!=1||destination.Holder!=holder||destination.IsSaveHolder||
                        !BalanceRules.TryTransfer(source.Balance,destination.Balance,amount,out _,out _)){Reply(player,request,"recipient");return;}
                    quote=AtmTransferQuote.CreatePhone(character.UUID,account.Login,character.Bank,player.Name,targetBank,holder,amount,character.Sim,number,target.Uuid,DateTime.UtcNow);
                    if(quote==null||!CurrentRecipient(quote)){Reply(player,request,"recipient");return;}
                    state.Pending.Issue(quote);balance=source.Balance;code="ready";
                }
            }
            catch(Exception e){Log.Write($"Phone bank quote failed: {e.GetType().Name}",nLog.Type.Error);quote=null;code="unavailable";}
            Reply(player,request,code,quote,balance);
        }

        [RemoteEvent("server.phone.bank.confirm")]
        public void Confirm(ExtPlayer player,string request,string token,bool accepted)
        {
            if(!ValidRequest(request)||token?.Length!=32||!Guid.TryParseExact(token,"N",out var id)||player==null||!player.Exists)return;
            string code="expired";
            try
            {
                lock(Character.Change.Repository.Gate)
                {
                    var phone=player.getPhoneData();
                    if(phone!=null&&States.TryGetValue(phone,out var state))
                    {
                        if(!accepted){state.Pending.Take(id,false,DateTime.UtcNow);return;}
                        var quote=state.Pending.Take(id,true,DateTime.UtcNow);
                        if(quote!=null&&quote.IsPhone&&CurrentPhone(player,phone,quote.SourcePhone))
                            // Consume once before settlement. Never retry a
                            // failed/uncertain transactional result implicitly.
                            code=MoneySystem.Bank.Transfer(player,quote)?"committed":"unconfirmed";
                    }
                }
            }
            catch(Exception e){Log.Write($"Phone bank confirm failed: {e.GetType().Name}",nLog.Type.Error);code="unconfirmed";}
            if(accepted)Finish(player,request,token,code);
        }
    }
}
