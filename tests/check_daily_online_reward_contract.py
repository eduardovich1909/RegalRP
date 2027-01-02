from pathlib import Path
r=Path(__file__).resolve().parents[1]
main=(r/'dotnet/resources/NeptuneEvo/Main.cs').read_text()
assert 'OnlineReward(foreachPlayer, 2, 1)' not in main,'unguarded legacy daily grant must not coexist with replacement'
legacy=main.split('private static void LegacyOnlineRewardBeforeActivation(',1)[1].split('private void ClearDataInNewDay()',1)[0]
assert legacy.index('DailyOnlineRewardRuntime.LegacyActive(DateTimeOffset.UtcNow)')<legacy.index('UpdateData.RedBucks'), 'legacy transitional grant must stop at activation boundary'
assert main.count('LegacyOnlineRewardBeforeActivation(foreachPlayer,')==3
rules=(r/'dotnet/resources/NeptuneEvo/Character/DailyOnlineRewardRules.cs').read_text()
assert 'TimeSpan.FromHours(3)' in rules and '7200000' in rules and '10800000' in rules
