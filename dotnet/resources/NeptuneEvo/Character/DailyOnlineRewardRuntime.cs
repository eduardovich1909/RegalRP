using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Newtonsoft.Json;
using NeptuneEvo.Core;
using NeptuneEvo.Database;
using Redage.SDK;

namespace NeptuneEvo.Character
{
    internal sealed class DailyOnlineBatch
    {
        public readonly string Day,Token=Guid.NewGuid().ToString("N");
        public readonly int Milliseconds;
        public DailyOnlineBatch(string day,int milliseconds){Day=day;Milliseconds=milliseconds;}
    }
    internal sealed class DailyOnlineState
    {
        public readonly object Gate=new object();
        public readonly DailyOnlineActivity Activity=new DailyOnlineActivity();
        public readonly SortedDictionary<string,int> Pending=new SortedDictionary<string,int>(StringComparer.Ordinal);
        public DailyOnlineRewardSnapshot Snapshot;
        public DailyOnlineBatch Reserved;
        public bool Queued,InFlight,Closed,WritableAtClose;
        public volatile bool Uncertain;
        public long LastView;
    }
    // Independent reward persistence and UI state, sampling only from existing
    // validated server activity. No raw client request may add or claim time.
    internal static class DailyOnlineRewardRuntime
    {
        private static readonly nLog Log=new nLog("DailyOnlineReward");
        private static readonly ConcurrentQueue<PassivePlaytimeState> Queue=new ConcurrentQueue<PassivePlaytimeState>();
        private static readonly AutoResetEvent Wake=new AutoResetEvent(false);
        private static int started;
        private static string legacyCutoverDay;
        private static int legacyRetired;
        public static void StartWorker()
        {
            if(Interlocked.Exchange(ref started,1)!=0)return;
            // The stopped-server migration initializes this once. Do not use
            // machine midnight or guess an activation date if the DB is absent.
            try
            {
                using var db=new global::Database.ServerBD("MainDB");
                var day=DailyOnlineRewardStore.FirstRewardDay(db);
                if(!DailyOnlineRewardRules.ValidDay(day))throw new InvalidOperationException("Invalid daily reward activation.");
                legacyCutoverDay=day;
            }
            catch(Exception e){Log.Write($"Daily online activation unavailable: {e.GetType().Name}",nLog.Type.Error);}
            new Thread(Worker){Name="DailyOnlineReward",IsBackground=true}.Start();
        }
        public static bool LegacyActive(DateTimeOffset utc)
        {
            if(Volatile.Read(ref legacyRetired)!=0)return false;
            var day=Volatile.Read(ref legacyCutoverDay);
            if(day==null)return false;
            if(DailyOnlineRewardRules.LegacyActive(utc,day))return true;
            // Once the boundary was seen in this process, a wall-clock
            // correction cannot resurrect legacy rewards.
            Interlocked.Exchange(ref legacyRetired,1);
            return false;
        }
        private static string Today()=>DailyOnlineRewardRules.Day(DateTimeOffset.UtcNow);
        private static bool Exact(PassivePlaytimeState state)=>PassiveProgressRuntime.ExactActor(state);
        public static void Sample(PassivePlaytimeState state,long now,bool eligible,bool evidence)
        {
            var d=state.DailyReward;bool changed;
            lock(d.Gate)
            {
                if(d.Closed)return;
                bool old=d.Activity.Active;
                eligible=eligible&&Exact(state)&&!state.Session.AfkData.IsAfk&&state.Character.DemorganTime<=0&&!d.Uncertain;
                d.Activity.Sample(now,DateTimeOffset.UtcNow,eligible,evidence&&eligible,
                    PassiveActivityWindow.TimeoutMilliseconds(Main.ServerSettings.PassiveXpActivityTimeoutSeconds),
                    (day,ms)=>
                    {
                        if(d.Snapshot?.Day==day&&(!d.Snapshot.Enabled||d.Snapshot.Claimed==3))return;
                        d.Pending.TryGetValue(day,out int pending);
                        d.Pending[day]=Math.Min(DailyOnlineRewardRules.LastMilliseconds,pending+ms);
                    });
                changed=old!=d.Activity.Active||d.Snapshot?.Day!=Today();
                if(!d.Queued&&!d.InFlight&&(d.Reserved!=null||d.Snapshot?.Day!=Today()||
                    d.Pending.Any(x=>x.Key!=Today()||x.Value>=DailyOnlineRewardRules.CheckpointMilliseconds||!d.Activity.Active||
                        (d.Snapshot?.Day==x.Key&&d.Snapshot.Enabled&&
                         ((d.Snapshot.Claimed==0&&d.Snapshot.ActiveMilliseconds+x.Value>=DailyOnlineRewardRules.FirstMilliseconds)||
                          (d.Snapshot.Claimed==1&&d.Snapshot.ActiveMilliseconds+x.Value>=DailyOnlineRewardRules.LastMilliseconds))))||
                    (d.Snapshot.Enabled&&d.Snapshot.Claimed!=3&&now-d.LastView>=DailyOnlineRewardRules.CheckpointMilliseconds)))
                {d.Queued=true;Queue.Enqueue(state);Wake.Set();}
            }
            if(changed)Publish(state);
        }

        // A client may mark AFK earlier; AFK=false can never confer time. Only
        // subsequent verified movement or validated action may restart accrual.
        public static void Pause(PassivePlaytimeState state)
        {if(state!=null)Sample(state,Environment.TickCount64,false,false);}

        private static void Publish(PassivePlaytimeState state)
        {
            if(!Exact(state)||!state.Session.IsConnect)return;
            string json="null";
            var d=state.DailyReward;
            lock(d.Gate)
            {
                var s=d.Snapshot;
                if(s!=null&&s.Day==Today()&&!d.Uncertain)
                    json=JsonConvert.SerializeObject(new{uuid=state.Character.UUID,rewardDay=s.Day,activeMilliseconds=s.ActiveMilliseconds,
                        firstClaimed=(s.Claimed&1)!=0,secondClaimed=(s.Claimed&2)!=0,active=s.Enabled&&s.Claimed!=3&&d.Activity.Active,
                        resetUtc=DailyOnlineRewardRules.ResetUtc(s.Day).ToString("O"),enabled=s.Enabled});
            }
            try{Trigger.ClientEvent(state.Player,"client.regal.onlineReward.state",json);}
            catch(Exception e){Log.Write($"Daily online UI: {e.GetType().Name}");}
        }

        private static DailyOnlineBatch Reserve(DailyOnlineState d,bool final)
        {
            if(d.Reserved!=null)return d.Reserved;
            if(d.Pending.Count>0)
            {
                var first=d.Pending.First();
                return d.Reserved=new DailyOnlineBatch(first.Key,Math.Min(first.Value,DailyOnlineRewardRules.MaxBatchMilliseconds));
            }
            if(final)return null;
            return d.Reserved=new DailyOnlineBatch(Today(),0);
        }

        private static bool Commit(PassivePlaytimeState state,DailyOnlineBatch batch,bool final)
        {
            var d=state.DailyReward;
            DailyOnlineRewardSnapshot result=null;
            try{result=Database.Models.Money.CommitDailyOnlineReward(state,batch,final);}
            catch(Exception e){Log.Write($"Daily online commit: {e.GetType().Name}",nLog.Type.Error);}
            finally
            {
                lock(d.Gate)
                {
                    if(result!=null)
                    {
                        if(batch.Milliseconds>0&&d.Pending.TryGetValue(batch.Day,out int pending))
                        {if(pending<=batch.Milliseconds)d.Pending.Remove(batch.Day);else d.Pending[batch.Day]=pending-batch.Milliseconds;}
                        if(!result.Enabled||result.Claimed==3)d.Pending.Remove(batch.Day);
                        d.Snapshot=result;d.Reserved=null;d.LastView=Environment.TickCount64;
                    }
                    d.InFlight=false;Monitor.PulseAll(d.Gate);
                }
            }
            if(result==null&&!final&&d.Uncertain)Trigger.SetMainTask(()=>Publish(state));
            if(result!=null&&!final)
            {
                var credit=result.Credit;
                Trigger.SetMainTask(()=>
                {
                    if(!Exact(state)||!state.Session.IsConnect)return;
                    if(credit>0)
                    {
                        // Read current RB under the live lock, so a later
                        // authorized mutation cannot be overwritten in CEF.
                        int balance;lock(state.Account)balance=state.Account.RedBucks;
                        Trigger.ClientEvent(state.Player,"client.accountStore.Redbucks",balance);
                        string msg=$"Награда за активный онлайн: начислено {credit} RC.";
                        Players.Phone.Messages.Repository.AddSystemMessage(state.Player,(int)Players.Phone.Messages.Models.DefaultNumber.RegalRP,msg,DateTime.Now);
                        Notify.Send(state.Player,NotifyType.Success,NotifyPosition.BottomCenter,msg,5000);
                    }
                    Publish(state);
                });
            }
            return result!=null;
        }

        private static void Worker()
        {
            while(true)
            {
                Wake.WaitOne();
                while(Queue.TryDequeue(out var state))
                {
                    var d=state.DailyReward;DailyOnlineBatch batch;
                    lock(d.Gate)
                    {
                        d.Queued=false;
                        if(d.Closed||d.InFlight||!Exact(state)||!state.Session.IsConnect)continue;
                        batch=Reserve(d,false);d.InFlight=true;
                    }
                    Commit(state,batch,false); // on failure retain the exact token; next game-thread tick retries
                }
            }
        }
        public static void Close(PassivePlaytimeState state,bool eligible)
        {
            if(state==null)return;
            var d=state.DailyReward;
            lock(d.Gate)
            {
                if(d.Closed)return;
                d.WritableAtClose=Exact(state)&&(state.Session.BalanceWritesOpen||d.Uncertain);
                d.Activity.Sample(Environment.TickCount64,DateTimeOffset.UtcNow,eligible&&!state.Session.AfkData.IsAfk&&state.Character.DemorganTime<=0,
                    false,PassiveActivityWindow.TimeoutMilliseconds(Main.ServerSettings.PassiveXpActivityTimeoutSeconds),(day,ms)=>
                    {if(d.Snapshot?.Day==day&&(!d.Snapshot.Enabled||d.Snapshot.Claimed==3))return;d.Pending.TryGetValue(day,out int pending);d.Pending[day]=Math.Min(DailyOnlineRewardRules.LastMilliseconds,pending+ms);});
                d.Closed=true;
            }
            if(Exact(state)&&state.Session.IsConnect)Trigger.ClientEvent(state.Player,"client.regal.onlineReward.state","null");
        }
        public static bool FlushClosed(PassivePlaytimeState state)
        {
            if(state==null)return true;
            var d=state.DailyReward;
            if(!d.Closed)return true;
            if(!Exact(state)||state.Session.IsConnect)return false;
            lock(d.Gate)if(!d.WritableAtClose)return d.Pending.Count==0&&d.Reserved==null;
            for(int attempt=0;attempt<32;attempt++)
            {
                DailyOnlineBatch batch;
                lock(d.Gate)
                {
                    if(d.InFlight&&(!Monitor.Wait(d.Gate,TimeSpan.FromSeconds(5))||d.InFlight))return false;
                    batch=Reserve(d,true);
                    if(batch==null)return true;
                    d.InFlight=true;
                }
                if(!Commit(state,batch,true))
                {
                    // Bounded retry of the original receipt, never recreate a token.
                    for(int retry=0;retry<2;retry++)
                    {
                        Thread.Sleep(100);
                        lock(d.Gate)d.InFlight=true;
                        if(Commit(state,batch,true))break;
                    }
                    lock(d.Gate)if(d.Reserved!=null)return false;
                }
            }
            return false;
        }
    }
}
