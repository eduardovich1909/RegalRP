"""Verify opt-in diagnostics preserve the existing server save and GC entry points."""
from pathlib import Path
import unittest

ROOT=Path(__file__).resolve().parents[1]
SERVER=ROOT/"dotnet/resources/NeptuneEvo"

def read(name): return (SERVER/name).read_text(encoding="utf-8-sig")

class PerformanceContract(unittest.TestCase):
    def test_explicit_gc_and_update_gap(self):
        main=read("Main.cs")
        self.assertIn('Timers.Start("ClearCollect", 1000 * (60 * 30), () => GarbageCollector(), true);',main)
        self.assertIn('Timers.Start("savedb", 1000 * (60 * 60), () => Admin.SaveServer(), true);',main)
        gc=main.split("private void GarbageCollector()",1)[1].split("public static DateTime ServerDateTime",1)[0]
        self.assertIn("ServerPerformance.BeginGc()",gc)
        self.assertIn("ServerPerformance.EndGc(",gc)
        self.assertLess(gc.index("ServerPerformance.BeginGc()"),gc.index("GC.Collect();"))
        self.assertLess(gc.index("GC.Collect();"),gc.index("GC.WaitForPendingFinalizers();"))
        self.assertLess(gc.index("GC.WaitForPendingFinalizers();"),gc.index("ServerPerformance.EndGc("))
        self.assertIn("finally",gc)
        update=main.split("[ServerEvent(Event.Update)]",1)[1].split("private void enviromentChangeTrigger()",1)[0]
        self.assertIn("TickServer++",update)
        self.assertIn("ServerPerformance.ObserveUpdate()",update)
        self.assertIn("ServerPerformance.ReportIfDue()",main)

    def test_save_pipeline_preserves_awaits(self):
        admin=read("Core/Admin.cs").split("public static async void SaveServer()",1)[1].split("private static readonly NeptuneEvo.Functions.RequestGate",1)[0]
        sequence=["ServerPerformance.BeginSave()", "foreachPlayer.SavePlayerPosition()", "vehicle.SavePosition()",
            "ServerPerformance.CaptureFinished(", "await NAPI.Task.WaitForMainThread()", "Trigger.SetTask(async () =>",
            "ServerPerformance.WorkerStarted(", 'await using var db = new ServerBD("MainDB")', "ServerPerformance.AttachSqlTrace(db)",
            "await Character.Save.Repository.SaveSql(db, foreachPlayer)", "await Accounts.Save.Repository.SaveSql(db, foreachPlayer)",
            "await VehicleManager.SaveSql(db, number)", "await Organizations.Manager.SaveOrganizations(db)",
            "await Main.SaveDoorsControl(db)", "finally", "ServerPerformance.FinishSave("]
        for part in sequence: self.assertIn(part,admin)
        positions=[admin.index(part) for part in sequence]
        self.assertEqual(positions,sorted(positions))
        for name,metric in [("Character/Save/Repository.cs","CharacterSave"),("Accounts/Save/Repository.cs","AccountSave")]:
            body=read(name).split("public static async Task SaveSql",1)[1].split("\n        public static",1)[0]
            self.assertIn("finally",body)
            self.assertIn("ServerPerformance.Observe(ServerPerformance."+metric,body)
            self.assertIn("saveError = true;",body)

    def test_vehicle_lock_and_sql(self):
        vehicle=read("Core/Vehicle.cs").split("public static Task SaveSql",1)[1].split("internal static bool CanPublishPlates",1)[0]
        self.assertIn("waitStarted = ServerPerformance.Stamp()",vehicle)
        self.assertIn("entered = ServerPerformance.Stamp()",vehicle)
        self.assertIn("exited = ServerPerformance.Stamp()",vehicle)
        self.assertLess(vehicle.index("waitStarted = ServerPerformance.Stamp()"),vehicle.index("lock(vehicleData)"))
        self.assertLess(vehicle.index("lock(vehicleData)"),vehicle.index("entered = ServerPerformance.Stamp()"))
        self.assertLess(vehicle.index("ReferenceEquals(GetVehicleToNumber(number),vehicleData)"),vehicle.index("db.Vehicles"))
        self.assertLess(vehicle.index("Auction.Repository.IsAssetBlocked"),vehicle.index("db.Vehicles"))
        self.assertIn(".Where(v => v.AutoId == vehicleData.SqlId)",vehicle)
        self.assertIn(".Set(v => v.Holder, vehicleData.Holder)",vehicle)
        self.assertIn(".Update();",vehicle)
        self.assertNotIn(".UpdateAsync()",vehicle)
        self.assertLess(vehicle.index(".Update();"),vehicle.index("exited = ServerPerformance.Stamp()"))
        self.assertIn("ServerPerformance.RecordVehicle(",vehicle)

    def test_trace_is_scoped_and_never_logs_sql_parameters(self):
        self.assertTrue((SERVER/"Core/ServerPerformance.cs").is_file())
        p=read("Core/ServerPerformance.cs")
        self.assertIn('Environment.GetEnvironmentVariable("REGAL_PROFILE_SERVER")',p)
        self.assertIn("if (!Enabled) return;",p)
        self.assertIn("db.TraceSwitchConnection = new TraceSwitch",p)
        self.assertIn("db.OnTraceConnection = ObserveSql",p)
        self.assertIn("TraceInfoStep.AfterExecute",p)
        self.assertIn("TraceInfoStep.Error",p)
        self.assertIn("ExecutionTime",p)
        self.assertNotIn("info.SqlText",p)
        self.assertNotIn("info.CommandText",p)
        self.assertNotIn("info.Exception",p)
        self.assertNotIn("TurnTraceSwitchOn",p)
        self.assertNotIn("GC.Collect(",p)
        self.assertNotIn("GC.GetTotalMemory(true)",p)

if __name__=="__main__": unittest.main()
