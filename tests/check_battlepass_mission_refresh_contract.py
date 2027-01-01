from pathlib import Path
src=(Path(__file__).resolve().parents[1]/'dotnet/resources/NeptuneEvo/BattlePass/Repository.cs').read_text(encoding='utf-8-sig')
refresh=src.split('public static void OnSkip(ExtPlayer player)',1)[1]
assert 'if (!TryUpdateMission(player, paid: true))' in refresh, 'paid refresh must not charge until complete valid replacement is prepared'
assert 'UpdateData.RedBucks(player, -500' not in refresh, 'unchecked direct charge in remote handler'
assert 'return MissionSelection.Draw(' in src, 'daily/weekly/mission selection must handle exhaustion'
for method,next_method in [('UpdateDay','UpdateWeek'),('UpdateWeek','UpdateMission')]:
    portion=src.split('public static void '+method+'(',1)[1].split('public static void '+next_method+'(',1)[0]
    assert 'randomTasks.Count != MaxCountTasks' in portion, 'exhaustion must retain current '+method+' tasks'
print('PASS battle pass real entrypoints preserve existing tasks and paid refresh is validated')
