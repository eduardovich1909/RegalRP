using GTANetworkAPI;
using NeptuneEvo.Handles;
using System;
using System.Collections.Generic;
using NeptuneEvo.Core;
using Redage.SDK;
using System.Data;
using System.Linq;
using Newtonsoft.Json;
using MySqlConnector;
using Database;
using LinqToDB;
using System.Threading.Tasks;
using NeptuneEvo.Functions;
using System.Collections.Concurrent;
using GTANetworkMethods;
using Localization;
using NeptuneEvo.Accounts;
using NeptuneEvo.Players.Models;
using NeptuneEvo.Players;
using NeptuneEvo.Character.Models;
using NeptuneEvo.Character;
using NeptuneEvo.Players.Phone.Messages.Models;
using Task = System.Threading.Tasks.Task;

namespace NeptuneEvo.MoneySystem
{
    class Bank : Script
    {
        public static readonly nLog Log = new nLog("MoneySystem.Bank");
        private static Random Rnd = new Random();
        internal static readonly object BalanceLock = new object();
        private static readonly HashSet<int> FrozenPayoutBanks=new HashSet<int>();

        public static ConcurrentDictionary<int, Data> Accounts = new ConcurrentDictionary<int, Data>();

        public enum BankNotifyType
        {
            PaySuccess,
            PayIn,
            PayOut,
            PayError,
            InputError,
        }
        public static async void Init()
        {
            try
            {
                Log.Write("Loading Bank Accounts...");

                await using var db = new ServerBD("MainDB");//При старте

                var banks = await db.Money
                    .ToListAsync();
                
                foreach (var bank in banks)
                {
                    var data = new Data();
                    data.ID = Convert.ToInt32(bank.Id);
                    data.Type = Convert.ToInt32(bank.Type);
                    data.Holder = bank.Holder;
                    data.InitializeLoadedBalance(Convert.ToInt64(bank.Balance));
                    Accounts.TryAdd(data.ID, data);
                }
            }
            catch (Exception e)
            {
                Log.Write($"Bank Exception: {e.ToString()}");
            }
        }

        public static long GetBalance(int bankId)
        {

            if (Accounts.ContainsKey(bankId))
                return Accounts[bankId].Balance;

            return 0;
        }
        #region Changing account balance
        public static bool Change(int bankId, long amount, bool notify = true)
        {
            Data bank;
            lock (BalanceLock)
            {
                if (FrozenPayoutBanks.Contains(bankId) || !Accounts.TryGetValue(bankId, out bank) || (amount < 0 && Admin.IsServerStoping) ||
                    !BalanceRules.TryChange(bank.Balance, amount, out var updated)) return false;
                bank.Balance = updated;
                bank.IsSave = true;
            }
            NotifyBalance(bank, amount, notify);
            return true;
        }

        // The shop holds BalanceLock through the durable sale and publication.
        // Flush only an existing matching personal owner account; a stale
        // cached bank holder is not permission to overwrite persisted ownership.
        internal static bool PrepareShopProfit(ServerBD db,int bankId,string owner,int price,out int balance)
        {
            balance=0;
            lock(BalanceLock)
            {
                if(FrozenPayoutBanks.Contains(bankId)||!Accounts.TryGetValue(bankId,out var bank)||bank.Type!=1||
                    bank.Holder!=owner||bank.Balance<0||bank.Balance>int.MaxValue||!BalanceRules.TryChange(bank.Balance,price,out _)||
                    !db.Money.Any(m=>m.Id==bankId&&m.Type==1&&m.Holder==owner))return false;
                if(bank.IsSave){Save(db,bankId).GetAwaiter().GetResult();if(bank.IsSave)return false;}
                balance=(int)bank.Balance;return true;
            }
        }
        internal static void PublishShopProfit(int bankId,string owner,int balance)
        {
            lock(BalanceLock)
            {
                if(FrozenPayoutBanks.Contains(bankId)||!Accounts.TryGetValue(bankId,out var bank)||bank.Type!=1||bank.Holder!=owner)
                    throw new InvalidOperationException("Committed shop bank requires reconciliation.");
                bank.Balance=balance;bank.IsSave=bank.IsSaveHolder;
            }
        }

        // Exact existing personal bank. The previous queued balance (if any)
        // is a separate, already-authorized action, flushed under the same
        // bank lock with holder/type/current-row predicates before settlement.
        internal static bool PrepareMayorBalance(ServerBD db,Data bank,int actor,string owner,int expected,long delta,out bool reloadRequired)
        {
            reloadRequired=false;
            if(!System.Threading.Monitor.IsEntered(BalanceLock)||db==null||bank==null||actor<=0||expected<0||
                FrozenPayoutBanks.Contains(bank.ID)||!Accounts.TryGetValue(bank.ID,out var current)||!ReferenceEquals(bank,current)||
                bank.Type!=1||bank.Holder!=owner||bank.Balance!=expected||!BalanceRules.TryChange(bank.Balance,delta,out _))return false;
            var status=NeptuneEvo.Database.MayorTreasuryStore.PrepareBank(db,actor,bank.ID,owner,expected,bank.IsSave);
            reloadRequired=status==NeptuneEvo.Database.MayorTreasuryStatus.ReloadRequired;
            if(status!=NeptuneEvo.Database.MayorTreasuryStatus.Applied)return false;
            bank.IsSave=false;bank.IsSaveHolder=false;return true;
        }
        internal static bool PublishMayorBalance(Data bank,string owner,int expected,int after)
        {
            if(!System.Threading.Monitor.IsEntered(BalanceLock)||bank==null||after<0||
                FrozenPayoutBanks.Contains(bank.ID)||!Accounts.TryGetValue(bank.ID,out var current)||!ReferenceEquals(current,bank)||
                bank.Type!=1||bank.Holder!=owner||bank.Balance!=expected)return false;
            bank.Balance=after;bank.IsSave=bank.IsSaveHolder;
            return bank.Balance==after;
        }
        internal static void NotifyMayorBalance(Data bank,string owner,long amount)
        {
            lock(BalanceLock)
            {
                if(bank==null||bank.Holder!=owner||!Accounts.TryGetValue(bank.ID,out var current)||!ReferenceEquals(current,bank))return;
            }
            NotifyBalance(bank,amount);
        }

        internal static bool CanCredit(int bankId,int amount)
        {
            lock(BalanceLock)
                return !FrozenPayoutBanks.Contains(bankId)&&Accounts.TryGetValue(bankId,out var bank)&&
                    BalanceRules.TryChange(bank.Balance,amount,out _);
        }
        internal static NeptuneEvo.Database.AuctionBidResult PlaceAuctionBid(int id,int previousBidder,int previousPrice,int buyer,int bankId,int price,out bool uncertain)
        {
            uncertain=false;
            Data bank;NeptuneEvo.Database.AuctionBidResult result;
            lock(BalanceLock)
            {
                if(FrozenPayoutBanks.Contains(bankId)||!Accounts.TryGetValue(bankId,out bank)||bank.Type!=1||
                    bank.Balance<0||bank.Balance>int.MaxValue||!BalanceRules.TryAuctionCharge(price,out int charge)||bank.Balance<charge)return null;
                bool started=false;
                try
                {
                    using var db=new ServerBD("MainDB");
                    if(bank.IsSave){Save(db,bankId).GetAwaiter().GetResult();if(bank.IsSave)return null;}
                    started=true;
                    result=NeptuneEvo.Database.AuctionStore.PlaceBid(db,id,previousBidder,previousPrice,buyer,bankId,(int)bank.Balance,price,DateTime.Now);
                    if(result==null)return null;
                    bank.Balance=result.Balance;
                }
                catch(Exception e)
                {
                    uncertain=started;
                    if(started)ReconcileAuctionBank(bankId);
                    Log.Write($"Auction debit failed: {e.GetType().Name}",nLog.Type.Error);return null;
                }
            }
            NotifyBalance(bank,-result.Charge);return result;
        }
        internal static bool CanResetAuctionBank(int id,int type)
        {
            lock(BalanceLock)return !FrozenPayoutBanks.Contains(id)&&Accounts.TryGetValue(id,out var bank)&&bank.Type==type;
        }
        internal static void PublishAuctionBank(int id,int balance)
        {
            lock(BalanceLock)
            {
                if(!Accounts.TryGetValue(id,out var bank)||FrozenPayoutBanks.Contains(id))return;
                bank.Balance=balance;bank.IsSave=bank.IsSaveHolder;
            }
        }
        internal static void ReconcileAuctionBank(int id)
        {
            lock(BalanceLock)
            {
                if(!Accounts.TryGetValue(id,out var bank))return;
                try
                {
                    using var db=new ServerBD("MainDB");
                    int balance=db.Money.Where(m=>m.Id==id).Select(m=>m.Balance).Single();
                    FrozenPayoutBanks.Remove(id);bank.Balance=balance;bank.IsSave=bank.IsSaveHolder;
                }
                catch{FrozenPayoutBanks.Add(id);}
            }
        }
        internal static bool SettlePayout(NeptuneEvo.Database.PayoutRow row,int bankId)
        {
            Data bank;
            lock(BalanceLock)
            {
                if(FrozenPayoutBanks.Contains(bankId)||!Accounts.TryGetValue(bankId,out bank)||bank.Type!=1||
                    !BalanceRules.TryChange(bank.Balance,row.Amount,out _))return false;
                bool started=false;
                try
                {
                    using var db=new ServerBD("MainDB");
                    if(bank.IsSave){Save(db,bankId).GetAwaiter().GetResult();if(bank.IsSave)return false;}
                    started=true;
                    var result=NeptuneEvo.Database.PayoutStore.SettleBank(db,row.Source,row.Uuid,bankId,(int)bank.Balance,NeptuneEvo.Database.FinanceLedgerStore.AppendPayout);
                    if(!result.Applied)return false;
                    bank.Balance=result.Balance;
                }
                catch(Exception e)
                {
                    if(started)
                    {
                        try
                        {
                            using var recovery=new ServerBD("MainDB");
                            bank.Balance=recovery.Money.Where(m=>m.Id==bankId).Select(m=>m.Balance).Single();
                        }
                        catch{FrozenPayoutBanks.Add(bankId);}
                    }
                    Log.Write($"Bank payout failed: {e.GetType().Name}",nLog.Type.Error);return false;
                }
            }
            NotifyBalance(bank,row.Amount);return true;
        }

        private static void NotifyBalance(Data bank, long amount, bool notify = true)
        {
            try
            {
                if (bank.Type != 1) return;
                var target = (ExtPlayer)NAPI.Player.GetPlayerFromName(bank.Holder);
                if (target == null) return;
                if (notify && amount != 0)
                    BankNotify(target, amount > 0 ? BankNotifyType.PayIn : BankNotifyType.PayOut, amount.ToString());
                Trigger.ClientEvent(target, "client.charStore.BankMoney", bank.Balance);
            }
            catch (Exception e) { Log.Write($"NotifyBalance failed: {e.GetType().Name}", nLog.Type.Error); }
        }
        #endregion Changing account balance
        #region Transfer money from 1-Acc to 2-Acc
        internal static bool Transfer(ExtPlayer player,NeptuneEvo.Database.AtmTransferQuote quote)
        {
            var account=player.GetAccountData();var character=player.GetCharacterData();var session=player.GetSessionData();
            if(account==null||character==null||session==null||quote==null)return false;
            Data source,destination;
            var phone=quote.IsPhone?player.getPhoneData():null;
            lock(Character.Change.Repository.Gate)
            lock(account)
            lock(character)
            lock(BalanceLock)
            {
                bool Current()=>!Admin.IsServerStoping&&FunctionsAccess.IsWorking("atmtransfer")&&
                    ReferenceEquals(player.GetAccountData(),account)&&ReferenceEquals(player.GetCharacterData(),character)&&ReferenceEquals(player.GetSessionData(),session)&&
                    session.IsConnect&&session.BalanceWritesOpen&&!character.PurchaseProgressUncertain&&!account.PurchaseStateUncertain&&!account.ReferralVipUncertain&&
                    character.UUID==quote.Actor&&account.Chars.Contains(quote.Actor)&&string.Equals(account.Login,quote.Login,StringComparison.OrdinalIgnoreCase)&&
                    character.Bank==quote.Source&&player.Name==quote.SourceHolder&&character.LVL>=1&&character.DemorganTime<=0&&
                    (character.WantedLVL==null||character.WantedLVL.Level<=0)&&(quote.DestinationType==1||quote.Admin&&character.AdminLVL>0)&&
                    (!quote.IsPhone||Players.Phone.Fleeca.Repository.CurrentPhone(player,phone,quote.SourcePhone)&&
                        Players.Phone.Fleeca.Repository.CurrentRecipient(quote));
                if(!Current()||DateTime.UtcNow>=quote.ExpiresUtc||!RenameBanksAvailable(new[]{quote.Source,quote.Destination})||
                    !Accounts.TryGetValue(quote.Source,out source)||!Accounts.TryGetValue(quote.Destination,out destination)||
                    source.Type!=1||source.Holder!=quote.SourceHolder||destination.Type!=quote.DestinationType||destination.Holder!=quote.DestinationHolder||
                    source.IsSaveHolder||destination.IsSaveHolder||
                    !BalanceRules.TryTransfer(source.Balance,destination.Balance,quote.Amount,out long sourceAfter,out long destinationAfter))return false;
                bool started=false;
                try
                {
                    using var db=new ServerBD("MainDB");
                    if(!Current())return false;
                    started=true;
                    var result=NeptuneEvo.Database.AtmTransferStore.Settle(db,quote,source.Balance,destination.Balance,source.IsSave,destination.IsSave,DateTime.UtcNow);
                    if(result==null)return false;
                    if(result.SourceAfter!=sourceAfter||result.DestinationAfter!=destinationAfter||!Current())throw new InvalidOperationException("Bank transfer publication changed.");
                    source.Balance=result.SourceAfter;destination.Balance=result.DestinationAfter;
                    source.IsSave=false;destination.IsSave=false;
                }
                catch(Exception e)
                {
                    if(started){session.BalanceWritesOpen=false;character.PurchaseProgressUncertain=true;FreezeRenameBanks(new[]{quote.Source,quote.Destination});}
                    Log.Write($"Transfer failed: {e.GetType().Name}",nLog.Type.Error);return false;
                }
            }
            NotifyBalance(source,-quote.Amount);NotifyBalance(destination,quote.Amount);
            try{GameLog.Money($"bank({quote.Source})",$"bank({quote.Destination})",quote.Amount,"bankTransfer");}
            catch(Exception e){Log.Write($"Transfer log failed: {e.GetType().Name}");}
            return true;
        }
        #endregion Transfer money from 1-Acc to 2-Acc
        #region Save Acc
        
        internal static void FreezeRenameBanks(IEnumerable<int> ids)
        {
            lock(BalanceLock)foreach(var id in ids)FrozenPayoutBanks.Add(id);
        }
        internal static bool RenameBanksAvailable(IEnumerable<int> ids)
        {
            lock(BalanceLock)return ids.All(id=>Accounts.ContainsKey(id)&&!FrozenPayoutBanks.Contains(id));
        }
        public static void SetSave(int bankId)
        {
            lock (BalanceLock)
                if (Accounts.TryGetValue(bankId, out var data)) data.IsSave = true;
        }
        public static Task Save(ServerBD db, int bankId)
        {
            lock (BalanceLock)
            {
                if (FrozenPayoutBanks.Contains(bankId)||!Accounts.TryGetValue(bankId, out var bank)) return Task.CompletedTask;
                try
                {
                    var update = db.Money.Where(m => m.Id == bankId).Set(m => m.Balance, checked((int)bank.Balance));
                    if (bank.IsSaveHolder) update = update.Set(m => m.Holder, bank.Holder);
                    if (update.Update() == 1) { bank.IsSave = false; bank.IsSaveHolder = false; }
                }
                catch (Exception e)
                {
                    bank.IsSave = true;
                    Log.Write($"Bank save failed: {e.GetType().Name}", nLog.Type.Error);
                }
                return Task.CompletedTask;
            }
        }
        #endregion Save Acc

        public static void BankNotify(ExtPlayer player, BankNotifyType type, string info)
        {
            try
            {
                switch (type)
                {
                    case BankNotifyType.InputError:
                        Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.ErrorInput), 3000);
                        return;
                    case BankNotifyType.PayError:
                        Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.ErrorWithdraw), 3000);
                        return;
                    case BankNotifyType.PayIn:
                        int money = Convert.ToInt32(info);
                        //Notify.Send(player, NotifyType.Success, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.MoneyIncome, Wallet.Format(money)), 3000);
                        Players.Phone.Messages.Repository.AddSystemMessage(player, (int)DefaultNumber.Bank, LangFunc.GetText(LangType.Ru, DataName.MoneyIncome, Wallet.Format(money)), DateTime.Now);
                        if (money >= 10)
                            BattlePass.Repository.UpdateReward(player, 5);
                        return;
                    case BankNotifyType.PayOut:
                        money = Convert.ToInt32(info);
                        //Notify.Send(player, NotifyType.Success, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.MoneyOutcome, Wallet.Format(money)), 3000);
                        Players.Phone.Messages.Repository.AddSystemMessage(player, (int)DefaultNumber.Bank, LangFunc.GetText(LangType.Ru, DataName.MoneyOutcome, Wallet.Format(money)), DateTime.Now);
                        return;
                    default:
                        // Not supposed to end up here. 
                        break;
                }
            }
            catch (Exception e)
            {
                Log.Write($"BankNotify Exception: {e.ToString()}");
            }
        }

        public static async Task<int> Create(string holder, int type = 1, long balance = 0)
        {
            try
            {
                await using var db = new ServerBD("MainDB");//В отдельном потоке

                int moneyId = await db.InsertWithInt32IdentityAsync(new Moneys
                {
                    Type = (sbyte)type,
                    Holder = holder,
                    Balance = (int)balance,
                });

                Data data = new Data();
                data.ID = moneyId;
                data.Type = type;
                data.Holder = holder;
                data.Balance = balance;
                Accounts.TryAdd(moneyId, data);

                Log.Write($"Created new Bank Account! ID:{moneyId}", nLog.Type.Success);
                return moneyId;
            }
            catch (Exception e)
            {
                Log.Write($"Create Exception: {e.ToString()}");
                return 0;
            }
        }
        public static void Remove(int bankId)
        {
            try
            {
                if (!Accounts.ContainsKey(bankId))
                    return;
                lock (BalanceLock) Accounts.TryRemove(bankId, out _);
                
                Database.Models.Bank.OnDell(bankId);
                
                Log.Write("Bank account deleted! ID:" + bankId, nLog.Type.Warn);
            }
            catch (Exception e)
            {
                Log.Write($"Remove Exception: {e.ToString()}");
            }
        }
        public static Data Get(string holder)
        {
            return Accounts.FirstOrDefault(A => A.Value.Holder == holder).Value;
        }

        public static Data Get(int bankId)
        {
            if (Accounts.ContainsKey(bankId))
                return Accounts[bankId];
            
            return null;
        }

        public static void changeHolder(string oldName, string newName)
        {
            try
            {
                var toChange = Accounts
                    .Where(b => b.Value.Holder == oldName)
                    .Select(b => b.Key)
                    .ToList();

                foreach (int id in toChange)
                {
                    if (Accounts.ContainsKey(id))
                    {
                        Accounts[id].Holder = newName;
                        Accounts[id].IsSaveHolder = true;
                        Accounts[id].IsSave = true;
                    }
                }
            }
            catch (Exception e)
            {
                Log.Write($"changeHolder Exception: {e.ToString()}");
            }
        }

        internal class Data
        {
            public int ID { get; set; }
            public int Type { get; set; }
            public string Holder { get; set; }
            private long balance;
            // Initialization reads a fresh durable value into a new cache
            // object even when a startup receipt already froze that bank ID.
            // The normal writable Balance setter still rejects frozen IDs.
            internal void InitializeLoadedBalance(long value){lock(BalanceLock)balance=value;}
            public long Balance { get { lock (BalanceLock) return balance; } set { lock (BalanceLock) { if(FrozenPayoutBanks.Contains(ID))throw new InvalidOperationException("Bank requires reconciliation."); balance = value; } } }
            public bool IsSave { get; set; }
            public bool IsSaveHolder { get; set; }
        }
    }

    class ATM : Script
    {

        #region ATMs List
        public static List<Vector3> ATMs = new List<Vector3>
        {
            new Vector3(-30.28312, -723.7054, 43.10828),
            new Vector3(-846.4784, -340.7381, 37.56028),
            new Vector3(-30.28312, -723.7054, 43.10828),
            new Vector3(-57.79301, -92.57375, 56.65908),
            new Vector3(-203.8796, -861.4044, 29.14762),
            new Vector3(-301.6998, -830.0975, 31.29726),
            new Vector3(-1315.741, -834.8119, 15.84172),
            new Vector3(-526.7958, -1222.796, 17.33497),
            new Vector3(-165.068, 232.6937, 93.80193),
            new Vector3(147.585, -1035.683, 28.22313),
            new Vector3(-2072.433, -317.1329, 12.19597),
            new Vector3(112.6747, -819.3305, 30.21771),
            new Vector3(111.1934, -775.319, 30.31857),
            new Vector3(-254.3221, -692.4096, 32.49045),
            new Vector3(-256.154, -716.0692, 32.39723),
            new Vector3(-258.849, -723.3128, 32.36183),
            new Vector3(-537.8723, -854.4181, 28.16625),
            new Vector3(-594.6927, -1161.374, 21.20427),
            new Vector3(1167.063, -456.2611, 65.6659),
            new Vector3(1138.276, -469.0832, 65.60734),
            new Vector3(-821.5346, -1081.945, 10.01243),
            new Vector3(527.2645, -161.3371, 55.95051), // 30
            new Vector3(158.4433, 234.1823, 105.5114),
            new Vector3(-56.88515, -1752.214, 28.30102),
            new Vector3(33.25563, -1348.147, 28.37702),
            new Vector3(89.62029, 2.412876, 67.18955),
            new Vector3(-1410.304, -98.57402, 51.31698),
            new Vector3(288.7548, -1282.287, 28.52028),
            new Vector3(-1212.692, -330.7367, 36.66656),
            new Vector3(-1205.556, -325.066, 36.73424),
            new Vector3(-611.844, -704.7563, 30.11593),
            new Vector3(-867.6541, -186.0634, 36.72196),
            new Vector3(289.0122, -1256.787, 28.32075), // 50
            new Vector3(-1305.292, -706.3788, 24.20243),
            new Vector3(-1570.267, -546.7006, 33.83642),
            new Vector3(-1430.069, -211.1082, 45.37187),
            new Vector3(-1416.06, -212.0282, 45.38037),
            new Vector3(-1109.778, -1690.661, 3.255033),
            new Vector3(1153.742, -326.8381, 69.08506),
            new Vector3(296.4094, -894.2438, 28.4),
            new Vector3(74.07938, -218.9531, 53.6),
            new Vector3(285.4006, 143.6701, 103.1),
            new Vector3(380.7721, 323.4297, 102.6),
            new Vector3(-721.1078, -415.4442, 34.0),
            new Vector3(1077.621, -776.4483, 57.2),
            new Vector3(-1827.272, 784.8806, 137.2),
            new Vector3(-273.0953, -2024.532, 29.1),
            new Vector3(300.42, -588.85, 43.26),
            new Vector3(-1649.4552, -815.45593, 10.197399),
            new Vector3(920.234, 40.72909, 81.09598),
            new Vector3(751.941, -913.6929, 24.16644),
            new Vector3(468.4216, -990.5975, 26.273373),
            new Vector3(-1285.7714, -572.65314, 30f),
            new Vector3(-433.14172, 265.18628, 83f),
            new Vector3(-717.572, -915.6549, 19f),//new
        };
        #endregion ATMs List

        [ServerEvent(Event.ResourceStart)]
        public void onResourceStart()
        {
            try
            {
                for (int i = 0; i < ATMs.Count; i++)
                {
                    if (i != 58) Main.CreateBlip(new Main.BlipData(500, "Банкомат", ATMs[i], 7, true, 0.32f));
                    CustomColShape.CreateCylinderColShape(ATMs[i], 1, 2, 0, ColShapeEnums.Atm, i);
                }
                Bank.Log.Write("ATMs loaded", nLog.Type.Success);
            }
            catch (Exception e)
            {
                Bank.Log.Write($"onResourceStart Exception: {e.ToString()}");
            }
        }

        private static bool InCashAtmScope(ExtPlayer player,NeptuneEvo.Accounts.Models.AccountData account,CharacterData character,SessionData session)
        {
            if(player==null||!player.Exists||account==null||character==null||session==null||!session.IsConnect||
                !session.BalanceWritesOpen||character.PurchaseProgressUncertain||!character.IsSpawned||player.Dimension!=0||
                !ReferenceEquals(player.GetSessionData(),session)||!ReferenceEquals(player.GetAccountData(),account)||
                !ReferenceEquals(player.GetCharacterData(),character)||!ReferenceEquals(Main.GetPlayerByUUID(character.UUID),player)||
                !session.ATMData.CashEntry.Matches(character.UUID,character.Bank,account,character,session,out int index))return false;
            return index>=0&&index<ATMs.Count&&player.Position.DistanceTo(ATMs[index])<=4;
        }

        [Interaction(ColShapeEnums.Atm)]
        public static void OnAtm(ExtPlayer player, int _)
        {
            try
            {
                var characterData = player.GetCharacterData();
                if (characterData == null) return;
                if (characterData.DemorganTime >= 1) return;
                if (characterData.WantedLVL != null && characterData.WantedLVL.Level > 0)
                {
                    Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.WantedNOATM), 3000);
                    return;
                }
                if (characterData.Bank == 0 || !Bank.Accounts.ContainsKey(characterData.Bank))
                {
                    Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.NoBanks), 3000);
                    return;
                }
                var session=player.GetSessionData();
                var account=player.GetAccountData();
                if(session==null||account==null||_<0||_>=ATMs.Count||player.Dimension!=0||
                    player.Position.DistanceTo(ATMs[_])>4||
                    !session.ATMData.CashEntry.Open(characterData.UUID,characterData.Bank,_,account,characterData,session))return;
                session.ATMData.Type=-1;session.ATMData.ClearBusinessSelection();session.PendingAtmTransfer.Clear();
                Trigger.ClientEvent(player, "setatm", characterData.Bank.ToString(), player.Name, Bank.GetBalance(characterData.Bank).ToString(), "",characterData.UUID,characterData.Money.ToString());
                Trigger.ClientEvent(player, "openatm");
                //Trigger.PlayAnimation(player, "amb@prop_human_atm@female@enter", "enter", 2);
                BattlePass.Repository.UpdateReward(player, 39);
            }
            catch (Exception e)
            {
                Bank.Log.Write($"OpenATM Exception: {e.ToString()}");
            }
        }

        public static void AtmBizGen(ExtPlayer player)
        {
            try
            {
                var character=player.GetCharacterData();var session=player.GetSessionData();
                if(character==null||session==null)return;
                var atm=session.ATMData;
                var names=new List<string>();var choices=new List<int>();
                lock(character)
                {
                    atm.Type=-1;atm.ClearBusinessSelection();
                    if(character.BizIDs!=null)
                    {
                        foreach(int id in character.BizIDs.Distinct())
                        {
                            if(!BusinessManager.BizList.TryGetValue(id,out var biz)||biz.Owner!=player.Name||biz.IsDeleted||biz.IsAuction||
                                biz.Type<0||biz.Type>=BusinessManager.BusinessTypeNames.Length)continue;
                            choices.Add(id);names.Add(BusinessManager.BusinessTypeNames[biz.Type]);
                        }
                    }
                    if(choices.Count>0){atm.BizChoices=choices.ToArray();atm.Type=3;}
                }
                if(choices.Count>0)Trigger.ClientEvent(player,"atmOpenBiz",JsonConvert.SerializeObject(names),"");
                else
                {
                    Trigger.ClientEvent(player,"atmOpen","[1,0,0]");
                    Notify.Send(player,NotifyType.Error,NotifyPosition.BottomCenter,LangFunc.GetText(LangType.Ru,DataName.NoBusiness),3000);
                }
            }
            catch(Exception e){Bank.Log.Write($"AtmBizGen Exception: {e.GetType().Name}");}
        }

        [RemoteEvent("atmVal")]
        public static void ClientEvent_ATMVAL(ExtPlayer player, params object[] args)
        {
            try
            {
                var sessionData = player.GetSessionData();
                if (sessionData == null) return;
                var accountData = player.GetAccountData();
                if (accountData == null) return;
                var characterData = player.GetCharacterData();
                if (characterData == null) return;
                if (Admin.IsServerStoping)
                {
                    Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.ServerCant), 3000);
                    return;
                }
                int type = sessionData.ATMData.Type;
                if(args==null||args.Length<1)return;
                string data = Convert.ToString(args[0]);
                int amount;
                if (!int.TryParse(data, out amount)) return;
                switch (type)
                {
                    case 0:
                    case 1:
                    {
                        bool deposit=type==0;
                        string token=args.Length>1?Convert.ToString(args[1]):null;
                        if(token==null||!Guid.TryParseExact(token,"N",out _))return;
                        // Replay/stale packets are never allowed to overwrite a
                        // pending or successful receipt for the current token.
                        if(!sessionData.ATMData.CashEntry.Take(type,token,Environment.TickCount64))return;
                        NeptuneEvo.Database.AtmCashResult result=null;
                        bool unexpected=false;
                        try
                        {
                            if(InCashAtmScope(player,accountData,characterData,sessionData))
                                result=NeptuneEvo.Database.Models.Money.CommitAtmCash(player,deposit,amount);
                        }
                        catch(Exception e){unexpected=true;Bank.Log.Write($"ATM cash result uncertain: {e.GetType().Name}",nLog.Type.Error);}
                        finally{sessionData.ATMData.Type=-1;sessionData.ATMData.CashEntry.Finish();}
                        if(!ReferenceEquals(player.GetSessionData(),sessionData)||!ReferenceEquals(player.GetCharacterData(),characterData)||
                            !ReferenceEquals(player.GetAccountData(),accountData)||!sessionData.IsConnect)return;
                        if(result==null)
                        {
                            string status=unexpected||!sessionData.BalanceWritesOpen||characterData.PurchaseProgressUncertain?"uncertain":"rejected";
                            Trigger.ClientEvent(player,"atmCashResult",token,status,0,-1,-1,characterData.UUID);
                            Bank.BankNotify(player,Bank.BankNotifyType.PayError,"");
                            return;
                        }
                        // Explicit committed receipt and direct projection for this
                        // exact actor; no successful deposit silently closes the ATM.
                        Trigger.ClientEvent(player,"client.charStore.Money",result.CashAfter);
                        Trigger.ClientEvent(player,"client.charStore.BankMoney",result.BankAfter);
                        Trigger.ClientEvent(player,"atmCashResult",token,"committed",result.Amount,result.CashAfter,result.BankAfter,characterData.UUID);
                        Notify.Send(player,NotifyType.Success,NotifyPosition.BottomCenter,
                            deposit?$"На счёт зачислено ${result.Amount}.":$"Вы сняли ${result.Amount}.",3500);
                        player.Eval($"mp.game.audio.playSoundFrontend(-1, \"Bus_Schedule_Pickup\", \"DLC_PRISON_BREAK_HEIST_SOUNDS\", true);");
                        if(characterData.AdminLVL<=7)
                        {
                            string wallet=$"player({characterData.UUID})", bankLog=$"bank({characterData.Bank})";
                            GameLog.Money(deposit?wallet:bankLog,deposit?bankLog:wallet,result.Amount,deposit?"atmIn":"atmOut");
                        }
                        break;
                    }
                    case 2:
                    {
                        var result=NeptuneEvo.Database.Models.Money.CommitAtmHouseTax(player,amount);
                        if(result==null){Bank.BankNotify(player,Bank.BankNotifyType.PayError,"");return;}
                        GameLog.Money($"player({characterData.UUID})",$"bank({result.BankId})",result.Amount,"atmHouse");
                        Players.Phone.Messages.Repository.AddSystemMessage(player,(int)DefaultNumber.Bank,LangFunc.GetText(LangType.Ru,DataName.SucTransactH,result.Amount,result.BankAfter,result.Limit),DateTime.Now);
                        Trigger.ClientEvent(player,"atmOpen",$"[2,'{result.BankAfter}/{result.Limit}$','Сумма внесения наличных']");
                        break;
                    }
                    case 3:
                    {
                        var result=NeptuneEvo.Database.Models.Money.CommitAtmBusinessTax(player,amount);
                        if(result==null){Bank.BankNotify(player,Bank.BankNotifyType.PayError,"");return;}
                        GameLog.Money($"player({characterData.UUID})",$"bank({result.BankId})",result.Amount,"atmBiz");
                        Players.Phone.Messages.Repository.AddSystemMessage(player,(int)DefaultNumber.Bank,LangFunc.GetText(LangType.Ru,DataName.SucTransactB,result.Amount,result.BankAfter,result.Limit),DateTime.Now);
                        Trigger.ClientEvent(player,"atmOpen",$"[2,'{result.BankAfter}/{result.Limit}$','Сумма зачисления']");
                        break;
                    }
                    case 4:
                        if (!Bank.Accounts.ContainsKey(amount) || amount <= 0)
                        {
                            Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.CantFindBankAccount), 3000);
                            Trigger.ClientEvent(player, "closeatm");
                            Trigger.StopAnimation(player);
                            return;
                        }
                        sessionData.ATMData.Amount = amount; // ATM2ACC
                        Trigger.ClientEvent(player, "atmOpen", "[2,0,'Сумма для перевода']");
                        sessionData.ATMData.Type = 44;
                        break;
                    case 44:
                    {
                        if(!FunctionsAccess.IsWorking("atmtransfer"))
                        {
                            Notify.Send(player,NotifyType.Error,NotifyPosition.BottomCenter,LangFunc.GetText(LangType.Ru,DataName.FunctionOffByAdmins),3000);return;
                        }
                        if(characterData.LVL<1)
                        {
                            Notify.Send(player,NotifyType.Error,NotifyPosition.BottomCenter,LangFunc.GetText(LangType.Ru,DataName.flvltotransact),3000);return;
                        }
                        if(DateTime.Now<sessionData.TimingsData.NextBankTransfer)
                        {
                            Notify.Send(player,NotifyType.Error,NotifyPosition.BottomCenter,LangFunc.GetText(LangType.Ru,DataName.NextTransactionSoon),3000);return;
                        }
                        NeptuneEvo.Database.AtmTransferQuote quote;
                        lock(Character.Change.Repository.Gate)
                        lock(accountData)
                        lock(characterData)
                        lock(Bank.BalanceLock)
                        {
                            int bank=sessionData.ATMData.Amount;
                            if(amount<=0||!sessionData.IsConnect||!sessionData.BalanceWritesOpen||!ReferenceEquals(player.GetSessionData(),sessionData)||
                                !ReferenceEquals(player.GetAccountData(),accountData)||!ReferenceEquals(player.GetCharacterData(),characterData)||
                                sessionData.ATMData.Type!=44||!accountData.Chars.Contains(characterData.UUID)||characterData.PurchaseProgressUncertain||
                                !Bank.RenameBanksAvailable(new[]{characterData.Bank,bank})||!Bank.Accounts.TryGetValue(characterData.Bank,out var source)||
                                !Bank.Accounts.TryGetValue(bank,out var destination)||source.Type!=1||source.Holder!=player.Name||source.IsSaveHolder||destination.IsSaveHolder||
                                !BalanceRules.TryTransfer(source.Balance,destination.Balance,amount,out _,out _)){Bank.BankNotify(player,Bank.BankNotifyType.PayError,"");return;}
                            quote=NeptuneEvo.Database.AtmTransferQuote.Create(characterData.UUID,accountData.Login,characterData.Bank,player.Name,
                                bank,destination.Holder,destination.Type,amount,characterData.AdminLVL>0,DateTime.UtcNow);
                            if(quote==null){Bank.BankNotify(player,Bank.BankNotifyType.PayError,"");return;}
                            sessionData.PendingAtmTransfer.Issue(quote);
                            sessionData.ATMData.Type=-1;sessionData.ATMData.Amount=0;
                            if(characterData.AdminLVL==0)sessionData.TimingsData.NextBankTransfer=DateTime.Now.AddSeconds(10);
                        }
                        Trigger.ClientEvent(player,"closeatm");
                        Trigger.StopAnimation(player);
                        string recipient=string.IsNullOrEmpty(quote.DestinationHolder)?$"#{quote.Destination}":$"{quote.DestinationHolder} (#{quote.Destination})";
                        Trigger.ClientEvent(player,"openDialog","AcceptBankTransfer:"+quote.Token.ToString("N"),
                            LangFunc.GetText(LangType.Ru,DataName.TransactionConfirm1,quote.Amount)+" "+LangFunc.GetText(LangType.Ru,DataName.TransactionConfirm2,recipient));
                        break;
                    }
                    default:
                        // Not supposed to end up here. 
                        break;
                }
            }
            catch (Exception e)
            {
                Bank.Log.Write($"ClientEvent_ATMVAL Exception: {e.ToString()}");
            }
        }
        public static void AcceptTransfer(ExtPlayer player,Guid token,bool accepted)
        {
            var session=player.GetSessionData();
            if(session==null)return;
            var quote=session.PendingAtmTransfer.Take(token,accepted,DateTime.UtcNow);
            if(quote==null)return;
            if(!Bank.Transfer(player,quote))Bank.BankNotify(player,Bank.BankNotifyType.PayError,"");
        }
        [RemoteEvent("atmDP")]
        public static void ClientEvent_ATMDupe(ExtPlayer player)
        {
            try
            {
                if (!player.IsCharacterData()) return;
                Trigger.SendToAdmins(3, $"!{{#d35400}}[ATM-FLOOD] {player.Name} ({player.Value})");
            }
            catch (Exception e)
            {
                Bank.Log.Write($"ClientEvent_ATMDupe Exception: {e.ToString()}");
            }
        }

        [RemoteEvent("atmCB")]
        public static void ClientEvent_ATMCB(ExtPlayer player, params object[] args)
        {
            try
            {
                var sessionData = player.GetSessionData();
                if (sessionData == null) return;
                var accountData = player.GetAccountData();
                if (accountData == null) return;
                var characterData = player.GetCharacterData();
                if (characterData == null) return;
                if(args==null||args.Length<2)return;
                int type = Convert.ToInt32(args[0]);
                int index = Convert.ToInt32(args[1]);
                if (index == -1)
                {
                    sessionData.ATMData.CashEntry.Close();
                    sessionData.ATMData.Type=-1;sessionData.ATMData.ClearBusinessSelection();sessionData.PendingAtmTransfer.Clear();
                    Trigger.ClientEvent(player, "closeatm");
                    Trigger.StopAnimation(player);
                    return;
                }
                switch (type)
                {
                    case 1:
                        sessionData.ATMData.CashEntry.ClearEntry();
                        sessionData.ATMData.Type=-1;sessionData.ATMData.ClearBusinessSelection();sessionData.PendingAtmTransfer.Clear();
                        switch (index)
                        {
                            case 0:
                            case 1:
                            {
                                if(!InCashAtmScope(player,accountData,characterData,sessionData))
                                {Notify.Send(player,NotifyType.Error,NotifyPosition.BottomCenter,"Подойдите к банкомату и откройте его заново.",3000);return;}
                                string token=sessionData.ATMData.CashEntry.Issue(index,Environment.TickCount64);
                                if(token==null)return;
                                sessionData.ATMData.Type=index;
                                Trigger.ClientEvent(player,"atmOpen",JsonConvert.SerializeObject(new object[]{2," ",
                                    index==0?"Сумма внесения наличных":"Сумма для снятия",token}));
                                break;
                            }
                            case 2:
                                if (Houses.HouseManager.GetHouse(player, true) == null)
                                {
                                    Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.NoHome), 3000);
                                    return;
                                }
                                var house = Houses.HouseManager.GetHouse(player, true);
                                var bankBalance = Bank.GetBalance(house.BankID);
                                
                                switch (accountData.VipLvl)
                                {
                                    case 0:
                                    case 1:
                                        Trigger.ClientEvent(player, "atmOpen", $"[2,'{bankBalance}/{Convert.ToInt32(house.Price / 100 * 0.026 * 24 * 7)}$','Сумма внесения наличных']");
                                        break;
                                    case 2:
                                        Trigger.ClientEvent(player, "atmOpen", $"[2,'{bankBalance}/{Convert.ToInt32(house.Price / 100 * 0.026 * 24 * 14)}$','Сумма внесения наличных']");
                                        break;
                                    case 3:
                                        Trigger.ClientEvent(player, "atmOpen", $"[2,'{bankBalance}/{Convert.ToInt32(house.Price / 100 * 0.026 * 24 * 21)}$','Сумма внесения наличных']");
                                        break;
                                    case 4: // Platinum
                                    case 5: // Media Platinum
                                        Trigger.ClientEvent(player, "atmOpen", $"[2,'{bankBalance}/{Convert.ToInt32(house.Price / 100 * 0.026 * 24 * 28)}$','Сумма внесения наличных']");
                                        break;
                                    default:
                                        Trigger.ClientEvent(player, "atmOpen", $"[2,'{bankBalance}/{Convert.ToInt32(house.Price / 100 * 0.026 * 24 * 7)}$','Сумма внесения наличных']");
                                        break;
                                }
                                Trigger.ClientEvent(player, "setatm", LangFunc.GetText(LangType.Ru, DataName.House), $"Недвижимость #{house.ID}", bankBalance, "");
                                sessionData.ATMData.Type = index;
                                break;
                            case 3:
                                AtmBizGen(player);
                                break;
                            case 4:
                                Trigger.ClientEvent(player, "atmOpen", "[2,0,'Счет зачисления']");
                                sessionData.ATMData.Type = index;
                                break;
                            default:
                                // Not supposed to end up here. 
                                break;
                        }
                        break;
                    case 2:
                        sessionData.ATMData.CashEntry.ClearEntry();
                        sessionData.ATMData.Type=-1;sessionData.ATMData.ClearBusinessSelection();sessionData.PendingAtmTransfer.Clear();
                        Trigger.ClientEvent(player, "atmOpen", "[1,0,0]");
                        Trigger.ClientEvent(player, "setatm", characterData.Bank, player.Name, Bank.GetBalance(characterData.Bank), "",characterData.UUID,characterData.Money.ToString());
                        break;
                    case 3:
                    {
                        var atm=sessionData.ATMData;
                        lock(Character.Change.Repository.Gate)
                        lock(Players.Phone.Auction.Repository.AuctionGate)
                        {
                            if(atm.Type!=3||index<0||index>=atm.BizChoices.Length)return;
                            int id=atm.BizChoices[index];
                            if(!BusinessManager.BizList.TryGetValue(id,out var biz))return;
                            lock(biz)
                            lock(accountData)
                            lock(characterData)
                            lock(Bank.BalanceLock)
                            {
                                var kind=Players.Phone.Auction.Models.AuctionType.Biz;
                                if(!ReferenceEquals(player.GetSessionData(),sessionData)||!ReferenceEquals(player.GetCharacterData(),characterData)||
                                    !ReferenceEquals(player.GetAccountData(),accountData)||atm.Type!=3||index>=atm.BizChoices.Length||atm.BizChoices[index]!=id||
                                    characterData.BizIDs==null||characterData.BizIDs.Count(x=>x==id)!=1||biz.Owner!=player.Name||biz.IsDeleted||biz.IsAuction||
                                    biz.Type<0||biz.Type>=BusinessManager.BusinessTypeNames.Length||
                                    Players.Phone.Auction.Repository.IsAssetBlocked(kind,id)||Players.Phone.Auction.Repository.IsElement(kind,id)||
                                    !Bank.CanResetAuctionBank(biz.BankID,3)||!Bank.Accounts.TryGetValue(biz.BankID,out var reserve)||
                                    !NeptuneEvo.Database.AtmCashStore.TryGetBusinessTaxLimit(biz.SellPrice,biz.Tax,accountData.VipLvl,out int limit))return;
                                atm.BizID=id;atm.BizEpoch=biz.OwnershipEpoch;atm.BizBankId=biz.BankID;atm.BizType=biz.Type;
                                atm.BizPrice=biz.SellPrice;atm.BizRate=biz.Tax;atm.BizVip=accountData.VipLvl;
                                Trigger.ClientEvent(player,"atmOpen",$"[2,'{reserve.Balance}/{limit}$','Сумма зачисления']");
                                Trigger.ClientEvent(player,"setatm","Бизнес",BusinessManager.BusinessTypeNames[biz.Type],reserve.Balance,"");
                            }
                        }
                        break;
                    }

                }
            }
            catch (Exception e)
            {
                Bank.Log.Write($"ClientEvent_ATMCB Exception: {e.ToString()}");
            }
        }
    }
}
