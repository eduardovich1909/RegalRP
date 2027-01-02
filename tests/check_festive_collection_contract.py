"""Server source contract for seasonal collection admission and delayed grants.
The real RAGE runtime is not instantiated by this test; verify the authoritative
entry point and the delayed callback both apply the same guard before mutation.
"""
import re
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
EVENTS = ROOT / 'dotnet/resources/NeptuneEvo/Events'


class FestiveCollectionContract(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.source = (EVENTS / 'Festive.cs').read_text(encoding='utf-8-sig')
        cls.init = cls.source.split('public static void InitPlayerData(ExtPlayer player)', 1)[1].split('[Interaction', 1)[0]
        cls.collect = cls.source.split('public static void EventsCollect(ExtPlayer player, int index)', 1)[1].split('[Command', 1)[0]
        cls.award = (EVENTS / 'EverydayAward.cs').read_text(encoding='utf-8-sig').split('public static void TakeDayAward(ExtPlayer player)', 1)[1].split('public static void GiveBonus', 1)[0]

    def test_expired_or_disabled_collection_cannot_start(self):
        self.assertRegex(self.source, r'CollectionOpen\(\)\s*=>\s*isEvent\s*&&\s*DateTime\.Now\s*<\s*DateTimeEnd\s*&&\s*!Admin\.IsServerStoping')
        self.assertIn('if (!CollectionOpen()', self.init)
        self.assertIn('if (!CanCollect(player, sessionData, scope, index)) return;', self.collect)
        self.assertLess(self.collect.index('if (!CanCollect'), self.collect.index('Main.OnAntiAnim'))

    def test_index_scope_and_world_position_checked_at_both_admissions(self):
        self.assertIn('private static bool CanCollect(', self.source)
        guard = self.source.split('private static bool CanCollect(', 1)[1].split('[RemoteEvent', 1)[0]
        for marker in ('index < 0', 'index >= GiftsListData.Length', 'GiftsListData[index].Id != index',
                       'scope.Offered.Contains(index)', 'scope.Account.CollectionGifts.Contains(index)',
                       'scope.Account.CollectionGifts.Count >= MaxGiftsCount', 'player.Dimension != 0',
                       'player.IsInVehicle', 'player.Position.DistanceTo(GiftsListData[index].Position)',
                       'sessionData.IsConnect', 'sessionData.LoggedIn', 'sessionData.BalanceWritesOpen',
                       'scope.Character.IsSpawned', 'scope.Character.IsAlive', 'sessionData.CuffedData.Cuffed',
                       'sessionData.DeathData.InDeath', 'sessionData.DeathData.IsDying',
                       'ReferenceEquals(player.GetSessionData(), sessionData)',
                       'ReferenceEquals(player.GetAccountData(), scope.Account)',
                       'ReferenceEquals(player.GetCharacterData(), scope.Character)',
                       'ReferenceEquals(Main.GetPlayerByUUID(scope.Character.UUID), player)',
                       'ReferenceEquals(sessionData.FestiveCollection, scope)'):
            self.assertIn(marker, guard, marker)
        self.assertIn('new FestiveCollectionScope(accountData, characterData, randomGiftsListData.Select(g => g.Id))', self.init)
        self.assertIn('if (!CanCollect(player, sessionData, scope, index)) return;', self.collect.split('NAPI.Task.Run', 1)[1])

    def test_one_pending_claim_no_unconfirmed_success(self):
        self.assertIn('scope.Pending = index;', self.collect)
        reserve = self.collect.index('scope.Pending = index;')
        self.assertLess(self.collect.index('scope.Pending.HasValue'), reserve)
        delayed = self.collect.split('NAPI.Task.Run', 1)[1]
        grant = delayed.index('Repository.AddNewItem')
        self.assertLess(delayed.index('scope.Pending != index'), grant)
        self.assertLess(delayed.index('if (!CanCollect'), grant)
        self.assertRegex(delayed, r'if\s*\(Repository\.AddNewItem\([^;]+\)\s*<\s*0\)\s*return;')
        self.assertLess(grant, delayed.index('scope.Account.CollectionGifts.Add(index)'))
        self.assertLess(delayed.index('scope.Account.CollectionGifts.Add(index)'), delayed.index('client.events.confirming'))
        self.assertIn('finally', delayed)
        self.assertIn('FinishCollection(player, sessionData, scope, index);', delayed)

    def test_legacy_calendar_obeys_existing_explicit_disable_gate(self):
        self.assertIn('if (!FunctionsAccess.IsWorking("everydayaward")) return;', self.award)
        self.assertLess(self.award.index('if (!FunctionsAccess.IsWorking'), self.award.index('GiveBonus(player'))


if __name__ == '__main__':
    unittest.main()
