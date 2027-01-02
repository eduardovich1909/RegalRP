"""Server F6 administrative protocol must retain server authority and real command scopes."""
from pathlib import Path
import re
p=Path(__file__).resolve().parents[1]
base=p/'dotnet/resources/NeptuneEvo'
r=(base/'Players/AdminPanel/Repository.cs').read_text()
policy=(base/'Players/AdminPanel/AdminPanelPolicy.cs').read_text()
scope=(base/'Players/AdminPanel/AdminPanelScope.cs').read_text()
access=(base/'Functions/CommandsAccess.cs').read_text(encoding='utf-8-sig')
for event in ['server.regal.admin.snapshot','client.regal.admin.snapshot','server.regal.admin.action','client.regal.admin.result','server.regal.admin.close']:
 assert event in r,event
assert 'Character.Change.Repository.Gate' in r
assert 'ReferenceEquals(Main.GetPlayerByID(' in r and 'ReferenceEquals(Main.GetPlayerByUUID(' in r
assert 'session.LoggedIn' in r and 'character.IsSpawned' in r and 'account.Chars.Contains(' in r
assert 'AdminPanelPolicy.Visible' in r and 'AdminPanelPolicy.CanTarget' in r and 'AdminPanelPolicy.Allowed' in r
assert 'CommandsAccess.CanUseCmd(actor,command,notify:false)' in r
assert 'bool notify = true' in access and 'if (notify) Notify.Send' in access
assert 'AdminPanelPolicy.TryArguments' in r and 'scope.Consume(' in r and 'scope.Issue(' in r
assert 'Admin.kickPlayer(actor,target,arguments.Text("reason"),false)' in r
assert 'Admin.giveMoney(actor,target,arguments.Int("amount"))' in r and 'CMD_adminGiveMoney' not in r
assert 'CMD_deleteVehByID(actor,vehicle.Id)' in r and 'VehicleAccess.Admin' in r
assert 'AdminPanelPolicy.CanChangeRank' in r and 'Admin.setPlayerAdminRank(actor,target,arguments.Int("rank"))' in r
assert 'FactionCargo.IsBlocked' in r and 'CurrentVehicle' in r and 'Occupants' in r
assert 'old.Fraction!=fresh.Fraction' in r and 'old.Number!=fresh.Number' in r and 'old.Dimension!=fresh.Dimension' in r
assert 'local.VehLoadedFuel>0' in r and 'local.BagInUse' in r
assert 'state.Invalidate()' in r and 'scope.Matches(scopeToken,current.Proof,Now())' in r
assert 'arguments.Display' in r
assert 'GameLog.Admin' in r and '"dispatched"' in r and 'confirmationToken' in r
assert 'report.take' not in policy and 'server.regal.report' not in r and 'ExecuteCommand' not in r
assert 'account.Login' not in r and 'RealHWID' not in r and 'Address' not in r
ids=re.findall(r'new AdminAction\("([^"]+)"',policy)
cases=re.findall(r'case "([^"]+)":',r)
assert set(ids)<=set(cases)|{'player.stats'},set(ids)-set(cases)
assert 'client.regal.admin.openStats' in r and 'client.regal.admin.uiClose' in r and 'TryPublishAdminPanelStats(actor,targetPlayer)' in r
assert 'Commands.CMD_showPlayerStats(actor,target.Value)' not in r
chars=(base/'Chars/Repository.cs').read_text(encoding='utf-8-sig')
assert 'AdminPanelStatsProjection.Redact' in chars and 'TryPublishAdminPanelStats' in chars
assert all(ids.count(i)==1 for i in ids)
print(f'PASS: {len(ids)} explicit F6 admin actions; dynamic game permissions, exact current identity, scoped confirmation and audited dispatch')
