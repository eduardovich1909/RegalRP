import pathlib
import re
import unittest

ROOT = pathlib.Path(__file__).resolve().parents[1]
def source(path):
    return (ROOT / path).read_text(encoding='utf-8-sig')

class DrivingExamContract(unittest.TestCase):
    def setUp(self):
        self.school = source('dotnet/resources/NeptuneEvo/Core/DrivingSchool.cs')

    def test_only_server_timer_can_advance(self):
        self.assertNotIn('[RemoteEvent', self.school)
        self.assertIn('Timers.Start(250, () => Tick(player, account, character, session, school, exam), true)', self.school)
        self.assertIn('player.Vehicle == vehicle && player.VehicleSeat == (int)VehicleSeat.Driver', self.school)
        self.assertIn('local.WorkDriver == school.OwnerUuid', self.school)
        self.assertIn('local.Access == VehicleAccess.School', self.school)
        self.assertIn('Point(vehicle.Position)', self.school)

    def test_road_licenses_not_granted_by_purchase(self):
        start = self.school[self.school.index('public static void startDrivingCourse'):self.school.index('private static void BeginExam')]
        self.assertRegex(start, r'if \(index < ExamModels.Length\)[\s\S]*?BeginExam\([\s\S]*?return;')
        self.assertIn('else if (result == ExamResult.Passed)', self.school)
        tick = self.school[self.school.index('else if (result == ExamResult.Passed)'):]
        self.assertIn('Money.CommitDrivingExam(player, account, character, session, license, 0, true)', tick)
        self.assertIn('bool awarded = award == ExamStoreStatus.Applied', tick)
        self.assertNotIn('character.Licenses[license] = true;', self.school)

    def test_single_charge_after_setup(self):
        begin = self.school[self.school.index('private static void BeginExam'):self.school.index('private static void ShowCheckpoint')]
        self.assertEqual(begin.count('Money.CommitDrivingExam(player, account, character, session, index, price, false)'), 1)
        self.assertLess(begin.index('school.IsDriving = true'), begin.index('Money.CommitDrivingExam'))
        self.assertLess(begin.index('ShowCheckpoint'), begin.index('Money.CommitDrivingExam'))
        self.assertLess(begin.index('Money.CommitDrivingExam'), begin.index('school.PaymentConfirmed = true'))
        self.assertIn('if (!school.PaymentConfirmed) return;', self.school)
        self.assertRegex(self.school, r'lock \(school\)[\s\S]*?if \(school.IsDriving \|\| Environment.TickCount64 < school.NextAttemptAt\)')

    def test_blocked_primary_can_try_source_backed_alternate_before_payment(self):
        bus = source('dotnet/resources/NeptuneEvo/Jobs/Bus.cs')
        for coordinates in ('402.01562, -998.7102, 29.867247', '354.1879, -1060.4279, 29.867931'):
            self.assertIn(coordinates, bus)
            self.assertIn(coordinates, self.school)
        begin = self.school[self.school.index('private static void BeginExam'):self.school.index('private static void ShowCheckpoint')]
        self.assertIn('TrySelectSpawn', self.school)
        self.assertLess(begin.index('SpawnClear'), begin.index('VehicleStreaming.CreateVehicle'))
        self.assertLess(begin.index('VehicleStreaming.CreateVehicle'), begin.index('Money.CommitDrivingExam'))
        self.assertIn('Point(spawn.Position)', begin)
        self.assertIn('Оплата не списана', begin)

    def test_cancel_disconnect_and_stale_timer_clear(self):
        self.assertIn('[Command("cancelexam")]', self.school)
        self.assertIn('[ServerEvent(Event.PlayerExitVehicle)]', self.school)
        self.assertIn('[ServerEvent(Event.PlayerDeath)]', self.school)
        self.assertIn('!ReferenceEquals(school.Exam, exam)', self.school)
        self.assertIn('school.Exam = null;', self.school)
        self.assertIn('school.PaymentConfirmed = false;', self.school)
        self.assertIn('Timers.Stop(timer)', self.school)
        self.assertIn('VehicleStreaming.DeleteVehicle(vehicle)', self.school)
        self.assertIn('player.Vehicle == vehicle', self.school)
        self.assertIn('client.drivingSchool.clear', self.school)
        self.assertIn('Core.DrivingSchool.CancelOnDisconnect(player);', source('dotnet/resources/NeptuneEvo/Players/Disconnect/Repository.cs'))

    def test_existing_durable_gates_and_exact_identity(self):
        money = source('dotnet/resources/NeptuneEvo/Database/Models/Money.cs')
        method = money[money.index('internal static ExamStoreStatus CommitDrivingExam'):money.index('private static bool FlushWalletSnapshot')]
        self.assertLess(method.index('lock (account)'), method.index('lock (character)'))
        self.assertLess(method.index('lock (character)'), method.index('WriteGate.Wait()'))
        self.assertLess(method.index('FlushWalletSnapshot'), method.index('DrivingExamStore.Award'))
        for identity in ('ReferenceEquals(player.GetAccountData(), account)', 'ReferenceEquals(player.GetCharacterData(), character)', 'ReferenceEquals(player.GetSessionData(), session)'):
            self.assertIn(identity, method)
        self.assertIn('!Core.Admin.IsServerStoping', method)
        self.assertIn('session.BalanceWritesOpen = false', method)
        self.assertIn('character.LicenseStateUncertain = true', method)
        self.assertIn('if (result == ExamStoreStatus.Applied || result == ExamStoreStatus.AlreadyLicensed)', method)
        self.assertIn('character.Licenses = committed;', method)
        self.assertIn('character.LicensePersistenceBaseline = LicenseSnapshotRules.Normalize(committed);', method)
        save = source('dotnet/resources/NeptuneEvo/Character/Save/Repository.cs')
        self.assertIn('!characterData.PurchaseProgressUncertain && !characterData.LicenseStateUncertain', save)
        self.assertLess(save.index('lock(characterData)'), save.index('!characterData.LicenseStateUncertain'))
        self.assertIn('LicenseSnapshotStore.Save(db, characterData.UUID', save)
        self.assertNotIn('.Set(v=>v.Licenses,JsonConvert.SerializeObject(characterData.Licenses))', save)
        self.assertIn('ReferenceEquals(player.GetCharacterData(), characterData)', save)
        self.assertIn('ReferenceEquals(player.GetSessionData(), capturedSession)', save)
        self.assertRegex(self.school, r'lock \(account\)\s*lock \(character\)')

    def test_baseline_tracks_all_full_license_writers(self):
        for path in ('Character/Create/Repository.cs','Character/Load/Repository.cs'):
            self.assertIn('LicensePersistenceBaseline', source('dotnet/resources/NeptuneEvo/'+path))
        money=source('dotnet/resources/NeptuneEvo/Database/Models/Money.cs')
        self.assertEqual(money.count('character.LicensePersistenceBaseline=LicenseSnapshotRules.Normalize(result.Licenses)'),2)
        for store in ('DrivingExamStore','CaseRewardStore','PackageStore','LicenseSnapshotStore'):
            code=source('dotnet/resources/NeptuneEvo/Database/'+store+'.cs')
            self.assertIn('LicenseSnapshotRules.TryMerge',code)
        self.assertIn('licenseBaseline',source('dotnet/resources/NeptuneEvo/Database/CaseRewardStore.cs'))
        self.assertIn('licenseBaseline',source('dotnet/resources/NeptuneEvo/Database/PackageStore.cs'))

    def test_start_exceptions_after_confirmed_payment_still_end_exam(self):
        begin=self.school[self.school.index('private static void BeginExam'):self.school.index('private static void ShowCheckpoint')]
        self.assertIn('school.PaymentConfirmed = true;',begin)
        self.assertLess(begin.index('school.PaymentConfirmed = true;'),begin.index('exam.ResetBeforeStart'))
        self.assertIn('EndExam(player, session, school, school.PaymentConfirmed',begin)
        self.assertNotIn('if (!school.PaymentConfirmed) EndExam',begin)

    def test_exam_markers_are_private_and_old_clear_tokens_cannot_clear_new(self):
        self.assertNotRegex(self.school, r'(?:createCheckpoint|deleteCheckpoint|createWaypoint)')
        self.assertIn('client.drivingSchool.route', self.school)
        client = source('src_client/phone/gps/index.js')
        route = client[client.index('let schoolRoute'):client.index('gm.events.add("gps.setPoint"')]
        self.assertIn('schoolRoute.token !== token', route)
        self.assertNotIn('global.gps', route)
        self.assertNotIn('SET_WAYPOINT_OFF', route)

if __name__ == '__main__':
    unittest.main()
