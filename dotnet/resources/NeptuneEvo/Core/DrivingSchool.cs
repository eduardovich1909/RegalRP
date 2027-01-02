using System;
using System.Linq;
using GTANetworkAPI;
using Localization;
using NeptuneEvo.Handles;
using NeptuneEvo.Players.Models;
using NeptuneEvo.Players;
using NeptuneEvo.Character;
using NeptuneEvo.Character.Models;
using NeptuneEvo.Accounts;
using NeptuneEvo.Accounts.Models;
using NeptuneEvo.Database;
using NeptuneEvo.Functions;
using NeptuneEvo.GUI;
using NeptuneEvo.Players.Popup.List.Models;
using NeptuneEvo.Quests;
using NeptuneEvo.VehicleData.LocalData;
using NeptuneEvo.VehicleData.LocalData.Models;
using Redage.SDK;

namespace NeptuneEvo.Core
{
    class DrivingSchool : Script
    {
        private static readonly nLog Log = new nLog("Core.DrivingSchool");
        private static readonly Vector3 enterSchool = new Vector3(435.8382, -984.11847, 30.689484);
        public static Vector3 Position => enterSchool;

        // Existing REGAL road coordinates from the city's bus route, selected into a shorter exam.
        // Spawn and traffic clearance must also be checked in a real gameplay test before release.
        private static readonly (Vector3 Position, float Heading)[] Spawns = {
            (new Vector3(402.01562, -998.7102, 29.867247), 308f),
            // Previous waypoint on the same bus route, facing its next waypoint.
            // Existing route remains intact; no checkpoint is skipped.
            (new Vector3(354.1879, -1060.4279, 29.867931), 322f)
        };
        private static readonly Vector3[] Route = {
            new Vector3(454.75784, -958.1483, 28.884958),
            new Vector3(503.65225, -890.3943, 26.0824),
            new Vector3(507.85663, -750.52423, 25.299847),
            new Vector3(463.78735, -674.06415, 27.818863),
            new Vector3(353.81128, -673.3719, 29.834314),
            new Vector3(308.50708, -764.00635, 29.754377),
            new Vector3(298.45306, -812.08545, 29.841228),
            new Vector3(241.48691, -832.1899, 30.405945)
        };
        private static readonly VehicleHash[] ExamModels = { VehicleHash.Bagger, VehicleHash.Dilettante, VehicleHash.Flatbed };
        private static ExamPosition Point(Vector3 v) => new ExamPosition(v.X, v.Y, v.Z);

        [ServerEvent(Event.ResourceStart)]
        public void onResourceStart()
        {
            try
            {
                PedSystem.Repository.CreateQuest("mp_m_securoguard_01", enterSchool, -60.65183f,
                    title: "~y~NPC~w~ Офицер Бенсон\nАвтошкола", colShapeEnums: ColShapeEnums.DriveSchool);
            }
            catch (Exception e) { Log.Write($"onResourceStart Exception: {e}"); }
        }

        private static bool CanUseSchool(ExtPlayer player, SessionData session) =>
            session != null && session.IsConnect && session.BalanceWritesOpen && !Admin.IsServerStoping &&
            player.Exists && !player.IsInVehicle && player.Dimension == 0 &&
            player.Health > 0 && !session.DeathData.IsDying && !session.DeathData.InDeath &&
            !session.CuffedData.Cuffed && !session.WorkData.OnWork &&
            Point(player.Position).Distance(Point(enterSchool)) <= 4.0;

        public static void startDrivingCourse(ExtPlayer player, int index)
        {
            try
            {
                if (!FunctionsAccess.IsWorking("startDrivingCourse"))
                {
                    Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.FunctionOffByAdmins), 3000);
                    return;
                }
                var session = player.GetSessionData();
                var character = player.GetCharacterData();
                var account = player.GetAccountData();
                if (account == null || character == null || !CanUseSchool(player, session)) return;
                if (index < 0 || index >= Main.LicPrices.Length || index >= 6 ||
                    character.Licenses == null || index >= character.Licenses.Count) return;
                var school = session.DSchoolData;
                lock (school)
                {
                    if (school.IsDriving || Environment.TickCount64 < school.NextAttemptAt)
                    {
                        Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.CantDoThisNow), 3000);
                        return;
                    }
                    lock (account)
                    lock (character)
                    {
                        if (!ReferenceEquals(player.GetSessionData(), session) || !ReferenceEquals(player.GetAccountData(), account) ||
                            !ReferenceEquals(player.GetCharacterData(), character) || !CanUseSchool(player, session) ||
                            character.PurchaseProgressUncertain || character.LicenseStateUncertain || character.Licenses == null ||
                            index >= character.Licenses.Count) return;
                        if (character.Licenses[index])
                        {
                            Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.YouAlreadyHaveLic), 3000);
                            return;
                        }
                        int price = Main.LicPrices[index];
                        if (price <= 0 || Chars.UpdateData.CanIChange(player, price, true) != 255) return;
                        if (index < ExamModels.Length)
                        {
                            BeginExam(player, account, character, session, school, index, price);
                            return;
                        }

                        // Sea/air licenses retain existing rules; this stage replaces driving categories A/B/C only.
                        if (index >= 4 && character.LVL < 20)
                        {
                            Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.LicMustBe20), 3000);
                            return;
                        }
                        var fraction = Fractions.Manager.GetFractionData((int)Fractions.Models.Fractions.CITY);
                        using var treasury=fraction?.Treasury.TryAcquire();
                        if(treasury==null||!treasury.CanAdjust(price)||!MoneySystem.Wallet.Change(player,-price))return;
                        character.Licenses[index]=true;
                        treasury.Adjust(price);
                        GameLog.Money($"player({character.UUID})", "frac(6)", price, "buyLic");
                        var text = index == 3 ? DataName.SucBuySeaLic : index == 4 ? DataName.SucBuyHeliLic : DataName.SucBuyPlaneLic;
                        Notify.Send(player, NotifyType.Success, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, text), 3000);
                    }
                }
            }
            catch (Exception e) { Log.Write($"startDrivingCourse Exception: {e}"); }
        }

        // Both native vehicles and other players can occupy the launch point.
        // Do not move or delete them, or weaken the clearance for a blocked site.
        private static ExamPosition[] SpawnObstacles(ExtPlayer player) =>
            NAPI.Pools.GetAllVehicles().Where(v => v.Exists && v.Dimension == 0).Select(v => Point(v.Position))
            .Concat(NAPI.Pools.GetAllPlayers().Where(p => p.Exists && p.Dimension == 0 && p != player).Select(p => Point(p.Position))).ToArray();

        private static bool SpawnClear(ExtPlayer player, Vector3 position) =>
            DrivingExamRules.TrySelectSpawn(new[] { Point(position) }, SpawnObstacles(player), out _);

        // Called on the RAGE main thread, with school -> account -> character locks.
        private static void BeginExam(ExtPlayer player, AccountData account, CharacterData character, SessionData session, DSchoolData school, int index, int price)
        {
            if (!DrivingExamRules.TrySelectSpawn(Spawns.Select(s => Point(s.Position)).ToArray(),
                SpawnObstacles(player), out int selected))
            {
                Notify.Send(player, NotifyType.Warning, NotifyPosition.BottomCenter,
                    "Все места для учебного транспорта заняты. Оплата не списана. Попробуйте немного позже.", 5000);
                return;
            }
            var spawn = Spawns[selected];
            // Recheck the chosen point immediately before creation, while still
            // on the main thread. If it became blocked, fail without a debit.
            if (!SpawnClear(player, spawn.Position))
            {
                Notify.Send(player, NotifyType.Warning, NotifyPosition.BottomCenter,
                    "Место для учебного транспорта занято. Оплата не списана. Попробуйте снова.", 5000);
                return;
            }
            int owner = character.UUID;
            var number = "S" + Guid.NewGuid().ToString("N").Substring(0, 7).ToUpperInvariant();
            var vehicle = VehicleStreaming.CreateVehicle((uint)ExamModels[index], spawn.Position, spawn.Heading, 30, 30, number,
                engine: false, dimension: 0, petrol: 9999, workdriv: owner, acc: VehicleAccess.School);
            if (vehicle == null)
            {
                Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, "Не удалось создать учебный транспорт. Оплата не списана.", 5000);
                return;
            }
            try
            {
                school.Vehicle = vehicle;
                var exam = new DrivingExamRules(Route.Select(Point).ToArray(), Point(spawn.Position), Environment.TickCount64);
                school.OwnerUuid = owner;
                school.License = (byte)index;
                school.Check = 0;
                school.IsDriving = true;
                school.Exam = exam;
                school.ExamToken = Guid.NewGuid().ToString("N");
                session.TimersData.SchoolTimer = Timers.Start(250, () => Tick(player, account, character, session, school, exam), true);
                if (session.TimersData.SchoolTimer == null)
                {
                    EndExam(player, session, school, "Не удалось начать экзамен.", false);
                    return;
                }
                player.SetIntoVehicle(vehicle, (int)VehicleSeat.Driver);
                ShowCheckpoint(player, school);
                var payment = NeptuneEvo.Database.Models.Money.CommitDrivingExam(player, account, character, session, index, price, false);
                if (payment != ExamStoreStatus.Applied)
                {
                    EndExam(player, session, school, payment == ExamStoreStatus.ReloadRequired
                        ? "Статус оплаты требует проверки. Переподключитесь к серверу."
                        : payment == ExamStoreStatus.AlreadyLicensed ? "Лицензия уже есть. Оплата не списана."
                        : "Не удалось оплатить экзамен.", false);
                    return;
                }
                school.PaymentConfirmed = true;
                if (!exam.ResetBeforeStart(Environment.TickCount64))
                    throw new InvalidOperationException("Exam clock cannot activate.");
                try { GameLog.Money($"player({owner})", "server", price, $"drivingExam({index},{school.ExamToken})"); }
                catch (Exception e) { Log.Write($"Exam payment log: {e}"); }
                if (!session.IsConnect || !ReferenceEquals(player.GetSessionData(), session) || Admin.IsServerStoping)
                {
                    EndExam(player, session, school, "Экзамен прерван.", !session.IsConnect);
                    return;
                }
                VehicleStreaming.SetEngineState(vehicle, true);
                Notify.Send(player, NotifyType.Info, NotifyPosition.BottomCenter,
                    "Экзамен: проедьте все контрольные точки на учебном транспорте за 10 минут. Серьёзное повреждение, выход из машины после начала или /cancelexam завершает попытку. Оплата за неудачную попытку не возвращается.", 10000);
            }
            catch (Exception e)
            {
                Log.Write($"BeginExam Exception: {e}");
                EndExam(player, session, school, school.PaymentConfirmed
                    ? "Экзамен прерван после оплаты."
                    : "Не удалось начать экзамен. Если статус оплаты неизвестен, переподключитесь для проверки.", false);
            }
        }

        private static void ShowCheckpoint(ExtPlayer player, DSchoolData school)
        {
            var position = Route[school.Check];
            Trigger.ClientEvent(player, "client.drivingSchool.route", school.ExamToken, position.X, position.Y, position.Z);
        }

        private static void Tick(ExtPlayer player, AccountData account, CharacterData character, SessionData session, DSchoolData school, DrivingExamRules exam)
        {
            lock (school)
            {
                if (!ReferenceEquals(school.Exam, exam)) return; // stopped timer queued by previous attempt
                if (!ReferenceEquals(player.GetSessionData(), session) || !ReferenceEquals(player.GetAccountData(), account) ||
                    !ReferenceEquals(player.GetCharacterData(), character))
                {
                    EndExam(player, session, school, null, true);
                    return;
                }
                if (!school.PaymentConfirmed) return;
                try
                {
                    var vehicle = school.Vehicle;
                    var local = vehicle?.GetVehicleLocalData();
                    bool valid = session.IsConnect && session.BalanceWritesOpen && player.Exists &&
                        character != null && character.UUID == school.OwnerUuid && !Admin.IsServerStoping &&
                        player.Health > 0 && !session.DeathData.IsDying && !session.DeathData.InDeath &&
                        !session.CuffedData.Cuffed && !session.WorkData.OnWork &&
                        player.Dimension == 0 && vehicle != null && vehicle.Exists && vehicle.Dimension == 0 &&
                        vehicle.Health >= 600 && local != null && local.Access == VehicleAccess.School &&
                        local.WorkDriver == school.OwnerUuid;
                    if (!valid)
                    {
                        EndExam(player, session, school, "Экзамен не сдан: нарушены условия.", false);
                        return;
                    }
                    bool driver = player.IsInVehicle && player.Vehicle == vehicle && player.VehicleSeat == (int)VehicleSeat.Driver;
                    var result = exam.Observe(Environment.TickCount64, Point(vehicle.Position), driver, true);
                    if (result == ExamResult.Checkpoint)
                    {
                        school.Check = (short)exam.NextCheckpoint;
                        ShowCheckpoint(player, school);
                        Notify.Send(player, NotifyType.Info, NotifyPosition.BottomCenter,
                            $"Контрольные точки: {school.Check}/{Route.Length}", 2500);
                    }
                    else if (result == ExamResult.Passed)
                    {
                        int license = school.License;
                        var award = NeptuneEvo.Database.Models.Money.CommitDrivingExam(player, account, character, session, license, 0, true);
                        bool awarded = award == ExamStoreStatus.Applied;
                        if (awarded)
                            try { GameLog.Money("server", $"player({character.UUID})", 0, $"drivingAward({license},{school.ExamToken})"); }
                            catch (Exception e) { Log.Write($"Exam award log: {e}"); }
                        bool current = session.IsConnect && ReferenceEquals(player.GetSessionData(), session) &&
                            ReferenceEquals(player.GetCharacterData(), character);
                        string message = awarded ? "Экзамен сдан! Водительская лицензия получена." :
                            award == ExamStoreStatus.ReloadRequired ? "Статус лицензии требует проверки. Переподключитесь к серверу." :
                            award == ExamStoreStatus.AlreadyLicensed ? "Состояние прав изменилось. Экзамен не выдал новые права." :
                            "Экзамен завершён, лицензия не была выдана.";
                        EndExam(player, session, school, message, !current, awarded);
                        if (awarded && current && license == 1)
                        {
                            qMain.UpdateQuestsStage(player, Zdobich.QuestName, (int)zdobich_quests.Stage7, 2, isUpdateHud: true);
                            qMain.UpdateQuestsComplete(player, Zdobich.QuestName, (int)zdobich_quests.Stage7, true);
                        }
                    }
                    else if (result == ExamResult.Failed)
                        EndExam(player, session, school, "Экзамен не сдан: нарушены правила маршрута, превышено время или покинут учебный транспорт.", false);
                }
                catch (Exception e)
                {
                    Log.Write($"Tick Exception: {e}");
                    EndExam(player, session, school, "Экзамен прерван.", false);
                }
            }
        }

        private static void EndExam(ExtPlayer player, SessionData session, DSchoolData school, string reason, bool disconnected, bool passed = false)
        {
            // Detach state before side effects: stale callbacks cannot grant licenses or charge twice.
            if (!school.IsDriving && school.Vehicle == null) return;
            var vehicle = school.Vehicle;
            var token = school.ExamToken;
            school.ExamToken = null;
            school.IsDriving = false;
            school.PaymentConfirmed = false;
            school.Exam = null;
            school.Vehicle = null;
            school.OwnerUuid = -1;
            school.License = 255;
            school.Check = -1;
            school.NextAttemptAt = Environment.TickCount64 + 10000;
            var timer = session.TimersData.SchoolTimer;
            session.TimersData.SchoolTimer = null;
            if (timer != null) Timers.Stop(timer);
            if (vehicle != null)
            {
                try
                {
                    if (!disconnected && session.IsConnect && player.Exists && player.IsInVehicle && player.Vehicle == vehicle)
                        VehicleManager.WarpPlayerOutOfVehicle(player, false);
                }
                catch (Exception e) { Log.Write($"Exam vehicle eject: {e}"); }
                finally { VehicleStreaming.DeleteVehicle(vehicle); }
            }
            try
            {
                if (!player.Exists) return;
                // A stale token never clears a new exam or another GPS/marker.
                if (token != null && (session.IsConnect || !ReferenceEquals(player.GetSessionData(), session)))
                    Trigger.ClientEvent(player, "client.drivingSchool.clear", token);
                if (disconnected || !session.IsConnect || !ReferenceEquals(player.GetSessionData(), session)) return;
                if (reason != null) Notify.Send(player, passed ? NotifyType.Success : NotifyType.Warning, NotifyPosition.BottomCenter, reason, 6000);
            }
            catch (Exception e) { Log.Write($"Exam client cleanup: {e}"); }
        }

        public static void CancelOnDisconnect(ExtPlayer player)
        {
            var session = player.GetSessionData();
            if (session == null) return;
            var school = session.DSchoolData;
            lock (school) EndExam(player, session, school, null, true);
        }

        [Command("cancelexam")]
        public void CancelExam(ExtPlayer player)
        {
            var session = player.GetSessionData();
            if (session == null) return;
            var school = session.DSchoolData;
            lock (school) EndExam(player, session, school, "Экзамен отменён.", false);
        }

        [ServerEvent(Event.PlayerEnterVehicle)]
        public void OnEnterVehicle(ExtPlayer player, ExtVehicle vehicle, sbyte seat)
        {
            var local = vehicle.GetVehicleLocalData();
            if (local == null || local.Access != VehicleAccess.School) return;
            var character = player.GetCharacterData();
            var session = player.GetSessionData();
            var school = session?.DSchoolData;
            if (character == null || school == null || !session.IsConnect || !school.IsDriving ||
                school.Exam == null || school.Vehicle != vehicle || school.OwnerUuid != character.UUID ||
                local.WorkDriver != character.UUID || seat != (int)VehicleSeat.Driver)
            {
                VehicleManager.WarpPlayerOutOfVehicle(player);
                if (character != null)
                    Notify.Send(player, NotifyType.Warning, NotifyPosition.BottomCenter, "Это учебный транспорт другого экзаменуемого.", 3000);
            }
        }

        [ServerEvent(Event.PlayerExitVehicle)]
        public void OnExitVehicle(ExtPlayer player, ExtVehicle vehicle)
        {
            var session = player.GetSessionData();
            if (session == null) return;
            var school = session.DSchoolData;
            lock (school)
                if (school.Vehicle == vehicle && school.Exam?.HasStarted == true)
                    EndExam(player, session, school, "Экзамен не сдан: вы покинули учебный транспорт.", false);
        }

        [ServerEvent(Event.PlayerDeath)]
        public void OnDeath(ExtPlayer player, ExtPlayer killer, uint weapon)
        {
            var session = player.GetSessionData();
            if (session == null) return;
            var school = session.DSchoolData;
            lock (school) EndExam(player, session, school, "Экзамен прерван.", false);
        }

        [Interaction(ColShapeEnums.DriveSchool)]
        public static void OnDriveSchool(ExtPlayer player)
        {
            try
            {
                var session = player.GetSessionData();
                if (!player.IsCharacterData() || !CanUseSchool(player, session)) return;
                Notify.Send(player, NotifyType.Info, NotifyPosition.BottomCenter,
                    "Оплата водительского экзамена — за одну попытку. При провале, выходе или перезапуске незавершённая попытка прекращается без возврата.", 7000);
                var frameList = new FrameListData { Header = "Автошкола / лицензии", Callback = callback_driveschool };
                frameList.List.Add(new ListData($"Практический экзамен A — мотоцикл (\u0024{Main.LicPrices[0]})", 0));
                frameList.List.Add(new ListData($"Практический экзамен B — автомобиль (\u0024{Main.LicPrices[1]})", 1));
                frameList.List.Add(new ListData($"Практический экзамен C — грузовик (\u0024{Main.LicPrices[2]})", 2));
                frameList.List.Add(new ListData(LangFunc.GetText(LangType.Ru, DataName.VodLic, Main.LicPrices[3]), 3));
                frameList.List.Add(new ListData(LangFunc.GetText(LangType.Ru, DataName.VertLic, Main.LicPrices[4]), 4));
                frameList.List.Add(new ListData(LangFunc.GetText(LangType.Ru, DataName.SamLic, Main.LicPrices[5]), 5));
                Players.Popup.List.Repository.Open(player, frameList);
                BattlePass.Repository.UpdateReward(player, 149);
            }
            catch (Exception e) { Log.Write($"OnDriveSchool Exception: {e}"); }
        }

        private static void callback_driveschool(ExtPlayer player, object listItem)
        {
            if (listItem is int index && player.IsCharacterData())
                startDrivingCourse(player, index);
        }
    }
}
