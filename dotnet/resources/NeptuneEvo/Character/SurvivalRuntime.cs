using System;
using System.Collections.Concurrent;
using System.Threading;
using Database;
using GTANetworkAPI;
using NeptuneEvo.Accounts;
using NeptuneEvo.Accounts.Models;
using NeptuneEvo.Character.Models;
using NeptuneEvo.Core;
using NeptuneEvo.Database;
using NeptuneEvo.Handles;
using NeptuneEvo.Players;
using NeptuneEvo.Players.Models;
using Redage.SDK;

namespace NeptuneEvo.Character
{
    internal sealed class SurvivalPlaytimeState
    {
        public readonly ExtPlayer Player;
        public readonly AccountData Account;
        public readonly CharacterData Character;
        public readonly SessionData Session;
        // A separate instance: hunger does not depend on XP eligibility or wallet state.
        public readonly PassivePlaytimeClock Clock = new PassivePlaytimeClock();
        public bool EligibleAtClose, AliveAtClose;
        public PassiveProgressBatch WaitingNative;
        public SurvivalPlaytimeState(ExtPlayer player,AccountData account,CharacterData character,SessionData session)
        { Player=player; Account=account; Character=character; Session=session; }
    }

    internal enum SurvivalCommitOutcome { Applied, Retry, Unknown, NeedsMainThread }

    internal static class SurvivalRuntime
    {
        private static readonly nLog Log=new nLog("Survival");
        private static readonly ConcurrentQueue<SurvivalPlaytimeState> Pending=new ConcurrentQueue<SurvivalPlaytimeState>();
        private static readonly AutoResetEvent Wake=new AutoResetEvent(false);
        private static int workerStarted;

        public static void StartWorker()
        {
            if(Interlocked.Exchange(ref workerStarted,1)!=0)return;
            new Thread(Worker){Name="Survival",IsBackground=true}.Start();
        }

        public static bool ExactActor(SurvivalPlaytimeState s)=>s!=null&&ReferenceEquals(s.Player.GetSessionData(),s.Session)&&
            ReferenceEquals(s.Player.GetAccountData(),s.Account)&&ReferenceEquals(s.Player.GetCharacterData(),s.Character)&&
            ReferenceEquals(s.Session.SurvivalPlaytime,s)&&s.Character.IsSpawned;
        private static bool Eligible(SurvivalPlaytimeState s)=>ExactActor(s)&&s.Session.IsConnect&&!s.Character.SurvivalStateUncertain;
        private static bool Alive(SurvivalPlaytimeState s)=>s.Character.IsAlive&&!s.Session.DeathData.IsDying&&!s.Session.DeathData.InDeath;

        public static void BeginSpawn(ExtPlayer player)
        {
            var account=player.GetAccountData();var character=player.GetCharacterData();var session=player.GetSessionData();
            if(account==null||character==null||session==null||!session.IsConnect||!character.IsSpawned||
                character.SurvivalStateUncertain||!character.Survival.Valid||Admin.IsServerStoping)return;
            if(session.SurvivalPlaytime!=null)return;
            var state=new SurvivalPlaytimeState(player,account,character,session);
            session.SurvivalPlaytime=state;
            lock(state.Clock)state.Clock.Start(Environment.TickCount64);
            PublishNeeds(state);
        }

        public static void PublishNeeds(SurvivalPlaytimeState state)
        {
            lock(state.Character)
            {
                if(!Eligible(state))return;
                try { Trigger.ClientEvent(state.Player,"client.survival.needs",state.Character.Survival.Hunger,state.Character.Survival.Thirst); }
                catch(Exception e){Log.Write($"Survival UI notification: {e.GetType().Name}");}
            }
        }

        public static void Tick()
        {
            if(!Main.IsReady||Admin.IsServerStoping)return;
            long now=Environment.TickCount64;bool queued=false;
            foreach(var player in Repository.GetPlayers())
            {
                var state=player.GetSessionData()?.SurvivalPlaytime;
                if(state==null)continue;
                lock(state.Clock)
                {
                    bool eligible=Eligible(state);state.Clock.Observe(now,eligible);
                    if(eligible&&state.Clock.TryQueue()){Pending.Enqueue(state);queued=true;}
                }
            }
            if(queued)Wake.Set();
        }

        private static void Worker()
        {
            while(true)
            {
                Wake.WaitOne();
                while(Pending.TryDequeue(out var state))
                {
                    PassiveProgressBatch batch;
                    lock(state.Clock)if(!state.Clock.TryTakeQueued(out batch))continue;
                    Process(state,batch,false,false);
                }
            }
        }

        private static void Freeze(SurvivalPlaytimeState state)
        {
            lock(state.Character)state.Character.SurvivalStateUncertain=true;
        }

        private static SurvivalCommitOutcome CommitAdvance(SurvivalPlaytimeState state,int elapsed,bool onMain,bool final)
        {
            var account=state.Account;var character=state.Character;var session=state.Session;
            bool IsCurrent()=>ExactActor(state)&&!character.SurvivalStateUncertain&&
                (final?!session.IsConnect&&state.Clock.Closed&&state.EligibleAtClose:session.IsConnect&&!Admin.IsServerStoping);
            lock(account)
            lock(character)
            {
                if(!IsCurrent())return SurvivalCommitOutcome.Retry;
                if(!account.Chars.Contains(character.UUID)||!character.Survival.Valid)
                {character.SurvivalStateUncertain=true;return SurvivalCommitOutcome.Unknown;}
                bool damageApplicable=final?state.AliveAtClose:Alive(state);
                int? health=damageApplicable?(final?character.Health:onMain?(int?)state.Player.Health:null):null;
                int hungerDrain=SurvivalRules.DrainRate(Main.ServerSettings.SurvivalHungerDrainPerFiveMinutes);
                int thirstDrain=SurvivalRules.DrainRate(Main.ServerSettings.SurvivalThirstDrainPerThreeMinutes);
                // No DB work on the worker when native HP is required. A concurrent food
                // consumption can only improve needs; the main callback recomputes.
                try
                {
                    var next=SurvivalRules.Advance(character.Survival,elapsed,hungerDrain,thirstDrain);
                    if(next.Damage>0&&!onMain&&!final)return SurvivalCommitOutcome.NeedsMainThread;
                }
                catch(Exception e)
                {character.SurvivalStateUncertain=true;Log.Write($"Invalid survival calculation: {e.GetType().Name}");return SurvivalCommitOutcome.Unknown;}
                bool started=false;
                try
                {
                    using var db=new ServerBD("MainDB");
                    started=true;
                    var status=SurvivalStore.Advance(db,account.Login,character.UUID,character.Survival,
                        elapsed,hungerDrain,thirstDrain,damageApplicable,health,out var result);
                    if(status==SurvivalStoreStatus.NeedsHealth)return SurvivalCommitOutcome.NeedsMainThread;
                    if(status!=SurvivalStoreStatus.Applied)
                    {character.SurvivalStateUncertain=true;return SurvivalCommitOutcome.Unknown;}
                    character.Survival=result.State;
                    if(result.Health.HasValue)
                    {
                        // Health is committed with needs before native application; SaveSql
                        // uses this same character lock and cannot publish an older HP snapshot.
                        character.Health=result.Health.Value;
                        if(!final&&IsCurrent()&&Alive(state))state.Player.Health=result.Health.Value;
                    }
                    return SurvivalCommitOutcome.Applied;
                }
                catch(Exception e)
                {
                    if(started)character.SurvivalStateUncertain=true;
                    Log.Write($"Survival persistence failed: {e.GetType().Name}");
                    return started?SurvivalCommitOutcome.Unknown:SurvivalCommitOutcome.Retry;
                }
            }
        }

        private static SurvivalCommitOutcome Process(SurvivalPlaytimeState state,PassiveProgressBatch batch,bool onMain,bool final)
        {
            SurvivalCommitOutcome result;
            try{result=CommitAdvance(state,batch.Milliseconds,onMain,final);}
            catch(Exception e){Freeze(state);Log.Write($"Survival advance failed: {e.GetType().Name}");result=SurvivalCommitOutcome.Unknown;}
            if(result==SurvivalCommitOutcome.NeedsMainThread)
            {
                lock(state.Clock)
                {
                    if(state.Clock.Closed)result=SurvivalCommitOutcome.Retry;
                    else state.WaitingNative=batch;
                }
                if(result==SurvivalCommitOutcome.NeedsMainThread)
                {
                    try
                    {
                        // A closed session can cancel a callback that has not begun;
                        // once cancelled, it cannot apply the old reservation.
                        NAPI.Task.Run(()=>
                        {
                            lock(state.Clock)
                            {
                                if(state.WaitingNative.Token!=batch.Token)return;
                                state.WaitingNative=default;
                            }
                            Process(state,batch,true,false);
                        });
                        return result;
                    }
                    catch(Exception e)
                    {
                        lock(state.Clock)state.WaitingNative=default;
                        Log.Write($"Survival native dispatch failed: {e.GetType().Name}");
                        result=SurvivalCommitOutcome.Retry;
                    }
                }
            }
            lock(state.Clock)
            {
                state.Clock.Complete(batch,result==SurvivalCommitOutcome.Applied?PassiveWriteOutcome.Applied:
                    result==SurvivalCommitOutcome.Retry?PassiveWriteOutcome.Retry:PassiveWriteOutcome.Unknown);
                Monitor.PulseAll(state.Clock);
            }
            if(!final&&result==SurvivalCommitOutcome.Applied)
                Trigger.SetMainTask(()=>PublishNeeds(state));
            else if(!final&&result==SurvivalCommitOutcome.Unknown)
                Trigger.SetMainTask(()=>
                {
                    if(ExactActor(state)&&state.Session.IsConnect)
                        Notify.Send(state.Player,NotifyType.Warning,NotifyPosition.BottomCenter,
                            "Состояние персонажа требует проверки. Переподключитесь к серверу.",7000);
                });
            return result;
        }

        // Food must not retroactively restore needs before older elapsed time.
        // Never block the main thread waiting for its own pending native callback.
        public static bool FlushBeforeConsume(ExtPlayer player)
        {
            var state=player.GetSessionData()?.SurvivalPlaytime;
            if(!Eligible(state))return false;
            PassiveProgressBatch batch;
            lock(state.Clock)
            {
                state.Clock.Observe(Environment.TickCount64,true);
                if(state.Clock.InFlight||state.Clock.Frozen||state.Clock.Closed)return false;
                if(state.Clock.PendingMilliseconds==0)return true;
                if(!state.Clock.TryTakeImmediate(out batch))return false;
            }
            var result=Process(state,batch,true,false);
            lock(state.Clock)return result==SurvivalCommitOutcome.Applied&&state.Clock.PendingMilliseconds==0;
        }

        public static void Close(ExtPlayer player,SessionData session)
        {
            var state=session?.SurvivalPlaytime;
            if(state==null)return;
            long now=Environment.TickCount64;
            lock(state.Clock)
            {
                if(state.Clock.Closed)return;
                state.EligibleAtClose=Eligible(state);
                state.AliveAtClose=Alive(state);
                state.Clock.Close(now,state.EligibleAtClose);
                if(state.WaitingNative.Token!=0)
                {
                    state.Clock.Complete(state.WaitingNative,PassiveWriteOutcome.Retry);
                    state.WaitingNative=default;
                    Monitor.PulseAll(state.Clock);
                }
            }
        }

        // Only previously observed ONLINE time can be settled during logout save.
        // HP has been captured by SavePlayerPosition; no native calls or offline ticks.
        public static bool FlushClosed(ExtPlayer player,CharacterData character,SessionData session)
        {
            var state=session?.SurvivalPlaytime;
            if(state==null||!ReferenceEquals(state.Character,character)||!state.Clock.Closed)return true;
            if(!ExactActor(state)||session.IsConnect)return false;
            if(!state.EligibleAtClose||character.SurvivalStateUncertain)return true;
            int retries=0;
            for(int attempt=0;attempt<32;attempt++)
            {
                PassiveProgressBatch batch;
                lock(state.Clock)
                {
                    if(state.Clock.InFlight)
                        if(!Monitor.Wait(state.Clock,TimeSpan.FromSeconds(5))||state.Clock.InFlight)return false;
                    if(state.Clock.Frozen)return true;
                    if(!state.Clock.TryTakeClosed(out batch))return state.Clock.PendingMilliseconds==0;
                }
                var result=Process(state,batch,false,true);
                if(result==SurvivalCommitOutcome.Unknown)return true;
                if(result==SurvivalCommitOutcome.Retry)
                {if(++retries>=3)return false;Thread.Sleep(100);}
                else retries=0;
            }
            lock(state.Clock)return state.Clock.PendingMilliseconds==0||state.Clock.Frozen;
        }
    }
}
