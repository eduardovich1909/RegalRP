from pathlib import Path
r=Path(__file__).resolve().parents[1]
main=(r/'dotnet/resources/NeptuneEvo/Main.cs').read_text()
assert 'OnlineReward(foreachPlayer, 2, 1)' not in main,'legacy daily grant must not coexist with replacement'
rules=(r/'dotnet/resources/NeptuneEvo/Character/DailyOnlineRewardRules.cs').read_text()
assert 'TimeSpan.FromHours(3)' in rules and '7200000' in rules and '10800000' in rules
