from pathlib import Path
root=Path(__file__).resolve().parents[1]
s=(root/'dotnet/resources/NeptuneEvo/Core/Report.cs').read_text()
assert 'server.regal.reports.load' in s and 'server.regal.reports.action' in s
assert 'MinAdminLvlReport' in s and 'ReferenceEquals(Main.GetPlayerByUUID' in s
assert 'ClaimedUuid' in s and 'ClaimedSession' in s
assert '.Where(v => v.ID == repID && v.Status == 0)' in s
assert 'case "kill"' not in s and 'case "metp"' not in s
assert 'AuthorUuid' in s
assert 'Trigger.SendChatMessage' not in s and 'EventSys.SendCoolMsg' not in s, 'report text must never reach raw HUD HTML/JS sinks'
native=(root/'src_client/player/report.js').read_text()
assert 'JSON.stringify' in native and 'client.regal.reports.load' in native
assert "setView('PlayerReports')" not in native
menu=(root/'src_cef/src/views/player/menu/index.svelte').read_text()
assert "id:'Reports'" in menu and 'import Reports' in menu
print('PASS F2 report ownership/session/scoped author and atomic close contracts')
