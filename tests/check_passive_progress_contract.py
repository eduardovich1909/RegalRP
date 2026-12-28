import pathlib
import re
import unittest
ROOT=pathlib.Path(__file__).resolve().parents[1]
def read(path):return (ROOT/path).read_text(encoding='utf-8-sig')
CS='dotnet/resources/NeptuneEvo/'
class PassiveProgressContract(unittest.TestCase):
    def test_exact_session_spawn_close_and_async_final_save(self):
        main=read(CS+'Main.cs')
        self.assertIn('characterData.IsSpawned = true;\n                Character.PassiveProgressRuntime.BeginSpawn(player);',main)
        self.assertIn('PassiveProgressRuntime.Tick',main)
        self.assertIn('PassiveProgressRuntime.StartWorker()',main)
        disconnect=read(CS+'Players/Disconnect/Repository.cs')
        self.assertLess(disconnect.index('PassiveProgressRuntime.Close(player, sessionData)'),disconnect.index('sessionData.IsConnect = false'))
        save=read(CS+'Character/Save/Repository.cs')
        self.assertIn('PassiveProgressRuntime.FlushClosed(player, characterData, capturedSession)',save)
        self.assertNotRegex(save,r'\.Set\(.*(?:PassiveXpMs|PassiveXpRevision)')
        runtime=read(CS+'Character/PassiveProgressRuntime.cs')
        for identity in ('ReferenceEquals(state.Player.GetSessionData(), state.Session)','ReferenceEquals(state.Player.GetAccountData(), state.Account)',
                         'ReferenceEquals(state.Player.GetCharacterData(), state.Character)','ReferenceEquals(state.Session.PassivePlaytime, state)'):
            self.assertIn(identity,runtime)
        self.assertIn('Environment.TickCount64',runtime)
        self.assertIn('Monitor.Wait(state.Clock',runtime)
        self.assertNotIn('[RemoteEvent',runtime)
    def test_durable_exact_cas_and_uncertain_freeze(self):
        money=read(CS+'Database/Models/Money.cs')
        method=money[money.index('internal static PassiveCommitResult CommitPassiveProgress'):money.index('// Exact per-session driving exam writes.')]
        self.assertLess(method.index('lock(account)'),method.index('lock(character)'))
        self.assertLess(method.index('lock(character)'),method.index('WriteGate.Wait'))
        self.assertIn('character.PurchaseProgressUncertain=true',method)
        self.assertIn('session.BalanceWritesOpen=false',method)
        self.assertIn('if(transactionStarted)Freeze()',method)
        self.assertIn('character.PassiveXpMilliseconds=result.Remainder',method)
        store=read(CS+'Database/PassiveProgressStore.cs')
        self.assertIn('CompensationStore.Owns',store)
        self.assertIn('row.Lvl != baselineLevel || row.Exp != baselineExp || row.PassiveXpMs != expectedRemainder || row.PassiveXpRevision != expectedRevision',store)
        self.assertIn('.Set(c => c.PassiveXpRevision, nextRevision)',store)
        self.assertIn('.Set(c => c.PassiveXpMs, next.Remainder)',store)
        self.assertLess(store.index('tx.Commit()'),store.index('result = next'))
        clock=read(CS+'Character/PassiveProgressRules.cs')
        self.assertIn('PendingMilliseconds -= inFlight.Milliseconds',clock)
        self.assertIn('Frozen = true;',clock)
        self.assertIn('batch.Token != inFlight.Token',clock)
    def test_salary_and_passive_paths_are_independent(self):
        main=read(CS+'Main.cs')
        self.assertIn('Trigger.ClientEvent(foreachPlayer, "payday.salary", payment)',main)
        self.assertIn('foreachCharacterData.LastHourMin < 15',main)
        self.assertIn('World.PayDayBonus.Repository.AddBonus(foreachPlayer)',main)
        self.assertNotIn('Group.GroupEXP[foreachAccountData.VipLvl]',main)
        runtime=read(CS+'Character/PassiveProgressRuntime.cs')
        self.assertNotIn('AfkData',runtime)
        self.assertNotIn('LastHourMin',runtime)
        self.assertNotIn('ExpMultiplier',runtime)
        self.assertIn('client.progression.passive',read(CS+'Chars/UpdateData.cs'))
    def test_active_time_is_server_observed_and_pause_preserves_reservation(self):
        runtime=read(CS+'Character/PassiveProgressRuntime.cs')
        self.assertIn('PassiveActivityWindow',runtime)
        self.assertIn('player.VehicleSeat==(int)VehicleSeat.Driver',runtime)
        self.assertIn('player.Position',runtime)
        self.assertIn('state.Clock.AddActiveElapsed(state.Activity.Sample',runtime)
        self.assertIn('state.Clock.TryQueue(flushPartial:!active)',runtime)
        self.assertIn('state.Clock.Close(now,false)',runtime)
        self.assertIn('CanObserve(state,closing:true)',runtime)
        self.assertNotIn('state.Clock.Observe(now, eligible)',runtime)
        self.assertNotIn('AfkData',runtime)
        self.assertIn('RecordVerifiedAction(player)',read(CS+'Jobs/Electrician.cs'))
        self.assertIn('AtPassiveXpMinePoint(player)',read(CS+'Jobs/Miner.cs'))
        self.assertIn('if(verifiedWork)NeptuneEvo.Character.PassiveProgressRuntime.RecordVerifiedAction(player)',read(CS+'Jobs/Lumberjack.cs'))
        self.assertIn('PassiveProgressRuntime.RecordVerifiedAction(player)',read(CS+'Chars/Repository.cs'))
        self.assertNotIn('RecordVerifiedAction',read(CS+'Main.cs'))
        self.assertIn('client.progression.active',read('src_client/player/passive-progress.js'))
        self.assertIn('passiveXpActive',read('src_cef/src/views/player/menu/elements/stats.svelte'))
        self.assertNotIn('PassiveActivityWindow',read(CS+'Character/SurvivalRuntime.cs'))

    def test_migration_default_and_progress_baseline(self):
        for path in ('database/main.sql','database/migrations/20261229_passive_xp_clock.sql'):
            s=read(path);self.assertRegex(s,r'passive_xp_ms` int\(11\) NOT NULL DEFAULT 0')
            self.assertIn('`passive_xp_ms` < 3600000',s)
            self.assertIn('`passive_xp_revision` bigint(20) unsigned NOT NULL DEFAULT 0',s)
        for path in ('Character/Create/Repository.cs','Character/Load/Repository.cs','Character/Save/Repository.cs','Database/Models/Money.cs'):
            self.assertIn('PersistedProgressLevel',read(CS+path))
        for path in ('Database/CaseRewardStore.cs','Database/PackageStore.cs'):
            self.assertIn('ProgressConflict',read(CS+path))

if __name__=='__main__':unittest.main()
