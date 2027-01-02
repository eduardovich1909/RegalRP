using System;
using System.Collections.Concurrent;
using System.Threading;
using GTANetworkAPI;
using NeptuneEvo.Accounts;
using NeptuneEvo.Accounts.Models;
using NeptuneEvo.Character.Models;
using NeptuneEvo.Core;
using NeptuneEvo.Handles;
using NeptuneEvo.Players;
using NeptuneEvo.Players.Models;
using Redage.SDK;

namespace NeptuneEvo.Character
{
    internal sealed class PassivePlaytimeState
    {
        public readonly ExtPlayer Player;
        public readonly AccountData Account;
        public readonly CharacterData Character;
        public readonly SessionData Session;
        public readonly PassivePlaytimeClock Clock = new PassivePlaytimeClock();
        public readonly PassiveActivityWindow Activity = new PassiveActivityWindow();
        public readonly PassiveMovementEvidence Movement = new PassiveMovementEvidence();
        public readonly DailyOnlineState DailyReward = new DailyOnlineState();
        public bool WritableAtClose;
        public PassivePlaytimeState(ExtPlayer player, AccountData account, CharacterData character, SessionData session)
        { Player = player; Account = account; Character = character; Session = session; }
    }

    internal readonly struct PassiveCommitResult
    {
        public readonly PassiveWriteOutcome Outcome;
        public readonly int PreviousLevel, Earned;
        public PassiveCommitResult(PassiveWriteOutcome outcome, int previousLevel = 0, int earned = 0)
        { Outcome = outcome; PreviousLevel = previousLevel; Earned = earned; }
    }

    // Server-only monotonic activity sampling; no client-supplied AFK or clock values.
    // One background worker services a bounded single reservation per session.
    internal static class PassiveProgressRuntime
    {
        private static readonly nLog Log = new nLog("PassiveProgress");
        private static readonly ConcurrentQueue<PassivePlaytimeState> Pending = new ConcurrentQueue<PassivePlaytimeState>();
        private static readonly AutoResetEvent Wake = new AutoResetEvent(false);
        private static int workerStarted;

        public static void StartWorker()
        {
            if (Interlocked.Exchange(ref workerStarted, 1) != 0) return;
            new Thread(Worker) { Name = "PassiveXP", IsBackground = true }.Start();
        }

        public static bool ExactActor(PassivePlaytimeState state) =>
            state != null && ReferenceEquals(state.Player.GetSessionData(), state.Session) &&
            ReferenceEquals(state.Player.GetAccountData(), state.Account) &&
            ReferenceEquals(state.Player.GetCharacterData(), state.Character) &&
            ReferenceEquals(state.Session.PassivePlaytime, state) &&
            state.Character.IsSpawned;

        public static bool Eligible(PassivePlaytimeState state) =>
            ExactActor(state) && state.Session.IsConnect && state.Session.BalanceWritesOpen &&
            !state.Character.PurchaseProgressUncertain;

        public static void BeginSpawn(ExtPlayer player)
        {
            var account = player.GetAccountData();
            var character = player.GetCharacterData();
            var session = player.GetSessionData();
            if (account == null || character == null || session == null || !session.IsConnect ||
                !character.IsSpawned || !session.BalanceWritesOpen || character.PurchaseProgressUncertain ||
                !PassiveProgressRules.ValidRemainder(character.PassiveXpMilliseconds) || Admin.IsServerStoping) return;
            if (session.PassivePlaytime != null) return; // respawn is not a new clock
            var state = new PassivePlaytimeState(player, account, character, session);
            session.PassivePlaytime = state;
            lock (state.Clock)
            {
                long now=Environment.TickCount64;
                state.Clock.Start(now);
                state.Activity.Start(now);
            }
            Chars.UpdateData.PublishPassiveProgress(state, character.LVL, false);
            PublishActivity(state,false);
            DailyOnlineRewardRuntime.Sample(state,Environment.TickCount64,false,false);
        }

        private static bool CanObserve(PassivePlaytimeState state,bool closing=false)=>Eligible(state)&&state.Character.IsAlive&&
            !state.Session.DeathData.IsDying&&!state.Session.DeathData.InDeath&&(closing||!Admin.IsServerStoping);

        private static int ActivityTimeout()=>PassiveActivityWindow.TimeoutMilliseconds(Main.ServerSettings.PassiveXpActivityTimeoutSeconds);

        private static void PublishActivity(PassivePlaytimeState state,bool active)
        {
            if(!ExactActor(state)||!state.Session.IsConnect)return;
            try{Trigger.ClientEvent(state.Player,"client.progression.active",active);}
            catch(Exception e){Log.Write($"Passive activity UI: {e.GetType().Name}");}
        }

        // Must run in the actual game thread. Vehicle passenger movement does
        // not prove activity; moving the same driver/foot in the same dimension does.
        private static void Sample(PassivePlaytimeState state,long now,bool sampleMovement,bool verifiedAction)
        {
            bool changed=false,active=false,queued=false;
            lock(state.Clock)
            {
                if(state.Clock.Closed||state.Clock.Frozen)return;
                bool eligible=CanObserve(state);
                bool evidence=eligible&&verifiedAction;
                if(!eligible)state.Movement.Reset();
                else if(sampleMovement)
                {
                    try
                    {
                        var player=state.Player;
                        var position=player.Position;
                        long mode=-1;
                        if(player.IsInVehicle)
                            mode=player.Vehicle!=null&&player.VehicleSeat==(int)VehicleSeat.Driver?player.Vehicle.Value:-2;
                        evidence|=state.Movement.Observe(now,new PassiveMovementSample(position.X,position.Y,position.Z,player.Dimension,mode));
                    }
                    catch(Exception e){state.Movement.Reset();eligible=false;Log.Write($"Passive movement sample: {e.GetType().Name}");}
                }
                DailyOnlineRewardRuntime.Sample(state,now,eligible,evidence);
                bool previous=state.Activity.IsActive;
                state.Clock.AddActiveElapsed(state.Activity.Sample(now,eligible,evidence,ActivityTimeout()));
                active=state.Activity.IsActive;
                changed=previous!=active;
                // Even when paused, already accrued time can be durably settled.
                if(Eligible(state)&&state.Clock.TryQueue(flushPartial:!active))
                {Pending.Enqueue(state);queued=true;}
            }
            if(queued)Wake.Set();
            if(changed)PublishActivity(state,active);
        }

        public static void Tick()
        {
            if(!Main.IsReady||Admin.IsServerStoping)return;
            long now=Environment.TickCount64;
            foreach(var player in Repository.GetPlayers())
            {
                var state=player.GetSessionData()?.PassivePlaytime;
                if(state!=null)Sample(state,now,true,false);
            }
        }

        // Only call after a validated game-state transition, never from a raw
        // heartbeat/chat/AFK remote event, or a button press without success.
        internal static void RecordVerifiedAction(ExtPlayer player)
        {
            var state=player.GetSessionData()?.PassivePlaytime;
            if(state!=null)Sample(state,Environment.TickCount64,false,true);
        }

        private static void Worker()
        {
            while (true)
            {
                Wake.WaitOne();
                while (Pending.TryDequeue(out var state))
                {
                    PassiveProgressBatch batch;
                    lock (state.Clock)
                        if (!state.Clock.TryTakeQueued(out batch)) continue;
                    var result = Commit(state, batch, false);
                    if (result.Outcome == PassiveWriteOutcome.Applied)
                    {
                        // Never mutate GTA/CEF objects from the DB worker.
                        var captured = state;
                        var previous = result.PreviousLevel;
                        var earned = result.Earned > 0;
                        Trigger.SetMainTask(() => Chars.UpdateData.PublishPassiveProgress(captured, previous, earned));
                    }
                    else if (result.Outcome == PassiveWriteOutcome.Unknown)
                    {
                        var captured = state;
                        Trigger.SetMainTask(() =>
                        {
                            if (ExactActor(captured) && captured.Session.IsConnect)
                            {
                                PublishActivity(captured,false);
                                Notify.Send(captured.Player, NotifyType.Warning, NotifyPosition.BottomCenter,
                                    "Статус опыта требует проверки. Переподключитесь к серверу.", 7000);
                            }
                        });
                    }
                }
            }
        }

        private static PassiveCommitResult Commit(PassivePlaytimeState state, PassiveProgressBatch batch, bool final)
        {
            PassiveCommitResult result = new PassiveCommitResult(PassiveWriteOutcome.Unknown);
            try
            {
                result = Database.Models.Money.CommitPassiveProgress(state, batch.Milliseconds, final);
                return result;
            }
            catch (Exception e)
            {
                // Unexpected caller exception: cannot prove no commit. Protect snapshots and
                // invalidate this reservation rather than retrying a possibly credited interval.
                lock (state.Account)
                lock (state.Character)
                {
                    state.Character.PurchaseProgressUncertain = true;
                    state.Session.BalanceWritesOpen = false;
                }
                Log.Write($"Passive progression commit failed: {e.GetType().Name}", nLog.Type.Error);
                return result;
            }
            finally
            {
                lock (state.Clock)
                {
                    state.Clock.Complete(batch, result.Outcome);
                    Monitor.PulseAll(state.Clock);
                }
            }
        }

        // Called before ordinary disconnect closes IsConnect/BalanceWritesOpen.
        // Only sample and close; do not block the RAGE main thread on DB I/O.
        public static void Close(ExtPlayer player, SessionData session)
        {
            if (session?.PassivePlaytime == null) return;
            var state = session.PassivePlaytime;
            long now = Environment.TickCount64;
            lock (state.Clock)
            {
                if (state.Clock.Closed) return;
                state.WritableAtClose = Eligible(state);
                DailyOnlineRewardRuntime.Close(state,CanObserve(state,closing:true));
                state.Clock.AddActiveElapsed(state.Activity.Sample(now,CanObserve(state,closing:true),false,ActivityTimeout()));
                state.Clock.Close(now,false); // no ordinary online-time accrual
            }
        }

        // Ordinary logout/restart saves already run asynchronously and hold the
        // SavingAccounts gate. Finish the exact closed clock before saving XP.
        public static bool FlushClosed(ExtPlayer player, CharacterData character, SessionData session)
        {
            var state = session?.PassivePlaytime;
            if (state == null || !ReferenceEquals(state.Character, character) || !state.Clock.Closed) return true;
            if (!ExactActor(state) || state.Session.IsConnect) return false;
            if (!state.WritableAtClose || state.Character.PurchaseProgressUncertain) return true;
            int retries = 0;
            for (int attempt = 0; attempt < 32; attempt++)
            {
                PassiveProgressBatch batch;
                lock (state.Clock)
                {
                    if (state.Clock.InFlight)
                    {
                        if (!Monitor.Wait(state.Clock, TimeSpan.FromSeconds(5)) || state.Clock.InFlight) return false;
                    }
                    if (state.Clock.Frozen) return true;
                    if (!state.Clock.TryTakeClosed(out batch)) return state.Clock.PendingMilliseconds == 0;
                }
                var result = Commit(state, batch, true);
                if (result.Outcome == PassiveWriteOutcome.Unknown) return true;
                if (result.Outcome == PassiveWriteOutcome.Retry)
                {
                    if (++retries >= 3) return false;
                    Thread.Sleep(100);
                }
                else retries = 0;
            }
            lock (state.Clock) return state.Clock.PendingMilliseconds == 0 || state.Clock.Frozen;
        }
    }
}
