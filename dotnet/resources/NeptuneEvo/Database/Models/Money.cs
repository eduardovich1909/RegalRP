using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Database;
using LinqToDB;
using Redage.SDK;
using NeptuneEvo.Handles;
using NeptuneEvo.Players;
using NeptuneEvo.Character;
using NeptuneEvo.Accounts;
using NeptuneEvo.MoneySystem;

namespace NeptuneEvo.Database.Models
{
    public class Money
    {
        private static readonly nLog Log = new nLog("Database.Money");
        private static readonly LatestWrites<string, int> DonateUpdateList = new LatestWrites<string, int>();
        private static readonly LatestWrites<int, int> MoneyUpdateList = new LatestWrites<int, int>();
        private static readonly SemaphoreSlim WriteGate = new SemaphoreSlim(1,1);

        public static bool HasPending => DonateUpdateList.Count > 0 || MoneyUpdateList.Count > 0;
        public static void Start()
        {
            var thread = new Thread(() => Worker().GetAwaiter().GetResult()) { IsBackground = true, Name = "MoneySave" };
            thread.Start();
        }

        private static async Task Worker()
        {
            int payoutTick=0;
            while (true)
            {
                try
                {
                    if (DonateUpdateList.Count > 0 || MoneyUpdateList.Count > 0)
                    {
                        await using var db = new ServerBD("MainDB");
                        foreach (var entry in DonateUpdateList.Snapshot()) await FlushDonate(db, entry.Key);
                        foreach (var entry in MoneyUpdateList.Snapshot()) await FlushWallet(db, entry.Key);
                    }
                    if(Main.IsReady && !Core.Admin.IsServerStoping && ++payoutTick>=5)
                    {
                        payoutTick=0;
                        await PayoutService.ProcessBatch();
                    }
                }
                catch (Exception e) { Log.Write($"Money worker failed: {e.GetType().Name}", nLog.Type.Error); }
                await Task.Delay(TimeSpan.FromSeconds(1)).ConfigureAwait(false);
            }
        }

        public static void AddDonateUpdate(string login, int amount)
        {
            if (!string.IsNullOrWhiteSpace(login) && amount >= 0)
                DonateUpdateList.Put(login.ToLowerInvariant(), amount);
        }

        public static void AddMoneyUpdate(int uuid, long amount)
        {
            if (uuid > 0 && amount >= 0 && amount <= int.MaxValue)
                MoneyUpdateList.Put(uuid, (int)amount);
        }

        // A currency conversion touches both live balances and must commit both
        // together. Hold the same object locks used by ordinary mutations, then
        // serialize with the snapshot writer. Publish only after the DB commit.
        public static bool Exchange(ExtPlayer player, int rb, int cash)
        {
            var account=player.GetAccountData();var character=player.GetCharacterData();
            if(account==null || character==null || rb<=0 || cash<=0 || Core.Admin.IsServerStoping) return false;
            int donateAfter,walletAfter;
            lock(account)
            lock(character)
            {
                if(player.GetSessionData()?.IsConnect!=true || player.GetSessionData()?.BalanceWritesOpen!=true ||
                    !BalanceRules.TryChange(account.RedBucks,-(long)rb,out var nextDonate) ||
                    !BalanceRules.TryChange(character.Money,cash,out var nextWallet)) return false;
                donateAfter=(int)nextDonate;walletAfter=(int)nextWallet;
                WriteGate.Wait();
                try
                {
                    var login=account.Login.ToLowerInvariant();
                    bool hasDonate=DonateUpdateList.TryPeek(login,out var donateEntry);
                    bool hasWallet=MoneyUpdateList.TryPeek(character.UUID,out var walletEntry);
                    using var db=new ServerBD("MainDB");
                    if(!TransactionPersistence.Exchange(db,login,character.UUID,donateAfter,walletAfter))return false;
                    account.RedBucks=donateAfter; character.Money=walletAfter;
                    character.EarnedMoney += (ulong)cash;
                    if(hasDonate)DonateUpdateList.Acknowledge(donateEntry);
                    if(hasWallet)MoneyUpdateList.Acknowledge(walletEntry);
                }
                catch(Exception e){Log.Write($"Currency exchange failed: {e.GetType().Name}",nLog.Type.Error);return false;}
                finally{WriteGate.Release();}
            }
            try
            {
                Trigger.ClientEvent(player,"client.accountStore.Redbucks",donateAfter);
                Trigger.ClientEvent(player,"client.charStore.Money",walletAfter);
            }
            catch(Exception e){Log.Write($"Exchange notification failed: {e.GetType().Name}");}
            return true;
        }

        // A durable Sapper transition shares the account and writer locks with
        // all existing RB mutations. Flush previous snapshots first; after a new
        // transaction with an uncertain result, freeze writes until re-login so
        // stale memory cannot overwrite a potentially committed debit/payout.
        public static SapperResult Sapper(ExtPlayer player,string action,string id,int row,int column,int stake,bool disconnect=false)
        {
            var account=player.GetAccountData();var session=player.GetSessionData();
            if(account==null||session==null||!player.IsCharacterData()||!session.BalanceWritesOpen||
                (!disconnect&&!session.IsConnect)||(Core.Admin.IsServerStoping&&action=="start"))return null;
            SapperResult result;
            lock(account)
            {
                if(!session.BalanceWritesOpen||(!disconnect&&!session.IsConnect))return null;
                WriteGate.Wait();
                bool transitionStarted=false;
                try
                {
                    var login=account.Login.ToLowerInvariant();
                    using var db=new ServerBD("MainDB");
                    if(DonateUpdateList.TryPeek(login,out var entry))
                    {
                        if(entry.Value!=account.RedBucks)return null;
                        using(var tx=db.BeginTransaction())
                        {
                            if(db.Accounts.Where(a=>a.Login.ToLower()==login).Set(a=>a.Redbucks,entry.Value).Update()!=1)return null;
                            tx.Commit();
                        }
                        if(!DonateUpdateList.Acknowledge(entry))return null;
                    }
                    transitionStarted=true;
                    result=SapperStore.Execute(db,login,account.RedBucks,action,id,row,column,stake);
                    account.RedBucks=result.Balance;
                    session.SapperRoundId=result.State!=null&&!result.State.Settled?result.State.Id:null;
                }
                catch(Exception e)
                {
                    if(transitionStarted)session.BalanceWritesOpen=false;
                    Log.Write($"Sapper persistence failed: {e.GetType().Name}",nLog.Type.Error);
                    return null;
                }
                finally{WriteGate.Release();}
            }
            if(!disconnect)
            {
                try{Trigger.ClientEvent(player,"client.accountStore.Redbucks",result.Balance);}
                catch(Exception e){Log.Write($"Sapper notification failed: {e.GetType().Name}");}
            }
            return result;
        }

        // A claim owns both live balances and the destination warehouse until
        // the transaction commits. Clear prior snapshots first so an uncertain
        // commit cannot subsequently be overwritten with pre-claim values.
        public static CompensationResult ClaimCompensation(ExtPlayer player)
        {
            var account=player.GetAccountData();var character=player.GetCharacterData();var session=player.GetSessionData();
            if(account==null||character==null||session==null||!session.IsConnect||!session.BalanceWritesOpen||Core.Admin.IsServerStoping)return null;
            CompensationResult result;
            lock(account)
            lock(character)
            lock(Chars.WarehouseCache.Gate(character.UUID))
            {
                if(!session.IsConnect||!session.BalanceWritesOpen||!account.Chars.Contains(character.UUID)||character.Money<0||character.Money>int.MaxValue)return null;
                WriteGate.Wait();
                bool claimStarted=false;
                try
                {
                    string login=account.Login.ToLowerInvariant();
                    using var db=new ServerBD("MainDB");
                    bool hasDonate=DonateUpdateList.TryPeek(login,out var donateEntry);
                    bool hasCash=MoneyUpdateList.TryPeek(character.UUID,out var cashEntry);
                    if((hasDonate&&donateEntry.Value!=account.RedBucks)||(hasCash&&cashEntry.Value!=character.Money))return null;
                    if(hasDonate||hasCash)
                    {
                        using(var tx=db.BeginTransaction())
                        {
                            if(hasDonate&&db.Accounts.Where(a=>a.Login.ToLower()==login).Set(a=>a.Redbucks,donateEntry.Value).Update()!=1)return null;
                            if(hasCash&&db.Characters.Where(c=>c.Uuid==character.UUID&&!c.IsDelete).Set(c=>c.Money,cashEntry.Value).Update()!=1)return null;
                            tx.Commit();
                        }
                        if(hasDonate&&!DonateUpdateList.Acknowledge(donateEntry))return null;
                        if(hasCash&&!MoneyUpdateList.Acknowledge(cashEntry))return null;
                    }
                    claimStarted=true;
                    result=CompensationStore.Claim(db,login,character.UUID,(int)character.Money,account.RedBucks,
                        Chars.WarehouseCache.Reserved(character.UUID),id=>Chars.Repository.ItemsInfo.ContainsKey((Chars.Models.ItemId)id));
                    if(result.Status!=CompensationStatus.Claimed)return result;
                    account.RedBucks=result.Rb;
                    character.Money=result.Cash;
                    character.EarnedMoney+=(ulong)result.Reward.Money;
                    if(result.Item!=null)result.ItemPublished=Chars.WarehouseCache.Publish(character.UUID,result.Item);
                }
                catch(Exception e)
                {
                    if(claimStarted)session.BalanceWritesOpen=false;
                    Log.Write($"Compensation persistence failed: {e.GetType().Name}",nLog.Type.Error);
                    return null;
                }
                finally{WriteGate.Release();}
            }
            try
            {
                Trigger.ClientEvent(player,"client.accountStore.Redbucks",result.Rb);
                Trigger.ClientEvent(player,"client.charStore.Money",result.Cash);
            }
            catch(Exception e){Log.Write($"Compensation notification failed: {e.GetType().Name}");}
            return result;
        }

        public static bool ClaimReferral(ExtPlayer player)=>ClaimReferralBundle(player,false);
        public static bool ClaimReferralOwner(ExtPlayer player)=>ClaimReferralBundle(player,true);
        private static bool ClaimReferralBundle(ExtPlayer player,bool owner)
        {
            var account=player.GetAccountData();var character=player.GetCharacterData();var session=player.GetSessionData();
            if(account==null||character==null||session==null||!session.IsConnect||!session.BalanceWritesOpen||Core.Admin.IsServerStoping)return false;
            ReferralClaim result;
            lock(account)
            lock(character)
            lock(Chars.WarehouseCache.Gate(character.UUID))
            {
                if(!session.IsConnect||!session.BalanceWritesOpen||!account.Chars.Contains(character.UUID)||character.Money<0||character.Money>int.MaxValue)return false;
                WriteGate.Wait();bool started=false;
                try
                {
                    string login=account.Login.ToLowerInvariant();
                    using var db=new ServerBD("MainDB");
                    if(owner&&!db.GetTable<ReferralRewardRow>().Any(r=>r.Owner==login&&r.Uuid==character.UUID&&!r.Settled))return false;
                    if(!owner&&(account.RefPresentGet||account.RefferalId<=0||character.LVL<3))return false;
                    if(!FlushWalletSnapshot(db,character.UUID,character.Money))return false;
                    if(DonateUpdateList.TryPeek(login,out var donateEntry))
                    {
                        if(donateEntry.Value!=account.RedBucks||db.Accounts.Where(a=>a.Login.ToLower()==login).Set(a=>a.Redbucks,donateEntry.Value).Update()!=1||
                            !DonateUpdateList.Acknowledge(donateEntry))return false;
                    }
                    started=true;
                    var reserved=Chars.WarehouseCache.Reserved(character.UUID);
                    if(owner)
                        result=ReferralStore.ClaimOwner(db,login,character.UUID,(int)character.Money,account.RedBucks,account.VipLvl,account.VipDate,reserved,DateTime.Now);
                    else
                        result=ReferralStore.ClaimRecipient(db,login,character.UUID,account.RefferalId,Main.GetLoginFromUUID(account.RefferalId),
                            (int)character.Money,account.RedBucks,reserved,count=>{
                                var tier=Chars.Repository.RefferalsData.LastOrDefault(t=>t.Count<=count);
                                return tier==null?null:new ReferralRewardRow{Cash=tier.Money,Rb=tier.RB,VipRank=tier.VipId,VipDays=tier.VipDays,FreeCase=tier.FreeCoin};
                            },DateTime.Now);
                    if(result==null)return false;
                    account.RedBucks=result.Rb;character.Money=result.Cash;
                    if(owner){account.VipLvl=result.VipRank;account.VipDate=result.VipDate;}
                    else account.RefPresentGet=true;
                    character.EarnedMoney+=(ulong)result.GrantedCash;
                    foreach(var item in result.Items)Chars.WarehouseCache.Publish(character.UUID,item);
                }
                catch(Exception e)
                {
                    if(started)
                    {
                        session.BalanceWritesOpen=false;
                        if(owner)account.ReferralVipUncertain=true;
                    }
                    Log.Write($"Referral persistence failed: {e.GetType().Name}",nLog.Type.Error);return false;
                }
                finally{WriteGate.Release();}
            }
            try
            {
                Trigger.ClientEvent(player,"client.accountStore.Redbucks",result.Rb);
                Trigger.ClientEvent(player,"client.charStore.Money",result.Cash);
                Core.GameLog.Money("server",$"player({character.UUID})",result.GrantedCash,owner?"ReferralOwnerReward":"ReferralRecipientReward");
            }
            catch(Exception e){Log.Write($"Referral notification failed: {e.GetType().Name}");}
            return true;
        }

        public static RewardResult ClaimPromo(ExtPlayer player,string promo)=>CommitAccountReward(player,0,promo,0,0,0,0);
        public static RewardResult ClaimSubscription(ExtPlayer player,int money,int rb)=>CommitAccountReward(player,1,null,0,money,rb,0);
        public static RewardResult BuySubscription(ExtPlayer player,int price,int money,int rb)=>CommitAccountReward(player,2,null,price,money,rb,0);
        public static RewardResult BuyVip(ExtPlayer player,int price,int rank)=>CommitAccountReward(player,3,null,price,0,0,rank);

        private static RewardResult CommitAccountReward(ExtPlayer player,int mode,string promo,int price,int money,int rb,int rank)
        {
            var account=player.GetAccountData();var character=player.GetCharacterData();var session=player.GetSessionData();
            if(account==null||character==null||session==null||!session.IsConnect||!session.BalanceWritesOpen||Core.Admin.IsServerStoping)return null;
            RewardResult result;int priorRb=0;
            lock(account)
            lock(character)
            lock(Chars.WarehouseCache.Gate(character.UUID))
            {
                if(!session.IsConnect||!session.BalanceWritesOpen||!account.Chars.Contains(character.UUID)||character.Money<0||character.Money>int.MaxValue||
                    (mode!=3&&Chars.InventoryAccess.IsBlocked(WarehouseStore.LocationName(character.UUID))))return null;
                WriteGate.Wait();bool started=false;
                try
                {
                    string login=account.Login.ToLowerInvariant();
                    using var db=new ServerBD("MainDB");
                    if(!FlushWalletSnapshot(db,character.UUID,character.Money))return null;
                    if(DonateUpdateList.TryPeek(login,out var entry))
                    {
                        var exact=ReferralStore.ResolveLogin(db,login);
                        if(exact==null||entry.Value!=account.RedBucks||
                            db.Accounts.Where(a=>a.Login==exact).Set(a=>a.Redbucks,entry.Value).Update()!=1||
                            !DonateUpdateList.Acknowledge(entry))return null;
                    }
                    var reserved=Chars.WarehouseCache.Reserved(character.UUID);
                    priorRb=account.RedBucks;
                    started=true;
                    if(mode==0)
                        result=RewardStore.ClaimPromo(db,login,character.UUID,promo,(int)character.Money,account.RedBucks,account.VipLvl,account.VipDate,reserved,(id,data)=>{
                            var itemId=(Chars.Models.ItemId)id;
                            if(!Chars.Repository.ItemsInfo.TryGetValue(itemId,out var definition))return(0,null);
                            if(definition.functionType==Chars.Models.newItemType.Weapons||definition.functionType==Chars.Models.newItemType.MeleeWeapons)
                            {
                                int hp=Events.CustomDamage.WeaponsHP.TryGetValue(itemId,out int value)?value:100;
                                data=$"{data}_{hp}";
                            }
                            return(definition.Stack,data);
                        },DateTime.Now);
                    else if(mode==3)
                        result=RewardStore.BuyVip(db,login,character.UUID,(int)character.Money,account.RedBucks,price,rank,account.VipLvl,account.VipDate,DateTime.Now);
                    else
                        result=RewardStore.Subscription(db,login,character.UUID,(int)character.Money,account.RedBucks,price,money,rb,mode==2,reserved,DateTime.Now);
                    if(result==null)return null;
                    if(mode==0)
                    {
                        if(result.Codes!=null)account.PromoCodes=result.Codes;
                        if(result.Present)account.PresentGet=true;
                    }
                    if((mode==1||mode==2)&&(result.Status==RewardStatus.Applied||result.Status==RewardStatus.Expired||result.Status==RewardStatus.NotDue||result.Status==RewardStatus.Active))
                    {
                        account.isSubscribe=result.Subscribed;
                        account.SubscribeTime=result.SubscribeTime;account.SubscribeEndTime=result.SubscribeEnd;
                    }
                    if(result.Status!=RewardStatus.Applied)return result;
                    account.RedBucks=result.Rb;character.Money=result.Cash;
                    if(mode==0||mode==3){account.VipLvl=result.VipRank;account.VipDate=result.VipDate;}
                    character.EarnedMoney+=(ulong)result.GrantedCash;
                    foreach(var item in result.Items)Chars.WarehouseCache.Publish(character.UUID,item);
                }
                catch(Exception e)
                {
                    if(started)
                    {
                        session.BalanceWritesOpen=false;
                        if(mode==0||mode==3)account.ReferralVipUncertain=true;
                    }
                    Log.Write($"Account reward persistence failed: {e.GetType().Name}",nLog.Type.Error);return null;
                }
                finally{WriteGate.Release();}
            }
            try
            {
                Trigger.ClientEvent(player,"client.accountStore.Redbucks",result.Rb);
                Trigger.ClientEvent(player,"client.charStore.Money",result.Cash);
                if(mode==0||mode==3)
                {
                    Trigger.ClientEvent(player,"client.accountStore.Vip",result.VipRank);
                    Trigger.ClientEvent(player,"client.accountStore.VipDate",result.VipDate.ToString("s"),true);
                }
                Core.GameLog.Money("system",$"player({character.UUID})",result.GrantedCash,mode==0?"PromoReward":mode==3?"VipPurchase":"SubscriptionReward");
                if(mode==2||mode==3)
                    Core.GameLog.AccountLog(account.Login,account.HWID,account.IP,account.SocialClub,$"{(mode==2?"SubscriptionPurchase":"VipPurchase")} (-{price} RedBucks)");
                if(mode==1||mode==2)
                {
                    int credited=result.Rb-priorRb+(mode==2?price:0);
                    if(credited>0)Core.GameLog.AccountLog(account.Login,account.HWID,account.IP,account.SocialClub,$"SubscriptionReward (+{credited} RedBucks)");
                }
            }
            catch(Exception e){Log.Write($"Reward notification failed: {e.GetType().Name}");}
            return result;
        }

        private static bool FlushPurchaseRb(ServerBD db,string login,int rb)
        {
            if(!DonateUpdateList.TryPeek(login,out var entry))return true;
            var exact=ReferralStore.ResolveLogin(db,login);
            return exact!=null&&entry.Value==rb&&db.Accounts.Where(a=>a.Login==exact).Set(a=>a.Redbucks,rb).Update()==1&&DonateUpdateList.Acknowledge(entry);
        }
        // Caller holds the name, auction and affected asset gates. The same lock
        // order as ordinary balance operations protects the commit and publication.
        public static RenameResult CommitRename(ExtPlayer player,string oldName,string newName,int price,int adminRank,int actorUuid,RenameScope scope,Func<RenameResult,bool> publish)
        {
            var account=player.GetAccountData();var character=player.GetCharacterData();var session=player.GetSessionData();
            if(account==null||character==null||session==null||price<0||publish==null||Core.Admin.IsServerStoping)return null;
            RenameResult result=null;
            lock(account)
            lock(character)
            lock(NeptuneEvo.MoneySystem.Bank.BalanceLock)
            {
                if(!session.IsConnect||!session.BalanceWritesOpen||session.Name!=oldName||!account.Chars.Contains(character.UUID)||
                    character.FirstName+"_"+character.LastName!=oldName||price>0&&account.RedBucks<price)return null;
                scope.Banks=NeptuneEvo.MoneySystem.Bank.Accounts.Where(x=>x.Value.Holder==oldName).Select(x=>x.Key).ToArray();
                if(!NeptuneEvo.MoneySystem.Bank.RenameBanksAvailable(scope.Banks)||NeptuneEvo.MoneySystem.Bank.Accounts.Values.Any(b=>b.Holder==newName))return null;
                WriteGate.Wait();bool started=false;
                try
                {
                    using var db=new ServerBD("MainDB");
                    if(price>0&&!FlushPurchaseRb(db,account.Login.ToLowerInvariant(),account.RedBucks))return null;
                    started=true;result=RenameStore.Change(db,account.Login,character.UUID,oldName,newName,account.RedBucks,price,adminRank,actorUuid,scope);
                    if(!result.Applied)return result;
                    if(price>0)account.RedBucks=result.Rb;
                    result.CachePublished=publish(result);
                    if(!result.CachePublished)session.BalanceWritesOpen=false;
                }
                catch(Exception e)
                {
                    if(started)session.BalanceWritesOpen=false;
                    Log.Write($"Rename transaction failed: {e.GetType().Name}",nLog.Type.Error);
                    if(result?.Applied==true){result.CachePublished=false;return result;}
                    return new RenameResult{Unknown=started};
                }
                finally{WriteGate.Release();}
            }
            if(price>0)try{Trigger.ClientEvent(player,"client.accountStore.Redbucks",result.Rb);Core.GameLog.AccountLog(account.Login,account.HWID,account.IP,account.SocialClub,$"Rename (-{price} RB)");}
            catch(Exception e){Log.Write($"Rename notification failed: {e.GetType().Name}");}
            return result;
        }

        public static CreatorPurchase BuyAppearanceEdit(ExtPlayer player,int price)
        {
            var account=player.GetAccountData();var character=player.GetCharacterData();var session=player.GetSessionData();
            if(account==null||character==null||session==null||price<=0||Core.Admin.IsServerStoping)return null;
            CreatorPurchase result;
            lock(account)
            lock(character)
            {
                if(!session.IsConnect||!session.BalanceWritesOpen||session.CreatorData.Inside||session.CuffedData.Cuffed||session.DeathData.InDeath||
                    character.DemorganTime!=0||character.ArrestTime!=0||!account.Chars.Contains(character.UUID))return null;
                WriteGate.Wait();bool started=false;
                try
                {
                    using var db=new ServerBD("MainDB");
                    if(!FlushPurchaseRb(db,account.Login.ToLowerInvariant(),account.RedBucks))return null;
                    started=true;result=CreatorStore.Purchase(db,account.Login,character.UUID,account.RedBucks,price,DateTime.Now);
                    if(result.Applied)account.RedBucks=result.Rb;
                }
                catch(Exception e)
                {
                    if(started)session.BalanceWritesOpen=false;
                    Log.Write($"Creator purchase failed: {e.GetType().Name}",nLog.Type.Error);return new CreatorPurchase{Unknown=started};
                }
                finally{WriteGate.Release();}
            }
            if(result.Applied)try{Trigger.ClientEvent(player,"client.accountStore.Redbucks",result.Rb);Core.GameLog.AccountLog(account.Login,account.HWID,account.IP,account.SocialClub,$"Creator (-{price} RB)");}
            catch(Exception e){Log.Write($"Creator notification failed: {e.GetType().Name}");}
            return result;
        }

        public static BattlePassClaim ClaimBattlePassReward(ExtPlayer player, BattlePass.Models.SeasonId season,
            BattlePass.Models.BattlePassReward award, bool premium, Func<int,string> itemData)
        {
            var account=player.GetAccountData();var character=player.GetCharacterData();var session=player.GetSessionData();
            var progress=player.BattlePassData;
            if(account==null||character==null||session==null||progress==null||award==null||Core.Admin.IsServerStoping)return null;
            bool Current()=>session.IsConnect&&session.BalanceWritesOpen&&ReferenceEquals(player.GetSessionData(),session)&&
                ReferenceEquals(player.GetCharacterData(),character)&&ReferenceEquals(player.GetAccountData(),account)&&ReferenceEquals(player.BattlePassData,progress)&&account.Chars.Contains(character.UUID);
            BattlePassClaim result=null;
            lock(account)
            lock(character)
            lock(Chars.WarehouseCache.Gate(character.UUID))
            {
                if(!Current()||character.Money<0||character.Money>int.MaxValue||account.ReferralVipUncertain||character.PurchaseProgressUncertain||
                    Chars.InventoryAccess.IsBlocked(WarehouseStore.LocationName(character.UUID)))return null;
                if(!WriteGate.Wait(2000))return null;
                bool started=false;
                try
                {
                    using var db=new ServerBD("MainDB");
                    if(!FlushWalletSnapshot(db,character.UUID,character.Money)||!FlushPurchaseRb(db,account.Login.ToLowerInvariant(),account.RedBucks)||!Current())return null;
                    started=true;
                    result=BattlePassClaimStore.Claim(db,account.Login,character.UUID,season,character.Gender,progress.Lvl,progress.Exp,
                        progress.IsPremium,award,premium,(int)character.Money,account.RedBucks,character.EarnedMoney,account.VipLvl,account.VipDate,
                        Chars.WarehouseCache.Reserved(character.UUID),itemData,DateTime.Now);
                    if(!result.Applied&&!result.Already)return result;
                    progress.TookReward=result.Free;progress.TookRewardPremium=result.Premium;
                    if(!result.Applied)return result;
                    character.Money=result.Cash;character.EarnedMoney=result.Earned;
                    account.RedBucks=result.Rb;account.VipLvl=result.Rank;account.VipDate=result.VipDate;
                    foreach(var item in result.Items)if(!Chars.WarehouseCache.Publish(character.UUID,item))result.CachePublished=false;
                    if(!result.CachePublished){session.BalanceWritesOpen=false;Chars.InventoryAccess.Block(WarehouseStore.LocationName(character.UUID));}
                }
                catch(Exception e)
                {
                    if(started){session.BalanceWritesOpen=false;account.ReferralVipUncertain=true;character.PurchaseProgressUncertain=true;Chars.InventoryAccess.Block(WarehouseStore.LocationName(character.UUID));}
                    Log.Write($"Battle Pass reward failed: {e.GetType().Name}",nLog.Type.Error);
                    if(result?.Applied==true){result.CachePublished=false;return result;}
                    return new BattlePassClaim{Unknown=started};
                }
                finally{WriteGate.Release();}
            }
            if(!Current())return result;
            try
            {
                Trigger.ClientEvent(player,"client.charStore.Money",result.Cash);
                Trigger.ClientEvent(player,"client.accountStore.Redbucks",result.Rb);
                Trigger.ClientEvent(player,"client.accountStore.Vip",result.Rank);
                Trigger.ClientEvent(player,"client.accountStore.VipDate",result.VipDate.ToString("s"),true);
                Core.GameLog.AccountLog(account.Login,account.HWID,account.IP,account.SocialClub,$"BattlePassReward:{(int)season}:{premium}:{award.Id}");
            }
            catch(Exception e){Log.Write($"Battle Pass reward notification failed: {e.GetType().Name}");}
            return result;
        }

        public static CaseClaim ClaimCaseReward(ExtPlayer player,string round,int index,bool sell)
        {
            var account=player.GetAccountData();var character=player.GetCharacterData();var session=player.GetSessionData();
            if(account==null||character==null||session==null)return null;
            CaseClaim result=null;
            int previousLevel;
            lock(account)
            lock(character)
            lock(Chars.WarehouseCache.Gate(character.UUID))
            {
                if(!session.BalanceWritesOpen||character.LicenseStateUncertain||character.PurchaseProgressUncertain||!character.PersistedProgressLevel.HasValue||!character.PersistedProgressExp.HasValue||!account.Chars.Contains(character.UUID)||character.Money<0||character.Money>int.MaxValue||
                    Chars.InventoryAccess.IsBlocked(WarehouseStore.LocationName(character.UUID)))return null;
                previousLevel=character.LVL;
                WriteGate.Wait();bool started=false;
                try
                {
                    using var db=new ServerBD("MainDB");
                    if(!FlushWalletSnapshot(db,character.UUID,character.Money)||!FlushPurchaseRb(db,account.Login.ToLowerInvariant(),account.RedBucks))return null;
                    started=true;
                    result=CaseRewardStore.Claim(db,account.Login,character.UUID,round,index,sell,(int)character.Money,account.RedBucks,
                        character.LVL,character.EXP,character.EarnedMoney,account.VipLvl,account.VipDate,character.Licenses,
                        id=>Chars.Repository.ItemsInfo.TryGetValue((Chars.Models.ItemId)id,out var info)?info.Stack:0,
                        Chars.WarehouseCache.Reserved(character.UUID),DateTime.Now,character.LicensePersistenceBaseline,character.PersistedProgressLevel,character.PersistedProgressExp);
                    if(!result.Applied)
                    {
                        if(result.LicenseConflict){session.BalanceWritesOpen=false;character.LicenseStateUncertain=true;}
                        if(result.ProgressConflict){session.BalanceWritesOpen=false;character.PurchaseProgressUncertain=true;}
                        return result;
                    }
                    account.RedBucks=result.Rb;account.VipLvl=result.Rank;account.VipDate=result.VipDate;
                    character.Money=result.Cash;character.EXP=result.Exp;character.LVL=result.Level;character.PersistedProgressLevel=result.Level;character.PersistedProgressExp=result.Exp;character.Licenses=result.Licenses;character.LicensePersistenceBaseline=LicenseSnapshotRules.Normalize(result.Licenses);character.EarnedMoney=result.Earned;
                    foreach(var item in result.Items)if(!Chars.WarehouseCache.Publish(character.UUID,item))result.CachePublished=false;
                    if(!result.CachePublished){session.BalanceWritesOpen=false;Chars.InventoryAccess.Block(WarehouseStore.LocationName(character.UUID));}
                    if(sell&&result.Prize.Kind=="sim"&&result.Prize.Sell>0)
                    {
                        int number=result.Prize.Amount;string sim=number.ToString();
                        if(!db.Characters.Any(c=>c.Sim==number)&&!db.ItemsData.Any(i=>i.ItemId==271&&i.ItemData==sim)&&
                            !db.GetTable<CaseRewardRow>().Any(r=>!r.Claimed&&r.Sim==number))Players.Phone.Sim.Repository.Remove(number);
                    }
                }
                catch(Exception e)
                {
                    if(started){session.BalanceWritesOpen=false;account.ReferralVipUncertain=true;character.PurchaseProgressUncertain=true;
                        Chars.InventoryAccess.Block(WarehouseStore.LocationName(character.UUID));}
                    Log.Write($"Case reward failed: {e.GetType().Name}",nLog.Type.Error);
                    if(result?.Applied==true){result.CachePublished=false;return result;}
                    return new CaseClaim{Unknown=started};
                }
                finally{WriteGate.Release();}
            }
            if(!session.IsConnect||!ReferenceEquals(player.GetSessionData(),session)||!ReferenceEquals(player.GetCharacterData(),character)||
                !ReferenceEquals(player.GetAccountData(),account))return result;
            try
            {
                Trigger.ClientEvent(player,"client.accountStore.Redbucks",result.Rb);
                Trigger.ClientEvent(player,"client.accountStore.Vip",result.Rank);
                Trigger.ClientEvent(player,"client.accountStore.VipDate",result.VipDate.ToString("s"),true);
                Trigger.ClientEvent(player,"client.charStore.Money",result.Cash);
                Chars.UpdateData.PublishDurableProgress(player,account,character,session,previousLevel);
                Core.GameLog.AccountLog(account.Login,account.HWID,account.IP,account.SocialClub,$"CaseReward:{round}:{index}");
            }
            catch(Exception e){Log.Write($"Case reward notification failed: {e.GetType().Name}");}
            return result;
        }

        public static PackageResult BuyPackage(ExtPlayer player,int index,int price,int cashGrant)
        {
            var account=player.GetAccountData();var character=player.GetCharacterData();var session=player.GetSessionData();
            var def=PackageStore.Define(index);
            if(account==null||character==null||session==null||def==null||price<=0||cashGrant<0||Core.Admin.IsServerStoping)return null;
            PackageResult result=null;int previousLevel;bool vehiclePublished=false;
            lock(account)
            lock(character)
            lock(Chars.WarehouseCache.Gate(character.UUID))
            {
                if(!session.IsConnect||!session.BalanceWritesOpen||character.LicenseStateUncertain||character.PurchaseProgressUncertain||!character.PersistedProgressLevel.HasValue||!character.PersistedProgressExp.HasValue||!account.Chars.Contains(character.UUID)||character.Money<0||character.Money>int.MaxValue||
                    Chars.InventoryAccess.IsBlocked(WarehouseStore.LocationName(character.UUID)))return null;
                int maxCars=NeptuneEvo.Houses.GarageManager.MaxGarageCars;string components=null;
                if(def.Vehicle!=null)
                {
                    var house=NeptuneEvo.Houses.HouseManager.GetHouse(player,true);
                    if(house!=null)
                    {
                        var garage=house.GetGarageData();
                        if(garage==null||!NeptuneEvo.Houses.GarageManager.GarageTypes.TryGetValue(garage.Type,out var type))return null;
                        maxCars=Math.Min(maxCars,type.MaxCars);
                    }
                    if(Core.VehicleManager.GetVehiclesCarCountToPlayer(session.Name)>=maxCars)return null;
                    components=Newtonsoft.Json.JsonConvert.SerializeObject(new VehicleData.Models.VehicleCustomization
                    {PrimColor=new GTANetworkAPI.Color(225,225,225),SecColor=new GTANetworkAPI.Color(225,225,225)});
                }
                previousLevel=character.LVL;
                WriteGate.Wait();bool started=false;
                try
                {
                    using var db=new ServerBD("MainDB");
                    if(!FlushWalletSnapshot(db,character.UUID,character.Money)||!FlushPurchaseRb(db,account.Login.ToLowerInvariant(),account.RedBucks))return null;
                    started=true;
                    lock(Core.VehicleManager.PlateCacheGate)
                    {
                        result=PackageStore.Buy(db,account.Login,character.UUID,session.Name,(int)character.Money,account.RedBucks,account.Unique,
                            account.VipLvl,account.VipDate,character.LVL,character.EXP,character.EarnedMoney,character.Licenses,index,price,cashGrant,maxCars,components,
                            VehicleModel.AirAutoRoom.isAirCar,id=>Chars.Repository.ItemsInfo.TryGetValue((Chars.Models.ItemId)id,out var info)?info.Stack:0,
                            Chars.WarehouseCache.Reserved(character.UUID),DateTime.Now,character.LicensePersistenceBaseline,character.PersistedProgressLevel,character.PersistedProgressExp);
                        if(!result.Applied)
                        {
                            if(result.LicenseConflict){session.BalanceWritesOpen=false;character.LicenseStateUncertain=true;}
                            if(result.ProgressConflict){session.BalanceWritesOpen=false;character.PurchaseProgressUncertain=true;}
                            return result;
                        }
                        account.RedBucks=result.Rb;account.Unique=result.Unique;account.VipLvl=result.Rank;account.VipDate=result.VipDate;
                        character.Money=result.Cash;character.EXP=result.Exp;character.LVL=result.Level;character.PersistedProgressLevel=result.Level;character.PersistedProgressExp=result.Exp;character.Licenses=result.Licenses;character.LicensePersistenceBaseline=LicenseSnapshotRules.Normalize(result.Licenses);character.EarnedMoney=result.Earned;
                        foreach(var item in result.Items)
                            if(!Chars.WarehouseCache.Publish(character.UUID,item))result.CachePublished=false;
                        if(result.Vehicle!=null)
                        {
                            vehiclePublished=Core.VehicleManager.PublishPackageVehicle(result.Vehicle);
                            if(!vehiclePublished)result.CachePublished=false;
                        }
                    }
                    if(!result.CachePublished)
                    {
                        session.BalanceWritesOpen=false;Chars.InventoryAccess.Block(WarehouseStore.LocationName(character.UUID));
                    }
                }
                catch(Exception e)
                {
                    if(started)
                    {
                        session.BalanceWritesOpen=false;account.PurchaseStateUncertain=true;account.ReferralVipUncertain=true;character.PurchaseProgressUncertain=true;
                        Chars.InventoryAccess.Block(WarehouseStore.LocationName(character.UUID));
                    }
                    Log.Write($"Package purchase failed: {e.GetType().Name}",nLog.Type.Error);
                    if(result?.Applied==true) {result.CachePublished=false;return result;}
                    return new PackageResult{Unknown=started};
                }
                finally{WriteGate.Release();}
            }
            if(!session.IsConnect||!ReferenceEquals(player.GetSessionData(),session)||!ReferenceEquals(player.GetCharacterData(),character)||
                !ReferenceEquals(player.GetAccountData(),account))return result;
            try
            {
                Trigger.ClientEvent(player,"client.accountStore.Redbucks",result.Rb);
                Trigger.ClientEvent(player,"client.accountStore.Unique",result.Unique,true);
                Trigger.ClientEvent(player,"client.accountStore.Vip",result.Rank);
                Trigger.ClientEvent(player,"client.accountStore.VipDate",result.VipDate.ToString("s"),true);
                Trigger.ClientEvent(player,"client.charStore.Money",result.Cash);
                Chars.UpdateData.PublishDurableProgress(player,account,character,session,previousLevel);
                Core.GameLog.AccountLog(account.Login,account.HWID,account.IP,account.SocialClub,$"Package:{index} (-{result.Price} RB)");
                if(vehiclePublished)Core.VehicleManager.NotifyPackageVehicle(player,result.Vehicle.Number,result.Vehicle.Model);
            }
            catch(Exception e){Log.Write($"Package notification failed: {e.GetType().Name}");}
            return result;
        }

        public static PurchaseResult BuyCharacterSlot(ExtPlayer player,int slot,int price)
        {
            var account=player.GetAccountData();var session=player.GetSessionData();
            if(account==null||session==null||player.IsCharacterData()||Core.Admin.IsServerStoping)return null;
            PurchaseResult result;
            lock(account)
            {
                if(!session.IsConnect||!session.BalanceWritesOpen||slot<0||slot>=account.Chars.Count||slot>=9||
                    (!Main.ServerSettings.IsMerger&&slot>=3)||account.Chars[slot]!=-2)return null;
                WriteGate.Wait();bool started=false;
                try
                {
                    using var db=new ServerBD("MainDB");
                    if(!FlushPurchaseRb(db,account.Login.ToLowerInvariant(),account.RedBucks))return null;
                    started=true;
                    result=PurchaseStore.BuySlot(db,account.Login,slot,Main.ServerSettings.IsMerger,account.RedBucks,price,account.VipLvl,account.VipDate,DateTime.Now);
                    if(!result.Applied)return result;
                    account.Chars[slot]=-1;account.RedBucks=result.Rb;account.VipLvl=result.VipRank;account.VipDate=result.VipDate;
                }
                catch(Exception e)
                {
                    if(started){session.BalanceWritesOpen=false;account.PurchaseStateUncertain=true;account.ReferralVipUncertain=true;}
                    Log.Write($"Slot purchase failed: {e.GetType().Name}",nLog.Type.Error);return null;
                }
                finally{WriteGate.Release();}
            }
            try
            {
                Trigger.ClientEvent(player,"client.accountStore.Redbucks",result.Rb);
                Trigger.ClientEvent(player,"client.accountStore.Vip",result.VipRank);
                Trigger.ClientEvent(player,"client.accountStore.VipDate",result.VipDate.ToString("s"),true);
                Core.GameLog.AccountLog(account.Login,account.HWID,account.IP,account.SocialClub,$"CharacterSlot:{slot} (-{price} RB)");
            }
            catch(Exception e){Log.Write($"Slot notification failed: {e.GetType().Name}");}
            return result;
        }

        public static PurchaseResult BuyFirstSim(ExtPlayer player,int price,int number)
        {
            var account=player.GetAccountData();var character=player.GetCharacterData();var session=player.GetSessionData();
            if(price<=0||!PurchaseStore.ValidSimNumber(number)||!Chars.Repository.FirstSimActor(player,account,character,session))return null;
            string owner="char_"+character.UUID;
            PurchaseResult result=null;
            lock(Chars.Repository.InventoryDragGate)
            lock(account)
            lock(character)
            lock(Chars.WarehouseCache.Gate(owner))
            lock(Chars.WarehouseCache.Gate(character.UUID))
            {
                if(!Chars.Repository.FirstSimActor(player,account,character,session)||character.Money<0||character.Money>int.MaxValue)return null;
                WriteGate.Wait();bool started=false;
                try
                {
                    using var db=new ServerBD("MainDB");
                    if(!FlushWalletSnapshot(db,character.UUID,character.Money)||!FlushPurchaseRb(db,account.Login.ToLowerInvariant(),account.RedBucks))return null;
                    var scopes=SimStore.OwnedItemScopes(db,character.UUID);
                    var rows=db.ItemsData.Where(x=>scopes.Contains(x.DataId.ToLower())).ToArray();
                    if(!Items.CommitClear(rows,scopes,()=>
                    {
                        if(!Chars.Repository.FirstSimActor(player,account,character,session))return false;
                        started=true;
                        result=PurchaseStore.BuyItem(db,account.Login,character.UUID,(int)character.Money,account.RedBucks,account.Unique,
                            null,0,price,false,(int)Chars.Models.ItemId.SimCard,1,1,number.ToString(),Array.Empty<int>(),ActivateFirstSim:true);
                        return result.Applied;
                    },n=>n!=null&&scopes.Contains(n.ToLowerInvariant())))return result;
                    if(result.ActivatedSim!=number||result.Items.Count!=0)throw new InvalidOperationException("Committed premium SIM scope changed.");
                    account.RedBucks=result.Rb;
                    Chars.Repository.PublishFirstSim(player,account,character,session,number);
                }
                catch(Exception e)
                {
                    if(started){session.BalanceWritesOpen=false;account.PurchaseStateUncertain=true;Chars.Repository.FreezeFirstSim(character,number);}
                    Log.Write($"Premium SIM purchase needs reconciliation: {e.GetType().Name}",nLog.Type.Error);return null;
                }
                finally{WriteGate.Release();}
            }
            try
            {
                if(ReferenceEquals(player.GetCharacterData(),character)&&ReferenceEquals(player.GetSessionData(),session))
                    Trigger.ClientEvent(player,"client.accountStore.Redbucks",result.Rb);
                Core.GameLog.AccountLog(account.Login,account.HWID,account.IP,account.SocialClub,$"FirstSim:{number} (-{result.Price} RB)");
            }
            catch(Exception e){Log.Write($"Premium SIM notification failed: {e.GetType().Name}");}
            return result;
        }

        public static bool? CommitSimNumberChange(ExtPlayer player,int actor,int oldNumber,int number,int price)
        {
            var account=player.GetAccountData();var character=player.GetCharacterData();var session=player.GetSessionData();
            bool Current()=>character!=null&&character.UUID==actor&&Chars.Repository.NumberChangeActor(player,account,character,session,oldNumber);
            if(!Current()||!SimNumberChangeStore.TryPrice(number,out int expected)||price!=expected)return false;
            string owner="char_"+actor;
            lock(Chars.Repository.InventoryDragGate)
            lock(account)
            lock(character)
            lock(Chars.WarehouseCache.Gate(owner))
            lock(Chars.WarehouseCache.Gate(actor))
            {
                if(!Current()||account.RedBucks<price)return false;
                WriteGate.Wait();bool started=false;
                try
                {
                    using var db=new ServerBD("MainDB");
                    if(!FlushPurchaseRb(db,account.Login.ToLowerInvariant(),account.RedBucks))return false;
                    var scopes=SimStore.OwnedItemScopes(db,actor);
                    var rows=db.ItemsData.Where(x=>scopes.Contains(x.DataId.ToLower())).ToArray();
                    int oldRb=account.RedBucks;
                    if(!Items.CommitClear(rows,scopes,()=>
                    {
                        if(!Current()||account.RedBucks!=oldRb)return false;
                        started=true;
                        return SimNumberChangeStore.Change(db,account.Login,actor,oldNumber,number,oldRb,price,DateTime.UtcNow);
                    },n=>n!=null&&scopes.Contains(n.ToLowerInvariant())))return false;
                    account.RedBucks=oldRb-price;
                    Chars.Repository.PublishChangedSim(player,account,character,session,oldNumber,number);
                }
                catch(Exception e)
                {
                    if(started){session.BalanceWritesOpen=false;account.PurchaseStateUncertain=true;
                        Chars.Repository.FreezeFirstSim(character,oldNumber);Chars.Repository.FreezeFirstSim(character,number);}
                    Log.Write($"SIM number change needs reconciliation: {e.GetType().Name}",nLog.Type.Error);return started?(bool?)null:false;
                }
                finally{WriteGate.Release();}
            }
            try
            {
                if(ReferenceEquals(player.GetCharacterData(),character)&&ReferenceEquals(player.GetSessionData(),session))
                    Trigger.ClientEvent(player,"client.accountStore.Redbucks",account.RedBucks);
                Core.GameLog.AccountLog(account.Login,account.HWID,account.IP,account.SocialClub,$"SimNumberChange:{oldNumber}->{number} (-{price} RB)");
            }
            catch(Exception e){Log.Write($"SIM change notification failed: {e.GetType().Name}");}
            return true;
        }

        public static PurchaseResult BuyInventoryItem(ExtPlayer player,int price,bool cashPayment,Chars.Models.ItemId id,int count,string data="",string category=null,int index=0)
            =>id==Chars.Models.ItemId.SimCard?null:CommitOrdinaryPurchase(player,price,cashPayment,id,count,data,category,index,false);
        public static PurchaseResult BuyWarnRemoval(ExtPlayer player,int price)
            =>CommitOrdinaryPurchase(player,price,false,Chars.Models.ItemId.Debug,0,"",null,0,true);

        private static PurchaseResult CommitOrdinaryPurchase(ExtPlayer player,int price,bool cashPayment,Chars.Models.ItemId id,int count,string data,string category,int index,bool warn)
        {
            var account=player.GetAccountData();var character=player.GetCharacterData();var session=player.GetSessionData();
            if(account==null||character==null||session==null||price<=0||Core.Admin.IsServerStoping)return null;
            int stack=0;
            if(!warn)
            {
                if(!Chars.Repository.ItemsInfo.TryGetValue(id,out var info)||id==Chars.Models.ItemId.Debug||count<=0)return null;
                stack=info.Stack;
            }
            PurchaseResult result;
            lock(account)
            lock(character)
            lock(Chars.WarehouseCache.Gate(character.UUID))
            {
                if(!session.IsConnect||!session.BalanceWritesOpen||!account.Chars.Contains(character.UUID)||character.Money<0||
                    character.Money>int.MaxValue||(!warn&&Chars.InventoryAccess.IsBlocked(WarehouseStore.LocationName(character.UUID))))return null;
                WriteGate.Wait();bool started=false;
                try
                {
                    using var db=new ServerBD("MainDB");
                    if(!FlushWalletSnapshot(db,character.UUID,character.Money)||!FlushPurchaseRb(db,account.Login.ToLowerInvariant(),account.RedBucks))return null;
                    started=true;
                    if(warn)
                        result=PurchaseStore.RemoveWarn(db,account.Login,character.UUID,account.RedBucks,price,character.Warns);
                    else
                        result=PurchaseStore.BuyItem(db,account.Login,character.UUID,(int)character.Money,account.RedBucks,account.Unique,
                            category,index,price,cashPayment,(int)id,count,stack,data,Chars.WarehouseCache.Reserved(character.UUID));
                    if(!result.Applied)return result;
                    account.RedBucks=result.Rb;
                    if(warn)character.Warns=result.Warns;
                    else
                    {
                        character.Money=result.Cash;
                        if(category!=null)account.Unique=result.Unique;
                        foreach(var item in result.Items)Chars.WarehouseCache.Publish(character.UUID,item);
                    }
                }
                catch(Exception e)
                {
                    if(started){session.BalanceWritesOpen=false;account.PurchaseStateUncertain=true;if(warn)character.PurchaseWarnUncertain=true;}
                    Log.Write($"Purchase persistence failed: {e.GetType().Name}",nLog.Type.Error);return null;
                }
                finally{WriteGate.Release();}
            }
            try
            {
                Trigger.ClientEvent(player,"client.accountStore.Redbucks",result.Rb);
                Trigger.ClientEvent(player,"client.charStore.Money",character.Money);
                if(category!=null)Trigger.ClientEvent(player,"client.accountStore.Unique",account.Unique,true);
                string operation=warn?"WarnRemoval":$"PurchasedItem:{id}x{count}";
                if(cashPayment)Core.GameLog.Money($"player({character.UUID})","system",result.Price,operation);
                else Core.GameLog.AccountLog(account.Login,account.HWID,account.IP,account.SocialClub,$"{operation} (-{result.Price} RB)");
            }
            catch(Exception e){Log.Write($"Purchase notification failed: {e.GetType().Name}");}
            return result;
        }

        public static bool CommitDiscountDebit(ExtPlayer player,string category,int index,int price)
        {
            var account=player.GetAccountData();var session=player.GetSessionData();
            if(account==null||session==null||price<=0||!session.IsConnect||!session.BalanceWritesOpen||Core.Admin.IsServerStoping)return false;
            PurchaseResult result;
            lock(account)
            {
                if(!session.IsConnect||!session.BalanceWritesOpen)return false;
                WriteGate.Wait();bool started=false;
                try
                {
                    using var db=new ServerBD("MainDB");
                    if(!FlushPurchaseRb(db,account.Login.ToLowerInvariant(),account.RedBucks))return false;
                    started=true;
                    result=PurchaseStore.Debit(db,account.Login,account.RedBucks,account.Unique,category,index,price);
                    if(!result.Applied)return false;
                    account.RedBucks=result.Rb;account.Unique=result.Unique;
                }
                catch(Exception e)
                {
                    if(started){session.BalanceWritesOpen=false;account.PurchaseStateUncertain=true;}
                    Log.Write($"Discount purchase failed: {e.GetType().Name}",nLog.Type.Error);return false;
                }
                finally{WriteGate.Release();}
            }
            try
            {
                Trigger.ClientEvent(player,"client.accountStore.Redbucks",result.Rb);
                Trigger.ClientEvent(player,"client.accountStore.Unique",result.Unique,true);
                Core.GameLog.AccountLog(account.Login,account.HWID,account.IP,account.SocialClub,$"DiscountPurchase:{category}:{index} (-{result.Price} RB)");
            }
            catch(Exception e){Log.Write($"Discount notification failed: {e.GetType().Name}");}
            return true;
        }

        // The relationship/name gate and any surname asset locks are held by
        // Character.Change.Repository. Both online character/account locks use
        // a deterministic order, then the bank and wallet writer gates.
        internal static WeddingResult CommitWedding(ExtPlayer player,ExtPlayer target,int payerUuid,string payerName,int partnerUuid,
            string partnerName,int surname,bool divorce,bool solo,RenameScope scope,string renameOld,string renameNew,Func<WeddingResult,bool> publish)
        {
            var account=player.GetAccountData();var character=player.GetCharacterData();var session=player.GetSessionData();
            var otherAccount=target?.GetAccountData();var other=target?.GetCharacterData();var otherSession=target?.GetSessionData();
            if(account==null||character==null||session==null||publish==null||Core.Admin.IsServerStoping||
                (!divorce&&target==null)||(target!=null&&(other==null||otherAccount==null||otherSession==null)))return new WeddingResult();
            var secondAccount=otherAccount??account;
            bool swapAccounts=StringComparer.OrdinalIgnoreCase.Compare(account.Login,secondAccount.Login)>0;
            var secondCharacter=other??character;
            bool swapCharacters=character.UUID>secondCharacter.UUID;
            lock(swapAccounts?secondAccount:account)
            lock(swapAccounts?account:secondAccount)
            lock(swapCharacters?secondCharacter:character)
            lock(swapCharacters?character:secondCharacter)
            lock(NeptuneEvo.MoneySystem.Bank.BalanceLock)
            {
                if(!session.IsConnect||!session.BalanceWritesOpen||character.WeddingStateUncertain||character.UUID!=payerUuid||
                    session.Name!=payerName||player.GetCharacterData()!=character||player.GetAccountData()!=account||
                    !account.Chars.Contains(payerUuid)||character.Money<0||character.Money>int.MaxValue||
                    character.WeddingUUID!=(divorce?partnerUuid:0)||
                    (target!=null&&(!otherSession.IsConnect||!otherSession.BalanceWritesOpen||other.WeddingStateUncertain||
                        other.UUID!=partnerUuid||otherSession.Name!=partnerName||target.GetCharacterData()!=other||
                        target.GetAccountData()!=otherAccount||!otherAccount.Chars.Contains(partnerUuid)||
                        other.WeddingUUID!=(divorce?payerUuid:0))))return new WeddingResult();
                if(scope!=null)
                {
                    scope.Banks=NeptuneEvo.MoneySystem.Bank.Accounts.Where(x=>x.Value.Holder==renameOld).Select(x=>x.Key).ToArray();
                    if(!NeptuneEvo.MoneySystem.Bank.RenameBanksAvailable(scope.Banks)||
                        NeptuneEvo.MoneySystem.Bank.Accounts.Values.Any(b=>b.Holder==renameNew))return new WeddingResult();
                }
                WriteGate.Wait();bool started=false;WeddingResult result=null;
                void Freeze()
                {
                    session.BalanceWritesOpen=false;character.WeddingStateUncertain=true;
                    if(other!=null&&otherSession!=null){other.WeddingStateUncertain=true;otherSession.BalanceWritesOpen=false;}
                }
                try
                {
                    using var db=new ServerBD("MainDB");
                    if(!FlushWalletSnapshot(db,payerUuid,character.Money))return new WeddingResult();
                    started=true;
                    result=divorce
                        ?WeddingStore.Divorce(db,account.Login,payerUuid,payerName,partnerUuid,partnerName,(int)character.Money,solo)
                        :WeddingStore.Marry(db,account.Login,payerUuid,payerName,otherAccount.Login,partnerUuid,partnerName,(int)character.Money,surname,scope);
                    if(!result.Applied)return result;
                    character.Money=result.Cash;
                    result.CachePublished=publish(result);
                    if(!result.CachePublished)Freeze();
                    if(result.Rename!=null)result.Rename.CachePublished=result.CachePublished;
                    return result;
                }
                catch(Exception e)
                {
                    if(started)Freeze();
                    Log.Write($"Wedding relationship persistence failed: {e.GetType().Name}",nLog.Type.Error);
                    if(result?.Applied==true){result.CachePublished=false;if(result.Rename!=null)result.Rename.CachePublished=false;return result;}
                    return new WeddingResult{Unknown=started};
                }
                finally{WriteGate.Release();}
            }
        }

        // Reward ledger, receipt and RB balance commit atomically using the
        // same account -> character -> writer gate order as every purchase.
        internal static DailyOnlineRewardSnapshot CommitDailyOnlineReward(PassivePlaytimeState state, DailyOnlineBatch batch, bool final)
        {
            var account=state.Account;var character=state.Character;var session=state.Session;var daily=state.DailyReward;
            bool Current()=>PassiveProgressRuntime.ExactActor(state)&&
                (final ? !session.IsConnect&&daily.Closed&&daily.WritableAtClose
                       : session.IsConnect&&(session.BalanceWritesOpen||daily.Uncertain)&&!Core.Admin.IsServerStoping);
            lock(account)
            lock(character)
            {
                if(!Current()||!account.Chars.Contains(character.UUID))return null;
                if(!WriteGate.Wait(final?5000:2000))return null;
                bool started=false;
                try
                {
                    if(!Current())return null;
                    var login=account.Login.ToLowerInvariant();
                    using var db=new ServerBD("MainDB");
                    if(!FlushPurchaseRb(db,login,account.RedBucks))return null;
                    DailyOnlineRewardSnapshot result=null;
                    for(int attempt=0;attempt<2;attempt++)
                    {
                        try
                        {
                            started=true;
                            result=DailyOnlineRewardStore.Commit(db,login,character.UUID,account.RedBucks,batch.Day,batch.Token,batch.Milliseconds);
                            break;
                        }
                        catch when(attempt==0) { /* retry only the identical durable receipt token */ }
                    }
                    if(result==null)return null;
                    account.RedBucks=result.Balance;
                    if(result.Credit>0)
                    {
                        character.Achievements[16]=true;
                        try{Core.GameLog.AccountLog(account.Login,account.HWID,account.IP,account.SocialClub,$"Награда за активный онлайн (+{result.Credit} RedBucks)");}
                        catch(Exception e){Log.Write($"Daily online reward log failed: {e.GetType().Name}");}
                    }
                    // If an earlier unknown operation froze the session, leave
                    // it frozen until reconnect, but preserve any earned time
                    // and allow final settlement of the same captured state.
                    return result;
                }
                catch(Exception e)
                {
                    if(started){daily.Uncertain=true;session.BalanceWritesOpen=false;}
                    Log.Write($"Daily online reward persistence failed: {e.GetType().Name}",nLog.Type.Error);
                    return null;
                }
                finally{WriteGate.Release();}
            }
        }

        // A confirmed wallet purchase or payout must never race a queued old snapshot.
        // Preserve the established account -> character -> writer order used by
        // case/package XP grants. Passive time is never derived from wall clock or PayDay.
        internal static PassiveCommitResult CommitPassiveProgress(PassivePlaytimeState state, int elapsed, bool final)
        {
            var account=state.Account;var character=state.Character;var session=state.Session;
            bool IsCurrent() => PassiveProgressRuntime.ExactActor(state) &&
                (final ? !session.IsConnect && state.Clock.Closed && state.WritableAtClose
                       : session.IsConnect && session.BalanceWritesOpen && !Core.Admin.IsServerStoping);
            void Freeze()
            {
                character.PurchaseProgressUncertain=true;
                session.BalanceWritesOpen=false;
            }
            lock(account)
            lock(character)
            {
                if (!IsCurrent()) return new PassiveCommitResult(PassiveWriteOutcome.Retry);
                if (character.PurchaseProgressUncertain || !character.PersistedProgressLevel.HasValue ||
                    !character.PersistedProgressExp.HasValue || !account.Chars.Contains(character.UUID))
                {
                    Freeze();
                    return new PassiveCommitResult(PassiveWriteOutcome.Unknown);
                }
                if (!WriteGate.Wait(final ? 5000 : 2000)) return new PassiveCommitResult(PassiveWriteOutcome.Retry);
                bool transactionStarted=false;
                try
                {
                    if (!IsCurrent()) return new PassiveCommitResult(PassiveWriteOutcome.Retry);
                    using var db=new ServerBD("MainDB");
                    transactionStarted=true;
                    int previous=character.LVL;
                    var status=PassiveProgressStore.Commit(db,account.Login,character.UUID,
                        character.PersistedProgressLevel.Value,character.PersistedProgressExp.Value,
                        character.LVL,character.EXP,character.PassiveXpMilliseconds,character.PassiveXpRevision,elapsed,out var result,out var revision);
                    if (status!=PassiveStoreStatus.Applied)
                    {
                        Freeze(); // durable mismatch: do not overwrite a newer snapshot or retry
                        return new PassiveCommitResult(PassiveWriteOutcome.Unknown);
                    }
                    // Publish ONLY the exact captured object after confirmed commit. Disconnect
                    // waits for the account/character locks before its ordinary snapshot.
                    character.LVL=result.Level;character.EXP=result.Exp;
                    character.PersistedProgressLevel=result.Level;character.PersistedProgressExp=result.Exp;
                    character.PassiveXpMilliseconds=result.Remainder;character.PassiveXpRevision=revision;
                    return new PassiveCommitResult(PassiveWriteOutcome.Applied,previous,result.Earned);
                }
                catch(Exception e)
                {
                    if(transactionStarted)Freeze(); // commit acknowledgement may have been lost
                    Log.Write($"Passive XP persistence failed: {e.GetType().Name}",nLog.Type.Error);
                    return new PassiveCommitResult(transactionStarted ? PassiveWriteOutcome.Unknown : PassiveWriteOutcome.Retry);
                }
                finally{WriteGate.Release();}
            }
        }

        // Exact per-session driving exam writes. Keep the existing account -> character ->
        // WriteGate order; flush an earlier wallet snapshot before either durable transition.
        internal static ExamStoreStatus CommitDrivingExam(ExtPlayer player,
            NeptuneEvo.Accounts.Models.AccountData account, NeptuneEvo.Character.Models.CharacterData character,
            NeptuneEvo.Players.Models.SessionData session, int category, int price, bool award)
        {
            if (account == null || character == null || session == null || category < 0 || category >= 3 ||
                (!award && price <= 0)) return ExamStoreStatus.Rejected;
            bool IsCurrent() => ReferenceEquals(player.GetAccountData(), account) &&
                ReferenceEquals(player.GetCharacterData(), character) && ReferenceEquals(player.GetSessionData(), session) &&
                session.IsConnect && session.BalanceWritesOpen && !Core.Admin.IsServerStoping;
            ExamStoreStatus result = ExamStoreStatus.Rejected;
            int cashAfter = 0;
            lock (account)
            lock (character)
            {
                if (!IsCurrent() || !account.Chars.Contains(character.UUID) ||
                    character.PurchaseProgressUncertain || character.LicenseStateUncertain || character.Licenses == null ||
                    character.Licenses.Count < 8 || character.Licenses.Count > 32 || (!award && character.Licenses[category]) ||
                    character.Money < 0 || character.Money > int.MaxValue) return result;
                if (!award && (price > character.Money || Main.LicPrices == null ||
                    category >= Main.LicPrices.Length || Main.LicPrices[category] != price)) return result;
                WriteGate.Wait(); bool transactionStarted = false;
                try
                {
                    if (!IsCurrent()) return result;
                    using var db = new ServerBD("MainDB");
                    if (!FlushWalletSnapshot(db, character.UUID, character.Money) || !IsCurrent()) return result;
                    transactionStarted = true;
                    System.Collections.Generic.List<bool> committed;
                    result = award
                        ? DrivingExamStore.Award(db, account.Login, character.UUID, (int)character.Money, category,
                            character.LicensePersistenceBaseline, character.Licenses, out committed)
                        : DrivingExamStore.Pay(db, account.Login, character.UUID, (int)character.Money, category, price,
                            character.LicensePersistenceBaseline, character.Licenses, out committed);
                    if (result == ExamStoreStatus.Applied || result == ExamStoreStatus.AlreadyLicensed)
                    {
                        // Publish the FULL committed snapshot and independent baseline to the exact
                        // captured character; subsequent ordinary saves cannot restore stale bits.
                        if (committed == null) throw new InvalidOperationException("Missing committed license snapshot.");
                        character.Licenses = committed;
                        character.LicensePersistenceBaseline = LicenseSnapshotRules.Normalize(committed);
                        if (!award && result == ExamStoreStatus.Applied) character.Money -= price;
                        cashAfter = (int)character.Money;
                    }
                    else if (result == ExamStoreStatus.ReloadRequired)
                    {
                        session.BalanceWritesOpen = false;
                        character.LicenseStateUncertain = true;
                    }
                }
                catch (Exception e)
                {
                    if (transactionStarted)
                    {
                        // A commit acknowledgement may have been lost. Do not retry or publish guessed
                        // values; stop ordinary writes and exclude stale license snapshots until relogin.
                        session.BalanceWritesOpen = false;
                        character.LicenseStateUncertain = true;
                        result = ExamStoreStatus.ReloadRequired;
                    }
                    Log.Write($"Driving exam persistence failed: {e.GetType().Name}", nLog.Type.Error);
                }
                finally { WriteGate.Release(); }
            }
            if (result == ExamStoreStatus.Applied && !award)
                try { if (IsCurrent()) Trigger.ClientEvent(player, "client.charStore.Money", cashAfter); }
                catch (Exception e) { Log.Write($"Driving exam payment notification failed: {e.GetType().Name}"); }
            return result;
        }

        // Caller holds sorted exact account and character locks plus the same
        // nonblocking CITY treasury lease used by every ordinary money writer.
        internal static PaidLicenseStatus CommitPaidLicense(ExtPlayer seller,ExtPlayer buyer,PaidLicenseSnapshot quote,
            Guid operation,FractionTreasuryState.Lease treasury,Func<bool> current,out PaidLicenseResult result)
        {
            result=null;
            var sa=seller.GetAccountData();var ba=buyer.GetAccountData();
            var sc=seller.GetCharacterData();var bc=buyer.GetCharacterData();
            var ss=seller.GetSessionData();var bs=buyer.GetSessionData();
            bool Exact()=>sa!=null&&ba!=null&&sc!=null&&bc!=null&&ss!=null&&bs!=null&&treasury!=null&&current!=null&&
                ReferenceEquals(seller.GetAccountData(),sa)&&ReferenceEquals(buyer.GetAccountData(),ba)&&
                ReferenceEquals(seller.GetCharacterData(),sc)&&ReferenceEquals(buyer.GetCharacterData(),bc)&&
                ReferenceEquals(seller.GetSessionData(),ss)&&ReferenceEquals(buyer.GetSessionData(),bs)&&
                ss.IsConnect&&bs.IsConnect&&ss.BalanceWritesOpen&&bs.BalanceWritesOpen;
            bool Current()=>Exact()&&current();
            if(quote==null||!Current()||!Monitor.IsEntered(sa)||!Monitor.IsEntered(ba)||!Monitor.IsEntered(sc)||!Monitor.IsEntered(bc)||
                !PaidLicenseStore.Split(quote.Price,out int fee,out int credit)||!treasury.CanAdjust(credit)||
                bc.Money<quote.Price||bc.Money>int.MaxValue||sc.Money<0||sc.Money>int.MaxValue-fee||
                sc.EarnedMoney>ulong.MaxValue-(ulong)fee||bc.LicenseStateUncertain||bc.PurchaseProgressUncertain||sc.PurchaseProgressUncertain)
                return PaidLicenseStatus.Rejected;
            void FreezeActors(bool license)
            {
                if(ReferenceEquals(seller.GetSessionData(),ss)&&ReferenceEquals(seller.GetCharacterData(),sc))ss.BalanceWritesOpen=false;
                if(ReferenceEquals(buyer.GetSessionData(),bs)&&ReferenceEquals(buyer.GetCharacterData(),bc))bs.BalanceWritesOpen=false;
                if(license)bc.LicenseStateUncertain=true;
            }
            if(!WriteGate.Wait(2000))return PaidLicenseStatus.Rejected;
            bool started=false;
            try
            {
                if(!Current())return PaidLicenseStatus.Rejected;
                using var db=new ServerBD("MainDB");
                // Match existing durable wallet commit protocol before the compound transaction.
                if(!FlushWalletSnapshot(db,bc.UUID,bc.Money)||!FlushWalletSnapshot(db,sc.UUID,sc.Money)||!Current())
                    return PaidLicenseStatus.Rejected;
                int before=treasury.Persisted,live=treasury.Current;
                started=true;
                var status=PaidLicenseStore.Commit(db,quote,operation,(int)bc.Money,(int)sc.Money,before,live,
                    bc.LicensePersistenceBaseline,bc.Licenses,out result);
                if(status==PaidLicenseStatus.Applied)
                {
                    var committed=result?.Receipt;var licenses=LicenseSnapshotRules.Normalize(result?.Licenses);
                    if(committed==null||licenses==null||!Exact()||!treasury.PublishCommitted(before,live,committed.CityAfter))
                        throw new InvalidOperationException("Committed paid license publication failed.");
                    // Full snapshot plus independent baseline; ordinary saves
                    // cannot resurrect or lose unrelated license categories.
                    bc.Money=committed.BuyerAfter;
                    sc.Money=committed.SellerAfter;
                    sc.EarnedMoney+=(ulong)committed.SellerFee;
                    bc.Licenses=licenses;
                    bc.LicensePersistenceBaseline=LicenseSnapshotRules.Normalize(licenses);
                }
                else if(status==PaidLicenseStatus.TreasuryConflict)treasury.Freeze();
                else if(status==PaidLicenseStatus.LicenseConflict)
                {
                    bc.LicenseStateUncertain=true;bs.BalanceWritesOpen=false;
                }
                else if(status==PaidLicenseStatus.ReloadRequired)FreezeActors(false);
                return status;
            }
            catch(Exception e)
            {
                if(started){treasury.Freeze();FreezeActors(true);}
                Log.Write($"Paid virtual license persistence failed: {e.GetType().Name}",nLog.Type.Error);
                return started?PaidLicenseStatus.ReloadRequired:PaidLicenseStatus.Rejected;
            }
            finally{WriteGate.Release();}
        }

        // The caller holds exact actors, native asset and ownership gates.
        internal static MechanicServiceReceipt CommitMechanicService(ExtPlayer buyer,ExtPlayer seller,MechanicServiceSnapshot quote,
            Guid operation,Func<bool> current,out bool uncertain)
        {
            uncertain=false;
            var ba=buyer.GetAccountData();var sa=seller.GetAccountData();var bc=buyer.GetCharacterData();var sc=seller.GetCharacterData();
            var bs=buyer.GetSessionData();var ss=seller.GetSessionData();
            bool Exact()=>ba!=null&&sa!=null&&bc!=null&&sc!=null&&bs!=null&&ss!=null&&bc.UUID!=sc.UUID&&
                ReferenceEquals(buyer.GetAccountData(),ba)&&ReferenceEquals(seller.GetAccountData(),sa)&&
                ReferenceEquals(buyer.GetCharacterData(),bc)&&ReferenceEquals(seller.GetCharacterData(),sc)&&
                ReferenceEquals(buyer.GetSessionData(),bs)&&ReferenceEquals(seller.GetSessionData(),ss)&&bs.IsConnect&&ss.IsConnect&&bs.BalanceWritesOpen&&ss.BalanceWritesOpen;
            bool Current()=>Exact()&&current!=null&&current()&&!Core.Admin.IsServerStoping;
            if(quote==null||!Current()||!Monitor.IsEntered(ba)||!Monitor.IsEntered(sa)||!Monitor.IsEntered(bc)||!Monitor.IsEntered(sc)||
                quote.Buyer!=bc.UUID||quote.Seller!=sc.UUID||quote.Price<=0||bc.Money<quote.Price||bc.Money>int.MaxValue||sc.Money<0||sc.Money>int.MaxValue-quote.Price||
                sc.EarnedMoney>ulong.MaxValue-(ulong)quote.Price||!WriteGate.Wait(2000))return null;
            bool started=false;
            try
            {
                if(!Current())return null;
                using var db=new ServerBD("MainDB");
                if(!FlushWalletSnapshot(db,bc.UUID,bc.Money)||!FlushWalletSnapshot(db,sc.UUID,sc.Money)||!Current())return null;
                started=true;
                if(StationFuelStore.HasPending(db,bc.UUID,quote.Target,quote.VehicleId,quote.OrgId,quote.Plate)||
                    StationFuelStore.HasPending(db,sc.UUID,quote.Target,quote.VehicleId,quote.OrgId,quote.Plate)||
                    GovernmentStationFuelStore.HasPending(db,bc.UUID,quote.Plate)||GovernmentStationFuelStore.HasPending(db,sc.UUID,quote.Plate))return null;
                var receipt=MechanicServiceStore.Settle(db,quote,operation,(int)bc.Money,(int)sc.Money,(database,item)=>FinanceLedgerStore.AppendMechanic(database,item.Buyer,item.Seller,item.Operation,item.Price,item.Kind==(int)MechanicServiceKind.Fuel));
                if(receipt==null)return null;
                if(!Exact())throw new InvalidOperationException("Committed mechanic wallet actor changed.");
                bc.Money=receipt.BuyerAfter;sc.Money=receipt.SellerAfter;sc.EarnedMoney+=(ulong)receipt.Price;
                return receipt;
            }
            catch(Exception e)
            {
                uncertain=started;
                if(started)
                {
                    if(ReferenceEquals(buyer.GetSessionData(),bs))bs.BalanceWritesOpen=false;
                    if(ReferenceEquals(seller.GetSessionData(),ss))ss.BalanceWritesOpen=false;
                }
                Log.Write($"Mechanic service settlement failed: {e.GetType().Name}",nLog.Type.Error);return null;
            }
            finally{WriteGate.Release();}
        }

        internal static TicketPaymentStatus CommitTicketPayment(ExtPlayer officer,ExtPlayer payer,TicketPaymentSnapshot quote,Guid operation,
            FractionTreasuryState.Lease treasury,Func<bool> current,out TicketPaymentReceipt result)
        {
            result=null;
            var oa=officer.GetAccountData();var pa=payer.GetAccountData();var oc=officer.GetCharacterData();var pc=payer.GetCharacterData();
            var os=officer.GetSessionData();var ps=payer.GetSessionData();
            bool Exact()=>oa!=null&&pa!=null&&oc!=null&&pc!=null&&os!=null&&ps!=null&&treasury!=null&&
                ReferenceEquals(officer.GetAccountData(),oa)&&ReferenceEquals(payer.GetAccountData(),pa)&&ReferenceEquals(officer.GetCharacterData(),oc)&&ReferenceEquals(payer.GetCharacterData(),pc)&&
                ReferenceEquals(officer.GetSessionData(),os)&&ReferenceEquals(payer.GetSessionData(),ps)&&os.IsConnect&&ps.IsConnect&&os.BalanceWritesOpen&&ps.BalanceWritesOpen;
            bool Current()=>Exact()&&current!=null&&current()&&!Core.Admin.IsServerStoping;
            if(quote==null||!Current()||!Monitor.IsEntered(oa)||!Monitor.IsEntered(pa)||!Monitor.IsEntered(oc)||!Monitor.IsEntered(pc)||!Monitor.IsEntered(MoneySystem.Bank.BalanceLock)||
                !TicketPaymentStore.Split(quote.Amount,out int fee,out int credit)||!treasury.CanAdjust(credit)||pc.Money<0||pc.Money>int.MaxValue||oc.Money<0||oc.Money>int.MaxValue-fee||oc.EarnedMoney>ulong.MaxValue-(ulong)fee)
                return TicketPaymentStatus.Rejected;
            int bankId=0,bankBalance=0;
            void FreezeActors()
            {
                if(ReferenceEquals(officer.GetSessionData(),os))os.BalanceWritesOpen=false;
                if(ReferenceEquals(payer.GetSessionData(),ps))ps.BalanceWritesOpen=false;
                if(bankId>0)MoneySystem.Bank.FreezeRenameBanks(new[]{bankId});
            }
            if(!WriteGate.Wait(2000))return TicketPaymentStatus.Rejected;
            bool started=false;
            try
            {
                if(!Current())return TicketPaymentStatus.Rejected;
                using var db=new ServerBD("MainDB");
                if(!FlushWalletSnapshot(db,pc.UUID,pc.Money)||!FlushWalletSnapshot(db,oc.UUID,oc.Money)||!Current())return TicketPaymentStatus.Rejected;
                // Whole cash first, otherwise the confirmed owner's bank. Never split or debit blindly.
                if(pc.Money<quote.Amount)
                {
                    bankId=pc.Bank;
                    if(bankId<=0||!MoneySystem.Bank.PrepareShopProfit(db,bankId,quote.PayerName,-quote.Amount,out bankBalance))return TicketPaymentStatus.Rejected;
                }
                int baseline=treasury.Persisted,live=treasury.Current;started=true;
                var status=TicketPaymentStore.Settle(db,quote,operation,(int)pc.Money,(int)oc.Money,bankId,bankBalance,baseline,live,out result,(database,receipt)=>FinanceLedgerStore.AppendTicket(database,receipt.Payer,receipt.Officer,receipt.Operation,receipt.Amount,receipt.OfficerFee));
                if(status==TicketPaymentStatus.Applied)
                {
                    if(result==null||!Exact()||!treasury.PublishCommitted(baseline,live,result.CityAfter))throw new InvalidOperationException("Committed ticket publication changed.");
                    if(result.FromBank)MoneySystem.Bank.PublishShopProfit(bankId,quote.PayerName,result.BankAfter);
                    pc.Money=result.PayerAfter;oc.Money=result.OfficerAfter;oc.EarnedMoney+=(ulong)result.OfficerFee;
                }
                else if(status==TicketPaymentStatus.TreasuryConflict)treasury.Freeze();
                else if(status==TicketPaymentStatus.ReloadRequired)FreezeActors();
                return status;
            }
            catch(Exception e)
            {
                if(started){treasury.Freeze();FreezeActors();}
                Log.Write($"Ticket payment failed: {e.GetType().Name}",nLog.Type.Error);
                return started?TicketPaymentStatus.ReloadRequired:TicketPaymentStatus.Rejected;
            }
            finally{WriteGate.Release();}
        }

        internal static MedkitSaleStatus CommitMedkitSale(ExtPlayer medic,ExtPlayer buyer,MedkitSaleSnapshot quote,Guid operation,
            FractionTreasuryState.Lease treasury,Func<bool> current,System.Collections.Generic.IReadOnlyList<InventorySlotChange> changes,out MedkitSaleReceipt result)
        {
            result=null;
            var oa=medic.GetAccountData();var pa=buyer.GetAccountData();var oc=medic.GetCharacterData();var pc=buyer.GetCharacterData();
            var os=medic.GetSessionData();var ps=buyer.GetSessionData();
            bool Exact()=>oa!=null&&pa!=null&&oc!=null&&pc!=null&&os!=null&&ps!=null&&treasury!=null&&
                ReferenceEquals(medic.GetAccountData(),oa)&&ReferenceEquals(buyer.GetAccountData(),pa)&&ReferenceEquals(medic.GetCharacterData(),oc)&&ReferenceEquals(buyer.GetCharacterData(),pc)&&
                ReferenceEquals(medic.GetSessionData(),os)&&ReferenceEquals(buyer.GetSessionData(),ps)&&os.IsConnect&&ps.IsConnect&&os.BalanceWritesOpen&&ps.BalanceWritesOpen;
            bool Current()=>Exact()&&current!=null&&current()&&!Core.Admin.IsServerStoping;
            if(quote==null||!Current()||!Monitor.IsEntered(oa)||!Monitor.IsEntered(pa)||!Monitor.IsEntered(oc)||!Monitor.IsEntered(pc)||
                !Monitor.IsEntered(Chars.Repository.InventoryDragGate)||!MedkitSaleStore.Split(quote.Amount,out int fee,out int credit)||!treasury.CanAdjust(credit)||
                pc.Money<quote.Amount||pc.Money>int.MaxValue||oc.Money<0||oc.Money>int.MaxValue-fee||oc.EarnedMoney>ulong.MaxValue-(ulong)fee)
                return MedkitSaleStatus.Rejected;
            void FreezeActors()
            {
                if(ReferenceEquals(medic.GetSessionData(),os))os.BalanceWritesOpen=false;
                if(ReferenceEquals(buyer.GetSessionData(),ps))ps.BalanceWritesOpen=false;
                Chars.InventoryAccess.Block("char_"+quote.Medic);Chars.InventoryAccess.Block("char_"+quote.Buyer);
            }
            if(!WriteGate.Wait(2000))return MedkitSaleStatus.Rejected;
            bool started=false;
            try
            {
                if(!Current())return MedkitSaleStatus.Rejected;
                using var db=new ServerBD("MainDB");
                if(!FlushWalletSnapshot(db,pc.UUID,pc.Money)||!FlushWalletSnapshot(db,oc.UUID,oc.Money)||!Current())return MedkitSaleStatus.Rejected;
                int baseline=treasury.Persisted,live=treasury.Current;
                var status=MedkitSaleStatus.Rejected;MedkitSaleReceipt receipt=null;
                bool committed=Items.CommitBatch(db,changes.Select(x=>x.Before),()=>
                {
                    if(!Current())return false;
                    started=true;
                    status=MedkitSaleStore.Settle(db,quote,operation,(int)pc.Money,(int)oc.Money,baseline,live,changes,out receipt,FinanceLedgerStore.AppendMedkit);
                    return status==MedkitSaleStatus.Applied;
                });
                if(committed)
                {
                    result=receipt;
                    if(result==null||!Exact()||!treasury.PublishCommitted(baseline,live,result.CityAfter))throw new InvalidOperationException("Committed medkit publication changed.");
                    pc.Money=result.BuyerAfter;oc.Money=result.MedicAfter;oc.EarnedMoney+=(ulong)result.MedicFee;
                }
                else if(status==MedkitSaleStatus.TreasuryConflict)treasury.Freeze();
                else if(status==MedkitSaleStatus.ReloadRequired)FreezeActors();
                return status;
            }
            catch(Exception e)
            {
                if(started){treasury.Freeze();FreezeActors();}
                Log.Write($"Medkit sale failed: {e.GetType().Name}",nLog.Type.Error);
                return started?MedkitSaleStatus.ReloadRequired:MedkitSaleStatus.Rejected;
            }
            finally{WriteGate.Release();}
        }
        internal static EmsHealStatus CommitEmsHeal(ExtPlayer medic,ExtPlayer patient,EmsHealSnapshot quote,Guid operation,
            Func<bool> current,out EmsHealReceipt result)
        {
            result=null;
            var oa=medic.GetAccountData();var pa=patient.GetAccountData();var oc=medic.GetCharacterData();var pc=patient.GetCharacterData();
            var os=medic.GetSessionData();var ps=patient.GetSessionData();var survival=ps?.SurvivalPlaytime;
            bool Exact()=>oa!=null&&pa!=null&&oc!=null&&pc!=null&&os!=null&&ps!=null&&
                ReferenceEquals(medic.GetAccountData(),oa)&&ReferenceEquals(patient.GetAccountData(),pa)&&ReferenceEquals(medic.GetCharacterData(),oc)&&ReferenceEquals(patient.GetCharacterData(),pc)&&
                ReferenceEquals(medic.GetSessionData(),os)&&ReferenceEquals(patient.GetSessionData(),ps)&&os.IsConnect&&ps.IsConnect&&os.BalanceWritesOpen&&ps.BalanceWritesOpen&&SurvivalRuntime.ExactActor(survival);
            bool Current()=>Exact()&&!pc.SurvivalStateUncertain&&current!=null&&current()&&!Core.Admin.IsServerStoping;
            if(quote==null||!Current()||!Monitor.IsEntered(oa)||!Monitor.IsEntered(pa)||!Monitor.IsEntered(oc)||!Monitor.IsEntered(pc)||
                !EmsHealRules.Price(quote.Amount,quote.Minimum,quote.Maximum)||pc.Money<quote.Amount||pc.Money>int.MaxValue||oc.Money<0||
                oc.Money>int.MaxValue-quote.Amount||oc.EarnedMoney>ulong.MaxValue-(ulong)quote.Amount||!pc.Survival.Valid)return EmsHealStatus.Rejected;
            void FreezeActors()
            {
                if(ReferenceEquals(medic.GetSessionData(),os))os.BalanceWritesOpen=false;
                if(ReferenceEquals(patient.GetSessionData(),ps))ps.BalanceWritesOpen=false;
                if(ReferenceEquals(patient.GetCharacterData(),pc))pc.SurvivalStateUncertain=true;
            }
            if(!WriteGate.Wait(2000))return EmsHealStatus.Rejected;
            bool started=false;
            try
            {
                if(!Current())return EmsHealStatus.Rejected;
                using var db=new ServerBD("MainDB");
                if(!FlushWalletSnapshot(db,pc.UUID,pc.Money)||!FlushWalletSnapshot(db,oc.UUID,oc.Money)||!Current())return EmsHealStatus.Rejected;
                var expected=pc.Survival;int health=patient.Health;
                if(!EmsHealRules.CanHeal(health))return EmsHealStatus.Rejected;
                started=true;
                var status=EmsHealStore.Settle(db,quote,operation,(int)pc.Money,(int)oc.Money,expected,health,out result,FinanceLedgerStore.AppendEmsHeal);
                if(status==EmsHealStatus.Applied)
                {
                    if(result==null||!Exact())throw new InvalidOperationException("Committed EMS healing actor changed.");
                    pc.Money=result.PatientAfter;oc.Money=result.MedicAfter;oc.EarnedMoney+=(ulong)result.Amount;
                    pc.Survival=new SurvivalSnapshot(expected.Hunger,expected.Thirst,expected.Milliseconds,result.RevisionAfter);
                    pc.Health=100;
                    // Main-thread actor locks protect native health and the durable revision.
                    // An uncertain native publication is explicitly left pending, never charged again.
                    patient.Health=100;
                    if(patient.Health!=100||!Exact()||!EmsHealStore.MarkPublished(db,result))throw new InvalidOperationException("EMS heal publication uncertain.");
                }
                else if(status==EmsHealStatus.ReloadRequired)FreezeActors();
                return status;
            }
            catch(Exception e)
            {
                if(started)FreezeActors();
                Log.Write($"EMS heal settlement failed: {e.GetType().Name}",nLog.Type.Error);
                return started?EmsHealStatus.ReloadRequired:EmsHealStatus.Rejected;
            }
            finally{WriteGate.Release();}
        }
        internal static StockMoneyStatus CommitFactionStockMoney(ExtPlayer player,StockMoneySnapshot quote,Guid operation,int amount,
            FractionTreasuryState.Lease treasury,Func<bool> current,out FactionStockMoneyReceipt receipt)
        {
            receipt=null;
            var account=player.GetAccountData();var c=player.GetCharacterData();var session=player.GetSessionData();
            bool Exact()=>account!=null&&c!=null&&session!=null&&treasury!=null&&ReferenceEquals(player.GetAccountData(),account)&&
                ReferenceEquals(player.GetCharacterData(),c)&&ReferenceEquals(player.GetSessionData(),session)&&session.IsConnect&&session.BalanceWritesOpen&&!c.PurchaseProgressUncertain;
            bool Current()=>Exact()&&current!=null&&current()&&!Core.Admin.IsServerStoping;
            if(!FactionStockMoneyStore.Valid(quote)||!Current()||!Monitor.IsEntered(account)||!Monitor.IsEntered(c)||c.UUID!=quote.Authority.Uuid||
                !FactionStockMoneyStore.TryTransfer(quote.Direction,amount,quote.Cash,quote.Treasury,quote.Earned,out int cashAfter,out int treasuryAfter,out ulong earnedAfter)||
                !WriteGate.Wait(2000))return StockMoneyStatus.Rejected;
            void FreezeActor()
            {
                Core.FactionStockMoney.FreezeActor(c.UUID);
                c.PurchaseProgressUncertain=true;
                if(ReferenceEquals(player.GetCharacterData(),c)&&ReferenceEquals(player.GetSessionData(),session))session.BalanceWritesOpen=false;
            }
            bool started=false;
            try
            {
                if(!Current())return StockMoneyStatus.Rejected;
                using var db=new ServerBD("MainDB");
                if(!FactionStockMoneyStore.CheckWalletActor(db,quote.Authority))return StockMoneyStatus.Rejected;
                if(FactionStockMoneyStore.HasPending(db,quote.Authority.FractionId,c.UUID))
                {
                    if(db.GetTable<FactionStockMoneyReceipt>().Any(r=>!r.Published&&r.Actor==c.UUID))FreezeActor();
                    if(db.GetTable<FactionStockMoneyReceipt>().Any(r=>!r.Published&&r.FractionId==quote.Authority.FractionId))treasury.Freeze();
                    return StockMoneyStatus.ReloadRequired;
                }
                started=true;
                if(!FlushWalletSnapshot(db,c.UUID,c.Money)){FreezeActor();return StockMoneyStatus.ReloadRequired;}
                if(!Current())return StockMoneyStatus.Rejected;
                int baseline=treasury.Persisted,live=treasury.Current;
                var status=FactionStockMoneyStore.Settle(db,quote,operation,amount,baseline,DateTime.UtcNow,out receipt);
                if(status==StockMoneyStatus.Applied)
                {
                    if(receipt==null||receipt.Operation!=operation.ToString("N")||receipt.Actor!=c.UUID||receipt.FractionId!=quote.Authority.FractionId||
                        receipt.Direction!=(int)quote.Direction||receipt.Amount!=amount||receipt.StockEpoch!=quote.StockEpoch||receipt.CashBefore!=quote.Cash||receipt.CashAfter!=cashAfter||
                        receipt.EarnedBefore!=quote.Earned||receipt.EarnedAfter!=earnedAfter||receipt.TreasuryPersistedBefore!=baseline||receipt.TreasuryBefore!=live||
                        receipt.TreasuryAfter!=treasuryAfter||!Current()||!treasury.PublishCommitted(baseline,live,treasuryAfter))throw new InvalidOperationException("Faction cash stock publication changed.");
                    c.Money=cashAfter;c.EarnedMoney=earnedAfter;
                    if(!Exact()||c.Money!=cashAfter||c.EarnedMoney!=earnedAfter||treasury.Current!=treasuryAfter||treasury.Persisted!=treasuryAfter||
                        !FactionStockMoneyStore.MarkPublished(db,receipt))throw new InvalidOperationException("Faction cash stock acknowledgement failed.");
                }
                else if(status==StockMoneyStatus.TreasuryConflict)treasury.Freeze();
                else if(status==StockMoneyStatus.ReloadRequired)FreezeActor();
                return status;
            }
            catch(Exception e)
            {
                if(started){treasury.Freeze();FreezeActor();}
                Log.Write($"Faction cash stock failed: {e.GetType().Name}",nLog.Type.Error);
                return started?StockMoneyStatus.ReloadRequired:StockMoneyStatus.Rejected;
            }
            finally{WriteGate.Release();}
        }

        internal static StockMoneyStatus CommitOrganizationCash(ExtPlayer player,OrganizationCashSnapshot quote,Guid operation,int amount,
            FractionTreasuryState.Lease treasury,Func<bool> current,out OrganizationCashReceipt receipt)
        {
            receipt=null;
            var account=player.GetAccountData();var c=player.GetCharacterData();var session=player.GetSessionData();
            bool Exact()=>account!=null&&c!=null&&session!=null&&treasury!=null&&ReferenceEquals(player.GetAccountData(),account)&&
                ReferenceEquals(player.GetCharacterData(),c)&&ReferenceEquals(player.GetSessionData(),session)&&session.IsConnect&&session.BalanceWritesOpen&&!c.PurchaseProgressUncertain;
            bool Current()=>Exact()&&current!=null&&current()&&!Core.Admin.IsServerStoping;
            if(!OrganizationCashStore.Valid(quote)||!Current()||!Monitor.IsEntered(account)||!Monitor.IsEntered(c)||c.UUID!=quote.Actor||
                !OrganizationCashStore.TryTransfer(quote.Direction,amount,quote.Cash,quote.Money,quote.Earned,out int cashAfter,out int treasuryAfter,out ulong earnedAfter)||
                !WriteGate.Wait(2000))return StockMoneyStatus.Rejected;
            void FreezeActor()
            {
                Core.OrganizationCash.FreezeActor(c.UUID);
                c.PurchaseProgressUncertain=true;
                if(ReferenceEquals(player.GetCharacterData(),c)&&ReferenceEquals(player.GetSessionData(),session))session.BalanceWritesOpen=false;
            }
            bool started=false;
            try
            {
                if(!Current())return StockMoneyStatus.Rejected;
                using var db=new ServerBD("MainDB");
                if(!OrganizationCashStore.CheckWalletActor(db,quote))return StockMoneyStatus.Rejected;
                if(OrganizationCashStore.HasPending(db,quote.OrgId,c.UUID))
                {
                    if(db.GetTable<OrganizationCashReceipt>().Any(r=>!r.Published&&r.Actor==c.UUID))FreezeActor();
                    if(db.GetTable<OrganizationCashReceipt>().Any(r=>!r.Published&&r.OrgId==quote.OrgId))treasury.Freeze();
                    return StockMoneyStatus.ReloadRequired;
                }
                started=true;
                if(!FlushWalletSnapshot(db,c.UUID,c.Money)){FreezeActor();return StockMoneyStatus.ReloadRequired;}
                if(!Current())return StockMoneyStatus.Rejected;
                int baseline=treasury.Persisted,live=treasury.Current;
                var status=OrganizationCashStore.Settle(db,quote,operation,amount,baseline,DateTime.UtcNow,out receipt);
                if(status==StockMoneyStatus.Applied)
                {
                    if(receipt==null||receipt.Operation!=operation.ToString("N")||receipt.Actor!=c.UUID||receipt.OrgId!=quote.OrgId||receipt.OwnerUuid!=quote.OwnerUuid||receipt.Name!=quote.Name||!string.Equals(receipt.Login,quote.Login,StringComparison.OrdinalIgnoreCase)||receipt.OfficeUpgrade!=quote.OfficeUpgrade||
                        receipt.Direction!=(int)quote.Direction||receipt.Amount!=amount||receipt.StockEpoch!=quote.StockEpoch||receipt.CashBefore!=quote.Cash||receipt.CashAfter!=cashAfter||
                        receipt.EarnedBefore!=quote.Earned||receipt.EarnedAfter!=earnedAfter||receipt.MoneyPersistedBefore!=baseline||receipt.MoneyBefore!=live||
                        receipt.MoneyAfter!=treasuryAfter||!Current()||!treasury.PublishCommitted(baseline,live,treasuryAfter))throw new InvalidOperationException("Family cash stock publication changed.");
                    c.Money=cashAfter;c.EarnedMoney=earnedAfter;
                    if(!Exact()||c.Money!=cashAfter||c.EarnedMoney!=earnedAfter||treasury.Current!=treasuryAfter||treasury.Persisted!=treasuryAfter||
                        !OrganizationCashStore.MarkPublished(db,receipt))throw new InvalidOperationException("Family cash stock acknowledgement failed.");
                }
                else if(status==StockMoneyStatus.TreasuryConflict)treasury.Freeze();
                else if(status==StockMoneyStatus.ReloadRequired)FreezeActor();
                return status;
            }
            catch(Exception e)
            {
                if(started){treasury.Freeze();FreezeActor();}
                Log.Write($"Family cash stock failed: {e.GetType().Name}",nLog.Type.Error);
                return started?StockMoneyStatus.ReloadRequired:StockMoneyStatus.Rejected;
            }
            finally{WriteGate.Release();}
        }

        internal static BagRedemptionStatus CommitVirtualBagRedemption(ExtPlayer player,BagRedemptionSnapshot quote,Guid operation,
            System.Collections.Generic.IReadOnlyList<ItemsData> scope,Func<bool> current,Func<bool> nativeCurrent,out BagRedemptionReceipt receipt)
        {
            receipt=null;
            var account=player.GetAccountData();var c=player.GetCharacterData();var session=player.GetSessionData();
            bool Exact()=>account!=null&&c!=null&&session!=null&&ReferenceEquals(player.GetAccountData(),account)&&
                ReferenceEquals(player.GetCharacterData(),c)&&ReferenceEquals(player.GetSessionData(),session)&&session.IsConnect&&session.BalanceWritesOpen&&!c.PurchaseProgressUncertain;
            bool Current()=>Exact()&&current!=null&&current()&&!Core.Admin.IsServerStoping;
            if(!VirtualBagStore.ValidScope(quote,scope)||!Current()||!Monitor.IsEntered(Chars.Repository.InventoryDragGate)||
                !Monitor.IsEntered(account)||!Monitor.IsEntered(c)||!Monitor.IsEntered(Chars.WarehouseCache.Gate("char_"+c.UUID))||
                c.UUID!=quote.Actor||c.Money!=quote.Cash||c.EarnedMoney!=quote.Earned||
                !VirtualBagStore.TryValue(quote.Source.ItemData,out int value,out int payout)||
                !VirtualBagStore.TryBalance(quote.Cash,quote.Earned,payout,out int cashAfter,out ulong earnedAfter)||!WriteGate.Wait(2000))
                return BagRedemptionStatus.Rejected;
            void FreezeActor()
            {
                Core.VirtualBagRedemption.FreezeActor(c.UUID,scope.Select(x=>x.AutoId).Concat(new[]{quote.Source.AutoId}));
                c.PurchaseProgressUncertain=true;
                if(ReferenceEquals(player.GetCharacterData(),c)&&ReferenceEquals(player.GetSessionData(),session))session.BalanceWritesOpen=false;
            }
            bool started=false;
            try
            {
                using var db=new ServerBD("MainDB");
                if(!Current())return BagRedemptionStatus.Rejected;
                if(VirtualBagStore.HasPending(db,c.UUID,quote.Source.AutoId)){FreezeActor();return BagRedemptionStatus.ReloadRequired;}
                started=true;
                if(!FlushWalletSnapshot(db,c.UUID,quote.Cash)){FreezeActor();return BagRedemptionStatus.ReloadRequired;}
                if(!Current())return BagRedemptionStatus.Rejected;
                BagRedemptionStatus status=BagRedemptionStatus.Rejected;
                BagRedemptionReceipt committed=null;
                bool applied=Items.CommitScopedBatch(db,scope,"char_"+c.UUID,()=>
                {
                    if(!Current()||!FactionResourceTransferStore.EqualScope(scope,Chars.Repository.CaptureVirtualBagScope(player)))return false;
                    try
                    {
                        status=VirtualBagStore.Settle(db,quote,operation,scope,DateTime.UtcNow,out committed);
                        if(status!=BagRedemptionStatus.Applied)
                        {
                            if(status==BagRedemptionStatus.ReloadRequired)FreezeActor();
                            return false;
                        }
                        if(committed==null||committed.Operation!=operation.ToString("N")||committed.Actor!=c.UUID||committed.Login!=quote.Login||committed.Name!=quote.Name||
                            committed.ItemSqlId!=quote.Source.AutoId||committed.ItemData!=quote.Source.ItemData||committed.Value!=value||committed.Payout!=payout||
                            committed.CashBefore!=quote.Cash||committed.CashAfter!=cashAfter||committed.EarnedBefore!=quote.Earned||committed.EarnedAfter!=earnedAfter||
                            committed.ScopeBefore!=FactionResourceTransferStore.ScopeHash(scope)||!Current())
                            throw new InvalidOperationException("Virtual bag settlement identity changed.");
                        c.Money=cashAfter;c.EarnedMoney=earnedAfter;
                        if(!Chars.Repository.PublishVirtualBagRedemption(player,quote,committed,scope)||!Exact()||nativeCurrent==null||!nativeCurrent()||
                            c.Money!=cashAfter||c.EarnedMoney!=earnedAfter||!VirtualBagStore.MarkPublished(db,committed))
                            throw new InvalidOperationException("Virtual bag publication failed.");
                        return true;
                    }
                    catch
                    {
                        // Freeze the exact source and actor before releasing
                        // either the item or the wallet persistence gate.
                        FreezeActor();throw;
                    }
                });
                if(!applied)return status;
                receipt=committed;return BagRedemptionStatus.Applied;
            }
            catch(Exception e)
            {
                if(started)FreezeActor();
                Log.Write($"Virtual bag redemption failed: {e.GetType().Name}",nLog.Type.Error);
                return started?BagRedemptionStatus.ReloadRequired:BagRedemptionStatus.Rejected;
            }
            finally{WriteGate.Release();}
        }

        // A transfer between the player's own wallet and bank is not income.
        // Match the existing account -> character -> bank -> writer lock order.
        internal static AtmCashResult CommitAtmCash(ExtPlayer player,bool deposit,int requested)
        {
            var account=player.GetAccountData();var c=player.GetCharacterData();var session=player.GetSessionData();
            if(account==null||c==null||session==null||requested<=0)return null;
            int bankId=c.Bank,actor=c.UUID;string holder=player.Name;
            bool Current()=>!Core.Admin.IsServerStoping&&ReferenceEquals(player.GetAccountData(),account)&&ReferenceEquals(player.GetCharacterData(),c)&&
                ReferenceEquals(player.GetSessionData(),session)&&session.IsConnect&&session.BalanceWritesOpen&&!c.PurchaseProgressUncertain&&
                c.UUID==actor&&c.Bank==bankId&&player.Name==holder&&account.Chars.Contains(actor)&&session.ATMData.Type==(deposit?0:1);
            AtmCashResult result;MoneySystem.Bank.Data bank;
            lock(account)
            lock(c)
            lock(MoneySystem.Bank.BalanceLock)
            {
                if(!Current()||!MoneySystem.Bank.RenameBanksAvailable(new[]{bankId})||!MoneySystem.Bank.Accounts.TryGetValue(bankId,out bank)||
                    bank.Type!=1||bank.Holder!=holder||!AtmCashStore.TryPlan(deposit,requested,c.Money,bank.Balance,out var plan)||!WriteGate.Wait(2000))return null;
                bool started=false;
                void Freeze(){session.BalanceWritesOpen=false;c.PurchaseProgressUncertain=true;MoneySystem.Bank.FreezeRenameBanks(new[]{bankId});}
                try
                {
                    using var db=new ServerBD("MainDB");
                    if(!Current()||!AtmCashStore.CheckOwner(db,actor,bankId,holder))return null;
                    if(!FlushWalletSnapshot(db,actor,c.Money))return null;
                    if(!Current())return null;
                    started=true;
                    result=AtmCashStore.Settle(db,actor,bankId,holder,deposit,requested,(int)c.Money,(int)bank.Balance,bank.IsSave);
                    if(result==null)return null;
                    if(result.Amount!=plan.Amount||result.CashAfter!=plan.CashAfter||result.BankAfter!=plan.BankAfter||!Current())
                        throw new InvalidOperationException("ATM settlement publication changed.");
                    c.Money=result.CashAfter;bank.Balance=result.BankAfter;bank.IsSave=false;bank.IsSaveHolder=false;
                }
                catch(Exception e){if(started)Freeze();Log.Write($"ATM settlement failed: {e.GetType().Name}",nLog.Type.Error);return null;}
                finally{WriteGate.Release();}
            }
            try{Trigger.ClientEvent(player,"client.charStore.Money",c.Money);MoneySystem.Bank.NotifyMayorBalance(bank,holder,deposit?result.Amount:-result.Amount);}
            catch(Exception e){Log.Write($"ATM settlement notification failed: {e.GetType().Name}");}
            return result;
        }

        // House ownership changes and tax collection take the same outer gates.
        // Never charge a wallet if the exact reserve cannot be credited.
        internal static AtmCashResult CommitAtmHouseTax(ExtPlayer player,int requested)
        {
            var account=player.GetAccountData();var c=player.GetCharacterData();var session=player.GetSessionData();
            if(account==null||c==null||session==null||requested<=0)return null;
            lock(global::NeptuneEvo.Character.Change.Repository.Gate)
            lock(global::NeptuneEvo.Players.Phone.Auction.Repository.AuctionGate)
            {
                var house=global::NeptuneEvo.Houses.HouseManager.GetHouse(player,true);
                if(house==null)return null;
                lock(house)
                lock(account)
                lock(c)
                lock(MoneySystem.Bank.BalanceLock)
                {
                    int bankId=house.BankID,actor=c.UUID,price=house.Price,vip=account.VipLvl,id=house.ID;
                    string owner=player.Name;long epoch=house.OwnershipEpoch;
                    var kind=global::NeptuneEvo.Players.Phone.Auction.Models.AuctionType.House;
                    bool Current()=>!Core.Admin.IsServerStoping&&ReferenceEquals(player.GetAccountData(),account)&&ReferenceEquals(player.GetCharacterData(),c)&&
                        ReferenceEquals(player.GetSessionData(),session)&&session.IsConnect&&session.BalanceWritesOpen&&!c.PurchaseProgressUncertain&&
                        c.UUID==actor&&player.Name==owner&&account.Chars.Contains(actor)&&account.VipLvl==vip&&session.ATMData.Type==2&&
                        house.Owner==owner&&house.BankID==bankId&&house.Price==price&&house.OwnershipEpoch==epoch&&house.StatePurchaseAvailable&&!house.IsAuction&&
                        !global::NeptuneEvo.Players.Phone.Auction.Repository.IsAssetBlocked(kind,id)&&!global::NeptuneEvo.Players.Phone.Auction.Repository.IsElement(kind,id);
                    if(!Current()||!MoneySystem.Bank.CanResetAuctionBank(bankId,2)||!MoneySystem.Bank.Accounts.TryGetValue(bankId,out var bank)||
                        bank.IsSaveHolder||!AtmCashStore.TryPlanHouseTax(price,vip,requested,c.Money,bank.Balance,out var plan)||!WriteGate.Wait(2000))return null;
                    bool started=false;AtmCashResult result;
                    void Freeze(){session.BalanceWritesOpen=false;c.PurchaseProgressUncertain=true;MoneySystem.Bank.FreezeRenameBanks(new[]{bankId});}
                    try
                    {
                        using var db=new ServerBD("MainDB");
                        if(!Current()||!FlushWalletSnapshot(db,actor,c.Money)||!Current())return null;
                        started=true;
                        result=AtmCashStore.SettleHouseTax(db,actor,id,bankId,owner,bank.Holder,price,vip,requested,(int)c.Money,(int)bank.Balance,bank.IsSave);
                        if(result==null)return null;
                        if(result.Amount!=plan.Amount||result.CashAfter!=plan.CashAfter||result.BankAfter!=plan.BankAfter||!Current())
                            throw new InvalidOperationException("ATM house tax publication changed.");
                        c.Money=result.CashAfter;bank.Balance=result.BankAfter;bank.IsSave=false;
                    }
                    catch(Exception e){if(started)Freeze();Log.Write($"ATM house tax failed: {e.GetType().Name}",nLog.Type.Error);return null;}
                    finally{WriteGate.Release();}
                    try{Trigger.ClientEvent(player,"client.charStore.Money",c.Money);}
                    catch(Exception e){Log.Write($"ATM house tax notification failed: {e.GetType().Name}");}
                    return result;
                }
            }
        }

        internal static AtmCashResult CommitAtmBusinessTax(ExtPlayer player,int requested)
        {
            var account=player.GetAccountData();var c=player.GetCharacterData();var session=player.GetSessionData();
            if(account==null||c==null||session==null||requested<=0)return null;
            var atm=session.ATMData;
            lock(global::NeptuneEvo.Character.Change.Repository.Gate)
            lock(global::NeptuneEvo.Players.Phone.Auction.Repository.AuctionGate)
            {
                int id=atm.BizID;
                if(id<0||!Core.BusinessManager.BizList.TryGetValue(id,out var biz))return null;
                lock(biz)
                lock(account)
                lock(c)
                lock(MoneySystem.Bank.BalanceLock)
                {
                    int bankId=biz.BankID,actor=c.UUID,price=biz.SellPrice,vip=account.VipLvl,type=biz.Type;
                    string owner=player.Name,login=account.Login?.ToLowerInvariant();long epoch=biz.OwnershipEpoch;double rate=biz.Tax;
                    var kind=global::NeptuneEvo.Players.Phone.Auction.Models.AuctionType.Biz;
                    bool Current()=>!Core.Admin.IsServerStoping&&ReferenceEquals(player.GetAccountData(),account)&&ReferenceEquals(player.GetCharacterData(),c)&&
                        ReferenceEquals(player.GetSessionData(),session)&&ReferenceEquals(session.ATMData,atm)&&session.IsConnect&&session.BalanceWritesOpen&&!c.PurchaseProgressUncertain&&
                        !account.PurchaseStateUncertain&&!account.ReferralVipUncertain&&c.UUID==actor&&player.Name==owner&&account.Chars.Contains(actor)&&account.VipLvl==vip&&
                        atm.Type==3&&atm.BizID==id&&atm.BizEpoch==epoch&&atm.BizBankId==bankId&&atm.BizPrice==price&&atm.BizRate==rate&&atm.BizType==type&&atm.BizVip==vip&&
                        c.BizIDs!=null&&c.BizIDs.Count(x=>x==id)==1&&biz.Owner==owner&&biz.IsOwner()&&!biz.IsDeleted&&!biz.IsAuction&&
                        biz.BankID==bankId&&biz.SellPrice==price&&biz.Tax==rate&&biz.Type==type&&biz.OwnershipEpoch==epoch&&
                        Core.BusinessManager.BizList.TryGetValue(id,out var current)&&ReferenceEquals(current,biz)&&!Core.BusinessManager.IsReleaseOwnershipBlocked(actor)&&
                        !global::NeptuneEvo.Players.Phone.Auction.Repository.IsAssetBlocked(kind,id)&&!global::NeptuneEvo.Players.Phone.Auction.Repository.IsElement(kind,id);
                    if(!Current()||!MoneySystem.Bank.CanResetAuctionBank(bankId,3)||!MoneySystem.Bank.Accounts.TryGetValue(bankId,out var bank)||
                        bank.IsSaveHolder||!AtmCashStore.TryPlanBusinessTax(price,rate,vip,requested,c.Money,bank.Balance,out var plan)||!WriteGate.Wait(2000))return null;
                    bool started=false;AtmCashResult result;
                    void Freeze(){session.BalanceWritesOpen=false;c.PurchaseProgressUncertain=true;MoneySystem.Bank.FreezeRenameBanks(new[]{bankId});}
                    try
                    {
                        using var db=new ServerBD("MainDB");
                        if(!Current()||!FlushWalletSnapshot(db,actor,c.Money)||!Current())return null;
                        started=true;
                        result=AtmCashStore.SettleBusinessTax(db,actor,id,bankId,owner,login,bank.Holder,type,price,rate,vip,requested,(int)c.Money,(int)bank.Balance,bank.IsSave);
                        if(result==null)return null;
                        if(result.Amount!=plan.Amount||result.CashAfter!=plan.CashAfter||result.BankAfter!=plan.BankAfter||!Current())
                            throw new InvalidOperationException("ATM business tax publication changed.");
                        c.Money=result.CashAfter;bank.Balance=result.BankAfter;bank.IsSave=false;
                    }
                    catch(Exception e){if(started)Freeze();Log.Write($"ATM business tax failed: {e.GetType().Name}",nLog.Type.Error);return null;}
                    finally{WriteGate.Release();}
                    try{Trigger.ClientEvent(player,"client.charStore.Money",c.Money);}
                    catch(Exception e){Log.Write($"ATM business tax notification failed: {e.GetType().Name}");}
                    return result;
                }
            }
        }

        private static bool FlushWalletSnapshot(ServerBD db,int uuid,long expected)
        {
            if(!MoneyUpdateList.TryPeek(uuid,out var entry))return true;
            if(entry.Value!=expected || db.Characters.Where(c=>c.Uuid==uuid&&!c.IsDelete).Set(c=>c.Money,entry.Value).Update()!=1)return false;
            return MoneyUpdateList.Acknowledge(entry);
        }
        // Caller holds the business, inventory and bank gates while the
        // wallet writer is flushed and the shop transaction settles.
        public static T CommitShopSale<T>(ExtPlayer player,Func<ServerBD,int,T> commit,out bool uncertain) where T:ShopSaleResult
        {
            uncertain=false;
            var account=player.GetAccountData();var character=player.GetCharacterData();var session=player.GetSessionData();
            if(account==null||character==null||session==null||commit==null||Core.Admin.IsServerStoping)return null;
            lock(account)
            lock(character)
            {
                if(!session.IsConnect||!session.BalanceWritesOpen||!account.Chars.Contains(character.UUID)||character.Money<0||character.Money>int.MaxValue)return null;
                WriteGate.Wait();bool started=false;
                try
                {
                    using var db=new ServerBD("MainDB");
                    if(!FlushWalletSnapshot(db,character.UUID,character.Money))return null;
                    started=true;
                    var result=commit(db,(int)character.Money);
                    if(result!=null)character.Money=result.Cash;
                    return result;
                }
                catch(Exception e)
                {
                    uncertain=started;if(started)session.BalanceWritesOpen=false;
                    Log.Write($"Business shop purchase failed: {e.GetType().Name}",nLog.Type.Error);return null;
                }
                finally{WriteGate.Release();}
            }
        }

        internal static bool CommitPersonalShowroom(ExtPlayer player,PersonalShowroomQuote q,Guid operation,Func<bool> current,
            Func<PersonalShowroomReceipt,bool> publish,Action<PersonalShowroomReceipt> freeze,out PersonalShowroomReceipt receipt)
        {
            receipt=null;var a=player.GetAccountData();var c=player.GetCharacterData();var s=player.GetSessionData();
            bool Exact()=>a!=null&&c!=null&&s!=null&&ReferenceEquals(player.GetAccountData(),a)&&ReferenceEquals(player.GetCharacterData(),c)&&ReferenceEquals(player.GetSessionData(),s)&&s.IsConnect&&s.BalanceWritesOpen&&!a.PurchaseStateUncertain&&!c.PurchaseProgressUncertain;
            bool Current()=>Exact()&&current!=null&&current()&&!Core.Admin.IsServerStoping;
            if(!PersonalShowroomStore.Valid(q)||!Current()||q.Actor!=c.UUID||q.Cash!=c.Money||q.Rb!=a.RedBucks||
                !Monitor.IsEntered(a)||!Monitor.IsEntered(c)||!Monitor.IsEntered(Chars.Repository.InventoryDragGate)||!Monitor.IsEntered(Chars.WarehouseCache.Gate("char_"+c.UUID))||
                !Monitor.IsEntered(Chars.WarehouseCache.Gate(c.UUID))||!Monitor.IsEntered(Core.VehicleManager.PlateCacheGate)||!Monitor.IsEntered(Core.BusinessManager.MarketPriceGate)||
                !OrganizationFleetPurchaseStore.TryDebit(q.Cash,q.Rb,q.Route,q.Price,out int cash,out int rb)||publish==null||freeze==null||!WriteGate.Wait(2000))return false;
            bool started=false;PersonalShowroomReceipt committed=null;
            void Freeze(){a.PurchaseStateUncertain=true;c.PurchaseProgressUncertain=true;if(ReferenceEquals(player.GetCharacterData(),c)&&ReferenceEquals(player.GetSessionData(),s))s.BalanceWritesOpen=false;try{freeze(committed);}catch(Exception){}}
            try
            {
                if(!Current())return false;using var db=new ServerBD("MainDB");
                if(!FlushWalletSnapshot(db,c.UUID,c.Money)||!FlushPurchaseRb(db,a.Login.ToLowerInvariant(),a.RedBucks)){Freeze();return false;}
                string owner="char_"+c.UUID,warehouse=WarehouseStore.LocationName(c.UUID);
                var scope=db.ItemsData.Where(x=>x.DataId==owner||x.DataId==warehouse).ToArray();
                bool applied=Items.CommitClear(scope,new[]{owner,warehouse},()=>
                {
                    if(!Current())return false;started=true;committed=PersonalShowroomStore.Buy(db,q,operation,DateTime.UtcNow,FinanceLedgerStore.AppendShowroom);if(committed==null)return false;
                    var r=committed;if(r.Operation!=operation.ToString("N")||r.Actor!=q.Actor||r.Name!=q.Name||!string.Equals(r.Login,a.Login,StringComparison.OrdinalIgnoreCase)||
                        r.Route!=q.Route||r.Price!=q.Price||r.Number!=q.Number||r.Model!=q.Model||r.Components!=q.Components||r.Air!=q.Air||r.VehicleId<=0||r.KeyId<=0||
                        r.CashBefore!=q.Cash||r.CashAfter!=cash||r.RbBefore!=q.Rb||r.RbAfter!=rb||r.HouseId!=q.HouseId||r.GarageId!=q.GarageId||!Current())
                        throw new InvalidOperationException("Committed personal showroom identity changed.");
                    c.Money=cash;a.RedBucks=rb;
                    if(!publish(r)||!Exact()||c.Money!=cash||a.RedBucks!=rb||!PersonalShowroomStore.MarkPublished(db,r))throw new InvalidOperationException("Personal showroom acknowledgement failed.");
                    return true;
                });
                receipt=committed;return applied;
            }
            catch(Exception e){receipt=committed;if(started)Freeze();Log.Write($"Personal showroom failed: {e.GetType().Name}",nLog.Type.Error);return false;}
            finally{WriteGate.Release();}
        }

        internal static bool CommitOrganizationFleetPurchase(ExtPlayer player,OrganizationFleetQuote q,Guid operation,Func<bool> current,
            Func<OrganizationFleetReceipt,bool> publish,Action freeze,out OrganizationFleetReceipt receipt)
        {
            receipt=null;var a=player.GetAccountData();var c=player.GetCharacterData();var s=player.GetSessionData();
            bool Exact()=>a!=null&&c!=null&&s!=null&&ReferenceEquals(player.GetAccountData(),a)&&ReferenceEquals(player.GetCharacterData(),c)&&ReferenceEquals(player.GetSessionData(),s)&&s.IsConnect&&s.BalanceWritesOpen&&!a.PurchaseStateUncertain&&!c.PurchaseProgressUncertain;
            bool Current()=>Exact()&&current!=null&&current()&&!Core.Admin.IsServerStoping;
            if(!OrganizationFleetPurchaseStore.Valid(q)||!Current()||q.Auth.Uuid!=c.UUID||q.Cash!=c.Money||q.Rb!=a.RedBucks||
                !Monitor.IsEntered(a)||!Monitor.IsEntered(c)||!Monitor.IsEntered(Organizations.Manager.MembershipGate)||!Monitor.IsEntered(Core.VehicleManager.PlateCacheGate)||!Monitor.IsEntered(Core.BusinessManager.MarketPriceGate)||
                !OrganizationFleetPurchaseStore.TryDebit(q.Cash,q.Rb,q.Route,q.Price,out int cash,out int rb)||publish==null||freeze==null||!WriteGate.Wait(2000))return false;
            bool started=false;
            void Freeze(){a.PurchaseStateUncertain=true;c.PurchaseProgressUncertain=true;if(ReferenceEquals(player.GetCharacterData(),c)&&ReferenceEquals(player.GetSessionData(),s))s.BalanceWritesOpen=false;try{freeze();}catch(Exception){}}
            try
            {
                if(!Current())return false;using var db=new ServerBD("MainDB");
                if(!FlushWalletSnapshot(db,c.UUID,c.Money)||!FlushPurchaseRb(db,a.Login.ToLowerInvariant(),a.RedBucks)){Freeze();return false;}
                if(!Current())return false;started=true;
                receipt=OrganizationFleetPurchaseStore.Buy(db,q,operation,DateTime.UtcNow);if(receipt==null)return false;var r=receipt;
                if(r.Operation!=operation.ToString("N")||r.Actor!=c.UUID||r.Name!=player.Name||!string.Equals(r.Login,a.Login,StringComparison.OrdinalIgnoreCase)||r.OrgId!=q.Auth.OrgId||
                    r.Owner!=q.Auth.OwnerUuid||r.Route!=q.Route||r.Office!=q.Office||r.Number!=q.Number||r.Model!=q.Model||r.Slot!=q.Slot||r.Components!=q.Components||
                    r.Price!=q.Price||r.CashBefore!=q.Cash||r.CashAfter!=cash||r.RbBefore!=q.Rb||r.RbAfter!=rb||!Current())throw new InvalidOperationException("Committed family fleet identity changed.");
                c.Money=cash;a.RedBucks=rb;
                if(!publish(r)||!Exact()||c.Money!=cash||a.RedBucks!=rb||!OrganizationFleetPurchaseStore.MarkPublished(db,r))throw new InvalidOperationException("Family fleet native acknowledgement failed.");
                return true;
            }
            catch(Exception e){if(started)Freeze();Log.Write($"Family fleet purchase failed: {e.GetType().Name}",nLog.Type.Error);return false;}
            finally{WriteGate.Release();}
        }

        internal static bool CommitOrganizationDissolution(ExtPlayer player,OrganizationDissolutionSnapshot scope,Guid operation,Func<bool> current,
            Func<OrganizationDissolutionReceipt,bool> publish,Action freeze,out OrganizationDissolutionReceipt receipt)
        {
            receipt=null;var a=player.GetAccountData();var c=player.GetCharacterData();var s=player.GetSessionData();var q=scope?.Quote;
            bool Exact()=>a!=null&&c!=null&&s!=null&&ReferenceEquals(player.GetAccountData(),a)&&ReferenceEquals(player.GetCharacterData(),c)&&ReferenceEquals(player.GetSessionData(),s)&&s.IsConnect&&s.BalanceWritesOpen&&!a.PurchaseStateUncertain&&!c.PurchaseProgressUncertain;
            bool Current()=>Exact()&&current!=null&&current()&&!Core.Admin.IsServerStoping;
            if(!OrganizationDissolutionStore.Valid(q)||c==null||q.Actor!=c.UUID||scope.Cash!=c.Money||scope.Earned!=c.EarnedMoney||!Current()||!Monitor.IsEntered(a)||!Monitor.IsEntered(c)||!Monitor.IsEntered(Organizations.Manager.MembershipGate)||
                !OrganizationDissolutionStore.TryBalance(scope.Cash,scope.Earned,q.Refund,out int next,out ulong nextEarned)||publish==null||freeze==null||!WriteGate.Wait(2000))return false;
            bool started=false;
            void FreezeActor(){Core.OrganizationDissolution.RememberActor(c.UUID);c.PurchaseProgressUncertain=true;if(ReferenceEquals(player.GetCharacterData(),c)&&ReferenceEquals(player.GetSessionData(),s))s.BalanceWritesOpen=false;}
            try
            {
                if(!Current())return false;using var db=new ServerBD("MainDB");
                if(!FlushWalletSnapshot(db,c.UUID,c.Money)){FreezeActor();return false;}
                if(!Current())return false;started=true;
                receipt=OrganizationDissolutionStore.Dissolve(db,scope,operation,DateTime.UtcNow);
                if(receipt==null)return false;var r=receipt;
                if(r.Operation!=operation.ToString("N")||r.Actor!=q.Actor||r.Name!=q.Name||!string.Equals(r.Login,q.Login,StringComparison.OrdinalIgnoreCase)||r.OrgId!=q.OrgId||r.OrgName!=q.OrgName||
                    r.Refund!=q.Refund||r.CashBefore!=scope.Cash||r.CashAfter!=next||r.EarnedBefore!=scope.Earned||r.EarnedAfter!=nextEarned||r.MoneyBaseline!=scope.MoneyBaseline||r.MoneyRetained!=scope.MoneyRetained||
                    r.Retained!=scope.ResourceRetained||r.MaterialsBaseline!=scope.ResourceBaseline.Materials||r.DrugsBaseline!=scope.ResourceBaseline.Drugs||r.MedkitsBaseline!=scope.ResourceBaseline.Medkits||
                    !OrganizationDissolutionStore.SameMembers(scope.Members,OrganizationDissolutionStore.ReceiptMembers(r))||!Current())throw new InvalidOperationException("Committed family dissolution identity changed.");
                c.Money=next;c.EarnedMoney=nextEarned;
                if(!publish(r)||!Exact()||c.Money!=next||c.EarnedMoney!=nextEarned||!OrganizationDissolutionStore.MarkPublished(db,r))throw new InvalidOperationException("Family dissolution cache/native acknowledgement failed.");
                return true;
            }
            catch(Exception e)
            {
                if(started){FreezeActor();try{freeze();}catch(Exception){}}
                Log.Write($"Family dissolution failed: {e.GetType().Name}",nLog.Type.Error);return false;
            }
            finally{WriteGate.Release();}
        }

        internal static bool CommitOrganizationCreation(ExtPlayer player,OrganizationCreationSnapshot scope,Guid operation,Func<bool> current,
            Func<OrganizationCreationReceipt,bool> publish,Action<OrganizationCreationReceipt> freeze,out OrganizationCreationReceipt receipt)
        {
            receipt=null;var a=player.GetAccountData();var c=player.GetCharacterData();var s=player.GetSessionData();var q=scope?.Quote;
            bool Exact()=>a!=null&&c!=null&&s!=null&&ReferenceEquals(player.GetAccountData(),a)&&ReferenceEquals(player.GetCharacterData(),c)&&ReferenceEquals(player.GetSessionData(),s)&&
                s.IsConnect&&s.BalanceWritesOpen&&!a.PurchaseStateUncertain&&!c.PurchaseProgressUncertain;
            bool Current()=>Exact()&&current!=null&&current()&&!Core.Admin.IsServerStoping;
            if(!OrganizationCreationStore.Valid(q)||c==null||q.Actor!=c.UUID||scope.Cash!=c.Money||!Current()||!Monitor.IsEntered(a)||!Monitor.IsEntered(c)||
                !OrganizationCreationStore.TryPrice(q.Price,scope.Cash,out int next)||publish==null||freeze==null||!WriteGate.Wait(2000))return false;
            bool started=false;
            void FreezeActor(){Core.OrganizationCreation.RememberActor(c.UUID);c.PurchaseProgressUncertain=true;if(ReferenceEquals(player.GetCharacterData(),c)&&ReferenceEquals(player.GetSessionData(),s))s.BalanceWritesOpen=false;}
            try
            {
                if(!Current())return false;using var db=new ServerBD("MainDB");
                if(!FlushWalletSnapshot(db,c.UUID,c.Money)){FreezeActor();return false;}
                if(!Current())return false;started=true;
                receipt=OrganizationCreationStore.Create(db,scope,operation,DateTime.Now);
                if(receipt==null)return false;
                var r=receipt;
                if(r.Operation!=operation.ToString("N")||r.Actor!=q.Actor||r.Name!=q.Name||!string.Equals(r.Login,q.Login,StringComparison.OrdinalIgnoreCase)||r.OrgId<=0||r.OrganizationName!=scope.OrganizationName||
                    r.Crime!=scope.Crime||r.Price!=q.Price||r.CashBefore!=scope.Cash||r.CashAfter!=next||r.Ranks!=scope.Ranks||r.AdminLevel!=q.AdminLevel||r.Warns!=q.Warns||r.DimensionBase!=q.DimensionBase||!Current())throw new InvalidOperationException("Committed family creation identity changed.");
                c.Money=next;
                if(!publish(r)||!Exact()||c.Money!=next||!OrganizationCreationStore.MarkPublished(db,r))throw new InvalidOperationException("Family creation cache/native acknowledgement failed.");
                return true;
            }
            catch(Exception e)
            {
                if(started)
                {
                    FreezeActor();
                    try
                    {
                        if(receipt==null){using var inspect=new ServerBD("MainDB");receipt=inspect.GetTable<OrganizationCreationReceipt>().SingleOrDefault(r=>r.Operation==operation.ToString("N")&&r.Actor==q.Actor&&!r.Published);}
                        freeze(receipt);
                    }
                    catch(Exception){try{freeze(receipt);}catch(Exception){}}
                }
                Log.Write($"Family creation failed: {e.GetType().Name}",nLog.Type.Error);return false;
            }
            finally{WriteGate.Release();}
        }

        internal static bool CommitStateHousePurchase(ExtPlayer player,StateHousePurchaseSnapshot scope,Guid operation,
            Func<bool> current,Func<StateHousePurchaseResult,bool> publish,Action freeze)
        {
            var a=player.GetAccountData();var c=player.GetCharacterData();var session=player.GetSessionData();var q=scope?.Quote;
            bool Exact()=>a!=null&&c!=null&&session!=null&&ReferenceEquals(player.GetAccountData(),a)&&ReferenceEquals(player.GetCharacterData(),c)&&
                ReferenceEquals(player.GetSessionData(),session)&&session.IsConnect&&session.BalanceWritesOpen&&!a.PurchaseStateUncertain&&!c.PurchaseProgressUncertain;
            bool Current()=>Exact()&&current!=null&&current()&&!Core.Admin.IsServerStoping;
            if(!StateHousePurchaseStore.Valid(q)||q.Actor!=c?.UUID||scope.Cash!=c.Money||!Current()||!Monitor.IsEntered(a)||!Monitor.IsEntered(c)||
                !StateHousePurchaseStore.TryPrice(q.Price,scope.Cash,q.AdminLevel,out int next)||publish==null||freeze==null||!WriteGate.Wait(2000))return false;
            bool started=false;
            void FreezeActor(){Core.StateHousePurchase.RememberActor(c.UUID);c.PurchaseProgressUncertain=true;if(ReferenceEquals(player.GetCharacterData(),c)&&ReferenceEquals(player.GetSessionData(),session))session.BalanceWritesOpen=false;}
            try
            {
                if(!Current())return false;
                using var db=new ServerBD("MainDB");
                if(!FlushWalletSnapshot(db,c.UUID,c.Money)){FreezeActor();return false;}
                if(!Current())return false;
                started=true;
                var result=StateHousePurchaseStore.Buy(db,scope,operation,VehicleModel.AirAutoRoom.isAirCar,DateTime.UtcNow,FinanceLedgerStore.AppendStateHouse);
                if(result==null)return false;
                var r=result.Receipt;
                if(r==null||r.Operation!=operation.ToString("N")||r.Buyer!=q.Actor||r.Name!=q.Name||!string.Equals(r.Login,q.Login,StringComparison.OrdinalIgnoreCase)||r.HouseId!=q.HouseId||r.HouseType!=q.Type||
                    r.Price!=q.Price||r.BankId!=q.BankId||r.ReserveBefore!=scope.ReserveBefore||r.ReserveAfter!=q.Reserve||r.CashBefore!=scope.Cash||r.CashAfter!=next||r.TargetGarageId!=q.GarageId||!Current())throw new InvalidOperationException("State property committed scope changed.");
                c.Money=next;
                if(!publish(result)||!Exact()||c.Money!=next||!StateHousePurchaseStore.MarkPublished(db,r))throw new InvalidOperationException("State property native/cache acknowledgement failed.");
                return true;
            }
            catch(Exception e)
            {
                if(started){FreezeActor();try{freeze();}catch(Exception){}}
                Log.Write($"State property purchase failed: {e.GetType().Name}",nLog.Type.Error);return false;
            }
            finally{WriteGate.Release();}
        }

        internal static VehicleRepairResult CommitVehicleRepair(ExtPlayer player,Func<ServerBD,int,VehicleRepairResult> commit,out bool uncertain)
        {
            uncertain=false;
            var account=player.GetAccountData();var character=player.GetCharacterData();var session=player.GetSessionData();
            bool Exact()=>account!=null&&character!=null&&session!=null&&ReferenceEquals(player.GetAccountData(),account)&&
                ReferenceEquals(player.GetCharacterData(),character)&&ReferenceEquals(player.GetSessionData(),session)&&session.IsConnect&&session.BalanceWritesOpen;
            if(!Exact()||commit==null||Core.Admin.IsServerStoping||!Monitor.IsEntered(account)||!Monitor.IsEntered(character)||
                !account.Chars.Contains(character.UUID)||character.Money<0||character.Money>int.MaxValue||!WriteGate.Wait(2000))return null;
            bool started=false;
            try
            {
                if(!Exact())return null;
                using var db=new ServerBD("MainDB");
                if(!FlushWalletSnapshot(db,character.UUID,character.Money)||!Exact())return null;
                started=true;var result=commit(db,(int)character.Money);
                if(result!=null)
                {
                    if(!Exact())throw new InvalidOperationException("Committed repair wallet actor changed.");
                    character.Money=result.Receipt.CashAfter;
                }
                return result;
            }
            catch(Exception e)
            {
                uncertain=started;if(started&&ReferenceEquals(player.GetSessionData(),session))session.BalanceWritesOpen=false;
                Log.Write($"Vehicle repair payment failed: {e.GetType().Name}",nLog.Type.Error);return null;
            }
            finally{WriteGate.Release();}
        }
        internal static VehicleEvacResult CommitVehicleEvac(ExtPlayer player,Func<ServerBD,int,VehicleEvacResult> commit,out bool uncertain)
        {
            uncertain=false;
            var account=player.GetAccountData();var character=player.GetCharacterData();var session=player.GetSessionData();
            bool Exact()=>account!=null&&character!=null&&session!=null&&ReferenceEquals(player.GetAccountData(),account)&&
                ReferenceEquals(player.GetCharacterData(),character)&&ReferenceEquals(player.GetSessionData(),session)&&session.IsConnect&&session.BalanceWritesOpen;
            if(!Exact()||commit==null||Core.Admin.IsServerStoping||!Monitor.IsEntered(account)||!Monitor.IsEntered(character)||
                !account.Chars.Contains(character.UUID)||character.Money<0||character.Money>int.MaxValue||!WriteGate.Wait(2000))return null;
            bool started=false;
            try
            {
                if(!Exact())return null;
                using var db=new ServerBD("MainDB");
                if(!FlushWalletSnapshot(db,character.UUID,character.Money)||!Exact())return null;
                started=true;var result=commit(db,(int)character.Money);
                if(result!=null)
                {
                    if(!Exact())throw new InvalidOperationException("Committed evac wallet actor changed.");
                    character.Money=result.Receipt.CashAfter;
                }
                return result;
            }
            catch(Exception e)
            {
                uncertain=started;if(started&&ReferenceEquals(player.GetSessionData(),session))session.BalanceWritesOpen=false;
                Log.Write($"Vehicle evacuation payment failed: {e.GetType().Name}",nLog.Type.Error);return null;
            }
            finally{WriteGate.Release();}
        }
        internal static T CommitStationFuel<T>(ExtPlayer player,Func<ServerBD,int,T> commit,out bool uncertain) where T:ShopSaleResult
        {
            uncertain=false;
            var account=player.GetAccountData();var character=player.GetCharacterData();var session=player.GetSessionData();
            bool Exact()=>account!=null&&character!=null&&session!=null&&ReferenceEquals(player.GetAccountData(),account)&&
                ReferenceEquals(player.GetCharacterData(),character)&&ReferenceEquals(player.GetSessionData(),session)&&session.IsConnect&&session.BalanceWritesOpen;
            if(!Exact()||commit==null||Core.Admin.IsServerStoping||!Monitor.IsEntered(account)||!Monitor.IsEntered(character)||
                !Monitor.IsEntered(MoneySystem.Bank.BalanceLock)||!account.Chars.Contains(character.UUID)||character.Money<0||character.Money>int.MaxValue||!WriteGate.Wait(2000))return null;
            bool started=false;
            try
            {
                if(!Exact())return null;
                using var db=new ServerBD("MainDB");
                if(!FlushWalletSnapshot(db,character.UUID,character.Money)||!Exact())return null;
                started=true;
                var result=commit(db,(int)character.Money);
                if(result!=null)
                {
                    if(!Exact())throw new InvalidOperationException("Committed station wallet actor changed.");
                    character.Money=result.Cash;
                }
                return result;
            }
            catch(Exception e)
            {
                uncertain=started;
                if(started&&ReferenceEquals(player.GetSessionData(),session))session.BalanceWritesOpen=false;
                Log.Write($"Station fuel purchase failed: {e.GetType().Name}",nLog.Type.Error);return null;
            }
            finally{WriteGate.Release();}
        }
        // The caller holds both exact vehicle locks while this method
        // serializes the character wallet writer and commits the exchange.
        public static bool? CommitPlateExchange(ExtPlayer player,string holder,int firstId,string firstNumber,int secondId,string secondNumber)
        {
            var account=player.GetAccountData();var character=player.GetCharacterData();var session=player.GetSessionData();
            if(account==null||character==null||session==null||Core.Admin.IsServerStoping)return false;
            lock(account)
            lock(character)
            {
                if(!session.IsConnect||!session.BalanceWritesOpen||!account.Chars.Contains(character.UUID)||character.Money<PlateStore.ExchangeFee||character.Money>int.MaxValue)return false;
                WriteGate.Wait();bool started=false;
                try
                {
                    using var db=new ServerBD("MainDB");
                    if(!FlushWalletSnapshot(db,character.UUID,character.Money))return false;
                    started=true;
                    if(!PlateStore.SwapOwned(db,account.Login,character.UUID,holder,firstId,firstNumber,secondId,secondNumber,(int)character.Money))return false;
                    character.Money-=PlateStore.ExchangeFee;
                    return true;
                }
                catch(Exception e)
                {
                    if(started)session.BalanceWritesOpen=false;
                    Log.Write($"Plate exchange persistence failed: {e.GetType().Name}",nLog.Type.Error);
                    return started?(bool?)null:false;
                }
                finally{WriteGate.Release();}
            }
        }

        public static bool CommitTrade(ExtPlayer first,ExtPlayer second,int firstOffer,int secondOffer,Func<ServerBD,int,int,bool> commit)
        {
            var a=first.GetCharacterData();var b=second.GetCharacterData();
            var sa=first.GetSessionData();var sb=second.GetSessionData();
            if(a==null||b==null||a.UUID>=b.UUID||sa==null||sb==null||commit==null||Core.Admin.IsServerStoping)return false;
            lock(a)
            lock(b)
            {
                if(!sa.IsConnect||!sb.IsConnect||!sa.BalanceWritesOpen||!sb.BalanceWritesOpen||
                   a.Money<0||b.Money<0||a.Money>int.MaxValue||b.Money>int.MaxValue||
                   !TradeStore.TryCash((int)a.Money,(int)b.Money,firstOffer,secondOffer,out int nextA,out int nextB))return false;
                WriteGate.Wait();bool started=false;
                try
                {
                    using var db=new ServerBD("MainDB");
                    if(!FlushWalletSnapshot(db,a.UUID,a.Money)||!FlushWalletSnapshot(db,b.UUID,b.Money))return false;
                    started=true;
                    if(!commit(db,(int)a.Money,(int)b.Money))return false;
                    a.Money=nextA;b.Money=nextB;
                    a.EarnedMoney+=(ulong)secondOffer;b.EarnedMoney+=(ulong)firstOffer;
                }
                catch
                {
                    if(started){sa.BalanceWritesOpen=false;sb.BalanceWritesOpen=false;}
                    throw;
                }
                finally{WriteGate.Release();}
            }
            try
            {
                Trigger.ClientEvent(first,"client.charStore.Money",a.Money);
                Trigger.ClientEvent(second,"client.charStore.Money",b.Money);
            }
            catch(Exception e){Log.Write($"Trade wallet notification failed: {e.GetType().Name}");}
            return true;
        }

        public static bool CommitInventoryPurchase(ExtPlayer buyer,ExtPlayer seller,int price,Func<ServerBD,Func<bool>,bool> commit)
        {
            var a=buyer.GetCharacterData();var b=seller.GetCharacterData();
            var sa=buyer.GetSessionData();var sb=seller.GetSessionData();
            if(a==null||b==null||a.UUID==b.UUID||sa==null||sb==null||price<=0||Core.Admin.IsServerStoping)return false;
            int first=a.UUID,second=b.UUID;
            lock(first<second?a:b)
            lock(first<second?b:a)
            {
                if(!sa.IsConnect||!sb.IsConnect||!sa.BalanceWritesOpen||!sb.BalanceWritesOpen||
                   !BalanceRules.TryChange(a.Money,-(long)price,out var nextA)||
                   !BalanceRules.TryChange(b.Money,price,out var nextB))return false;
                WriteGate.Wait();bool started=false;
                try
                {
                    using var db=new ServerBD("MainDB");
                    if(!FlushWalletSnapshot(db,a.UUID,a.Money)||!FlushWalletSnapshot(db,b.UUID,b.Money))return false;
                    started=true;
                    if(!commit(db,()=>InventoryBatchStore.TransferWallets(db,a.UUID,b.UUID,(int)a.Money,(int)b.Money,price)))return false;
                    a.Money=nextA;b.Money=nextB;b.EarnedMoney+=(ulong)price;
                }
                catch
                {
                    if(started){sa.BalanceWritesOpen=false;sb.BalanceWritesOpen=false;}
                    throw;
                }
                finally{WriteGate.Release();}
            }
            try
            {
                Trigger.ClientEvent(buyer,"client.charStore.Money",a.Money);
                Trigger.ClientEvent(seller,"client.charStore.Money",b.Money);
            }
            catch(Exception e){Log.Write($"Purchase notification failed: {e.GetType().Name}");}
            return true;
        }

        // Hourly salary is an authoritative server-only obligation, not a
        // latest-balance snapshot. If immediate settlement is unavailable the
        // usual durable payout worker can retry, even after disconnect.
        public static int PaydaySalary(ExtPlayer player,Guid cycle,int amount)
        {
            if(cycle==Guid.Empty||amount<=0||Core.Admin.IsServerStoping)return 0;
            var account=player.GetAccountData();var character=player.GetCharacterData();var session=player.GetSessionData();
            if(account==null||character==null||session==null)return 0;
            bool Current()=>session.IsConnect&&session.BalanceWritesOpen&&ReferenceEquals(player.GetSessionData(),session)&&
                ReferenceEquals(player.GetCharacterData(),character)&&ReferenceEquals(player.GetAccountData(),account)&&account.Chars.Contains(character.UUID)&&character.LastHourMin>=15;
            lock(account)
            lock(character)
            {
                if(!Current()||Core.Admin.IsServerStoping||character.PurchaseProgressUncertain)return 0;
                try
                {
                    using var db=new ServerBD("MainDB");
                    var row=PayoutStore.QueuePayday(db,cycle,character.UUID,amount);
                    if(row==null||row.Settled)return 0;
                    return Current()&&SettleWalletPayout(player,row)?amount:0;
                }
                catch(Exception e){Log.Write($"Payday obligation failed: {e.GetType().Name}",nLog.Type.Error);return 0;}
            }
        }

        public static bool SettleWalletPayout(ExtPlayer player,PayoutRow row)
        {
            var character=player.GetCharacterData();var session=player.GetSessionData();
            bool payday=PayoutStore.IsPayday(row);
            if(character==null||character.UUID!=row.Uuid||session==null||!session.IsConnect||!session.BalanceWritesOpen)return false;
            PayoutResult result;
            lock(character)
            {
                if(!session.IsConnect||!session.BalanceWritesOpen||!ReferenceEquals(player.GetSessionData(),session)||!ReferenceEquals(player.GetCharacterData(),character)||character.Money<0||character.Money>int.MaxValue||(payday&&character.PurchaseProgressUncertain))return false;
                WriteGate.Wait();bool started=false;
                try
                {
                    using var db=new ServerBD("MainDB");
                    if(!FlushWalletSnapshot(db,character.UUID,character.Money)||!ReferenceEquals(player.GetSessionData(),session)||!ReferenceEquals(player.GetCharacterData(),character))return false;
                    started=true;
                    result=PayoutStore.SettleWallet(db,row.Source,row.Uuid,(int)character.Money,FinanceLedgerStore.AppendPayout,character.EarnedMoney);
                    if(!result.Applied)return false;
                    character.Money=result.Balance;
                    character.EarnedMoney=result.Earned??(character.EarnedMoney+(ulong)result.Row.Amount);
                }
                catch(Exception e)
                {
                    if(started){session.BalanceWritesOpen=false;if(payday)character.PurchaseProgressUncertain=true;}
                    Log.Write($"Wallet payout failed: {e.GetType().Name}",nLog.Type.Error);return false;
                }
                finally{WriteGate.Release();}
            }
            try{Trigger.ClientEvent(player,"client.charStore.Money",result.Balance);}catch(Exception e){Log.Write($"Payout UI failed: {e.GetType().Name}");}
            return true;
        }

        internal static T CommitGovernmentVehicleRelease<T>(ExtPlayer player,
            NeptuneEvo.Accounts.Models.AccountData account,NeptuneEvo.Character.Models.CharacterData character,
            NeptuneEvo.Players.Models.SessionData session,Func<ServerBD,T> commit,out bool uncertain) where T:class
        {
            uncertain=false;
            bool Current()=>account!=null&&character!=null&&session!=null&&session.IsConnect&&session.BalanceWritesOpen&&
                ReferenceEquals(player.GetAccountData(),account)&&ReferenceEquals(player.GetCharacterData(),character)&&
                ReferenceEquals(player.GetSessionData(),session)&&account.Chars.Contains(character.UUID)&&
                !Core.Admin.IsServerStoping;
            if(!Current()||commit==null)return null;
            // Caller holds the exact account and character locks.
            if(!WriteGate.Wait(2000))return null;
            bool started=false;
            try
            {
                if(!Current())return null;
                using var db=new ServerBD("MainDB");
                if(!FlushWalletSnapshot(db,character.UUID,character.Money))return null;
                started=true;
                return commit(db);
            }
            catch(Exception e)
            {
                uncertain=started;Log.Write($"Government vehicle release failed: {e.GetType().Name}",nLog.Type.Error);
                return null;
            }
            finally{WriteGate.Release();}
        }

        // The offline login and character request gates are held by the
        // caller. Never let a still-pending old wallet/RB snapshot overwrite
        // a committed reset: wait for the worker and retry instead.
        internal static T CommitOfflineClear<T>(int uuid,string login,Func<T> commit,out bool uncertain) where T:class
        {
            uncertain=false;
            if(uuid<=0||string.IsNullOrWhiteSpace(login)||commit==null||Core.Admin.IsServerStoping)return null;
            WriteGate.Wait();bool started=false;
            try
            {
                if(MoneyUpdateList.TryPeek(uuid,out _)||DonateUpdateList.TryPeek(login.ToLowerInvariant(),out _))return null;
                started=true;return commit();
            }
            catch(Exception e){uncertain=started;Log.Write($"Offline reset failed: {e.GetType().Name}",nLog.Type.Error);return null;}
            finally{WriteGate.Release();}
        }

        // All queued balance writes are serialized, and acknowledged only after the
        // actual DB row was updated. Full character/account saves must not write
        // a competing, possibly older balance snapshot.
        public static async Task<bool> FlushWallet(ServerBD db, int uuid)
        {
            await WriteGate.WaitAsync().ConfigureAwait(false);
            try
            {
                if (!MoneyUpdateList.TryPeek(uuid, out var entry)) return true;
                if (!await TransactionPersistence.SetWallet(db, uuid, entry.Value))
                    return false;
                return MoneyUpdateList.Acknowledge(entry);
            }
            catch (Exception e) { Log.Write($"Wallet persistence failed: {e.GetType().Name}", nLog.Type.Error); return false; }
            finally { WriteGate.Release(); }
        }

        public static async Task<bool> FlushDonate(ServerBD db, string login)
        {
            if (string.IsNullOrWhiteSpace(login)) return false;
            login = login.ToLowerInvariant();
            await WriteGate.WaitAsync().ConfigureAwait(false);
            try
            {
                if (!DonateUpdateList.TryPeek(login, out var entry)) return true;
                if (!await TransactionPersistence.SetDonate(db, login, entry.Value))
                    return false;
                return DonateUpdateList.Acknowledge(entry);
            }
            catch (Exception e) { Log.Write($"RedBucks persistence failed: {e.GetType().Name}", nLog.Type.Error); return false; }
            finally { WriteGate.Release(); }
        }
    }
}
