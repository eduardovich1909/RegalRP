using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using global::Database;
using NeptuneEvo.Accounts;
using NeptuneEvo.Character;
using NeptuneEvo.Database;
using NeptuneEvo.Fractions.Models;
using NeptuneEvo.Fractions.Player;
using NeptuneEvo.Handles;
using NeptuneEvo.Players;
using Newtonsoft.Json;
using Redage.SDK;

namespace NeptuneEvo.Core
{
    internal static class GovernmentFuel
    {
        internal static readonly int[] GovernmentIds={6,7,8,9,14,15,18};
        private static readonly nLog Log=new nLog("GovernmentFuel");
        private static readonly FuelLimitIntentStore Drafts=new FuelLimitIntentStore();
        // The migration preserves each existing fuel budget; startup may only
        // read it. The first operational day establishes the baseline without a grant.
        internal static void Initialize()
        {
            using var db=new ServerBD("MainDB");
            foreach(int id in GovernmentIds)
            {
                var faction=Fractions.Manager.GetFractionData(id);
                var budget=FuelBudgetStore.Read(db,id);
                if(faction==null||!budget.HasValue||!faction.FuelBudget.Initialize(budget.Value))
                    throw new InvalidOperationException($"Government fuel budget {id} not initialized.");
            }
        }
        internal static bool EnsureDay(FractionData faction)
        {
            if(faction==null||!FuelBudgetStore.IsGovernment(faction.Id)||Admin.IsServerStoping)return false;
            using var lease=faction.FuelBudget.TryAcquire();
            if(lease==null)return false;
            var before=lease.Current;
            int day=FuelBudgetStore.DayKey(DateTime.Now);
            if(!FuelBudgetStore.TryForDay(before,day,out var expected))
            {lease.Freeze();Log.Write($"Government fuel budget {faction.Id}: invalid day/state.",nLog.Type.Error);return false;}
            if(expected.Equals(before))return true;
            try
            {
                using var db=new ServerBD("MainDB");
                var status=FuelBudgetStore.EnsureDay(db,faction.Id,before,day,out var after);
                if(status!=FuelBudgetStatus.Applied||!lease.PublishCommitted(before,after))
                {lease.Freeze();Log.Write($"Government fuel budget {faction.Id}: daily reconciliation required.",nLog.Type.Error);return false;}
                return true;
            }
            catch(Exception e){lease.Freeze();Log.Write($"Government fuel budget reset failed: {e.GetType().Name}",nLog.Type.Error);return false;}
        }
        internal static void EnsureDaily()
        {
            foreach(int id in GovernmentIds)EnsureDay(Fractions.Manager.GetFractionData(id));
        }
        internal static FuelAuthoritySnapshot CaptureAuthority(ExtPlayer player,bool mayor,out FractionMemberData member,out FractionData faction)
        {
            member=null;faction=null;
            if(player==null||!player.Exists||!Monitor.IsEntered(Fractions.Manager.MembershipGate)||Admin.IsServerStoping)return null;
            var a=player.GetAccountData();var c=player.GetCharacterData();var s=player.GetSessionData();
            if(a==null||c==null||s==null||!s.IsConnect||!s.BalanceWritesOpen||!c.IsSpawned||!c.IsAlive||s.DeathData.IsDying||s.DeathData.InDeath||
                s.CuffedData.Cuffed||s.CreatorData.Inside||c.DemorganTime>0||!a.Chars.Contains(c.UUID)||a.PurchaseStateUncertain||c.PurchaseProgressUncertain||
                !ReferenceEquals(Main.GetPlayerByUUID(c.UUID),player)||!Main.PlayerUUIDs.TryGetValue(player.Name,out int uuid)||uuid!=c.UUID||player.Name!=s.Name||
                Players.Disconnect.Repository.SavingAccounts.IsActive(a.Login.ToLowerInvariant()))return null;
            member=player.GetFractionMemberData();faction=player.GetFractionData();
            if(member==null||faction==null||member.Id!=faction.Id||member.UUID!=c.UUID||member.Name!=player.Name||
                !FuelBudgetStore.IsGovernment(member.Id)||!Fractions.Manager.FractionTypes.TryGetValue(member.Id,out var type)||type!=FractionsType.Gov||
                Fractions.Manager.IsMembershipBlocked(c.UUID)||!ReferenceEquals(Fractions.Manager.GetFractionMemberData(c.UUID,member.Id),member)||
                Fractions.Manager.MembershipsFor(c.UUID,player.Name).Length!=1||
                mayor&&(member.Id!=6||!player.IsFractionLeader(6)))return null;
            var authority=new FuelAuthoritySnapshot{Uuid=c.UUID,Login=a.Login,Name=player.Name,FractionId=member.Id,Rank=member.Rank,
                DepartmentId=member.DepartmentId,DepartmentRank=member.DepartmentRank,Access=JsonConvert.SerializeObject(member.Access),Lock=JsonConvert.SerializeObject(member.Lock),
                RankAccess=JsonConvert.SerializeObject(faction.Ranks.ToDictionary(p=>p.Key,p=>p.Value.Access)),Departments=JsonConvert.SerializeObject(faction.Departments),Joined=member.Date};
            return FuelBudgetStore.ValidAuthority(authority)?authority:null;
        }
        internal static FuelAuthoritySnapshot CaptureFactionAuthority(ExtPlayer player,out FractionMemberData member,out FractionData faction)
        {
            member=null;faction=null;
            if(player==null||!player.Exists||!Monitor.IsEntered(Fractions.Manager.MembershipGate)||Admin.IsServerStoping)return null;
            var a=player.GetAccountData();var c=player.GetCharacterData();var s=player.GetSessionData();
            if(a==null||c==null||s==null||!s.IsConnect||!s.BalanceWritesOpen||!c.IsSpawned||!c.IsAlive||s.DeathData.IsDying||s.DeathData.InDeath||
                s.CuffedData.Cuffed||s.CreatorData.Inside||c.DemorganTime>0||!a.Chars.Contains(c.UUID)||a.PurchaseStateUncertain||c.PurchaseProgressUncertain||
                !ReferenceEquals(Main.GetPlayerByUUID(c.UUID),player)||!Main.PlayerUUIDs.TryGetValue(player.Name,out int uuid)||uuid!=c.UUID||player.Name!=s.Name||
                Players.Disconnect.Repository.SavingAccounts.IsActive(a.Login.ToLowerInvariant()))return null;
            member=player.GetFractionMemberData();faction=player.GetFractionData();
            if(member==null||faction==null||member.Id!=faction.Id||member.UUID!=c.UUID||member.Name!=player.Name||
                Fractions.Manager.IsMembershipBlocked(c.UUID)||!ReferenceEquals(Fractions.Manager.GetFractionMemberData(c.UUID,member.Id),member)||
                Fractions.Manager.MembershipsFor(c.UUID,player.Name).Length!=1)return null;
            var authority=new FuelAuthoritySnapshot{Uuid=c.UUID,Login=a.Login,Name=player.Name,FractionId=member.Id,Rank=member.Rank,
                DepartmentId=member.DepartmentId,DepartmentRank=member.DepartmentRank,Access=JsonConvert.SerializeObject(member.Access),Lock=JsonConvert.SerializeObject(member.Lock),
                RankAccess=JsonConvert.SerializeObject(faction.Ranks.ToDictionary(p=>p.Key,p=>p.Value.Access)),Departments=JsonConvert.SerializeObject(faction.Departments),Joined=member.Date};
            return FuelBudgetStore.ValidFactionAuthority(authority)?authority:null;
        }
        private static bool IsEditable(int id)=>id==6||id==7||id==8||id==9||id==14||id==15;
        private static void Error(ExtPlayer player)=>Notify.Send(player,NotifyType.Error,NotifyPosition.BottomCenter,
            "Лимит не изменён: откройте меню заново и проверьте полномочия.",4000);
        internal static void StartLimitDraft(ExtPlayer player,int targetId)
        {
            try
            {
                lock(Fractions.Manager.MembershipGate)
                {
                    var auth=CaptureAuthority(player,true,out var member,out var faction);
                    if(auth==null||!IsEditable(targetId)){Error(player);return;}
                    var target=Fractions.Manager.GetFractionData(targetId);
                    if(!EnsureDay(target)){Error(player);return;}
                    using var lease=target.FuelBudget.TryAcquire();
                    if(lease==null){Error(player);return;}
                    var draft=Drafts.Issue(auth,targetId,lease.Current,player,player.GetAccountData(),player.GetCharacterData(),player.GetSessionData(),
                        member,faction,target,DateTime.UtcNow);
                    if(draft==null){Error(player);return;}
                    Trigger.ClientEvent(player,"openInput","Установить лимит госзаправки",$"Денежный лимит ({target.Name}), $",5,"FuelLimitDraft:"+draft.Token.ToString("N"));
                }
            }
            catch(Exception e){Debugs.Repository.Exception(e);Error(player);}
        }
        internal static void DraftInput(ExtPlayer player,string callback,string text)
        {
            try
            {
                var a=player.GetAccountData();var c=player.GetCharacterData();var s=player.GetSessionData();
                if(a==null||c==null||s==null||callback.Length!=47||!Guid.TryParseExact(callback.Substring(15),"N",out var token))return;
                var draft=Drafts.Take(c.UUID,token,player,a,c,s,DateTime.UtcNow);
                if(draft==null)return;
                if(!int.TryParse((text??"").Replace(".",""),out int limit)||limit<=0){Error(player);return;}
                var target=Fractions.Manager.GetFractionData(draft.TargetId);if(target==null){Error(player);return;}
                lock(Fractions.Manager.MembershipGate)
                {
                    bool Current()
                    {
                        var auth=CaptureAuthority(player,true,out var member,out var faction);
                        return auth!=null&&ReferenceEquals(Fractions.Manager.GetFractionData(draft.TargetId),target)&&
                            draft.Matches(auth,draft.Expected,player,a,c,s,member,faction,target,DateTime.UtcNow);
                    }
                    if(!Current()||!Character.Load.Events.CharacterRequests.TryEnter(c.UUID)){Error(player);return;}
                    try
                    {
                        lock(a)
                        lock(c)
                        {
                            using var lease=target.FuelBudget.TryAcquire();
                            if(lease==null||!Current()||!lease.Current.Equals(draft.Expected)){Error(player);return;}
                            try
                            {
                                int day=FuelBudgetStore.DayKey(DateTime.Now);
                                if(day!=draft.Expected.DayKey){Error(player);return;}
                                using var db=new ServerBD("MainDB");
                                var status=FuelBudgetStore.ChangeLimit(db,draft.Authority,target.Id,draft.Expected,day,limit,out var after);
                                if(status!=FuelBudgetStatus.Applied)
                                {
                                    if(status==FuelBudgetStatus.ReloadRequired)lease.Freeze();
                                    Error(player);return;
                                }
                                if(!lease.PublishCommitted(draft.Expected,after))
                                    throw new InvalidOperationException("Committed government fuel budget changed.");
                                Notify.Send(player,NotifyType.Success,NotifyPosition.BottomCenter,$"{target.Name}: лимит {after.Limit}$, осталось {after.Left}$.",4000);
                            }
                            catch(Exception e){lease.Freeze();Log.Write($"Government fuel limit requires reconciliation: {e.GetType().Name}",nLog.Type.Error);Error(player);}
                        }
                    }
                    finally{Character.Load.Events.CharacterRequests.Exit(c.UUID);}
                }
            }
            catch(Exception e){Debugs.Repository.Exception(e);Error(player);}
        }
    }
}
