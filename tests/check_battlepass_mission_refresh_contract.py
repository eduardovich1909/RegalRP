from pathlib import Path
src=(Path(__file__).resolve().parents[1]/'dotnet/resources/NeptuneEvo/BattlePass/Repository.cs').read_text(encoding='utf-8-sig')
refresh=src.split('public static void OnSkip(ExtPlayer player)',1)[1]
assert 'if (!TryUpdateMission(player, paid: true))' in refresh, 'paid refresh must not charge until complete valid replacement is prepared'
assert 'UpdateData.RedBucks(player, -500' not in refresh, 'unchecked direct charge in remote handler'
assert 'return MissionSelection.Draw(' in src, 'daily/weekly/mission selection must handle exhaustion'
for method,next_method in [('UpdateDay','UpdateWeek'),('UpdateWeek','UpdateMission')]:
    portion=src.split('public static void '+method+'(',1)[1].split('public static void '+next_method+'(',1)[0]
    assert 'randomTasks.Count != MaxCountTasks' in portion, 'exhaustion must retain current '+method+' tasks'
# The graph is distinct from daily/weekly lists; do not make a day rollover
# replace an unfinished or earned-but-unclaimed chain. Guard the real route,
# including the initial SetMissionTask call, before preparing/charging.
mission=src.split('private static bool TryUpdateMission(',1)[1].split('public static void UpdateReward(',1)[0]
helper=(Path(__file__).resolve().parents[1]/'dotnet/resources/NeptuneEvo/BattlePass/MissionSelection.cs').read_text(encoding='utf-8-sig')
assert 'x.Count > 0' in helper, 'fully claimed graph requires positive progress; all actual Season4 task targets are positive'
assert 'MissionSelection.CanRefresh(missionData, 20, paid)' in mission, 'automatic refresh must retain incomplete and unclaimed graph'
assert mission.index('MissionSelection.CanRefresh(missionData, 20, paid)') < mission.index('RandomTasks('), 'check eligibility before randomizing'
assert 'lock (Character.Change.Repository.Gate)' in mission, 'serialize with actor changes'
for check in ['ReferenceEquals(player.GetSessionData(), sessionData)', 'ReferenceEquals(player.GetCharacterData(), characterData)', 'ReferenceEquals(player.GetMissionData(), missionData)', 'ReferenceEquals(player.BattlePassData, battlePassData)', 'sessionData.IsConnect', 'ReferenceEquals(Main.GetPlayerByUUID(characterData.UUID), player)']:
    assert check in mission, 'missing actor/session refresh guard: '+check
assert 'if (!Current() || !MissionSelection.TryReplace(' in mission, 'recheck actor before replacement'
assert 'Current() && sessionData.BalanceWritesOpen && UpdateData.RedBucks' in mission, 'paid refresh must reject stale or closed session before debit'
assert 'UpdateMission(player);' in src.split('public static void UpdateDay(',1)[1].split('public static void UpdateWeek(',1)[0], 'daily rotation still requests eligible mission refresh'
print('PASS battle pass actual initial/daily/paid refresh routes preserve unfinished and unclaimed graph, actor scope and existing exclusions')
